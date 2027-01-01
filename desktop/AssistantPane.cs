using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Controls.Primitives;

namespace XiaobaDesktop
{
    internal sealed partial class CompanionWindow
    {
        private int todayRequest, preferredPeriod;
        private PanelPage previousPage;
        private enum SettingsSection { Permissions, Sense, Memory }
        private SettingsSection settingsSection;
        private AssistantOptions Permissions { get { return model.Assistant; } }
        internal Action OpenDesktopPreferences { get; set; }

        private static string L(string zh, string en) { return PanelTheme.Text(zh,en); }
        private static Brush Tone(string key) { return PanelTheme.ColorOf(key); }

        private void InitSettings()
        {
            Permissions.ApplyTo(context);
            LoadMeetingTimes();
            ClickOn("DesktopPreferences",delegate {
                if (OpenDesktopPreferences == null)
                {
                    SettingsError(L("暂时无法打开桌面偏好。","Desktop preferences are unavailable."));
                    return;
                }
                OpenDesktopPreferences();
                if (!closed) ShowOptions();
            });
            ClickOn("Theme",delegate { ChangeStyle(!PanelTheme.IsDark,PanelTheme.English); });
            ClickOn("Language",delegate { ChangeStyle(PanelTheme.IsDark,!PanelTheme.English); });
            ClickOn("DrawerShade",CloseSettings);
            ClickOn("SettingsBack",CloseSettings);
            ClickOn("PermissionsTab",delegate { ShowSection(SettingsSection.Permissions); });
            ClickOn("SenseTab",delegate { ShowSection(SettingsSection.Sense); });
            ClickOn("MemoryTab",delegate { ShowSection(SettingsSection.Memory); });
            foreach(string name in new[]{"AssistToday","AssistBuild","AssistHabits","AssistMeetings"})
            {
                string option=name;
                Part<CheckBox>(name).Click+=delegate { SavePermissions(option); };
            }
            ClickOn("ApplyMeeting",delegate { SavePermissions("time"); });
            ClickOn("DisableAssistant",delegate { SavePermissions("all"); });
            ClickOn("ReloadToday",RequestBrief);
            ClickOn("TodayMore",delegate { OpenSettings(SettingsSection.Permissions); });
            ClickOn("HabitStart",delegate {
                if (Permissions.Habits && preferredPeriod>0 && !model.Clock.Active)
                    Submit("专注"+preferredPeriod+"分钟");
            });
            ClickOn("DeleteHabits",delegate {
                if (MessageBox.Show(this,L("清除时长和时段统计？普通专注计时和长期记忆会保留。",
                    "Clear duration and time-of-day totals? Timers and memories will stay."),
                    L("清除工作习惯","Clear focus habits"),MessageBoxButton.YesNo,MessageBoxImage.Question,
                    MessageBoxResult.No)!=MessageBoxResult.Yes) return;
                try { WorkHabits.Delete(); model.HabitSaveFailed=false; ShowPermissions(); ShowRhythm(); }
                catch (IOException) { SettingsError(L("统计没有清除，文件暂不可用。","The stats file is unavailable.")); }
                catch (UnauthorizedAccessException) { SettingsError(L("当前无法删除统计文件。","Access denied while clearing stats.")); }
            });
            string exe=System.Reflection.Assembly.GetExecutingAssembly().Location.Replace("'","''");
            Part<TextBox>("BuildText").Text="$code = $LASTEXITCODE\n& '"+exe+"' --build-result $code 'MyProject'\nexit $code";
            StyleButtons();
            ShowRhythm();
            ShowDailySummary(false);
        }

        private void StyleButtons()
        {
            Part<Button>("Theme").Content=PanelTheme.IsDark ? L("浅色","Light") : L("深色","Dark");
            Part<Button>("Language").Content=L("English","中文");
            Part<Button>("Language").ToolTip=L("切换面板语言。对话和部分指令仍使用中文。","Switch panel language. Some dialogue and commands remain in Chinese.");
            Part<Border>("CommandIcon").Child=QuickPanel.Icon("invite",Tone("Link"),18);
            Part<Border>("DigestIcon").Child=QuickPanel.Icon("mail",Tone("Link"),18);
            Part<Border>("ListIcon").Child=QuickPanel.Icon("review",Tone("Link"),18);
        }

