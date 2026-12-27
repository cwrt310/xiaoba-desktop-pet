using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace XiaobaDesktop
{
    internal sealed partial class CompanionWindow
    {
        private DesktopContext context;
        private MemoryBook book;
        private MemoryPreferences preferences;
        private TextBox editor, finder;
        private MemoryItem editing;
        private bool settingOptions;
        private string lastTopic;
        private const int PageSize = 6;
        private int page;

        private bool HasMemoryDraft
        {
            get { return editor != null && editor.Text != (editing == null ? "" : editing.Text); }
        }

        private void InitMind(DesktopContext desktop)
        {
            context = desktop;
            book = new MemoryBook();
            editor = Part<TextBox>("NewFact");
            finder = Part<TextBox>("FindFact");
            var threshold = Part<ComboBox>("IdleMinutes");
            foreach (int minutes in PetOptions.Thresholds) threshold.Items.Add(minutes + " 分钟");
            LoadPreferences();
            ShowOptions();
            threshold.SelectionChanged += delegate { SaveOptions(); };
            Part<CheckBox>("Sense").Click += delegate { SaveOptions(); };
            Part<CheckBox>("ReturnSummary").Click += delegate { SaveOptions(); };
            ClickOn("Relevant", delegate { OpenMind(model.Clock.Label); });
            ClickOn("AllFacts", delegate { ShowFacts(""); finder.Focus(); });
            ClickOn("PageNext", delegate { page++; RenderFacts(); });
            ClickOn("PagePrev", delegate { page--; RenderFacts(); });
            ClickOn("Store", SaveEditor);
            ClickOn("UndoEdit", delegate {
                ResetEditor();
                Explain(PreferenceHint());
                RenderFacts();
                editor.Focus();
            });
            ClickOn("ForgetAll", delegate {
                if (MessageBox.Show(this, "清空全部长期记忆？自定义时长会复原，当前计时、待办和消息不受影响。",
                    "清空长期记忆", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes)
                    ChangeMemory(delegate {
                        book.Clear();
                        ResetEditor(HasMemoryDraft);
                        AfterMemoryChange("长期记忆已清空。", true);
                    });
            });
            editor.TextChanged += delegate { SyncEditor(); };
            editor.KeyDown += delegate(object sender, KeyEventArgs e) {
                if (e.Key == Key.Enter) { e.Handled = true; SaveEditor(); }
            };
            finder.TextChanged += delegate { page = 0; ShowPart("FindHint", finder.Text.Length == 0); RenderFacts(); };
        }

        internal void Home()
        {
            ShowPart("MindView", false);
            ShowPart("HomeView", true);
            SelectTab(false);
            Refresh(DateTime.UtcNow);
            input.Focus();
        }

        internal void OpenMind(string query = null)
        {
            ShowPart("HomeView", false);
            ShowPart("MindView", true);
            SelectTab(true);
            if (book.Unavailable)
            {
                book = new MemoryBook();
                LoadPreferences();
                Related();
                if (!book.Unavailable && editing != null && !book.Items.Any(i => i.Id == editing.Id && i.Text == editing.Text))
                    ResetEditor(HasMemoryDraft);
            }
            ShowOptions();
            ShowFacts(query);
            Explain(book.Unavailable ? "记忆文件暂时无法读取，已保留原文件。" :
                editing != null ? "正在修改，点击「更新」替换原文。" : PreferenceHint(), book.Unavailable);
            if (query == "") Part<ScrollViewer>("MindView").ScrollToTop();
            if (!String.IsNullOrEmpty(query))
            {
                finder.Focus();
                finder.SelectAll();
                finder.BringIntoView();
            }
        }

        // Tab changes keep the current results. Explicit searches always start on page one.
        private void ShowFacts(string query)
        {
            if (query != null) page = 0;
            if (query != null && query != finder.Text) finder.Text = query;
            else RenderFacts();
        }

        internal void ShowOptions()
        {
            settingOptions = true;
            var options = context.Options;
            Part<CheckBox>("Sense").IsChecked = options.Aware;
            Part<CheckBox>("ReturnSummary").IsChecked = options.ReturnBrief;
            Part<CheckBox>("ReturnSummary").IsEnabled = options.Aware;
            Part<ComboBox>("IdleMinutes").SelectedIndex = Array.IndexOf(PetOptions.Thresholds, options.AwayMinutes);
            Part<ComboBox>("IdleMinutes").IsEnabled = options.Aware;
            Part<TextBlock>("IdleLabel").Opacity = options.Aware ? 1 : .55;
            settingOptions = false;
            UpdateEnvironment();
        }

        private void SaveOptions()
        {
            int i = Part<ComboBox>("IdleMinutes").SelectedIndex;
            if (settingOptions || i < 0) return;
            string error = null;
            try
            {
                context.Configure(Part<CheckBox>("Sense").IsChecked == true, PetOptions.Thresholds[i],
                    Part<CheckBox>("ReturnSummary").IsChecked == true);
                changed(null);
            }
            catch (IOException) { error = "无法保存环境设置，已保留原设置。"; }
            catch (UnauthorizedAccessException) { error = "无法写入环境设置，已保留原设置。"; }
            Label("SenseError", error);
            ShowPart("SenseError", error != null);
            ShowOptions();
        }

        private void UpdateEnvironment()
        {
            if (lastTopic != model.Clock.Label) Related();
            if (Part<ScrollViewer>("MindView").Visibility != Visibility.Visible) return;
            Label("EnvironmentState", context.Description);
            Label("Decision", Decision());
        }

        private string Decision()
        {
            if (Messages.QuietUntil() > DateTime.UtcNow) return "手动免打扰中，静默收件";
            if (model.Clock.Unavailable) return "计时文件被占用，暂时静默收件";
            return model.SilentAt(DateTime.UtcNow) ? "专注中，静默收件并在结束时汇总" : context.Reason;
        }

        private void Offer(string text, string label, Action action)
        {
            Reply(text);
            takeAdvice = action;
            Part<Button>("TakeAdvice").Content = label;
            ShowPart("TakeAdvice", true);
        }

        // Explain one recommendation on demand. Never execute a message or saved text.
        internal void Recommend(Briefing brief, DateTime now)
        {
            var clock = model.Clock;
            if (clock.Unavailable || clock.Active && !clock.Paused && clock.DueUtc <= now)
            { Reply("这一轮的计时还在恢复或结算，稍后再看看。"); return; }
            if (clock.Active)
            {
                string time = Time(clock.RemainingSeconds(now));
                if (clock.Paused) Offer("本轮还剩 " + time + "，要接着计时吗？", "继续本轮",
                    delegate { if (model.Clock.Paused) Submit("继续"); });
                else Reply(clock.IsBreak ? "休息还剩 " + time + "，先让眼睛放松一下。" :
                    "专注还剩 " + time + "，我会把消息留到这一轮结束。");
                return;
            }
            if (context.Suppress || Messages.QuietUntil() > now)
            { Reply(Decision() + "。需要时可以手动查看信封。"); return; }
            var alarm = model.Items.FirstOrDefault(i => i.Timed);
            if (alarm != null && alarm.DueTicks <= now.Ticks + 10 * TimeSpan.TicksPerMinute)
            {
                Offer("十分钟内有一条提醒，先留出时间再开始下一轮。", "查看清单",
                    delegate { Part<StackPanel>("Items").BringIntoView(); });
                return;
            }
            if (brief.Attention > 0)
            {
                Offer(brief.Summary() + "。建议先看需要处理的消息。", "查看需关注消息",
                    delegate { open("",true,true,null); });
                return;
            }
            if (brief.Incomplete) { Reply("有消息还没读到，请稍后再核对。"); return; }
            var task = model.Items.FirstOrDefault(i => !i.Timed);
            if (task != null)
            {
                int minutes = preferences.Focus;
                if (alarm != null) minutes = Math.Min(minutes, (int)((alarm.DueTicks - now.Ticks) / TimeSpan.TicksPerMinute) - 1);
                string reason = minutes < preferences.Focus ? "给下一条提醒预留一分钟。" :
                    preferences.HasFocus ? "沿用你记下的专注时长。" : "从清单里最早的待办开始。";
                Offer(reason + "建议先做「" + task.Text + "」。", "为这项待办专注 " + minutes + " 分钟", delegate {
                    if (!model.Items.Any(i => i.Id == task.Id) || model.Items.Any(i => i.Timed &&
                        i.DueTicks <= DateTime.UtcNow.AddMinutes(minutes).Ticks)) { Submit("下一步"); return; }
                    Submit("专注" + minutes + "分钟 " + task.Text);
                });
                return;
            }
            if (brief.Unread > 0) Offer(brief.Summary() + "。现在可以一起看完。", "查看未读", delegate { open("",true,false,null); });
            else Reply("目前没有需要处理的未读或待办。可以休息一下，或记下下一件事。");
        }

        private void LoadPreferences()
        {
            preferences = MemoryPreferences.From(book);
            Part<Button>("Standard").Content = preferences.Focus + " 分钟";
            Part<Button>("Break").Content = "休息 " + preferences.Break + " 分";
            Part<Button>("Break").FontSize = preferences.Break >= 100 ? 12 : 13;
            Part<Button>("Short").Content = (preferences.Focus == 15 ? 25 : 15) + " 分钟";
            Part<Button>("Long").Content = (preferences.Focus == 45 ? 25 : 45) + " 分钟";
            Part<Button>("Standard").ToolTip = preferences.HasFocus ? "来自长期记忆，修改或删除可调整时长" : "开始 25 分钟专注";
            Part<Button>("Break").ToolTip = preferences.HasBreak ? "来自长期记忆，修改或删除可调整时长" : "休息 5 分钟";
        }

        private string PreferenceHint()
        {
            return "默认专注 " + preferences.Focus + " 分钟，休息 " + preferences.Break + " 分钟。同类取最新一条。";
        }

        private void Related()
        {
            var c = model.Clock;
            lastTopic = c.Label;
            int matches = c.Active && !c.IsBreak && !String.IsNullOrWhiteSpace(c.Label)
                ? book.Recall(c.Label, DateTime.UtcNow).Count : 0;
            ShowPart("Relevant", matches != 0);
            if (matches != 0) Part<Button>("Relevant").Content = "查看与这轮专注相关的 " + matches + " 条记忆";
        }

        private string StoreFact(string text, string id, bool fromEditor = false)
        {
            string error = MemoryPreferences.Check(text);
            if (error != null) return error;
            error = id == null ? book.Save(text, DateTime.UtcNow) : book.Update(id, text, DateTime.UtcNow);
            if (error != null) return error;
            if (fromEditor) ResetEditor();
            AfterMemoryChange(id == null ? "已保存。" : "已更新。", fromEditor);
            return null;
        }

        private void SaveEditor()
        {
            if (!Part<Button>("Store").IsEnabled) return;
            string error = StoreFact(editor.Text, editing == null ? null : editing.Id, true);
            if (error != null)
            {
                if (book.Unavailable) RenderFacts();
                Explain(error, true);
                editor.Focus();
                return;
            }
            changed("study");
        }

        private void SyncEditor()
        {
            ShowPart("NewHint", editor.Text.Length == 0);
            Part<Button>("Store").IsEnabled = !book.Unavailable && HasMemoryDraft && !String.IsNullOrWhiteSpace(editor.Text);
        }

        private void ResetEditor(bool keepDraft = false)
        {
            editing = null;
            if (!keepDraft) editor.Clear();
            Part<Button>("Store").Content = "保存";
            ShowPart("UndoEdit", false);
        }

        private void EditFact(MemoryItem item)
        {
            if (editing == null || editing.Id != item.Id)
            {
                if (HasMemoryDraft && MessageBox.Show(this, "放弃当前草稿，修改另一条记忆？", "修改记忆",
                    MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
                editing = item;
                editor.Text = item.Text;
                Part<Button>("Store").Content = "更新";
                ShowPart("UndoEdit", true);
                Explain("正在修改，点击「更新」替换原文。");
                RenderFacts();
                editor.SelectAll();
            }
            editor.Focus();
            Part<Grid>("FactEditor").BringIntoView();
        }

        private void AfterMemoryChange(string feedback, bool showAll = false)
        {
            LoadPreferences();
            Related();
            ShowFacts(showAll ? "" : null);
            RenderList();
            Refresh(DateTime.UtcNow);
            Explain(feedback + PreferenceHint());
        }

        private static readonly Brush FactMuted = PanelTheme.Paint("#55698F");
        private static readonly Brush FactAccent = PanelTheme.Paint("#3859D9");
        private static readonly Brush FactWarning = PanelTheme.Paint("#A03049");

        private void Explain(string text, bool error = false)
        {
            var feedback = Part<TextBlock>("MemoryFeedback");
            feedback.Text = text;
            feedback.Foreground = error ? FactWarning : FactMuted;
            if (error && feedback.IsVisible) feedback.BringIntoView();
        }

        private void ChangeMemory(Action apply)
        {
            try { apply(); }
            catch (IOException)
            {
                if (book.Unavailable) RenderFacts();
                Explain(book.Unavailable ? "记忆文件已更改，请重新打开此页。" : "记忆文件被占用，操作未保存。", true);
            }
            catch (UnauthorizedAccessException) { Explain("无法写入记忆文件，操作未保存。", true); }
        }

        private static readonly Geometry EditFactGlyph = Geometry.Parse(
            "M2,13 L13,2 Q14,1 15,2 L17,4 Q18,5 17,6 L6,17 1,18 Z M11,4 L15,8");
        private static readonly Geometry RemoveFactGlyph = Geometry.Parse(
            "M1,5 H17 M6,5 V3 Q6,2 7,2 H11 Q12,2 12,3 V5 M3,5 L4,16 Q4,18 6,18 H12 Q14,18 14,16 L15,5 M7,9 V14 M11,9 V14");

        private static Button FactAction(string label, string text, Geometry glyph, Brush color)
        {
            var button = new Button {
                Width = 32, Height = 32, Padding = new Thickness(0), ToolTip = label + "记忆",
                Content = new System.Windows.Shapes.Path {
                    Data = glyph, Width = 16, Height = 16, Stretch = Stretch.Uniform, Stroke = color,
                    StrokeThickness = 1.5, StrokeLineJoin = PenLineJoin.Round,
                    StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round
                }
            };
            button.SetResourceReference(StyleProperty, "QuietButton");
            AutomationProperties.SetName(button, label + " " + text);
            return button;
        }

        private void RenderFacts()
        {
            var panel = Part<StackPanel>("Facts");
            panel.Children.Clear();
            string query = finder.Text.Trim();
            int count = book.Items.Count();
            var rows = query.Length == 0 && !book.Unavailable ? book.Items.ToList() : book.Recall(query, DateTime.UtcNow);
            Label("MemoryCount", book.Unavailable ? "暂不可用" :
                query.Length == 0 ? count + " / 64" : "找到 " + rows.Count + " 条");
            Part<Button>("ForgetAll").IsEnabled = count > 0 && !book.Unavailable;
            SyncEditor();
            ShowPart("EmptyFacts", rows.Count == 0);
            Label("MemoryEmpty", book.Unavailable ? "暂时读不到记忆" : count == 0 ? "还没有长期记忆" : "没有匹配的记忆");
            Label("MemoryEmptyHint", book.Unavailable ? "请检查 memory.json 后重新打开此页。" :
                count == 0 ? "试试在上方保存「项目名称是小巴」。" : "试试更短的关键词，或点击「全部」。");
            int pages = Math.Max(1, (rows.Count + PageSize - 1) / PageSize);
            page = Math.Max(0, Math.Min(page, pages - 1));
            ShowPart("AllFacts", finder.Text.Length > 0 || page > 0);
            ShowPart("Paging", pages > 1);
            Label("PageNumber", (page+1) + " / " + pages + " 页  ·  " + rows.Count + " 条");
            Part<Button>("PagePrev").IsEnabled = page > 0;
            Part<Button>("PageNext").IsEnabled = page+1 < pages;
            foreach (var item in rows.Skip(page * PageSize).Take(PageSize))
            {
                bool current = editing != null && item.Id == editing.Id;
                var row = new DockPanel { Margin = new Thickness(1,10,0,1) };
                var actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                var edit = FactAction("修改", item.Text, EditFactGlyph, FactAccent);
                var remove = FactAction("删除", item.Text, RemoveFactGlyph, FactWarning);
                remove.Margin = new Thickness(3,0,0,0);
                edit.Click += delegate { EditFact(item); };
                remove.Click += delegate {
                    if (MessageBox.Show(this, "确定删除这条长期记忆？\n" + item.Text, "删除记忆",
                        MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
                    ChangeMemory(delegate {
                        book.Remove(item.Id);
                        if (editing != null && editing.Id == item.Id) ResetEditor(HasMemoryDraft);
                        AfterMemoryChange("已删除。");
                    });
                };
                actions.Children.Add(edit); actions.Children.Add(remove);
                DockPanel.SetDock(actions, Dock.Right);
                row.Children.Add(actions);
                var body = new StackPanel { Margin = new Thickness(0,0,6,0) };
                body.Children.Add(new TextBlock { Text = item.Text, FontSize = 14, TextWrapping = TextWrapping.Wrap });
                body.Children.Add(new TextBlock {
                    Text = (current ? "修改中  ·  " : "") + item.CreatedUtc.ToLocalTime().ToString("yyyy/MM/dd HH:mm"),
                    FontSize = 12, Foreground = current ? FactAccent : FactMuted, Margin = new Thickness(0,2,0,0)
                });
                row.Children.Add(body);
                panel.Children.Add(row);
            }
        }
    }
}
