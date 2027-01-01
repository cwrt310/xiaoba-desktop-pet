using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Controls.Primitives;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace XiaobaDesktop
{
    internal sealed partial class CompanionWindow : Window
    {
        private readonly Grid view;
        private readonly Companion model;
        private readonly Action<string> changed;
        private readonly MessageCenter reader;
        private PanelPage current;
        private readonly TextBox input;
        private string first;
        private bool closed, reading, again;
        private DateTime nextBrief;
        private DateTime inboxStamp, archiveStamp;
        private string lastStats;
        private string lastPhase;
        private bool suggest, replyError;
        private bool exiting;
        private Action takeAdvice;

        internal CompanionWindow(Companion state, ImageSource image, Action<string> notify,
            Action<string> markRead, Action<ICollection<string>> afterRead, DesktopContext desktop = null,
            ChatBridge chatBridge = null, Dictionary<string, Animation> lakeMotions = null, RoomBond bond = null)
        {
            UpdateTitle();
            Width = Math.Min(636, SystemParameters.WorkArea.Width);
            Height = Math.Min(710, SystemParameters.WorkArea.Height);
            MinWidth = 490; MinHeight = 356;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            model = state; changed = notify;
            this.bond=bond ?? new RoomBond();
            view = PanelTheme.Load();
            Content = view;
            reader = new MessageCenter(this, (Grid)Part<Border>("MessageHost").Child, markRead, afterRead, Draft);
            InitChat(chatBridge ?? new ChatBridge());
            InitMind(desktop ?? new DesktopContext(PetOptions.Load(), DesktopSignals.Sample));
            InitLake(lakeMotions);
            InitRoom();
            PanelTheme.Connect(this, view, Home, delegate { OpenMessages(); }, delegate {
                if (current==PanelPage.Mind) CloseSettings(); else OpenMind();
            }, OpenPlayroom, OpenRoom);
            Part<Image>("Pet").Source = image;
            InitSettings();
            input = Part<TextBox>("Input");
            input.TextChanged += delegate {
                ShowPart("Placeholder", input.Text.Length == 0);
                Part<Button>("Send").IsEnabled = !String.IsNullOrWhiteSpace(input.Text);
            };
            Part<Button>("Send").IsEnabled = false;
            input.KeyDown += delegate(object sender, KeyEventArgs e) {
                if (e.Key == Key.Enter) { e.Handled = true; SendInput(); }
            };
            PreviewKeyDown += delegate(object sender, KeyEventArgs e) {
                if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control)
                {
                    e.Handled = true;
                    if (current == PanelPage.Mind)
                    {
                        ShowSection(SettingsSection.Memory);
                        finder.Focus(); finder.SelectAll(); finder.BringIntoView();
                    }
                    else OpenMessages();
                }
                if (current == PanelPage.Messages && e.Key == Key.F && Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift))
                { reader.ResetFilters(); e.Handled = true; }
                if (e.Key == Key.Escape)
                {
                    if (reader.DropDownOpen || Part<ComboBox>("IdleMinutes").IsDropDownOpen) return;
                    e.Handled = true;
                    if (e.IsRepeat) return;
                    if (current==PanelPage.Mind) { CloseSettings(); return; }
                    if (current==PanelPage.Lake) { OpenRoom(); return; }
                    if (current==PanelPage.Room && BackFromRoom()) return;
                    if (current == PanelPage.Home && Part<UniformGrid>("Examples").Visibility == Visibility.Visible) ShowExamples(false);
                    else Close();
                }
            };
            Closing += delegate(object sender, System.ComponentModel.CancelEventArgs e) {
                if (!exiting && !e.Cancel && IsVisible) e.Cancel = !ConfirmDiscard();
            };
            ClickOn("Short", delegate { Submit(preferences.Focus == 15 ? "专注25分钟" : "专注15分钟"); });
            ClickOn("Standard", delegate { Submit("专注" + preferences.Focus + "分钟"); });
            ClickOn("Long", delegate { Submit(preferences.Focus == 45 ? "专注25分钟" : "专注45分钟"); });
            ClickOn("Break", delegate { Submit("休息" + preferences.Break + "分钟"); });
            ClickOn("Pause", delegate { Submit(model.Clock.Paused ? "继续" : "暂停"); });
            ClickOn("End", delegate { Submit("结束计时"); });
            ClickOn("Send", SendInput);
            InitExamples();
            ClickOn("Suggest", delegate { Submit("下一步"); });
            ClickOn("TakeAdvice", delegate { if (takeAdvice != null) takeAdvice(); });
            ClickOn("NewMemo", delegate {
                if (input.Text.Length == 0) input.Text = L("待办 ","todo ");
                input.Focus(); input.CaretIndex = input.Text.Length;
                input.BringIntoView();
            });
            ClickOn("Priority", delegate { OpenMessages("", true, true); });
            ClickOn("Unread", delegate { OpenMessages("", true); });
            ClickOn("Pick", delegate { if (first != null) OpenMessages(id: first); });
            ClickOn("Stats", delegate {
                if (MessageBox.Show(this, L("已累计完成 " + model.Clock.TotalRounds +
                    " 轮专注。要清空今日和累计数据吗？当前计时会保留。",model.Clock.TotalRounds+
                    " sessions completed. Clear all statistics? The active timer will stay."),L("专注统计","Focus statistics"),
                    MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes)
                    Save(delegate { model.Clock.ClearStats(); Refresh(DateTime.UtcNow); Reply(L("专注统计已清空。","Focus statistics cleared.")); });
            });
            ShowPart("Pick", false);
            Label("Digest", L("正在查看本机未读消息…","Checking unread messages…"));
            Reply(DefaultReply);
            RenderList();
            Refresh(DateTime.UtcNow);
            Activated += delegate { RequestBrief(); };
            Closed += delegate { closed = true; reader.Dispose(); };
        }

        private bool SelectTab(PanelPage page)
        {
            if (floating && page!=PanelPage.Room) ExpandRoom();
            if (current == page) return true;
            if (current==PanelPage.Room) { EndToss(); HideTimerMenu(); }
            if (current == PanelPage.Messages) reader.Leave();
            current = page;
            PanelTheme.Select(view, page);
            SyncLake();
            SyncRoom();
            UpdateTitle();
            if (page==PanelPage.Home) RequestBrief();
            return true;
        }

        private void UpdateTitle()
        {
            Title = current == PanelPage.Messages ? L("小巴 · 消息","Xiaoba · Inbox") :
                current == PanelPage.Mind ? L("小巴 · 设置与接入","Xiaoba · Settings") :
                current == PanelPage.Lake ? PlayTitle : current == PanelPage.Room ? L("小巴 · 小屋","Xiaoba · Room") :
                L("小巴 · 陪伴","Xiaoba · Focus");
        }

        internal void OpenMessages(string search = null, bool onlyUnread = false, bool attention = false, string id = null)
        {
            if (!SelectTab(PanelPage.Messages)) return;
            reader.Enter(id, onlyUnread, search, attention);
        }

        internal void MessagesChanged()
        {
            if (current == PanelPage.Messages) reader.RequestRefresh();
            RequestBrief();
        }

        internal bool HasDraft
        {
            get { return !String.IsNullOrWhiteSpace(input.Text) || HasMemoryDraft || HasRoomDraft; }
        }

        private bool ConfirmDiscard()
        {
            if (!HasDraft) return true;
            return MessageBox.Show(this, L("还有未保存的内容。要放弃草稿并关闭吗？","Discard unsaved drafts and close the panel?"),
                L("小巴 · 保留草稿","Xiaoba · Unsaved draft"), MessageBoxButton.YesNo, MessageBoxImage.Question,
                MessageBoxResult.No) == MessageBoxResult.Yes;
        }

        internal bool PrepareExit()
        {
            exiting = ConfirmDiscard();
            return exiting;
        }

        internal void CancelExit() { exiting = false; }

        internal void Present()
        {
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            if (!IsVisible) Show();
            if (!IsActive) Activate();
            if (current == PanelPage.Home)
            {
                if (!String.IsNullOrEmpty(input.Text)) input.Focus();
                else Part<Button>(model.Clock.Active ? "Pause" : "Standard").Focus();
            }
            else if (current == PanelPage.Messages) reader.FocusSearch();
            else if (current == PanelPage.Lake) FocusPlayroom();
            else if (current == PanelPage.Room) FocusRoom();
        }

        internal void Draft(string title)
        {
            if (!String.IsNullOrWhiteSpace(input.Text) && MessageBox.Show(this, L("输入框里还有内容，要用这条消息的标题替换吗？","Replace the current draft with this message title?"),
                L("起草待办","Draft a task"), MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes)
                return;
            Home();
            string text = Regex.Replace(title, @"[\s\p{Cc}]+", " ").Trim();
            if (text.Length > 80) text = text.Substring(0, Char.IsHighSurrogate(text[79]) ? 79 : 80);
            input.Text = L("待办 ","todo ") + text;
            input.Focus(); input.CaretIndex = input.Text.Length;
            input.BringIntoView();
            Reply(L("已填入消息标题，可以编辑。点「发送」才会保存。","You can edit this message title. Select Send to save the task."));
        }

        private T Part<T>(string name) where T : FrameworkElement { return (T)view.FindName(name); }
        private void ClickOn(string name, Action run) { Part<Button>(name).Click += delegate { run(); }; }
        private void Label(string name, string text) { Part<TextBlock>(name).Text = text; }
        private void ShowPart(string name, bool visible)
        {
            Part<FrameworkElement>(name).Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        }

        internal static string Time(int seconds) { return (seconds / 60).ToString("00") + ":" + (seconds % 60).ToString("00"); }

        internal void Refresh(DateTime utc)
        {
            var c = model.Clock;
            UpdateEnvironment();
            if (current==PanelPage.Home)
            {
                Label("TodayQuiet",Decision());
                ShowPart("HabitStart",preferredPeriod>0 && !c.Active);
            }
            if (current==PanelPage.Room) UpdateRoom(utc);
            else UpdatePlayroom(utc);
            string stats = L("今日 " + c.TodayRounds(utc) + " 轮  ·  " + c.TodayMinutes(utc) + " 分钟",
                "Today " + c.TodayRounds(utc) + "  ·  " + c.TodayMinutes(utc) + " min");
            if (lastStats != stats) { Part<Button>("Stats").Content = stats; lastStats = stats; }
            ShowPart("Presets", !c.Active);
            ShowPart("Controls", c.Active);
            ShowPart("Track", c.Active);
            int seconds = c.Active ? c.RemainingSeconds(utc) : preferences.Focus * 60;
            Label("Time", Time(seconds));
            string phase = !c.Active ? L("陪你专注","Ready to focus") : c.Paused ? L("已暂停","Paused") : c.IsBreak ? L("休息中","Taking a break") : L("专注中","Focusing");
            var title = Part<TextBlock>("Phase");
            if (phase != lastPhase)
            {
                title.Foreground = Tone(c.Paused ? "Gold" : "Link");
                lastPhase = phase;
            }
            title.Text = phase + (String.IsNullOrEmpty(c.Label) ? "" : "  ·  " + c.Label);
            title.ToolTip = title.Text;
            Label("Hint", c.Unavailable ? L("计时文件被占用，正在重试…","Timer unavailable, retrying…") :
                !c.Active ? L("点选时长，开始一轮专注","Choose a duration to start") : c.Paused ? L("继续后接着计时","Resume to keep going") :
                c.IsBreak ? L("放松一下，喝口水吧","Relax and have some water") : L("消息静默收取，到点汇总","Quiet inbox until the timer ends"));
            if (c.Active)
            {
                Part<Button>("Pause").Content = c.Paused ? L("继续","Resume") : L("暂停","Pause");
                Part<UniformGrid>("Controls").IsEnabled = !model.Finishing;
                Part<Border>("Fill").Width = Part<Border>("Track").ActualWidth * (1.0 - seconds / (60.0 * c.Minutes));
            }
            foreach (var row in Part<StackPanel>("Items").Children.OfType<DockPanel>())
                if (row.Children.Count == 3) row.Children[1].Visibility = c.Active ? Visibility.Collapsed : Visibility.Visible;
            if (IsVisible && WindowState != WindowState.Minimized && !reading)
            {
                var inbox = Directory.GetLastWriteTimeUtc(Messages.Inbox);
                var archive = Directory.GetLastWriteTimeUtc(Messages.History);
                if (utc >= nextBrief || inboxStamp != inbox || archiveStamp != archive)
                {
                    inboxStamp = inbox; archiveStamp = archive;
                    RequestBrief();
                }
            }
        }

        internal async void RequestBrief()
        {
            if (closed) return;
            // A hidden panel can be initialized before WPF installs a synchronization context.
            if (System.Threading.SynchronizationContext.Current==null ||
                !Dispatcher.CheckAccess())
            {
                if (!Dispatcher.HasShutdownStarted) await Dispatcher.InvokeAsync(new Action(RequestBrief));
                return;
            }
            if (reading) { again = true; return; }
            LoadToday();
            reading = true;
            nextBrief = DateTime.UtcNow.AddMinutes(2);
            try
            {
                var b = await Task.Run(delegate { return Messages.Brief(DateTime.MinValue); });
                if (!closed) Display(b);
            }
            catch (IOException) { BriefFailed(); }
            catch (UnauthorizedAccessException) { BriefFailed(); }
            catch (System.Security.SecurityException) { BriefFailed(); }
            finally
            {
                reading = false;
                if (again && !closed) { again = false; RequestBrief(); }
            }
        }

        private void BriefFailed()
        {
            Label("Digest", L("暂时无法读取未读消息。","Unread messages are unavailable."));
            if (suggest) Reply(L("暂时无法核对消息，请稍后重试。","Try checking messages again later."), true);
        }

        internal void Display(Briefing b)
        {
            ShowUnreadDigest(b);
            if (suggest && !again) Recommend(b, DateTime.UtcNow);
            Label("Digest", b.Unread == 0 && !b.Incomplete ? L("未读已清空，可以安心做自己的事。","All caught up.") :
                L(b.Summary(),b.Unread+" unread  ·  "+b.Attention+" need attention"+(b.Incomplete ? " · Partial results" : "")));
            if (b.Incomplete) nextBrief = DateTime.UtcNow.AddSeconds(3);
            first = b.First == null ? null : b.First.Id;
            ShowPart("Pick", !Permissions.Today && first != null);
            if (first != null)
            {
                var e = b.First;
                Label("Top", L("先看  ·  ","First  ·  ") + e.Source + "   " + e.Title.Replace('\n', ' ').Replace('\r', ' '));
                Part<Button>("Pick").ToolTip = e.Notice.Status + " · 同等优先级先看最新一条，点击查看原文";
            }
        }

        internal void OnDelivery(bool finished)
        {
            RenderList();
            Reply(finished ? L("这轮结束啦，简报已放进消息中心。","Session complete. Your summary is in the inbox.") : L("到点了，提醒已送到消息中心。","Your reminder is in the inbox."));
            RequestBrief();
        }

        internal void Restored() { RenderList(); Reply(L("已重新载入本机清单。","Local tasks reloaded.")); }

        private void Reply(string text, bool error = false)
        {
            suggest = false;
            takeAdvice = null;
            ShowPart("TakeAdvice", false);
            Label("Reply", text);
            replyError=error;
            Part<TextBlock>("Reply").Foreground = Tone(error ? "Danger" : "Muted");
        }

        private string DefaultReply { get { return L("可以记待办、定提醒，也可以搜消息。","Add a task, set a reminder or search your inbox."); } }

        private void InitExamples()
        {
            var list = Part<UniformGrid>("Examples");
            ClickOn("Help", delegate { ShowExamples(list.Visibility != Visibility.Visible); });
            InitExampleLabels();
        }

        private void InitExampleLabels()
        {
            var list=Part<UniformGrid>("Examples");
            list.Children.Clear();
            Part<Button>("Help").Content = list.Visibility==Visibility.Visible ? L("收起示例","Hide") : L("指令示例","Examples");
            foreach (string example in PanelTheme.English ?
                new[] { "remind 10 water break","todo organize notes","focus 25 write report","search Codex","remember Project Xiaoba","recall Xiaoba" } :
                new[] { "10分钟后提醒我喝水", "待办 整理笔记", "专注25分钟 写报告",
                "搜 昨天未读的消息", "长期记住 项目名是小巴", "回忆 项目名" })
            {
                var button = new Button { Content = example, Margin = new Thickness(3), FontSize = 12,
                    Padding = new Thickness(2,6,2,6), Background = Tone("FieldFill"),
                    ToolTip = L("填入输入框，发送前可以修改","Fill in a draft that you can edit before sending.") };
                button.Click += delegate {
                    if (!String.IsNullOrWhiteSpace(input.Text) && input.Text != example &&
                        MessageBox.Show(this,L("用示例替换输入框中还没发送的内容？","Replace your current draft with this example?"),L("填入示例","Use example"),
                        MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No) != MessageBoxResult.Yes) return;
                    input.Text = example;
                    ShowExamples(false);
                    input.Focus(); input.CaretIndex = input.Text.Length;
                    Reply(L("已填入示例。编辑好后按回车或点「发送」。","Edit this example, then press Enter or select Send."));
                };
                list.Children.Add(button);
            }
        }

        private void ShowExamples(bool visible)
        {
            ShowPart("Examples", visible);
            Part<Button>("Help").Content = visible ? L("收起示例","Hide") : L("指令示例","Examples");
            if (visible) Part<UniformGrid>("Examples").BringIntoView();
        }

        private void SendInput()
        {
            if (String.IsNullOrWhiteSpace(input.Text)) return;
            ShowExamples(false);
            Submit(input.Text, true);
        }

        internal void ShowFailure() { Reply(L("暂时无法保存，请检查本机目录权限或磁盘空间。","Could not save. Check folder permissions and available disk space."), true); }

        private void Save(Action a)
        {
            try { a(); }
            catch (IOException) { ShowFailure(); }
            catch (UnauthorizedAccessException) { ShowFailure(); }
        }

        // Translate only the leading verb. Preserve user-supplied labels and message text verbatim.
        private static string CommandText(string text)
        {
            var match=Regex.Match(text,@"\A(?<cmd>todo|remember|recall|search) +(?<body>.+)\z",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
            if (match.Success)
            {
                string verb=match.Groups["cmd"].Value.ToLowerInvariant();
                return (verb=="todo" ? "待办 " : verb=="remember" ? "长期记住 " : verb=="search" ? "搜 " : "回忆 ")+match.Groups["body"].Value;
            }
            match=Regex.Match(text,@"\A(?<cmd>focus|break|remind) +(?<minutes>[0-9]{1,5})(?: +(?<body>.+))?\z",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
            if (match.Success)
            {
                string verb=match.Groups["cmd"].Value.ToLowerInvariant(), minutes=match.Groups["minutes"].Value+"分钟";
                string body=match.Groups["body"].Value;
                if (verb=="remind") return minutes+"后提醒我 "+body;
                return (verb=="focus" ? "专注" : "休息")+minutes+" "+body;
            }
            switch(text.Trim().ToLowerInvariant())
            {
                case "pause": return "暂停";
                case "resume": return "继续";
                case "stop": return "结束计时";
                case "brief": return "简报";
                case "room": return "小屋";
                case "next": return "下一步";
                default: return text;
            }
        }

        private void Submit(string text, bool fromInput = false)
        {
            suggest = false;
            var now = DateTime.UtcNow;
            string command=text.Trim()=="今日简报" ? "简报" : fromInput ? CommandText(text) : text;
            var cmd = CompanionCommand.Parse(preferences.Expand(command), now.ToLocalTime());
            Save(delegate {
                string error;
                switch (cmd.Kind)
                {
                    case "invalid": case "unknown":
                        Reply(L(cmd.Error,cmd.Kind=="unknown" ? "Unknown command. Try an example." :
                            "Check the command and its duration or text, then try again."), true);
                        return;
                    case "help": ShowExamples(true); Reply(L("点示例填入输入框，发送前可以修改。","Choose an example to edit before sending.")); break;
                    case "context": Reply(context.Description + "。"+ Decision() + "。"); break;
                    case "next":
                        Reply(L("正在核对计时、消息和待办…","Checking your timer, inbox and tasks…"));
                        suggest = true;
                        RequestBrief();
                        break;
                    case "mind":
                        OpenSettings(text.Contains("感知") ? SettingsSection.Sense : SettingsSection.Memory);
                        break;
                    case "recall": OpenMind(cmd.Text); break;
                    case "lake": OpenLake(); break;
                    case "party": OpenParty(); break;
                    case "garden": OpenGarden(); break;
                    case "room": OpenRoom(); break;
                    case "remember":
                        error = StoreFact(cmd.Text, null);
                        if (error != null) { Reply(error, true); return; }
                        Reply(L("已加入本机长期记忆。可在「设置」的长期记忆里修改或删除。","Saved locally. Edit or delete this memory in Settings."));
                        changed("study");
                        break;
                    case "search":
                        OpenMessages(cmd.Text);
                        Reply(L("已在消息中心打开搜索。","Search opened in Inbox.")); break;
                    case "brief":
                        RequestBrief(); Reply(L("简报会先列出失败，其次是待处理，同类按最新优先。","Failed tasks come first, then pending tasks, newest first in each group."));
                        Part<Border>("DigestIcon").BringIntoView();
                        break;
                    case "note": case "remind":
                        error = model.Add(cmd);
                        if (error != null) { Reply(error, true); return; }
                        RenderList();
                        Reply(cmd.Kind == "note" ? L("已放进本机清单。点「完成」就可以移除。","Added locally. Select Done to remove the task.") :
                            L("已记下 " + cmd.DueUtc.ToLocalTime().ToString("MM/dd HH:mm") + " 的提醒，专注和免打扰时静默送达。",
                                "Reminder set for "+cmd.DueUtc.ToLocalTime().ToString("MM/dd HH:mm")+". Quiet during Focus and Do Not Disturb."));
                        changed("study");
                        break;
                    default:
                        error = model.Control(cmd, now);
                        if (error != null) { Reply(error, true); return; }
                        var c = model.Clock;
                        changed(!c.Active || c.Paused ? "idle" : c.IsBreak ? "tea" : "study");
                        Reply(!c.Active ? L("已提前结束，本轮不计入统计。","Session ended early and will not count towards your totals.") : c.Paused ? L("计时已暂停，原有提醒设置生效。","Timer paused. Your usual notification settings apply.") :
                            c.IsBreak ? L("休息时按平常的设置收消息。","Your usual notification settings apply during breaks.") : L("我会收好消息，点信封随时可以看。","Messages will arrive quietly. Open the inbox at any time."));
                        Refresh(now);
                        Related();
                        break;
                }
                if (fromInput && input.Text == text) input.Clear();
            });
        }

        private void RenderList()
        {
            var panel = Part<StackPanel>("Items");
            panel.Children.Clear();
            Label("Checklist", L("我的清单","My tasks")+(model.Items.Any() ? " · " + model.Items.Count() : ""));
            ShowPart("Empty", !model.Items.Any());
            Label("Empty", model.Unavailable ? L("无法读取清单，已保留原文件。请检查 companion.json。","Cannot read the task list. Check companion.json. The original file is intact.") :
                L("记一件事，或给它定个提醒时间。","Add something to remember, with or without a reminder."));
            foreach (var memo in model.Items)
            {
                var row = new DockPanel { Margin = new Thickness(0, 9, 0, 0) };
                var remove = new Button { Content = memo.Timed ? L("取消","Cancel") : L("完成","Done"), VerticalAlignment = VerticalAlignment.Center,
                    Padding = new Thickness(8,4,8,4), Foreground = Tone(memo.Timed ? "Muted" : "Link"),
                    Background = Tone(memo.Timed ? "FieldFill" : "Soft") };
                AutomationProperties.SetName(remove, remove.Content + " " + memo.Text);
                remove.Click += delegate {
                    Save(delegate {
                        bool milestone=model.Remove(memo.Id);
                        RenderList();
                        Reply(memo.Timed ? L("已取消这条提醒。","Reminder cancelled.") : milestone ?
                            L("这件事忙了好久，终于做完啦！这颗星星送给你。","You finished a long task. Here is a star for you!") : L("完成一件事，清单里已移除。","Task completed and removed."));
                        if (!memo.Timed) changed(milestone ? "milestone" : "pat");
                    });
                };
                DockPanel.SetDock(remove, Dock.Right);
                row.Children.Add(remove);
                if (!memo.Timed)
                {
                    var focus = new Button { Content = L("专注","Focus"), ToolTip = "为这条待办专注 " + preferences.Focus + " 分钟，完成后仍保留待办",
                        VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0,0,5,0), Padding = new Thickness(8,4,8,4),
                        Visibility = model.Clock.Active ? Visibility.Collapsed : Visibility.Visible };
                    focus.Click += delegate { Submit("专注" + preferences.Focus + "分钟 " + memo.Text); };
                    AutomationProperties.SetName(focus, "专注 " + preferences.Focus + " 分钟 " + memo.Text);
                    DockPanel.SetDock(focus, Dock.Right);
                    row.Children.Add(focus);
                }
                var content = new DockPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(2,0,8,0) };
                var icon = QuickPanel.Icon(memo.Timed ? "bell" : "study", Tone(memo.Timed ? "Gold" : "Violet"), 16);
                icon.Margin = new Thickness(0,0,7,0);
                content.Children.Add(icon);
                var lines = new StackPanel();
                lines.Children.Add(new TextBlock { Text = memo.Text, TextWrapping = TextWrapping.Wrap, FontSize = 13 });
                if (memo.Timed) lines.Children.Add(new TextBlock { Text = memo.When, FontSize = 12, Foreground = Tone("Muted") });
                content.Children.Add(lines);
                row.Children.Add(content);
                panel.Children.Add(row);
            }
        }
    }
}