        private void ChangeStyle(bool dark, bool english)
        {
            try { PanelTheme.SetStyle(view,dark,english); }
            catch (IOException) { SettingsError(L("面板偏好未保存，请检查 panel-style.txt。","Check panel-style.txt. Preferences were not saved.")); return; }
            catch (UnauthorizedAccessException) { SettingsError(L("无法写入面板偏好。","Cannot write panel preferences.")); return; }
            PanelTheme.Select(view,current);
            StyleButtons();
            InitExampleLabels();
            LoadPreferences();
            RenderList();
            ShowRhythm();
            ShowSection(settingsSection,false);
            RefreshRoomButtons();
            if (interior!=null)
            {
                ShowDaily(dailyOpen);
                Part<Button>("RoomLog").Content=readingDiary ? L("回小屋","Room") : L("成长","Growth");
                if (editingRoom) { SelectDesignTab(designTab); RefreshDesign(); }
            }
            lastDay=null;
            shownMood=-2;
            shownGrowth=shownCountdown=-1;
            roomPhrase=null;
            if (Permissions.Today)
            {
                todayRequest++;
                Part<Button>("ReloadToday").IsEnabled=true;
                ShowDailySummary(false);
                Label("TodayHint",L("正在本机汇总未读消息…","Reading unread messages locally…"));
            }
            else ShowDailySummary(false);
            var threshold=Part<ComboBox>("IdleMinutes");
            settingOptions=true;
            int choice=threshold.SelectedIndex;
            for (int i=0;i<PetOptions.Thresholds.Length;i++) threshold.Items[i]=PetOptions.Thresholds[i]+L(" 分钟"," min");
            threshold.SelectedIndex=choice;
            settingOptions=false;
            Part<Button>("Store").Content=editing==null ? L("保存","Save") : L("更新","Update");
            lastPhase=null;
            if (!replyError && takeAdvice==null) Reply(DefaultReply);
            Part<TextBlock>("Reply").Foreground=Tone(replyError ? "Danger" : "Muted");
            reader.RefreshLanguage();
            RefreshChatLanguage();
            UpdateTitle();
            Refresh(DateTime.UtcNow);
        }

        private void OpenSettings(SettingsSection section)
        {
            if (current!=PanelPage.Mind) previousPage=current;
            if (!SelectTab(PanelPage.Mind)) return;
            if (Permissions.Unavailable)
            {
                model.Assistant=AssistantOptions.Load();
                Permissions.ApplyTo(context);
                LoadMeetingTimes();
            }
            ShowSection(section);
            ShowOptions();
            Part<Button>("SettingsBack").Focus();
        }

        private void ShowSection(SettingsSection section,bool resetScroll=true)
        {
            settingsSection=section;
            string[] pages={"PermissionsPage","SensePage","MemoryPane"};
            string[] tabs={"PermissionsTab","SenseTab","MemoryTab"};
            for (int i=0;i<tabs.Length;i++)
            {
                bool active=(int)section==i;
                ShowPart(pages[i],active);
                var tab=Part<Button>(tabs[i]);
                tab.Background=Tone(active ? "Soft" : "SurfaceBrush");
                tab.Foreground=Tone(active ? "Link" : "Muted");
                tab.FontWeight=active ? FontWeights.SemiBold : FontWeights.Normal;
                AutomationProperties.SetItemStatus(tab,active ? L("当前页","Selected") : "");
            }
            SettingsError(Permissions.Unavailable ? L("权限文件暂不可读，已停用各项权限。原文件保留。",
                "Permissions are disabled because the file cannot be read. The original file is intact.") : null);
            if (section==SettingsSection.Permissions) ShowPermissions();
            if (section==SettingsSection.Memory) RefreshMemories(null);
            if (resetScroll) Part<ScrollViewer>("MindView").ScrollToTop();
        }

