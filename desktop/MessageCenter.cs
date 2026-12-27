using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace XiaobaDesktop
{
    internal sealed class MessageCenter : Window
    {
        private readonly Grid layout;
        private readonly TextBox query;
        private readonly Button clearQuery, resetFilters;
        private readonly ComboBox sources;
        private readonly ComboBox mode;
        private readonly ListBox results;
        private readonly Button markResults;
        private readonly Action<string> markRead;
        private readonly Action<ICollection<string>> afterRead;
        private readonly FileSystemWatcher watcher;
        private readonly DispatcherTimer debounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
        private readonly DispatcherTimer typing = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(160) };
        private readonly DispatcherTimer retry = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        private int refreshQueued;
        private HistoryEntry viewed;
        private int filterId;
        private readonly Dictionary<string, HistoryEntry> cache = new Dictionary<string, HistoryEntry>();
        private List<HistoryEntry> entries = new List<HistoryEntry>();
        private bool loading, refreshAgain, closed, changingSources, filtering;
        private bool marking;
        private string[] unreadResults = new string[0];
        private string requested;

        internal MessageCenter(Action<string> markMessageRead, Action<ICollection<string>> onRead, Action<string> draft,
            Action<bool> openPanel)
        {
            markRead = markMessageRead;
            afterRead = onRead;
            Title = "小巴 · 消息中心";
            Width = 756; Height = 540; MinWidth = 490; MinHeight = 356;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            FontFamily = new System.Windows.Media.FontFamily("Segoe UI, Microsoft YaHei UI");
            FontSize = 14;
            layout = PanelTheme.Load("MessageCenter.xaml");
            Content = layout;
            query = (TextBox)layout.FindName("Query");
            clearQuery = (Button)layout.FindName("ClearQuery");
            resetFilters = (Button)layout.FindName("ResetFilters");
            sources = (ComboBox)layout.FindName("Sources");
            mode = (ComboBox)layout.FindName("Mode");
            results = (ListBox)layout.FindName("Results");
            PanelTheme.Connect(this, layout, delegate { openPanel(false); },
                delegate { query.Focus(); query.SelectAll(); }, delegate { openPanel(true); });
            markResults = (Button)layout.FindName("MarkResults");
            markResults.Click += delegate { MarkResultsRead(); };
            clearQuery.Click += delegate { query.Clear(); query.Focus(); };
            resetFilters.Click += delegate { ResetFilters(); };
            ((Button)layout.FindName("ShowAll")).Click += delegate { ResetFilters(); };
            ((Button)layout.FindName("ToMemo")).Click += delegate {
                if (viewed != null) draft(viewed.Title);
            };
            ((Button)layout.FindName("BackToSource")).Click += delegate {
                if (viewed != null) viewed.Notice.OpenSource();
            };
            sources.Items.Add("全部来源"); sources.SelectedIndex = 0;
            ShowDetail(null);
            typing.Tick += delegate { typing.Stop(); ApplyFilter(); };
            query.TextChanged += delegate { if (!changingSources) ChangeSelection(query.Text.Length > 0); };
            sources.SelectionChanged += delegate { if (!changingSources) ChangeSelection(); };
            mode.SelectionChanged += delegate { if (!changingSources) ChangeSelection(); };
            results.SelectionChanged += delegate {
                if (filtering) return;
                requested = null;
                var entry = results.SelectedItem as HistoryEntry;
                ShowDetail(entry);
                if (entry != null && entry.Unread) markRead(entry.Id);
            };
            PreviewKeyDown += delegate(object sender, KeyEventArgs e) {
                // Give a drop-down the first Escape so it can cancel its selection.
                if (e.Key == Key.Escape && !sources.IsDropDownOpen && !mode.IsDropDownOpen)
                { if (!e.IsRepeat) Close(); e.Handled = true; }
                if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control)
                { query.Focus(); query.SelectAll(); e.Handled = true; }
                if (e.Key == Key.F && Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift))
                { ResetFilters(); e.Handled = true; }
            };
            watcher = new FileSystemWatcher(Messages.Home, "*.json") { IncludeSubdirectories = true };
            watcher.Created += delegate { RequestRefresh(); };
            watcher.Renamed += delegate { RequestRefresh(); };
            watcher.Deleted += delegate { RequestRefresh(); };
            watcher.Error += delegate { RequestRefresh(); };
            watcher.EnableRaisingEvents = true;
            debounce.Tick += delegate { debounce.Stop(); LoadEntries(); };
            retry.Tick += delegate { retry.Stop(); LoadEntries(); };
            Activated += delegate { LoadEntries(); };
            Loaded += delegate { query.Focus(); };
            Closed += delegate { closed = true; typing.Stop(); debounce.Stop(); retry.Stop(); watcher.Dispose(); };
        }

        internal void Present(string id, bool onlyUnread, string search = "", bool attention = false)
        {
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            bool active = IsActive;
            SelectView(id, onlyUnread, search, attention);
            Show();
            Activate();
            query.Focus();
            query.SelectAll();
            // Activating the window also schedules a reload.
            if (active || !IsActive) LoadEntries();
        }

        internal void SelectView(string id, bool onlyUnread, string search, bool attention)
        {
            if (search != null || onlyUnread || attention || id != null)
            {
                SetFilters(search ?? "", attention ? 3 : onlyUnread ? 1 : 0);
                ShowDetail(null);
                requested = id;
                filterId++;
                results.IsEnabled = false;
                markResults.IsEnabled = false;
            }
        }

        private void SetFilters(string search, int choice)
        {
            typing.Stop();
            changingSources = true;
            query.Text = search;
            sources.SelectedIndex = 0;
            mode.SelectedIndex = choice;
            changingSources = false;
            UpdateFilterButtons();
        }

        private void ResetFilters()
        {
            if (resetFilters.IsEnabled)
            {
                SetFilters("", 0);
                ChangeSelection();
            }
            query.Focus();
        }

        private void UpdateFilterButtons()
        {
            clearQuery.Visibility = query.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            resetFilters.IsEnabled = query.Text.Length > 0 || sources.SelectedIndex > 0 || mode.SelectedIndex > 0;
        }

        private void ChangeSelection(bool waitForTyping = false)
        {
            // Stale rows must not be opened or marked read during the typing delay.
            filterId++;
            typing.Stop();
            results.IsEnabled = false;
            markResults.IsEnabled = false;
            requested = null;
            UpdateFilterButtons();
            ShowDetail(null);
            if (waitForTyping) typing.Start();
            else ApplyFilter();
        }

        internal void RequestRefresh()
        {
            if (Interlocked.Exchange(ref refreshQueued, 1) != 0) return;
            Dispatcher.BeginInvoke(new Action(delegate {
                Interlocked.Exchange(ref refreshQueued, 0);
                if (!closed) debounce.Start();
            }), DispatcherPriority.Background);
        }

        private async void LoadEntries()
        {
            if (closed) return;
            if (loading || marking) { refreshAgain = true; return; }
            loading = true;
            retry.Stop();
            try
            {
                bool incomplete = false;
                entries = await Task.Run(() => Messages.LoadHistory(cache, out incomplete));
                if (closed) return;
                if (incomplete) retry.Start();
                var source = sources.SelectedIndex > 0 ? (string)sources.SelectedItem : null;
                changingSources = true;
                sources.Items.Clear();
                sources.Items.Add("全部来源");
                int selectedSource = 0;
                foreach (var item in entries.Select(e => e.Source).Distinct().OrderBy(s => s))
                {
                    int index = sources.Items.Add(item);
                    if (item == source) selectedSource = index;
                }
                sources.SelectedIndex = selectedSource;
                changingSources = false;
                UpdateFilterButtons();
                ApplyFilter(true);
            }
            catch (IOException) { if (!closed) retry.Start(); SetStatus("暂时无法读取本机消息记录。"); }
            catch (UnauthorizedAccessException) { SetStatus("当前用户无法读取消息目录。"); }
            finally
            {
                loading = false;
                if (refreshAgain && !closed) { refreshAgain = false; debounce.Start(); }
            }
        }

        internal static List<HistoryEntry> Filter(List<HistoryEntry> all, string source, int choice, MessageQuery search)
        {
            return all.Where(e => (source == null || source == e.Source)
                && (choice != 1 || e.Unread) && (choice != 2 || e.Notice.state == "failed")
                && (choice != 3 || (e.Unread && e.Notice.NeedsAttention))
                && search.Matches(e)).ToList();
        }

        private async void ApplyFilter(bool keepDetail = false)
        {
            typing.Stop();
            int token = ++filterId;
            markResults.IsEnabled = false;
            string source = sources.SelectedIndex > 0 ? (string)sources.SelectedItem : null;
            int choice = mode.SelectedIndex;
            var all = entries;
            var search = MessageQuery.Parse(query.Text, DateTime.Now);
            var items = await Task.Run(() => Filter(all, source, choice, search));
            if (closed || token != filterId) return;
            var preferred = requested ?? (viewed == null ? null : viewed.Id);
            var match = items.Find(e => e.Id == preferred);
            filtering = true;
            try { results.ItemsSource = items; results.SelectedItem = match; }
            finally { filtering = false; }
            results.IsEnabled = true;
            if (!keepDetail && items.Count > 0) results.ScrollIntoView(items[0]);
            // An opened unread item leaves that list, but keep its text available for reading.
            if (match == null && keepDetail && (choice == 1 || choice == 3 || search.UnreadOnly)
                && requested == null && viewed != null)
                match = all.Find(e => e.Id == viewed.Id && !e.Unread && (source == null || source == e.Source));
            ShowDetail(match);
            if (requested != null && match != null)
            {
                results.ScrollIntoView(match);
                requested = null;
                if (match.Unread) markRead(match.Id);
            }
            unreadResults = items.Where(e => e.Unread).Select(e => e.Id).ToArray();
            markResults.IsEnabled = !marking && unreadResults.Length > 0;
            markResults.ToolTip = "只标记当前筛选结果中的 " + unreadResults.Length + " 条未读消息";
            SetStatus(String.Format("显示 {0} 条   ·   其中未读 {1} 条   ·   共 {2} 条", items.Count, unreadResults.Length, all.Count)
                + (search.Description.Length > 0 ? "   ·   " + search.Description : ""));
        }

        internal static HashSet<string> MarkSnapshot(string[] ids)
        {
            var saved = new HashSet<string>(StringComparer.Ordinal);
            foreach (var id in ids)
            {
                try { Messages.MarkAsRead(id); saved.Add(id); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            return saved;
        }

        private async void MarkResultsRead()
        {
            // Freeze the set before the modal dialog pumps incoming watcher events.
            var snapshot = unreadResults;
            if (marking || snapshot.Length == 0) return;
            if (MessageBox.Show(this, "将当前结果中的 " + snapshot.Length +
                " 条未读消息标为已读？记录仍可搜索，新收到的消息不受影响。", "小巴 · 消息中心",
                MessageBoxButton.OKCancel, MessageBoxImage.Question, MessageBoxResult.Cancel) != MessageBoxResult.OK) return;
            marking = true;
            markResults.IsEnabled = false;
            var saved = await Task.Run(() => MarkSnapshot(snapshot));
            marking = false;
            afterRead(saved);
            if (closed) return;
            if (saved.Count != snapshot.Length)
                MessageBox.Show(this, (snapshot.Length - saved.Count) + " 条消息未能标记，请稍后重试。", Title);
            RequestRefresh();
        }

        private void SetStatus(string text)
        {
            var status = (TextBlock)layout.FindName("Count");
            status.Text = text;
            status.ToolTip = text;
        }

        private void ShowDetail(HistoryEntry e)
        {
            if (e == null || viewed == null || e.Id != viewed.Id)
            {
                ((ScrollViewer)layout.FindName("Reading")).ScrollToTop();
                ((System.Windows.Controls.Primitives.ToggleButton)layout.FindName("ExpandTitle")).IsChecked = false;
            }
            viewed = e;
            ((Grid)layout.FindName("Detail")).Visibility = e == null ? Visibility.Collapsed : Visibility.Visible;
            ((StackPanel)layout.FindName("EmptyState")).Visibility = e == null ? Visibility.Visible : Visibility.Collapsed;
            if (e == null) ShowEmptyState();
            ((TextBlock)layout.FindName("Metadata")).Text = e == null ? "" : e.Source + "  ·  " + e.Notice.Status + "  ·  " + e.Received;
            ((TextBlock)layout.FindName("Headline")).Text = e == null ? "" : e.Title;
            ((TextBox)layout.FindName("Body")).Text = e == null ? "" : e.Body;
            ((TextBlock)layout.FindName("NoBody")).Visibility = e != null && String.IsNullOrWhiteSpace(e.Body)
                ? Visibility.Visible : Visibility.Collapsed;
            var back = (Button)layout.FindName("BackToSource");
            var link = e == null ? null : e.Notice.SourceLink();
            back.Visibility = link == null ? Visibility.Collapsed : Visibility.Visible;
            ((TextBlock)layout.FindName("Destination")).Text = link == null ? "" : e.Notice.SourceCaption(link);
            back.ToolTip = link == null ? null : e.Notice.SourceCaption(link);
        }

        private void ShowEmptyState()
        {
            bool noHistory = entries.Count == 0;
            bool noMatch = !noHistory && results.Items.Count == 0;
            string heading = noHistory ? "还没有消息" : noMatch ? "没有匹配的消息" : "选择一条消息";
            if (noMatch && query.Text.Length == 0 && sources.SelectedIndex == 0)
            {
                if (mode.SelectedIndex == 1) heading = "消息都已读完";
                if (mode.SelectedIndex == 2) heading = "没有失败的任务";
                if (mode.SelectedIndex == 3) heading = "暂无需要关注的消息";
            }
            ((TextBlock)layout.FindName("EmptyTitle")).Text = heading;
            ((TextBlock)layout.FindName("Empty")).Text = noHistory ? "收到的消息会保存在这里，随时可以搜索。" :
                noMatch ? "可以更换关键词，或调整来源和状态筛选。" : "打开后会标为已读，正文可以复制。";
            ((Button)layout.FindName("ShowAll")).Visibility = noMatch ? Visibility.Visible : Visibility.Collapsed;
        }
    }
}
