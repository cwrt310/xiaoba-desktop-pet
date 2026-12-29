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
        private bool suggest;
        private bool exiting;
        private Action takeAdvice;

        internal CompanionWindow(Companion state, ImageSource image, Action<string> notify,
            Action<string> markRead, Action<ICollection<string>> afterRead, DesktopContext desktop = null,
            ChatBridge chatBridge = null, Dictionary<string, Animation> lakeMotions = null, RoomBond bond = null)
        {
            Title = "小巴 · 陪伴面板";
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
            PanelTheme.Connect(this, view, Home, delegate { OpenMessages(); }, delegate { OpenMind(); }, OpenPlayroom, OpenRoom);
            Part<Image>("Pet").Source = image;
            InitAssistant(image);
            Part<Border>("CommandIcon").Child = QuickPanel.Icon("invite", PanelTheme.Paint("#3859D9"), 18);
            Part<Border>("DigestIcon").Child = QuickPanel.Icon("mail", PanelTheme.Paint("#087D77"), 18);
            Part<Border>("ListIcon").Child = QuickPanel.Icon("review", PanelTheme.Paint("#714BCB"), 18);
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
                        if (assistantOpen) OpenMind();
                        if (assistantOpen) return;
                        finder.Focus(); finder.SelectAll(); finder.BringIntoView();
                    }
                    else OpenMessages();
                }
                if (current == PanelPage.Messages && e.Key == Key.F && Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift))
                { reader.ResetFilters(); e.Handled = true; }
                if (e.Key == Key.Escape)
                {
                    if (assistantOpen) { e.Handled=true; if (!e.IsRepeat) BackFromAssistant(); return; }
                    if (reader.DropDownOpen || Part<ComboBox>("IdleMinutes").IsDropDownOpen) return;
                    e.Handled = true;
                    if (e.IsRepeat) return;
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
                if (input.Text.Length == 0) input.Text = "待办 ";
                input.Focus(); input.CaretIndex = input.Text.Length;
                input.BringIntoView();
            });
            ClickOn("Priority", delegate { OpenMessages("", true, true); });
            ClickOn("Unread", delegate { OpenMessages("", true); });
            ClickOn("Pick", delegate { if (first != null) OpenMessages(id: first); });
            ClickOn("Stats", delegate {
                if (MessageBox.Show(this, "已累计完成 " + model.Clock.TotalRounds +
                    " 轮专注。要清空今日和累计数据吗？当前计时会保留。", "专注统计",
                    MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes)
                    Save(delegate { model.Clock.ClearStats(); Refresh(DateTime.UtcNow); Reply("专注统计已清空。"); });
            });
            ShowPart("Pick", false);
            Label("Digest", "正在查看本机未读消息…");
            Reply("可以记待办、定提醒，也可以搜消息。");
            RenderList();
            Refresh(DateTime.UtcNow);
            Activated += delegate { RequestBrief(); };
            Closed += delegate { closed = true; reader.Dispose(); };
        }

        private bool SelectTab(PanelPage page)
        {
            if (HasModelDraft && IsVisible &&
                MessageBox.Show(this, "离开助手会清空问题和密钥。要放弃当前提问并离开吗？",
                    "小巴 · 保留提问", MessageBoxButton.YesNo, MessageBoxImage.Question,
                    MessageBoxResult.No)!=MessageBoxResult.Yes) return false;
            if (assistantOpen) LeaveAssistant();
            if (floating && page!=PanelPage.Room) ExpandRoom();
            if (current == page) return true;
            if (current==PanelPage.Room) { EndToss(); HideTimerMenu(); }
            if (current == PanelPage.Messages) reader.Leave();
            current = page;
            PanelTheme.Select(view, page);
            SyncLake();
            SyncRoom();
            Title = page == PanelPage.Messages ? "小巴 · 消息中心" :
                page == PanelPage.Mind ? "小巴 · 感知与记忆" :
                page == PanelPage.Lake ? PlayTitle : page == PanelPage.Room ? "小巴 · 小屋" : "小巴 · 陪伴面板";
            return true;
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
            get { return !String.IsNullOrWhiteSpace(input.Text) || HasMemoryDraft || HasRoomDraft || HasModelDraft; }
        }

        private bool ConfirmDiscard()
        {
            if (!HasDraft) return true;
            return MessageBox.Show(this, "还有未保存的内容。要放弃草稿并关闭吗？",
                "小巴 · 保留草稿", MessageBoxButton.YesNo, MessageBoxImage.Question,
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
            if (current == PanelPage.Home) input.Focus();
            else if (current == PanelPage.Messages) reader.FocusSearch();
            else if (current == PanelPage.Lake) FocusPlayroom();
            else if (current == PanelPage.Room) FocusRoom();
        }

        internal void Draft(string title)
        {
            if (!String.IsNullOrWhiteSpace(input.Text) && MessageBox.Show(this, "输入框里还有内容，要用这条消息的标题替换吗？",
                "起草待办", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes)
                return;
            Home();
            string text = Regex.Replace(title, @"[\s\p{Cc}]+", " ").Trim();
            if (text.Length > 80) text = text.Substring(0, Char.IsHighSurrogate(text[79]) ? 79 : 80);
            input.Text = "待办 " + text;
            input.Focus(); input.CaretIndex = input.Text.Length;
            input.BringIntoView();
            Reply("已填入消息标题，可以编辑。点「发送」才会保存。");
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
            if (assistantOpen && assistantPage==0)
            {
                Label("TodayQuiet",Decision());
                ShowPart("HabitStart",preferredPeriod>0 && !c.Active);
            }
            if (current==PanelPage.Room) UpdateRoom(utc);
            else UpdatePlayroom(utc);
            string stats = "今日 " + c.TodayRounds(utc) + " 轮  ·  " + c.TodayMinutes(utc) + " 分钟";
            if (lastStats != stats) { Part<Button>("Stats").Content = stats; lastStats = stats; }
            ShowPart("Presets", !c.Active);
            ShowPart("Controls", c.Active);
            ShowPart("Track", c.Active);
            int seconds = c.Active ? c.RemainingSeconds(utc) : preferences.Focus * 60;
            Label("Time", Time(seconds));
            string phase = !c.Active ? "陪你专注" : c.Paused ? "已暂停" : c.IsBreak ? "休息中" : "专注中";
            var title = Part<TextBlock>("Phase");
            if (phase != lastPhase)
            {
                title.Foreground = PanelTheme.Paint(c.Paused ? "#97550D" : c.IsBreak && c.Active ? "#08736D" : "#2E4AAC");
                lastPhase = phase;
            }
            title.Text = phase + (String.IsNullOrEmpty(c.Label) ? "" : "  ·  " + c.Label);
            title.ToolTip = title.Text;
            Label("Hint", c.Unavailable ? "计时文件被占用，正在重试…" : !c.Active ? "点选时长，开始一轮专注" : c.Paused ? "继续后接着计时" :
                c.IsBreak ? "放松一下，喝口水吧" : "消息静默收取，到点汇总");
            if (c.Active)
            {
                Part<Button>("Pause").Content = c.Paused ? "继续" : "暂停";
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
            if (reading) { again = true; return; }
            if (assistantOpen && assistantPage==0) LoadToday();
            reading = true;
            nextBrief = DateTime.UtcNow.AddMinutes(2);
            try
            {
                var b = await Task.Run(delegate { return Messages.Brief(DateTime.MinValue); });
                if (!closed) Display(b);
            }
            catch (IOException) { BriefFailed(); }
            catch (UnauthorizedAccessException) { BriefFailed(); }
            finally
            {
                reading = false;
                if (again && !closed) { again = false; RequestBrief(); }
            }
        }

        private void BriefFailed()
        {
            Label("Digest", "暂时无法读取未读消息。");
            if (suggest) Reply("暂时无法核对消息，请稍后重试。", true);
        }

        internal void Display(Briefing b)
        {
            ShowUnreadDigest(b);
            if (suggest && !again) Recommend(b, DateTime.UtcNow);
            Label("Digest", b.Unread == 0 && !b.Incomplete ? "未读已清空，可以安心做自己的事。" : b.Summary());
            if (b.Incomplete) nextBrief = DateTime.UtcNow.AddSeconds(3);
            first = b.First == null ? null : b.First.Id;
            ShowPart("Pick", first != null);
            if (first != null)
            {
                var e = b.First;
                Label("Top", "先看  ·  " + e.Source + "   " + e.Title.Replace('\n', ' ').Replace('\r', ' '));
                Part<Button>("Pick").ToolTip = e.Notice.Status + " · 同等优先级先看最新一条，点击查看原文";
            }
        }

        internal void OnDelivery(bool finished)
        {
            RenderList();
            Reply(finished ? "这轮结束啦，简报已放进消息中心。" : "到点了，提醒已送到消息中心。");
            RequestBrief();
        }

        internal void Restored() { RenderList(); Reply("已重新载入本机清单。"); }

        private void Reply(string text, bool error = false)
        {
            suggest = false;
            takeAdvice = null;
            ShowPart("TakeAdvice", false);
            Label("Reply", text);
            Part<TextBlock>("Reply").Foreground = PanelTheme.Paint(error ? "#AD2946" : "#50638A");
        }

        private void InitExamples()
        {
            var list = Part<UniformGrid>("Examples");
            ClickOn("Help", delegate { ShowExamples(list.Visibility != Visibility.Visible); });
            foreach (string example in new[] { "10分钟后提醒我喝水", "待办 整理笔记", "专注25分钟 写报告",
                "搜 昨天未读的消息", "长期记住 项目名是小巴", "回忆 项目名" })
            {
                var button = new Button { Content = example, Margin = new Thickness(3), FontSize = 12,
                    Padding = new Thickness(2,6,2,6), Background = PanelTheme.Paint("#F1F5FF"),
                    ToolTip = "填入输入框，发送前可以修改" };
                button.Click += delegate {
                    if (!String.IsNullOrWhiteSpace(input.Text) && input.Text != example &&
                        MessageBox.Show(this,"用示例替换输入框中还没发送的内容？","填入示例",
                        MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No) != MessageBoxResult.Yes) return;
                    input.Text = example;
                    ShowExamples(false);
                    input.Focus(); input.CaretIndex = input.Text.Length;
                    Reply("已填入示例。编辑好后按回车或点「发送」。");
                };
                list.Children.Add(button);
            }
        }

        private void ShowExamples(bool visible)
        {
            ShowPart("Examples", visible);
            Part<Button>("Help").Content = visible ? "收起示例" : "指令示例";
            if (visible) Part<UniformGrid>("Examples").BringIntoView();
        }

        private void SendInput()
        {
            if (String.IsNullOrWhiteSpace(input.Text)) return;
            ShowExamples(false);
            Submit(input.Text, true);
        }

        internal void ShowFailure() { Reply("暂时无法保存，请检查本机目录权限或磁盘空间。", true); }

        private void Save(Action a)
        {
            try { a(); }
            catch (IOException) { ShowFailure(); }
            catch (UnauthorizedAccessException) { ShowFailure(); }
        }

        private void Submit(string text, bool fromInput = false)
        {
            suggest = false;
            if (text.Trim()=="小巴助手" || text.Trim()=="今日简报" || text.Trim()=="陪伴日记")
            {
                OpenAssistant(text.Trim()=="陪伴日记" ? 1 : 0);
                if (fromInput) input.Clear();
                return;
            }
            var now = DateTime.UtcNow;
            var cmd = CompanionCommand.Parse(preferences.Expand(text), now.ToLocalTime());
            Save(delegate {
                string error;
                switch (cmd.Kind)
                {
                    case "invalid": case "unknown": Reply(cmd.Error, true); return;
                    case "help": ShowExamples(true); Reply("点示例填入输入框，发送前可以修改。"); break;
                    case "context": Reply(context.Description + "。"+ Decision() + "。"); break;
                    case "next":
                        Reply("正在核对计时、消息和待办…");
                        suggest = true;
                        RequestBrief();
                        break;
                    case "mind": case "recall": OpenMind(cmd.Text); break;
                    case "lake": OpenLake(); break;
                    case "party": OpenParty(); break;
                    case "garden": OpenGarden(); break;
                    case "room": OpenRoom(); break;
                    case "remember":
                        error = StoreFact(cmd.Text, null);
                        if (error != null) { Reply(error, true); return; }
                        Reply("已加入本机长期记忆。可在「感知与记忆」里修改或删除。");
                        changed("study");
                        break;
                    case "search":
                        OpenMessages(cmd.Text);
                        Reply("已在消息中心打开搜索。"); break;
                    case "brief":
                        RequestBrief(); Reply("简报会先列出失败，其次是待处理，同类按最新优先。");
                        Part<TextBlock>("Digest").BringIntoView();
                        break;
                    case "note": case "remind":
                        error = model.Add(cmd);
                        if (error != null) { Reply(error, true); return; }
                        RenderList();
                        Reply(cmd.Kind == "note" ? "已放进本机清单。点「完成」就可以移除。" :
                            "已记下 " + cmd.DueUtc.ToLocalTime().ToString("MM/dd HH:mm") + " 的提醒，专注和免打扰时静默送达。");
                        changed("study");
                        break;
                    default:
                        error = model.Control(cmd, now);
                        if (error != null) { Reply(error, true); return; }
                        var c = model.Clock;
                        changed(!c.Active || c.Paused ? "idle" : c.IsBreak ? "tea" : "study");
                        Reply(!c.Active ? "已提前结束，本轮不计入统计。" : c.Paused ? "计时已暂停，原有提醒设置生效。" :
                            c.IsBreak ? "休息时按平常的设置收消息。" : "我会收好消息，点信封随时可以看。");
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
            Label("Checklist", model.Items.Any() ? "我的清单 · " + model.Items.Count() : "我的清单");
            ShowPart("Empty", !model.Items.Any());
            Label("Empty", model.Unavailable ? "无法读取清单，已保留原文件。请检查 companion.json。" :
                "记一件事，或给它定个提醒时间。");
            foreach (var memo in model.Items)
            {
                var row = new DockPanel { Margin = new Thickness(0, 9, 0, 0) };
                var remove = new Button { Content = memo.Timed ? "取消" : "完成", VerticalAlignment = VerticalAlignment.Center,
                    Padding = new Thickness(8,4,8,4), Foreground = PanelTheme.Paint(memo.Timed ? "#53678D" : "#086F6A"),
                    Background = PanelTheme.Paint(memo.Timed ? "#F2F5FB" : "#E3F8F5") };
                AutomationProperties.SetName(remove, remove.Content + " " + memo.Text);
                remove.Click += delegate {
                    Save(delegate {
                        bool milestone=model.Remove(memo.Id);
                        RenderList();
                        Reply(memo.Timed ? "已取消这条提醒。" : milestone ?
                            "这件事忙了好久，终于做完啦！这颗星星送给你。" : "完成一件事，清单里已移除。");
                        if (!memo.Timed) changed(milestone ? "milestone" : "pat");
                    });
                };
                DockPanel.SetDock(remove, Dock.Right);
                row.Children.Add(remove);
                if (!memo.Timed)
                {
                    var focus = new Button { Content = "专注", ToolTip = "为这条待办专注 " + preferences.Focus + " 分钟，完成后仍保留待办",
                        VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0,0,5,0), Padding = new Thickness(8,4,8,4),
                        Visibility = model.Clock.Active ? Visibility.Collapsed : Visibility.Visible };
                    focus.Click += delegate { Submit("专注" + preferences.Focus + "分钟 " + memo.Text); };
                    AutomationProperties.SetName(focus, "专注 " + preferences.Focus + " 分钟 " + memo.Text);
                    DockPanel.SetDock(focus, Dock.Right);
                    row.Children.Add(focus);
                }
                var content = new DockPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(2,0,8,0) };
                var icon = QuickPanel.Icon(memo.Timed ? "bell" : "study", PanelTheme.Paint(memo.Timed ? "#AF641F" : "#714BCB"), 16);
                icon.Margin = new Thickness(0,0,7,0);
                content.Children.Add(icon);
                var lines = new StackPanel();
                lines.Children.Add(new TextBlock { Text = memo.Text, TextWrapping = TextWrapping.Wrap, FontSize = 13 });
                if (memo.Timed) lines.Children.Add(new TextBlock { Text = memo.When, FontSize = 12, Foreground = PanelTheme.Paint("#586C92") });
                content.Children.Add(lines);
                row.Children.Add(content);
                panel.Children.Add(row);
            }
        }
    }
}