        private void CloseSettings()
        {
            if (current!=PanelPage.Mind) return;
            if (previousPage==PanelPage.Messages) OpenMessages();
            else if (previousPage==PanelPage.Room)
            {
                SelectTab(PanelPage.Room);
                UpdateRoom(DateTime.UtcNow);
                FocusRoom();
            }
            else if (previousPage==PanelPage.Lake) OpenPlayroom();
            else Home();
        }

        private void SettingsError(string message)
        {
            Label("AssistError",message);
            ShowPart("AssistError",!String.IsNullOrEmpty(message));
        }

        private void LoadMeetingTimes()
        {
            Part<TextBox>("MeetingStart").Text=AssistantOptions.ClockText(Permissions.StartMinute);
            Part<TextBox>("MeetingEnd").Text=AssistantOptions.ClockText(Permissions.EndMinute);
        }

        private void ShowPermissions()
        {
            var p=Permissions;
            Part<CheckBox>("AssistToday").IsChecked=p.Today;
            Part<CheckBox>("AssistBuild").IsChecked=p.Build;
            Part<CheckBox>("AssistHabits").IsChecked=p.Habits;
            Part<CheckBox>("AssistMeetings").IsChecked=p.Meetings;
            ShowPart("BuildExample",p.Build);
            var history=new WorkHabits();
            Label("HabitDetail",history.Detail());
            Part<Button>("DeleteHabits").IsEnabled=history.Unavailable || history.Rounds>0;
        }

        private void SavePermissions(string key)
        {
            var p=Permissions.Copy();
            bool on=key!="time" && key!="all" && Part<CheckBox>(key).IsChecked==true;
            if (key=="AssistToday") p.Today=on;
            if (key=="AssistBuild") p.Build=on;
            if (key=="AssistHabits") p.Habits=on;
            if (key=="AssistMeetings") p.Meetings=on;
            if (key=="all") p.Today=p.Build=p.Habits=p.Meetings=false;
            bool saveTime=key=="time" || (key=="AssistMeetings" && on);
            if (saveTime)
            {
                if (!AssistantOptions.ParseTime(Part<TextBox>("MeetingStart").Text.Trim(),out p.StartMinute) ||
                    !AssistantOptions.ParseTime(Part<TextBox>("MeetingEnd").Text.Trim(),out p.EndMinute) ||
                    p.StartMinute==p.EndMinute)
                {
                    Part<CheckBox>("AssistMeetings").IsChecked=Permissions.Meetings;
                    SettingsError(L("请填两个不同的 24 小时时间，例如 09:30 至 10:15。原设置未变。",
                        "Enter two different times, such as 09:30 and 10:15. Settings are unchanged."));
                    return;
                }
            }
            try { p.Save(); }
            catch (IOException) { ShowPermissions(); SettingsError(L("设置未保存。请关闭并重新打开面板，检查本机权限。","Could not save. Reopen the panel and check permissions.")); return; }
            catch (UnauthorizedAccessException) { ShowPermissions(); SettingsError(L("没有写入权限，已保留原设置。","Write access denied. Settings are unchanged.")); return; }
            model.Assistant=p;
            if (saveTime) LoadMeetingTimes();
            p.ApplyTo(context);
            if (!p.Today)
            {
                todayRequest++;
                Part<Button>("ReloadToday").IsEnabled=true;
                ShowDailySummary(false);
                Part<StackPanel>("TodayRows").Children.Clear();
                Label("TodayHint","");
            }
            changed(null);
            SettingsError(null);
            ShowPermissions();
            ShowRhythm();
        }

        private void ShowRhythm()
        {
            preferredPeriod=0;
            ShowPart("HabitCard",Permissions.Habits);
            if (!Permissions.Habits) return;
            var history=new WorkHabits();
            string text=history.Summary();
            if (model.HabitSaveFailed) text+=L(" 上一轮统计未能保存。"," The last session could not be saved.");
            if (!history.Unavailable && history.Rounds>=3)
                preferredPeriod=preferences.HasFocus ? preferences.Focus : history.Usual;
            Part<Button>("HabitStart").Content=L((preferences.HasFocus ? "按偏好专注 " : "按习惯专注 ")+preferredPeriod+" 分钟",
                "Focus "+preferredPeriod+" min");
            ShowPart("HabitStart",preferredPeriod>0 && !model.Clock.Active);
            Label("HabitSummary",text);
        }

