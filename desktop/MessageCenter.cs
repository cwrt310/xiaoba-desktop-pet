using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Threading;

namespace XiaobaDesktop
{
    internal sealed class MessageCenter : Window
    {
        private readonly Grid layout;
        private readonly TextBox query;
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

        internal MessageCenter(Action<string> markMessageRead, Action<ICollection<string>> onRead, Action<string> draft)
        {
            markRead = markMessageRead;
            afterRead = onRead;
            Title = "小巴 · 消息中心";
            Width = 700; Height = 455; MinWidth = 490; MinHeight = 300;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            FontFamily = new System.Windows.Media.FontFamily("Segoe UI, Microsoft YaHei UI");
            FontSize = 14;
            using (var input = Assembly.GetExecutingAssembly().GetManifestResourceStream("MessageCenter.xaml"))
                layout = (Grid)XamlReader.Load(input);
            Content = layout;
            query = (TextBox)layout.FindName("Query");
            sources = (ComboBox)layout.FindName("Sources");
            mode = (ComboBox)layout.FindName("Mode");
            results = (ListBox)layout.FindName("Results");
            markResults = (Button)layout.FindName("MarkResults");
            markResults.Click += delegate { MarkResultsRead(); };
            ((Button)layout.FindName("ToMemo")).Click += delegate {
                if (viewed != null) draft(viewed.Title);
            };
            ((Button)layout.FindName("BackToSource")).Click += delegate {
                if (viewed != null) viewed.Notice.OpenSource();
            };
            sources.Items.Add("全部来源"); sources.SelectedIndex = 0;
            typing.Tick += delegate { typing.Stop(); ApplyFilter(); };
            query.TextChanged += delegate {
                filterId++;
                if (!changingSources) { requested = null; ShowDetail(null); }
                markResults.IsEnabled = false;
                typing.Stop();
                if (!changingSources) typing.Start();
            };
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
                if (e.Key == Key.Escape) { Close(); e.Handled = true; }
                if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control)
                { query.Focus(); query.SelectAll(); e.Handled = true; }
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
            ShowDetail(null);
            requested = id;
            filterId++;
            markResults.IsEnabled = false;
            changingSources = true;
            query.Text = search; sources.SelectedIndex = 0;
            mode.SelectedIndex = attention ? 3 : onlyUnread ? 1 : 0;
            changingSources = false;
            Show();
            Activate();
            query.Focus();
            LoadEntries();
        }

        private void ChangeSelection()
        {
            requested = null;
            ShowDetail(null);
            ApplyFilter();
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
            SetStatus((search.Description.Length > 0 ? search.Description + "   ·   " : "") +
                String.Format("显示 {0}   ·   未读 {1}   ·   共 {2}", items.Count, all.Count(e => e.Unread), all.Count));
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
            var empty = (TextBlock)layout.FindName("Empty");
            empty.Text = entries.Count == 0 ? "收到的消息会保存在这里。" : results.Items.Count == 0
                ? "没有匹配的消息，试试其他关键词或来源。" : "点选一条消息，查看正文。";
            empty.Visibility = e == null ? Visibility.Visible : Visibility.Collapsed;
            ((TextBlock)layout.FindName("Metadata")).Text = e == null ? "" : e.Source + "  ·  " + e.Notice.Status + "  ·  " + e.Received;
            ((TextBlock)layout.FindName("Headline")).Text = e == null ? "" : e.Title;
            ((TextBox)layout.FindName("Body")).Text = e == null ? "" : e.Body;
            var back = (Button)layout.FindName("BackToSource");
            var link = e == null ? null : e.Notice.SourceLink();
            back.Visibility = link == null ? Visibility.Collapsed : Visibility.Visible;
            ((TextBlock)layout.FindName("Destination")).Text = link == null ? "" : e.Notice.SourceCaption(link);
            back.ToolTip = link == null ? null : e.Notice.SourceCaption(link);
        }
    }
}
