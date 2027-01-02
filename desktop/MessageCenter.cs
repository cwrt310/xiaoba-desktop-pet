using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace XiaobaDesktop
{
    // The message page has no independent window, focus loop or close command.
    internal sealed class MessageCenter : IDisposable
    {
        private readonly Grid layout;
        private readonly TextBox query;
        private readonly Button clearQuery, resetFilters;
        private readonly ComboBox sources;
        private readonly ComboBox mode;
        private readonly ListBox results;
        private readonly Button markAll, markResults, undoRead, toggleRead, showAll, focusPriority;
        private readonly Action<string> markRead;
        private readonly Action<ICollection<string>> afterRead;
        private readonly FileSystemWatcher watcher;
        private readonly DispatcherTimer debounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
        private readonly DispatcherTimer typing = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(160) };
        private readonly DispatcherTimer retry = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        private int refreshQueued;
        private HistoryEntry viewed;
        private int filterId, openedRevision;
        private readonly Dictionary<string, HistoryEntry> cache = new Dictionary<string, HistoryEntry>();
        private List<HistoryEntry> entries = new List<HistoryEntry>();
        private bool active, loading, refreshAgain, closed, changingSources, filtering;
        private bool marking, incomplete, loadFailed, hasOlderHistory, batchFailed;
        private int priorityCount, widerMatches;
        private string[] undoIds = new string[0];
        private string feedback = "";
        private string requested;

        internal MessageCenter(Window parent, Grid page, Action<string> markMessageRead,
            Action<ICollection<string>> onRead, Action<string> draft)
        {
            layout = page;
            markRead = markMessageRead;
            afterRead = onRead;
            query = (TextBox)layout.FindName("Query");
            clearQuery = (Button)layout.FindName("ClearQuery");
            resetFilters = (Button)layout.FindName("ResetFilters");
            sources = (ComboBox)layout.FindName("Sources");
            mode = (ComboBox)layout.FindName("Mode");
            results = (ListBox)layout.FindName("Results");
            markAll = (Button)layout.FindName("MarkAll");
            markResults = (Button)layout.FindName("MarkResults");
            undoRead = (Button)layout.FindName("UndoRead");
            toggleRead = (Button)layout.FindName("ToggleRead");
            showAll = (Button)layout.FindName("ShowAll");
            focusPriority = (Button)layout.FindName("FocusPriority");
            toggleRead.Click += delegate { ChangeRead(toggleRead); };
            markAll.Click += delegate { ChangeRead(markAll); };
            markResults.Click += delegate { ChangeRead(markResults); };
            undoRead.Click += delegate { ChangeRead(undoRead); };
            clearQuery.Click += delegate { query.Clear(); query.Focus(); };
            resetFilters.Click += delegate { ResetFilters(); };
            showAll.Click += delegate {
                bool widen = widerMatches > 0;
                if (!widen && resetFilters.IsEnabled) { ResetFilters(); return; }
                SetFilters(widen ? query.Text : "", widen || hasOlderHistory ? 4 : 0);
                ChangeSelection();
                query.Focus();
            };
            focusPriority.Click += delegate {
                SetFilters("", 3);
                ChangeSelection();
                query.Focus();
            };
            ((Button)layout.FindName("ToMemo")).Click += delegate {
                if (viewed != null) draft(viewed.Title);
            };
            ((Button)layout.FindName("BackToSource")).Click += delegate {
                if (viewed != null) viewed.Notice.OpenSource();
            };
            sources.Items.Add(L("全部来源","All sources")); sources.SelectedIndex = 0;
            RefreshLanguage();
            ShowDetail(null);
            typing.Tick += delegate { typing.Stop(); ApplyFilter(); };
            query.TextChanged += delegate { if (!changingSources) ChangeSelection(query.Text.Length > 0); };
            sources.SelectionChanged += delegate { if (!changingSources) ChangeSelection(); };
            mode.SelectionChanged += delegate { if (!changingSources) ChangeSelection(); };
            results.SelectionChanged += delegate {
                if (filtering || !active || !results.IsEnabled) return;
                requested = null;
                var entry = results.SelectedItem as HistoryEntry;
                ShowDetail(entry);
                if (entry != null && entry.Unread) ReadOnOpen(entry.Id);
            };
            watcher = new FileSystemWatcher(Messages.Home, "*.json") { IncludeSubdirectories = true };
            watcher.Created += OnFileChange;
            watcher.Renamed += OnFileChange;
            watcher.Deleted += OnFileChange;
            watcher.Error += delegate { RequestRefresh(); };
            debounce.Tick += delegate { debounce.Stop(); LoadEntries(); };
            retry.Tick += delegate { retry.Stop(); LoadEntries(); };
        }

        private void ReadOnOpen(string id)
        {
            // The old row still says unread until the next disk snapshot. Do not let a
            // second click race that snapshot, or refreshes acknowledge this row twice.
            DisableActions();
            openedRevision++;
            filterId++;
            markRead(id);
            RequestRefresh();
        }

        private void OnFileChange(object sender, FileSystemEventArgs e)
        {
            if (IsMessageChange(e)) RequestRefresh();
        }

        internal static bool IsMessageChange(FileSystemEventArgs e)
        {
            // The watcher's *.json filter can match either side of a rename.
            var rename = e as RenamedEventArgs;
            return IsMessageFile(e.FullPath) || (rename != null && IsMessageFile(rename.OldFullPath));
        }

        private static bool IsMessageFile(string path)
        {
            if (String.IsNullOrEmpty(path) || !path.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) return false;
            string dir = Path.GetDirectoryName(path);
            if (String.IsNullOrEmpty(dir)) return false;
            return String.Equals(dir, Messages.Inbox, StringComparison.OrdinalIgnoreCase) ||
                String.Equals(dir, Messages.History, StringComparison.OrdinalIgnoreCase) ||
                String.Equals(dir, Messages.ReadHistory, StringComparison.OrdinalIgnoreCase);
        }

        private static string L(string zh, string en) { return PanelTheme.Text(zh,en); }

        internal void RefreshLanguage()
        {
            var recent=(ComboBoxItem)mode.Items[0];
            int days=Messages.RecentDays;
            recent.Content=days>0 ? L("近期消息","Recent") : L("全部消息","All");
            recent.ToolTip=days>0
                ? L("最近 "+Messages.RecentDays+" 天，以及全部未读、失败和待处理消息。搜索或指定来源可查全部历史。",
                    "Last "+Messages.RecentDays+" days plus unread, failed and pending messages. Search covers all history.")
                : L("显示全部消息","Show all messages");
            changingSources=true;
            try
            {
                int choice=sources.SelectedIndex;
                sources.Items[0]=L("全部来源","All sources");
                sources.SelectedIndex=choice;
            }
            finally { changingSources=false; }
            results.Items.Refresh();
            ShowDetail(viewed);
        }

        internal bool DropDownOpen { get { return sources.IsDropDownOpen || mode.IsDropDownOpen; } }

        internal void FocusSearch()
        {
            query.Focus();
            query.SelectAll();
        }

        internal void Enter(string id, bool onlyUnread, string search, bool attention)
        {
            bool targeted = search != null || onlyUnread || attention || id != null;
            if (active && !targeted) { FocusSearch(); return; }
            active = true;
            watcher.EnableRaisingEvents = true;
            DisableActions();
            results.IsEnabled = false;
            if (targeted)
            {
                SetFilters(search ?? "", attention ? 3 : onlyUnread ? 1 : 0);
                ShowDetail(null);
                requested = id;
                filterId++;
            }
            FocusSearch();
            LoadEntries();
        }

        internal void Leave()
        {
            if (!active) return;
            active = false;
            DisableActions();
            // A pending jump must never mark an unread item after a tab change.
            requested = null;
            filterId++;
            typing.Stop();
            debounce.Stop();
            retry.Stop();
            refreshAgain = false;
            watcher.EnableRaisingEvents = false;
        }

        public void Dispose()
        {
            if (closed) return;
            closed = true;
            Leave();
            watcher.Dispose();
        }

        private void SetFilters(string search, int choice)
        {
            typing.Stop();
            changingSources = true;
            try
            {
                query.Text = search;
                sources.SelectedIndex = 0;
                mode.SelectedIndex = choice;
            }
            finally { changingSources = false; }
            UpdateFilterButtons();
        }

        internal void ResetFilters()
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
            DisableActions();
            requested = null;
            widerMatches = 0;
            UpdateFilterButtons();
            ShowDetail(null);
            if (waitForTyping) typing.Start();
            else ApplyFilter();
        }

        private void DisableActions()
        {
            markAll.IsEnabled = markResults.IsEnabled = undoRead.IsEnabled = false;
            toggleRead.IsEnabled = showAll.IsEnabled = focusPriority.IsEnabled = false;
        }

        internal void RequestRefresh()
        {
            if (Interlocked.Exchange(ref refreshQueued, 1) != 0) return;
            layout.Dispatcher.BeginInvoke(new Action(delegate {
                Interlocked.Exchange(ref refreshQueued, 0);
                if (active) debounce.Start();
            }), DispatcherPriority.Background);
        }

        private async void LoadEntries()
        {
            if (!active) return;
            if (loading || marking) { refreshAgain = true; return; }
            loading = true;
            filterId++;
            DisableActions();
            retry.Stop();
            try
            {
                bool partial = false;
                int revision = openedRevision;
                var loaded = await Task.Run(() => Messages.LoadHistory(cache, out partial));
                if (!active) return;
                // A user may select a row during a background folder refresh.
                // Never re-enable the old action from a pre-read snapshot.
                if (revision != openedRevision) { refreshAgain = true; return; }
                entries = loaded;
                priorityCount = entries.Count(e => e.Unread && e.Notice.NeedsAttention);
                loadFailed = false;
                incomplete = partial;
                if (incomplete) retry.Start();
                var cutoff = RecentCutoff();
                hasOlderHistory = entries.Any(e => !InRecentView(e, cutoff));
                var source = sources.SelectedIndex > 0 ? (string)sources.SelectedItem : null;
                changingSources = true;
                sources.Items.Clear();
                sources.Items.Add(L("全部来源","All sources"));
                int selectedSource = 0;
                foreach (var item in entries.Select(e => e.Source).Distinct().OrderBy(s => s))
                {
                    int index = sources.Items.Add(item);
                    if (item == source) selectedSource = index;
                }
                // A missing or locked file must not silently widen a source filter.
                if (source != null && selectedSource == 0) selectedSource = sources.Items.Add(source);
                sources.SelectedIndex = selectedSource;
                if (requested != null && mode.SelectedIndex == 0 &&
                    entries.Any(e => e.Id == requested && !InRecentView(e, cutoff))) mode.SelectedIndex = 4;
                changingSources = false;
                UpdateFilterButtons();
                ShowFeedback();
            }
            catch (IOException) { LoadError(L("暂时无法读取本机消息记录。","Local messages are temporarily unavailable.")); return; }
            catch (UnauthorizedAccessException) { LoadError(L("当前用户无法读取消息目录。","Cannot read the message folder.")); return; }
            finally
            {
                changingSources = false;
                loading = false;
                if (refreshAgain && active) { refreshAgain = false; debounce.Start(); }
            }
            ApplyFilter(true);
        }

        private void LoadError(string message)
        {
            if (!active) return;
            loadFailed = true;
            results.IsEnabled = false;
            SetStatus(message);
            retry.Start();
        }

        private static DateTime RecentCutoff()
        {
            // Match the local calendar days used by the 最近7天 query.
            int days = Messages.RecentDays;
            return days > 0 ? DateTime.Today.AddDays(1 - days).ToUniversalTime() : DateTime.MinValue;
        }

        private static bool InRecentView(HistoryEntry entry, DateTime cutoff)
        {
            return entry.Unread || entry.Notice.NeedsAttention || entry.ReceivedUtc >= cutoff;
        }

        internal static List<HistoryEntry> Filter(List<HistoryEntry> all, string source, int choice, MessageQuery search)
        {
            bool recentOnly = choice == 0 && source == null && !search.HasTerms;
            var cutoff = RecentCutoff();
            return all.Where(e => (source == null || source == e.Source)
                && (!recentOnly || InRecentView(e, cutoff))
                && (choice != 1 || e.Unread) && (choice != 2 || e.Notice.state == "failed")
                && (choice != 3 || (e.Unread && e.Notice.NeedsAttention))
                && search.Matches(e)).ToList();
        }

        private async void ApplyFilter(bool keepDetail = false)
        {
            if (!active || loading || loadFailed || marking) return;
            typing.Stop();
            int token = ++filterId;
            DisableActions();
            string source = sources.SelectedIndex > 0 ? (string)sources.SelectedItem : null;
            int choice = mode.SelectedIndex;
            var all = entries;
            var search = MessageQuery.Parse(query.Text, DateTime.Now);
            int otherMatches = 0;
            var items = await Task.Run(() => {
                var matches = Filter(all, source, choice, search);
                if (matches.Count == 0 && search.HasTerms &&
                    (source != null || (choice >= 1 && choice <= 3)))
                    otherMatches = all.Count(search.Matches);
                return matches;
            });
            if (!active || token != filterId) return;
            widerMatches = otherMatches;
            var preferred = requested ?? (viewed == null ? null : viewed.Id);
            var match = items.Find(e => e.Id == preferred);
            filtering = true;
            try
            {
                // Reloading an unchanged folder should not reset the list's scroll position.
                var previous = results.ItemsSource as List<HistoryEntry>;
                if (previous == null || !previous.SequenceEqual(items)) results.ItemsSource = items;
                results.SelectedItem = match;
            }
            finally { filtering = false; }
            results.IsEnabled = true;
            if (!keepDetail && items.Count > 0) results.ScrollIntoView(items[0]);
            // Changing a read flag can remove a row from either a read or unread filter.
            // A deliberate change of filter already clears viewed in ChangeSelection.
            if (match == null && keepDetail && requested == null && viewed != null)
                match = all.Find(e => e.Id == viewed.Id && (source == null || source == e.Source));
            showAll.IsEnabled = focusPriority.IsEnabled = true;
            ShowDetail(match);
            if (requested != null && match != null)
            {
                results.ScrollIntoView(match);
                requested = null;
                if (match.Unread) { ReadOnOpen(match.Id); return; }
            }
            else if (!incomplete) requested = null;
            int unread = all.Count(e => e.Unread);
            int matched = items.Count(e => e.Unread);
            bool filtered = source != null || search.HasTerms || choice == 2 || choice == 3;
            markAll.IsEnabled = unread > 0;
            markAll.ToolTip = L("将所有来源中已加载的 " + unread + " 条未读消息标为已读，不受当前筛选影响","Mark all "+unread+" loaded unread messages as read, across all filters");
            markResults.IsEnabled = filtered && matched > 0;
            markResults.Visibility = markResults.IsEnabled ? Visibility.Visible : Visibility.Collapsed;
            markResults.ToolTip = L("仅将当前筛选结果中的 " + matched + " 条未读消息标为已读","Mark only these "+matched+" results as read");
            undoRead.IsEnabled = undoIds.Length > 0;
            if (PanelTheme.English)
                SetStatus(unread+" unread"+(filtered ? " · "+matched+" here" : "")+" · "+items.Count+"/"+all.Count+" shown");
            else SetStatus("全部未读 " + unread + (filtered ? " · 当前未读 " + matched + " · " : "  ·  显示 ")
                + items.Count + "/" + all.Count + " 条"
                + (search.Description.Length > 0 ? "  ·  " + search.Description : ""));
        }

        internal static HashSet<string> MarkSnapshot(string[] ids)
        {
            return MoveSnapshot(ids, false, new List<string>());
        }

        private static HashSet<string> MoveSnapshot(string[] ids, bool undo, List<string> failed)
        {
            var saved = new HashSet<string>(StringComparer.Ordinal);
            foreach (var id in ids)
            {
                try
                {
                    if (undo ? Messages.RestoreUnread(id) : Messages.MarkAsRead(id)) saved.Add(id);
                }
                catch (IOException) { failed.Add(id); }
                catch (UnauthorizedAccessException) { failed.Add(id); }
                catch (System.Security.SecurityException) { failed.Add(id); }
            }
            return saved;
        }

        private async void ChangeRead(Button action)
        {
            if (!active || marking || loading || !action.IsEnabled || action.Visibility != Visibility.Visible) return;
            // Capture exactly the loaded IDs at click time. Never rescan the inbox on the worker.
            bool single = action == toggleRead;
            if (single && (viewed == null || !results.IsEnabled)) return;
            bool undo = action == undoRead;
            bool restore = undo || (single && !viewed.Unread);
            var scope = action == markResults ? results.ItemsSource.Cast<HistoryEntry>() : entries;
            var snapshot = single ? new[] { viewed.Id } : undo ? undoIds :
                scope.Where(e => e.Unread).Select(e => e.Id).ToArray();
            if (snapshot.Length == 0) return;
            marking = true;
            filterId++;
            requested = null;
            results.IsEnabled = false;
            DisableActions();
            feedback = restore ? L("正在恢复未读…","Restoring unread…") : L("正在标为已读…","Marking as read…");
            batchFailed = false;
            ShowFeedback();
            var failed = new List<string>();
            HashSet<string> saved;
            try { saved = await Task.Run(() => MoveSnapshot(snapshot, restore, failed)); }
            catch (Exception ex)
            {
                // An async event must also recover if the worker failed before returning a snapshot.
                if (closed) return;
                System.Diagnostics.Trace.TraceError("Message batch failed: {0}",ex.GetType().Name);
                batchFailed=true;
                feedback=L("操作中断，正在重新核对消息状态。","Interrupted. Refreshing message status.");
                ShowFeedback();
                marking=false;
                LoadEntries();
                return;
            }
            finally { marking=false; }
            // Undo must neither acknowledge a bubble nor re-open the restored row.
            bool notified=true;
            try
            {
                if (restore) afterRead(new string[0]);
                else afterRead(saved);
            }
            catch (Exception ex)
            {
                notified=false;
                System.Diagnostics.Trace.TraceError("Message notification refresh failed: {0}",ex.GetType().Name);
            }
            if (closed) return;
            if (undo && viewed != null && saved.Contains(viewed.Id)) ShowDetail(null);
            // A later explicit choice wins over the last bulk read, including when
            // the user restores and then re-reads one message before undoing the rest.
            if (single) undoIds = undoIds.Where(id => !saved.Contains(id)).ToArray();
            else if (undo) undoIds = failed.ToArray();
            else if (saved.Count > 0) undoIds = saved.ToArray();
            undoRead.Visibility = undoIds.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            undoRead.ToolTip = L("将上次批量已读的 " + undoIds.Length + " 条消息恢复为未读，不会重复弹出提醒","Restore "+undoIds.Length+" unread messages without repeating alerts");
            feedback = restore ? L("已恢复 "+saved.Count+" 条未读","Restored "+saved.Count+" unread") :
                L("已将 "+saved.Count+" 条标为已读","Marked "+saved.Count+" as read");
            if (single && saved.Count > 0)
                feedback = restore ? L("已标为未读，不会再次弹出","Unread · no new alert") : L("已标为已读","Marked as read");
            batchFailed = failed.Count > 0 || !notified;
            if (failed.Count>0) feedback += L(" · " + failed.Count + " 条失败，请重试"," · "+failed.Count+" failed. Try again.");
            else if (saved.Count == 0) feedback = L("消息状态已变化，无需更新","Message status changed. No update needed.");
            if (!notified) feedback+=L(" · 桌面提醒未能刷新"," · Desktop alerts could not refresh");
            ShowFeedback();
            LoadEntries();
        }

        private void ShowFeedback()
        {
            var status = (TextBlock)layout.FindName("BatchStatus");
            status.Text = feedback;
            if (incomplete) status.Text += feedback.Length > 0 ? L(" · 部分消息未加载"," · Partial results") :
                L("部分消息暂时无法读取，将自动重试","Some messages are unavailable. Retrying…");
            status.Foreground = PanelTheme.ColorOf(incomplete || batchFailed ? "Gold" : "Link");
            status.Visibility = status.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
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
            toggleRead.Visibility = e == null ? Visibility.Collapsed : Visibility.Visible;
            toggleRead.IsEnabled = e != null && results.IsEnabled && active && !loading && !marking;
            bool unread = e != null && e.Unread;
            toggleRead.Content = unread ? L("标为已读","Mark read") : L("标为未读","Mark unread");
            toggleRead.ToolTip = unread ? L("只将这条消息标为已读","Mark this message as read") :
                L("稍后再处理，保留原时间，不重复弹窗","Keep for later with the original date and no new alert");
            ((Grid)layout.FindName("Detail")).Visibility = e == null ? Visibility.Collapsed : Visibility.Visible;
            ((StackPanel)layout.FindName("EmptyState")).Visibility = e == null ? Visibility.Visible : Visibility.Collapsed;
            if (e == null) ShowEmptyState();
            ((TextBlock)layout.FindName("Metadata")).Text = e == null ? "" : e.Source + "  ·  " + PanelTheme.Status(e.Notice) + "  ·  " + e.Received;
            ((TextBlock)layout.FindName("Headline")).Text = e == null ? "" : e.Title;
            ((TextBox)layout.FindName("Body")).Text = e == null ? "" : e.Body;
            ((TextBlock)layout.FindName("NoBody")).Visibility = e != null && String.IsNullOrWhiteSpace(e.Body)
                ? Visibility.Visible : Visibility.Collapsed;
            var back = (Button)layout.FindName("BackToSource");
            var link = e == null ? null : e.Notice.SourceLink();
            back.Visibility = link == null ? Visibility.Collapsed : Visibility.Visible;
            string caption=link==null ? null : L(e.Notice.SourceCaption(link),
                e.Notice.threadId!=null ? "Open Codex" : "Open "+link.IdnHost);
            ((TextBlock)layout.FindName("Destination")).Text = caption ?? "";
            back.ToolTip = caption;
        }

        private void ShowEmptyState()
        {
            bool noHistory = entries.Count == 0;
            bool noMatch = !noHistory && results.Items.Count == 0;
            bool recent = mode.SelectedIndex == 0 && sources.SelectedIndex == 0 && String.IsNullOrWhiteSpace(query.Text);
            string heading = noHistory ? L("还没有消息","No messages yet") :
                noMatch ? L("没有匹配的消息","No matches") : L("选择一条消息","Select a message");
            if (noMatch && query.Text.Length == 0 && sources.SelectedIndex == 0)
            {
                if (recent) heading = L("最近 "+Messages.RecentDays+" 天没有新消息","No recent messages");
                if (mode.SelectedIndex == 1) heading = L("消息都已读完","All caught up");
                if (mode.SelectedIndex == 2) heading = L("没有失败的任务","No failed tasks");
                if (mode.SelectedIndex == 3) heading = L("暂无需要关注的消息","Nothing needs attention");
            }
            bool partial = incomplete && results.Items.Count == 0;
            bool priority = recent && priorityCount > 0 && !noMatch && !noHistory;
            if (priority) heading = L("有 "+priorityCount+" 条需要关注",
                priorityCount==1 ? "1 needs attention" : priorityCount+" need attention");
            ((TextBlock)layout.FindName("EmptyTitle")).Text = partial ? L("部分消息暂时无法读取","Some messages are unavailable") : heading;
            ((TextBlock)layout.FindName("Empty")).Text = partial ? L("稍后会自动重试。","Retrying shortly.") :
                noHistory ? L("收到的消息会保存在这里，随时可以搜索。","Incoming messages will appear here.") :
                widerMatches > 0 ? L("移除来源和状态筛选后可找到 "+widerMatches+" 条。","Keep the search and show "+widerMatches+" across all sources and statuses.") :
                noMatch && recent ? L("更早的已读消息可以在全部历史中找到。","Older messages are in your history.") :
                noMatch ? L("可以更换关键词，或调整来源和状态筛选。","Try another keyword, source or filter.") :
                priority ? L("先看看失败和待处理的任务。","Review failed and pending tasks.") :
                L("打开后标为已读，也可以改回未读。","Open to read. Mark unread to revisit.");
            focusPriority.Content = L("查看需关注","View priority");
            focusPriority.Visibility = priority ? Visibility.Visible : Visibility.Collapsed;
            showAll.Content = widerMatches > 0 ? L("在全部历史中搜索","Search all history") :
                noMatch && !recent ? L("重置筛选","Reset filters") : L("查看全部历史","Full history");
            showAll.Visibility = noMatch || (recent && hasOlderHistory) ? Visibility.Visible : Visibility.Collapsed;
        }
    }
}