        private void ShowDailySummary(bool ready)
        {
            bool daily=Permissions.Today;
            Label("BriefHeading",daily ? L("今日简报","Today") : L("消息简报","Inbox"));
            Part<Button>("TodayMore").Content=daily ? L("简报设置","Summary settings") : L("设置今日简报 ›","Daily summary setup ›");
            ShowPart("Digest",!daily);
            ShowPart("Pick",!daily && first!=null);
            ShowPart("TodayHint",daily);
            ShowPart("TodayStats",daily && ready);
            ShowPart("TodayRows",daily && ready);
        }

        private async void LoadToday()
        {
            if (current!=PanelPage.Home || closed) return;
            ShowRhythm();
            if (!Permissions.Today) { ShowDailySummary(false); return; }
            int request=++todayRequest;
            var rows=Part<StackPanel>("TodayRows");
            var reload=Part<Button>("ReloadToday");
            if (Part<UniformGrid>("TodayStats").Visibility!=Visibility.Visible)
            {
                ShowDailySummary(false);
                Label("TodayHint",L("正在本机汇总未读消息…","Reading unread messages locally…"));
            }
            reload.IsEnabled=false;
            var now=DateTime.UtcNow;
            TodayBrief brief;
            try { brief=await Task.Run(()=>TodayBrief.Read(now)); }
            catch (IOException) { brief=new TodayBrief { Incomplete=true }; }
            catch (UnauthorizedAccessException) { brief=new TodayBrief { Incomplete=true }; }
            catch (System.Security.SecurityException) { brief=new TodayBrief { Incomplete=true }; }
            if (closed || request!=todayRequest) return;
            reload.IsEnabled=true;
            rows.Children.Clear();
            ShowDailySummary(true);
            Label("TodayFailed",brief.Failed.ToString());
            Label("TodayWaiting",brief.Waiting.ToString());
            Label("TodayNormal",brief.Normal.ToString());
            Label("TodayHint",L(now.ToLocalTime().ToString("M 月 d 日")+"   ·   未读 "+brief.Unread+" 条"+
                (brief.OlderAttention>0 ? "   ·   此前还有 "+brief.OlderAttention+" 条需关注" : "")+
                (brief.Incomplete ? "   ·   部分消息暂时无法读取" : ""),
                now.ToLocalTime().ToString("MMM d",System.Globalization.CultureInfo.InvariantCulture)+"   ·   "+brief.Unread+" unread"+
                (brief.OlderAttention>0 ? "   ·   "+brief.OlderAttention+" earlier alerts" : "")+
                (brief.Incomplete ? "   ·   Some messages are unavailable" : "")));
            foreach(var item in brief.Items)
            {
                string id=item.Id;
                var row=new DockPanel();
                var time=new TextBlock { Text=item.ReceivedUtc.ToLocalTime().ToString("HH:mm"),FontSize=12,
                    Foreground=Tone("Muted"),Margin=new Thickness(8,0,0,0) };
                DockPanel.SetDock(time,Dock.Right);
                row.Children.Add(time);
                row.Children.Add(new TextBlock { Text=L(item.Status,item.Failed ? "Failed" : "Waiting")+"   ",FontWeight=FontWeights.SemiBold,
                    Foreground=Tone(item.Failed ? "Danger" : "Gold") });
                var title=new TextBlock { Text=item.Source+"   ·   "+item.Title,TextTrimming=TextTrimming.CharacterEllipsis,
                    Foreground=Tone("Ink") };
                row.Children.Add(title);
                var button=new Button { Content=row,Background=Tone("FieldFill"),
                    HorizontalContentAlignment=HorizontalAlignment.Stretch,Margin=new Thickness(0,6,0,0),
                    Padding=new Thickness(10,8,10,8),ToolTip=L("在消息中心查看原文","Read in Inbox") };
                AutomationProperties.SetName(button,item.Status+" "+title.Text);
                button.Click+=delegate { OpenMessages(id:id); };
                rows.Children.Add(button);
            }
        }
    }
}
