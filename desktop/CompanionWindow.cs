using System;
using System.IO;
using System.Linq;
using System.Windows.Controls.Primitives;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;

namespace XiaobaDesktop
{
    internal sealed partial class CompanionWindow : Window
    {
        private readonly Grid view;
        private readonly Companion model;
        private readonly Action<string> changed;
        private readonly Action<string, bool, bool, string> open;
        private readonly TextBox input;
        private string first;
        private bool closed, reading, again;
        private DateTime nextBrief;
        private DateTime inboxStamp, archiveStamp;
        private string lastStats;
        private bool suggest;
        private Action takeAdvice;

        internal CompanionWindow(Companion state, ImageSource image, Action<string> notify,
            Action<string, bool, bool, string> messages, DesktopContext desktop = null)
        {
            Title = "小巴 · 陪伴面板";
            Width = 460; Height = Math.Min(692, SystemParameters.WorkArea.Height);
            MinWidth = 382; MinHeight = 350; MaxWidth = 680;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            model = state; changed = notify; open = messages;
            using (var file = Assembly.GetExecutingAssembly().GetManifestResourceStream("CompanionWindow.xaml"))
                view = (Grid)XamlReader.Load(file);
            view.Resources[typeof(ScrollBar)] = RecentBubble.VerticalScrollStyle;
            Content = view;
            InitMind(desktop ?? new DesktopContext(PetOptions.Load(), DesktopSignals.Sample));
            Part<Image>("Pet").Source = image;
            input = Part<TextBox>("Input");
            input.TextChanged += delegate { ShowPart("Placeholder", input.Text.Length == 0); };
            input.KeyDown += delegate(object sender, KeyEventArgs e) {
                if (e.Key == Key.Enter) { e.Handled = true; Submit(input.Text); }
            };
            PreviewKeyDown += delegate(object sender, KeyEventArgs e) {
                if (e.Key == Key.Escape) { e.Handled = true; Close(); }
            };
            ClickOn("Short", delegate { Submit(preferences.Focus == 15 ? "专注25分钟" : "专注15分钟"); });
            ClickOn("Standard", delegate { Submit("专注" + preferences.Focus + "分钟"); });
            ClickOn("Long", delegate { Submit(preferences.Focus == 45 ? "专注25分钟" : "专注45分钟"); });
            ClickOn("Break", delegate { Submit("休息" + preferences.Break + "分钟"); });
            ClickOn("Pause", delegate { Submit(model.Clock.Paused ? "继续" : "暂停"); });
            ClickOn("End", delegate { Submit("结束计时"); });
            ClickOn("Send", delegate { Submit(input.Text); });
            ClickOn("Help", Examples);
            ClickOn("Suggest", delegate { Submit("下一步"); });
            ClickOn("TakeAdvice", delegate { if (takeAdvice != null) takeAdvice(); });
            ClickOn("NewMemo", delegate {
                if (input.Text.Length == 0) input.Text = "待办 ";
                input.Focus(); input.CaretIndex = input.Text.Length;
                input.BringIntoView();
            });
            ClickOn("Priority", delegate { open("", true, true, null); });
            ClickOn("Unread", delegate { open("", true, false, null); });
            ClickOn("Pick", delegate { if (first != null) open("", false, false, first); });
            ClickOn("Stats", delegate {
                if (MessageBox.Show(this, "已累计完成 " + model.Clock.TotalRounds +
                    " 轮专注。要清空今日和累计数据吗？当前计时会保留。", "专注统计",
                    MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes)
                    Save(delegate { model.Clock.ClearStats(); Refresh(DateTime.UtcNow); Reply("专注统计已清空。"); });
            });
            ShowPart("Pick", false);
            Label("Digest", "正在查看本机未读消息…");
            Reply("试试「待办 明天交图」或「长期记住 默认专注40分钟」");
            RenderList();
            Refresh(DateTime.UtcNow);
            Activated += delegate { RequestBrief(); };
            Closed += delegate { closed = true; };
        }

        internal void Present()
        {
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            Show(); Activate(); Home();
        }

        internal void Draft(string title)
        {
            if (!String.IsNullOrWhiteSpace(input.Text) && MessageBox.Show(this, "输入框里还有内容，要用这条消息的标题替换吗？",
                "起草待办", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes)
                return;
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
            string stats = "今日 " + c.TodayRounds(utc) + " 轮  ·  " + c.TodayMinutes(utc) + " 分钟";
            if (lastStats != stats) { Part<Button>("Stats").Content = stats; lastStats = stats; }
            ShowPart("Presets", !c.Active);
            ShowPart("Controls", c.Active);
            ShowPart("Track", c.Active);
            int seconds = c.Active ? c.RemainingSeconds(utc) : preferences.Focus * 60;
            Label("Time", Time(seconds));
            string phase = !c.Active ? "陪你专注" : c.Paused ? "已暂停" : c.IsBreak ? "休息中" : "专注中";
            var title = Part<TextBlock>("Phase");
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
            Part<TextBlock>("Reply").Foreground = error ? Brushes.Firebrick : Brushes.DarkSlateBlue;
        }

        private void Examples()
        {
            Reply("专注25分钟 写报告　·　休息5分钟\n明天上午9点提醒我开会　·　待办 整理笔记\n搜 昨天未读的消息　·　我错过了什么\n长期记住 项目名是小巴　·　回忆 项目名\n「记住」只加待办。退出时的到期提醒下次启动补送。");
        }

        internal void ShowFailure() { Reply("暂时无法保存，请检查本机目录权限或磁盘空间。", true); }

        private void Save(Action a)
        {
            try { a(); }
            catch (IOException) { ShowFailure(); }
            catch (UnauthorizedAccessException) { ShowFailure(); }
        }

        private void Submit(string text)
        {
            suggest = false;
            var now = DateTime.UtcNow;
            var cmd = CompanionCommand.Parse(preferences.Expand(text), now.ToLocalTime());
            bool typed = text == input.Text;
            Save(delegate {
                string error;
                switch (cmd.Kind)
                {
                    case "invalid": case "unknown": Reply(cmd.Error, true); return;
                    case "help": Examples(); break;
                    case "context": Reply(context.Description + "。"+ Decision() + "。"); break;
                    case "next":
                        Reply("正在核对计时、消息和待办…");
                        suggest = true;
                        RequestBrief();
                        break;
                    case "mind": case "recall": OpenMind(cmd.Text); break;
                    case "remember":
                        error = StoreFact(cmd.Text, null);
                        if (error != null) { Reply(error, true); return; }
                        Reply("已加入本机长期记忆。可在「感知与记忆」里修改或删除。");
                        changed("study");
                        break;
                    case "search":
                        open(cmd.Text, false, false, null);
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
                if (typed) input.Clear();
            });
        }

        private void RenderList()
        {
            var panel = Part<StackPanel>("Items");
            panel.Children.Clear();
            ShowPart("Empty", !model.Items.Any());
            Label("Empty", model.Unavailable ? "无法读取清单，已保留原文件。请检查 companion.json。" :
                "记一件事，或给它定个提醒时间。");
            foreach (var memo in model.Items)
            {
                var row = new DockPanel { Margin = new Thickness(0, 9, 0, 0) };
                var remove = new Button { Content = memo.Timed ? "取消" : "完成", VerticalAlignment = VerticalAlignment.Center };
                AutomationProperties.SetName(remove, remove.Content + " " + memo.Text);
                remove.Click += delegate {
                    Save(delegate {
                        model.Remove(memo.Id); RenderList();
                        Reply(memo.Timed ? "已取消这条提醒。" : "完成一件事，清单里已移除。");
                        if (!memo.Timed) changed("pat");
                    });
                };
                DockPanel.SetDock(remove, Dock.Right);
                row.Children.Add(remove);
                if (!memo.Timed)
                {
                    var focus = new Button { Content = "专注", ToolTip = "为这条待办专注 " + preferences.Focus + " 分钟，完成后仍保留待办",
                        VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0,0,5,0),
                        Visibility = model.Clock.Active ? Visibility.Collapsed : Visibility.Visible };
                    focus.Click += delegate { Submit("专注" + preferences.Focus + "分钟 " + memo.Text); };
                    AutomationProperties.SetName(focus, "专注 " + preferences.Focus + " 分钟 " + memo.Text);
                    DockPanel.SetDock(focus, Dock.Right);
                    row.Children.Add(focus);
                }
                row.Children.Add(new TextBlock { Text = memo.When + "   " + memo.Text, TextWrapping = TextWrapping.Wrap,
                    VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(1, 0, 8, 0) });
                panel.Children.Add(row);
            }
        }
    }
}
