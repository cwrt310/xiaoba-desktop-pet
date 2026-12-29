using System;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace XiaobaDesktop
{
    internal sealed partial class CompanionWindow
    {
        private static readonly string[] Rugs={"星夜","薄荷叶","桃花"};
        private static readonly string[] Rewards={"窗边灯串","星星灯","纸鹤"};
        private readonly Stopwatch roomTimer=new Stopwatch();
        private RoomJournal room;
        private RoomScene interior;
        private RoomJournal RoomData { get { return room ?? (room=new RoomJournal()); } }
        internal string PetName { get { return RoomData.Nickname; } }
        private int rugChoice;
        private bool editingRoom, readingDiary, roomLive, resetRoom;
        private RoomDay lastDay;
        private string roomPhrase, roomFailure;
        private DateTime roomQuiet, nextQuietCheck;
        private bool HasRoomDraft
        {
            get { return editingRoom && (rugChoice!=room.Rug || Part<TextBox>("RoomName").Text!=PetName); }
        }

        private void InitRoom()
        {
            RoomButton("RoomPat","pat","摸头");
            RoomButton("RoomTea","tea","喝茶");
            RoomButton("RoomBook","study","读书");
            RoomButton("RoomNap","nap","小睡");
            RoomButton("RoomTank","tank","鱼缸");
            ClickOn("StarVisit",ShowDiary);
            ClickOn("StarPat",delegate { Interact("pat"); });
            ClickOn("StarTea",delegate { Interact("tea"); });
            ClickOn("StarFocus",Home);
            ClickOn("StarPlay",OpenParty);
            ClickOn("RoomLog",ShowDiary);
            ClickOn("RoomDecor",EditRoom);
            ClickOn("RoomCancel",EndEdit);
            ClickOn("RoomSave",SaveRoom);
            ClickOn("RoomClear",ClearRoom);
            for(int i=0;i<Rugs.Length;i++)
            {
                int index=i;
                ClickOn("Rug"+index,delegate { ChooseRug(index); });
            }
            Activated+=delegate { SyncRoom(); UpdateRoom(DateTime.UtcNow); };
            Part<TextBox>("RoomName").TextChanged+=delegate {
                if (editingRoom) Label("RoomEditNote","给她起个昵称，会显示在小屋和右键菜单。");
            };
            Deactivated+=delegate { StopRoom(); };
            IsVisibleChanged+=delegate { SyncRoom(); };
            StateChanged+=delegate { SyncRoom(); };
            Closed+=delegate { StopRoom(); };
        }

        private void RoomButton(string name,string icon,string text)
        {
            var b=Part<Button>(name);
            var line=new StackPanel { Orientation=Orientation.Horizontal };
            line.Children.Add(QuickPanel.Icon(icon,b.Foreground,16));
            line.Children.Add(new TextBlock { Text=text,Margin=new Thickness(5,0,0,0),VerticalAlignment=VerticalAlignment.Center });
            b.Content=line;
            AutomationProperties.SetName(b,text);
            ClickOn(name,delegate { Interact(icon=="tank" ? "garden" : icon); });
        }

        internal void OpenRoom()
        {
            if (interior==null)
            {
                interior=new RoomScene(PlaySprites,Interact);
                Part<Viewbox>("RoomFrame").Child=interior;
                if (journal==null) journal=new ShoalJournal(DateTime.Today);
            }
            resetRoom=false;
            if (!editingRoom) readingDiary=false;
            interior.SetFish(Enumerable.Range(0,LakeBook.Species).Where(i=>Collection.Count(i)>0).ToArray());
            SelectTab(PanelPage.Room);
            ChangeRoomPage();
            UpdateRoom(DateTime.UtcNow);
        }

        private void SyncRoom()
        {
            if (closed || current!=PanelPage.Room || !IsVisible || !IsActive ||
                readingDiary || WindowState==WindowState.Minimized || interior==null)
            {
                StopRoom();
                return;
            }
            if (roomLive) return;
            roomLive=true;
            roomTimer.Restart();
            CompositionTarget.Rendering+=RoomFrame;
        }

        private void StopRoom()
        {
            if (roomLive) CompositionTarget.Rendering-=RoomFrame;
            roomLive=false;
            roomTimer.Reset();
        }

        private void RoomFrame(object sender, EventArgs e)
        {
            double dt=roomTimer.Elapsed.TotalSeconds;
            if (!roomLive || dt<(interior.Resting ? .065 : .015)) return;
            roomTimer.Restart();
            interior.Advance(Math.Min(.1,dt));
            UpdateRoomLine();
        }

        private void ChangeRoomPage()
        {
            Label("RoomTitle",readingDiary ? "相伴日记" : PetName+"的小屋");
            ShowPart("RoomFrame",!readingDiary);
            ShowPart("RoomLiving",!readingDiary && !editingRoom);
            ShowPart("RoomEditor",editingRoom);
            ShowPart("RoomDiary",readingDiary);
            Part<Button>("RoomLog").Content=readingDiary ? "回小屋" : "日记";
            Part<Button>("RoomLog").IsEnabled=!editingRoom;
            Part<Button>("RoomDecor").IsEnabled=!editingRoom && !RoomData.Unavailable;
            Part<Viewbox>("RoomFrame").IsHitTestVisible=!editingRoom;
            if (editingRoom)
            {
                Part<TextBox>("RoomName").Focus();
                Part<Border>("RoomEditor").BringIntoView();
            }
            else Part<ScrollViewer>("RoomView").ScrollToTop();
            SyncRoom();
        }

        private void FocusRoom()
        {
            if (editingRoom) Part<TextBox>("RoomName").Focus();
            else Part<Button>(readingDiary ? "RoomLog" : "RoomPat").Focus();
        }

        private void ShowDiary()
        {
            readingDiary=!readingDiary;
            ChangeRoomPage();
            if (readingDiary) DrawDiary();
            else { resetRoom=false; UpdateRoom(DateTime.UtcNow); }
        }

        private void EditRoom()
        {
            if (RoomData.Unavailable) return;
            resetRoom=false;
            readingDiary=false;
            editingRoom=true;
            Part<TextBox>("RoomName").Text=PetName;
            Label("RoomEditNote","给她起个昵称，会显示在小屋和右键菜单。");
            ChangeRoomPage();
            ChooseRug(room.Rug);
        }

        private void ChooseRug(int rug)
        {
            rugChoice=rug;
            for (int i=0;i<Rugs.Length;i++)
            {
                var choice=Part<Button>("Rug"+i);
                choice.Content=(i==rug ? "✓  " : "")+Rugs[i];
                choice.BorderBrush=i==rug ? choice.Foreground : Brushes.Transparent;
            }
            UpdateRoom(DateTime.UtcNow);
        }

        private void EndEdit()
        {
            editingRoom=false;
            ChangeRoomPage();
            UpdateRoom(DateTime.UtcNow);
        }

        private void SaveRoom()
        {
            string name=Part<TextBox>("RoomName").Text.Trim();
            if (!RoomJournal.ValidName(name)) { Label("RoomEditNote","请填 1 至 12 个有效字符。"); return; }
            if (!room.Customize(name,rugChoice)) { Label("RoomEditNote","没有保存成功，原文件已保留。"); return; }
            roomFailure=null;
            EndEdit();
        }

        private void ClearRoom()
        {
            if (MessageBox.Show(this,"将清除昵称、装扮、星光和小屋日记。计时、图鉴和消息都会保留。确定重置吗？",
                "重置小屋",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes) return;
            resetRoom=room.Reset();
            roomFailure=resetRoom ? null : "重置失败，之前的记录仍在。请稍后重试。";
            lastDay=null;
            UpdateRoom(DateTime.UtcNow);
            DrawDiary();
        }

        private void Interact(string key)
        {
            if (editingRoom || readingDiary) return;
            if (key=="garden") { OpenGarden(); return; }
            interior.Act(key);
            UpdateRoom(DateTime.UtcNow,key=="pat" || key=="tea" ? key : null);
        }

        private void UpdateRoom(DateTime utc,string action=null)
        {
            if (current!=PanelPage.Room || interior==null) return;
            var date=utc.ToLocalTime();
            var data=RoomData;
            UpdatePlayroom(utc);
            if (!resetRoom && (!IsVisible || (IsActive && WindowState!=WindowState.Minimized)))
            {
                RoomDay previous=null;
                if (model.Clock.Unavailable || Collection.Unavailable)
                    previous=data.Days.FirstOrDefault(d=>d.Date==date.Date);
                int minutes=model.Clock.Unavailable && previous!=null ? previous.FocusMinutes : model.Clock.TodayMinutes(utc);
                int species=Collection.Unavailable && previous!=null ? previous.Species : Collection.Discovered;
                bool ok=data.Visit(date,minutes,species,journal.Starfish,action);
                if (action!=null) roomFailure=ok ? null : "本次互动没有保存，请稍后再试。";
            }
            Part<Button>("RoomDecor").IsEnabled=!editingRoom && !data.Unavailable;
            Part<Button>("RoomClear").IsEnabled=!data.Unavailable && data.TotalDays>0;
            if (utc>=nextQuietCheck)
            {
                roomQuiet=Messages.QuietUntil();
                nextQuietCheck=utc.AddSeconds(5);
            }
            interior.Configure(date.Hour,editingRoom ? rugChoice : data.Rug,data.Level,
                context.Options.Automatic && !context.Suppress && roomQuiet<=utc,Companion.Focusing(model.Clock));
            Label("RoomTitle",readingDiary ? "相伴日记" : PetName+"的小屋");
            Label("RoomDays","相伴 "+data.TotalDays+" 天");
            Label("RoomPeriod",new[]{"晨光","午后","黄昏","夜色"}[interior.Period]+"  ·  "+date.ToString("HH:mm"));
            ShowPart("RoomError",!data.Saved || roomFailure!=null);
            if (!data.Saved || roomFailure!=null) Label("RoomError",roomFailure ?? "小屋记录暂时无法保存，原文件已保留。请稍后重新打开面板。");
            UpdateRoomLine();
            var day=data.Days.FirstOrDefault(d=>d.Date==date.Date);
            if (day==lastDay && day!=null) return;
            lastDay=day;
            Label("RoomStars","★  "+data.Stars+"  星光");
            int next=data.NextLevelAt;
            Label("RoomNext",next==0 ? "三件装饰都已点亮" : "再收集 "+(next-data.Stars)+" 颗，点亮"+Rewards[data.Level]);
            var bar=Part<Grid>("RoomMeter").ColumnDefinitions;
            bar[0].Width=new GridLength(next==0 ? 1 : data.Stars,GridUnitType.Star);
            bar[1].Width=new GridLength(next==0 ? 0 : next-data.Stars,GridUnitType.Star);
            Star("StarVisit","到访",day!=null);
            Star("StarPat","摸头",day!=null && day.Pat);
            Star("StarTea","喝茶",day!=null && day.Tea);
            Star("StarFocus","专注",day!=null && day.Focused);
            Star("StarPlay","派对",day!=null && day.PuzzleStar);
            if (readingDiary) DrawDiary();
        }

        private void Star(string id,string label,bool earned)
        {
            var b=Part<Button>(id);
            b.Content=(earned ? "✓ " : "")+label;
            b.Background=PanelTheme.Paint(earned ? "#FFF1D9" : "#EFF3FD");
            b.Foreground=PanelTheme.Paint(earned ? "#955011" : "#455B85");
        }

        private void UpdateRoomLine()
        {
            string key=interior.Activity;
            if (key==roomPhrase) return;
            roomPhrase=key;
            string text=key=="pat" ? "再摸一下嘛，我把头低一点。" :
                key=="tea" ? "我留了杯热茶给你。慢慢喝，小心烫。" :
                key=="nap" ? "借我一小会儿，去梦里看看星湖。" :
                key=="study" ? "你忙你的，我来读完这一页。" :
                key=="invite" ? "要不要一起去看看鱼缸里的小家伙？" :
                "点点我，或者试试书桌、茶杯、床和鱼缸。";
            Label("RoomLine",text);
        }

        private void DrawDiary()
        {
            var list=Part<StackPanel>("RoomEntries");
            list.Children.Clear();
            Label("RoomFirst",room.StartDate.HasValue ? room.StartDate.Value.ToString("yyyy 年 M 月 d 日")+"，我们第一次见面" : "小屋准备好了");
            Label("RoomKeepsakes","★  "+room.Stars+"  星光    ·    "+(room.Level==0 ? "攒到 3 颗就能挂上窗边灯串" :
                "已点亮  "+String.Join("、",Rewards.Take(room.Level))));
            foreach (var day in room.Days)
            {
                var content=new DockPanel { Margin=new Thickness(14,11,14,11) };
                var date=new StackPanel { Width=90,VerticalAlignment=VerticalAlignment.Center };
                date.Children.Add(new TextBlock { Text=day.Date.ToString("MM / dd"),FontWeight=FontWeights.SemiBold,
                    FontSize=17,Foreground=PanelTheme.Paint("#4559AE") });
                date.Children.Add(new TextBlock { Text="第 "+day.TotalDays+" 天",FontSize=12,Foreground=PanelTheme.Paint("#617292") });
                content.Children.Add(date);
                var story=new StackPanel { VerticalAlignment=VerticalAlignment.Center };
                story.Children.Add(new TextBlock { Text=day.Pat && day.Tea ? "摸摸头，又一起喝了茶。" :
                    day.Pat ? "今天收到了摸摸头。" : day.Tea ? "一起喝了一杯热茶。" : "来小屋看了看我。",
                    FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap });
                var stats=(day.FocusMinutes>0 ? "专注 "+day.FocusMinutes+" 分钟    " : day.Focused ? "完成专注    " : "")+
                    (day.PuzzleStar ? "派对摘星    " : "")+"图鉴 "+day.Species+" / "+LakeBook.Species;
                story.Children.Add(new TextBlock { Text=stats,FontSize=13,Margin=new Thickness(0,4,0,0),
                    Foreground=PanelTheme.Paint("#506684"),TextWrapping=TextWrapping.Wrap });
                content.Children.Add(story);
                list.Children.Add(new Border { Child=content,Style=(Style)view.FindResource("Pane"),Margin=new Thickness(0,0,0,7) });
            }
        }
    }
}
