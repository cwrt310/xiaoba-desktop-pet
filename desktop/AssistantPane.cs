using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace XiaobaDesktop
{
    internal sealed partial class CompanionWindow
    {
        private int assistantPage,todayRequest,preferredPeriod;
        private bool assistantOpen, diaryOrigin;
        private PanelPage previousPage;
        private AssistantOptions Permissions { get { return model.Assistant; } }

        private void InitAssistant(ImageSource image)
        {
            Permissions.ApplyTo(context);
            Part<Image>("AssistantPet").Source=image;
            ClickOn("HomeAssistant",delegate { OpenAssistant(0); });
            ClickOn("MindAssistant",delegate { OpenAssistant(3); });
            ClickOn("RoomWrite",delegate { OpenAssistant(1); });
            ClickOn("AssistantBack",BackFromAssistant);
            for(int i=0;i<4;i++)
            {
                int pageNumber=i;
                ClickOn("AssistTab"+i,delegate { AssistantPage(pageNumber); });
            }
            foreach(string name in new[]{"AssistToday","AssistBuild","AssistHabits","AssistMeetings","AssistDiary"})
            {
                string option=name;
                Part<CheckBox>(name).Click+=delegate { SaveAssistant(option); };
            }
            ClickOn("ApplyMeeting",delegate { SaveAssistant("time"); });
            ClickOn("DisableAssistant",delegate { SaveAssistant("all"); });
            ClickOn("ReloadToday",LoadToday);
            ClickOn("TodayMore",delegate {
                if (!Permissions.Today) AssistantPage(3); else OpenMessages("",true,true);
            });
            ClickOn("HabitOptions",delegate { AssistantPage(3); });
            ClickOn("ToQuiet",delegate { AssistantPage(3); });
            ClickOn("HabitStart",delegate {
                if (!Permissions.Habits || preferredPeriod<1 || model.Clock.Active) return;
                Home();
                Submit("专注"+preferredPeriod+"分钟");
            });
            ClickOn("DeleteHabits",delegate {
                if (MessageBox.Show(this,"清除时长和时段统计？普通专注计时和长期记忆会保留。",
                    "清除工作习惯",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes) return;
                try { WorkHabits.Delete(); model.HabitSaveFailed=false; ShowPermissions(); }
                catch (IOException) { AssistantError("统计没有清除，文件暂不可用。"); }
                catch (UnauthorizedAccessException) { AssistantError("当前无法删除统计文件。"); }
            });
            ClickOn("AssistantSense",delegate { OpenMind(""); });
            ClickOn("AssistantMind",EditMemories);
            ClickOn("ManageMemories",EditMemories);
            string exe=System.Reflection.Assembly.GetExecutingAssembly().Location.Replace("'","''");
            Part<TextBox>("BuildText").Text="$code = $LASTEXITCODE\n& '"+exe+"' --build-result $code '我的项目'\nexit $code";
            InitNotebook();
            Closed+=delegate { if (assistantOpen) LeaveAssistant(); };
        }

        private void EditMemories()
        {
            OpenMind("");
            if (assistantOpen) return;
            editor.Focus();
            Part<TextBlock>("MemoryHeading").BringIntoView();
        }

        private void OpenAssistant(int index)
        {
            previousPage=current;
            diaryOrigin=previousPage==PanelPage.Room && readingDiary;
            if (!SelectTab(PanelPage.Mind)) return;
            assistantOpen=true;
            ShowPart("MindView",false);
            ShowPart("AssistantView",true);
            Title="小巴 · 助手";
            if (Permissions.Unavailable)
            {
                model.Assistant=AssistantOptions.Load();
                Permissions.ApplyTo(context);
            }
            LoadMeetingTimes();
            AssistantPage(index);
        }

        private void LeaveAssistant()
        {
            assistantOpen=false;
            todayRequest++;
            Part<StackPanel>("TodayRows").Children.Clear();
            ClearDiaryPage();
            CloseModel();
            ShowPart("AssistantView",false);
            ShowPart("MindView",true);
            Title="小巴 · 感知与记忆";
        }

        private void BackFromAssistant()
        {
            if (previousPage==PanelPage.Room)
            {
                OpenRoom();
                if (!assistantOpen && diaryOrigin && !readingDiary) ShowDiary();
            }
            else if (previousPage==PanelPage.Home) Home();
            else OpenMind();
        }

        private void AssistantError(string message)
        {
            Label("AssistError",message);
            ShowPart("AssistError",!String.IsNullOrEmpty(message));
            if (!String.IsNullOrEmpty(message)) Part<TextBlock>("AssistError").BringIntoView();
        }

        private void AssistantBadge()
        {
            bool modelOn=Part<CheckBox>("EnableModel").IsChecked==true;
            Label("AssistantBadge",(modelOn ? "模型待确认" : "仅本机处理")+"   ·   已开启 "+Permissions.EnabledCount+" 项权限");
        }

        private void AssistantPage(int index)
        {
            todayRequest++;
            assistantPage=index;
            AssistantBadge();
            AssistantError(Permissions.Unavailable ? "助手设置暂不可读，已停用各项权限。原文件保留，请稍后重新打开。" : null);
            for(int i=0;i<4;i++)
            {
                bool active=i==index;
                ShowPart("AssistPage"+i,active);
                var tab=Part<Button>("AssistTab"+i);
                tab.Foreground=PanelTheme.Paint(active ? "#364FC7" : "#4B6085");
                tab.Background=active ? Brushes.White : Brushes.Transparent;
                tab.FontWeight=active ? FontWeights.SemiBold : FontWeights.Normal;
                AutomationProperties.SetItemStatus(tab,active ? "当前页" : "");
            }
            if (index==0) LoadToday();
            if (index==1) ShowDiaryChoices();
            if (index==3) ShowPermissions();
            Part<ScrollViewer>("AssistantView").ScrollToTop();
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
            Part<CheckBox>("AssistDiary").IsChecked=p.Diary;
            Part<CheckBox>("AssistMeetings").IsChecked=p.Meetings;
            ShowPart("BuildExample",p.Build);
            var history=new WorkHabits();
            Label("HabitDetail",history.Detail());
            Part<Button>("DeleteHabits").IsEnabled=history.Unavailable || history.Rounds>0;
            AssistantBadge();
        }

        private void SaveAssistant(string key)
        {
            var p=Permissions.Copy();
            bool on=key!="time" && key!="all" && Part<CheckBox>(key).IsChecked==true;
            if (key=="AssistToday") p.Today=on;
            if (key=="AssistBuild") p.Build=on;
            if (key=="AssistHabits") p.Habits=on;
            if (key=="AssistDiary") p.Diary=on;
            if (key=="AssistMeetings") p.Meetings=on;
            if (key=="all")
            {
                p.Today=p.Build=p.Habits=p.Diary=p.Meetings=false;
                CloseModel();
                ClearDiaryPage();
            }
            bool saveTime=key=="time" || (key=="AssistMeetings" && on);
            if (saveTime)
            {
                if (!AssistantOptions.ParseTime(Part<TextBox>("MeetingStart").Text.Trim(),out p.StartMinute) ||
                    !AssistantOptions.ParseTime(Part<TextBox>("MeetingEnd").Text.Trim(),out p.EndMinute) ||
                    p.StartMinute==p.EndMinute)
                {
                    Part<CheckBox>("AssistMeetings").IsChecked=Permissions.Meetings;
                    AssistantError("请填两个不同的 24 小时时间，例如 09:30 至 10:15。原设置未变。");
                    return;
                }
            }
            try { p.Save(); }
            catch (IOException) { ShowPermissions(); AssistantError("设置未保存。请关闭并重新打开面板，检查助手权限。"); return; }
            catch (UnauthorizedAccessException) { ShowPermissions(); AssistantError("没有写入权限，已保留原设置。"); return; }
            model.Assistant=p;
            if (saveTime) LoadMeetingTimes();
            p.ApplyTo(context);
            if (!p.Diary) ClearDiaryPage();
            if (!p.Today)
            {
                todayRequest++;
                Part<StackPanel>("TodayRows").Children.Clear();
                ShowPart("TodayStats",false);
                Label("TodayHint","");
            }
            changed(null);
            AssistantError(null);
            ShowPermissions();
        }

        private void ShowRhythm()
        {
            Label("TodayQuiet",Decision());
            preferredPeriod=0;
            string text="开启后可了解常用专注时长。统计只留在电脑上。";
            if (Permissions.Habits)
            {
                var history=new WorkHabits();
                text=history.Summary();
                if (model.HabitSaveFailed) text+=" 上一轮统计未能保存。";
                if (!history.Unavailable && history.Rounds>=3)
                    preferredPeriod=preferences.HasFocus ? preferences.Focus : history.Usual;
            }
            var start=Part<Button>("HabitStart");
            start.Content=(preferences.HasFocus ? "按偏好专注 " : "按习惯专注 ")+preferredPeriod+" 分钟";
            ShowPart("HabitStart",preferredPeriod>0 && !model.Clock.Active);
            Label("HabitSummary",text);
        }

        private async void LoadToday()
        {
            if (!assistantOpen || assistantPage!=0 || closed) return;
            int request=++todayRequest;
            ShowRhythm();
            var rows=Part<StackPanel>("TodayRows");
            rows.Children.Clear();
            var reload=Part<Button>("ReloadToday");
            ShowPart("ReloadToday",Permissions.Today);
            ShowPart("TodayStats",false);
            Part<Button>("TodayMore").Content=Permissions.Today ? "查看全部需关注" : "管理简报权限";
            if (!Permissions.Today)
            {
                Label("TodayHint","开启后在这里看今天的未读和最先要处理的三条消息。查看简报不会标为已读。");
                return;
            }
            Label("TodayHint","正在本机汇总未读消息…");
            reload.IsEnabled=false;
            var now=DateTime.UtcNow;
            var brief=await Task.Run(()=>TodayBrief.Read(now));
            if (closed || request!=todayRequest) return;
            reload.IsEnabled=true;
            ShowPart("TodayStats",true);
            Label("TodayFailed",brief.Failed.ToString());
            Label("TodayWaiting",brief.Waiting.ToString());
            Label("TodayNormal",brief.Normal.ToString());
            Label("TodayHint",now.ToLocalTime().ToString("M 月 d 日")+"   ·   未读 "+brief.Unread+" 条"+
                (brief.OlderAttention>0 ? "   ·   此前还有 "+brief.OlderAttention+" 条需关注" : "")+
                (brief.Incomplete ? "   ·   部分消息暂时无法读取" : ""));
            foreach(var item in brief.Items)
            {
                string id=item.Id;
                var row=new DockPanel();
                var time=new TextBlock { Text=item.ReceivedUtc.ToLocalTime().ToString("HH:mm"),FontSize=12,
                    Foreground=PanelTheme.Paint("#5E7092"),Margin=new Thickness(8,0,0,0) };
                DockPanel.SetDock(time,Dock.Right);
                row.Children.Add(time);
                row.Children.Add(new TextBlock { Text=item.Status+"   ",FontWeight=FontWeights.SemiBold,
                    Foreground=PanelTheme.Paint(item.Failed ? "#A83352" : "#915121") });
                var title=new TextBlock { Text=item.Source+"   ·   "+item.Title,TextTrimming=TextTrimming.CharacterEllipsis,
                    Foreground=PanelTheme.Paint("#273E69") };
                row.Children.Add(title);
                var button=new Button { Content=row,Background=PanelTheme.Paint("#F5F7FE"),
                    HorizontalContentAlignment=HorizontalAlignment.Stretch,Margin=new Thickness(0,6,0,0),
                    Padding=new Thickness(10,8,10,8),ToolTip="在消息中心查看原文" };
                AutomationProperties.SetName(button,item.Status+" "+title.Text);
                button.Click+=delegate { OpenMessages(id:id); };
                rows.Children.Add(button);
            }
        }
    }
}
