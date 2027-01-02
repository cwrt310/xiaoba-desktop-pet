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
        private static readonly string[] Rewards={"窗边灯串","星星灯","纸鹤"};
        private readonly Stopwatch roomTimer=new Stopwatch();
        private readonly Stopwatch effectTimer=new Stopwatch();
        private RoomJournal room;
        private RoomScene interior;
        private RoomJournal RoomData { get { return room ?? (room=new RoomJournal()); } }
        internal string PetName { get { return RoomData.Nickname; } }
        private bool editingRoom, readingDiary, roomLive, resetRoom;
        private RoomDay lastDay;
        private string roomPhrase, roomFailure;
        private DateTime roomQuiet, nextQuietCheck;
        private bool HasRoomDraft
        {
            get { return editingRoom && (!previewDesign.Equals(OriginalDesign()) || Part<TextBox>("RoomName").Text!=PetName); }
        }

        private void InitRoom()
        {
            InitRoomFloat();
            InitRoomTimers();
            InitToss();
            InitAlbum();
            InitBond();
            InitDesign();
            RefreshRoomButtons(true);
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
            Activated+=delegate { SyncRoom(); UpdateRoom(DateTime.UtcNow); };
            Part<TextBox>("RoomName").TextChanged+=delegate {
                if (editingRoom) Label("RoomEditNote","给她起个昵称，会显示在小屋和右键菜单。");
            };
            Deactivated+=delegate { if (!floating || (interior!=null && interior.Playing)) StopRoom(); };
            IsVisibleChanged+=delegate { SyncRoom(); };
            StateChanged+=delegate { SyncRoom(); };
            Closed+=delegate { StopRoom(); if (interior!=null) interior.EndGame(); };
        }

        private void RefreshRoomButtons(bool bind=false)
        {
            RoomButton(bind,"RoomPat","pat",L("摸头","Pat"));
            RoomButton(bind,"RoomWave","waving",L("挥手","Wave"));
            RoomButton(bind,"RoomTea","tea",L("喝茶","Tea"));
            RoomButton(bind,"RoomBook","study",L("读书","Read"));
            RoomButton(bind,"RoomNap","nap",L("小睡","Nap"));
            RoomButton(bind,"RoomTank","tank",L("鱼缸","Tank"));
        }

        private void RoomButton(bool bind,string name,string icon,string text)
        {
            var b=Part<Button>(name);
            var line=new StackPanel { Orientation=Orientation.Horizontal };
            line.Children.Add(QuickPanel.Icon(icon,b.Foreground,16));
            line.Children.Add(new TextBlock { Text=text,Margin=new Thickness(5,0,0,0),VerticalAlignment=VerticalAlignment.Center });
            b.Content=line;
            AutomationProperties.SetName(b,text);
            if (bind) ClickOn(name,delegate { Interact(icon=="tank" ? "garden" : icon); });
        }

        internal void OpenRoom()
        {
            if (floating) ExpandRoom();
            if (interior==null)
            {
                interior=new RoomScene(PlaySprites,Interact);
                ConnectBond();
                Part<Viewbox>("RoomFrame").Child=interior;
                interior.FurnitureDropped=DropPiece;
                interior.FurniturePicked=PickPiece;
                if (journal==null) journal=new ShoalJournal(DateTime.Today);
            }
            resetRoom=false;
            if (!editingRoom) readingDiary=false;
            interior.BeginVisit();
            interior.SetFish(Enumerable.Range(0,LakeBook.Species).Where(i=>Collection.Count(i)>0).ToArray());
            if (!SelectTab(PanelPage.Room)) return;
            ChangeRoomPage();
            UpdateRoom(DateTime.UtcNow);
        }

        private void SyncRoom()
        {
            if (closed || current!=PanelPage.Room || !IsVisible || (!IsActive && !floating) ||
                readingDiary || WindowState==WindowState.Minimized || interior==null || context.Locked ||
                (!IsActive && (context.Away || interior.Playing)))
            {
                StopRoom();
                return;
            }
            if (roomLive) return;
            roomLive=true;
            // Keep the original lifetime for water and stars, without skipping poses on resume.
            if (!effectTimer.IsRunning) effectTimer.Start();
            roomTimer.Restart();
            CompositionTarget.Rendering+=RoomFrame;
        }

        private void StopRoom()
        {
            if (interior!=null)
            {
                interior.CancelFurniture();
                interior.EndCelebration();
            }
            if (interior!=null && interior.IsMouseCaptured) interior.ReleaseMouseCapture();
            if (roomLive) CompositionTarget.Rendering-=RoomFrame;
            roomLive=false;
        }

        private void RoomFrame(object sender, EventArgs e)
        {
            double dt=roomTimer.Elapsed.TotalSeconds;
            if (!roomLive || dt<(interior.Resting && !interior.Watering && !interior.DelightActive ? .047 : IsActive ? .012 : .028)) return;
            roomTimer.Restart();
            if (interior.DraggingFurniture || (interior.Playing && timerMenu!=TimerMenu.None)) return;
            interior.Advance(Math.Min(.1,dt),effectTimer.Elapsed.TotalSeconds);
            effectTimer.Restart();
            UpdateRoomLine();
        }

        private void ChangeRoomPage()
        {
            if (!readingDiary) { HideAlbum(); confirmForget=confirmPatterns=false; }
            HideSketchOverlay();
            ShowPart("RoomWhisper",false);
            whisperVisible=false;
            if (editingRoom || readingDiary) EndToss();
            if (timerMenu!=TimerMenu.None) HideTimerMenu();
            Label("RoomTitle",albumOpen ? L("成长相册","Album") : readingDiary ? L("相伴日记","Journal") : L(PetName+"的小屋",PetName+" · Room"));
            ShowPart("RoomFrame",!readingDiary);
            ShowPart("RoomLiving",!floating && !readingDiary && !editingRoom);
            ShowPart("DailyMenu",!readingDiary && !editingRoom);
            if (readingDiary || editingRoom) ShowDaily(false);
            ShowPart("RoomFloat",!readingDiary && !editingRoom);
            ShowPart("RoomEditor",editingRoom);
            FitDesign();
            ShowPart("DesignPreview",editingRoom);
            ShowPart("RoomDecor",!editingRoom);
            ShowPart("RoomLog",!editingRoom);
            ShowPart("RoomDiary",readingDiary);
            Part<Button>("RoomLog").Content=readingDiary ? L("回小屋","Room") : L("成长","Growth");
            Part<Button>("RoomLog").IsEnabled=!editingRoom;
            Part<Button>("RoomDecor").IsEnabled=!editingRoom && !RoomData.Unavailable && !roomStyle.Unavailable;
            SetLayoutPage();
            RefreshFlowerPreview();
            if (editingRoom)
            {
                Part<TextBox>("RoomName").Focus();
                Part<Border>("RoomEditor").BringIntoView();
            }
            else Part<ScrollViewer>("RoomView").ScrollToTop();
            if (interior.Playing) Part<Viewbox>("RoomFrame").Focus();
            SyncRoom();
        }

        private void FocusRoom()
        {
            if (interior.Playing) Part<Viewbox>("RoomFrame").Focus();
            else if (floating) Part<Button>("FloatExpand").Focus();
            else if (editingRoom) Part<TextBox>("RoomName").Focus();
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
            if (RoomData.Unavailable || roomStyle.Unavailable) return;
            resetRoom=false;
            readingDiary=false;
            editingRoom=true;
            Part<TextBox>("RoomName").Text=PetName;
            ChangeRoomPage();
            StartDesign();
        }

        private void EndEdit()
        {
            StopTry();
            editingRoom=false;
            ChangeRoomPage();
            UpdateRoom(DateTime.UtcNow);
        }

        private void SaveRoom()
        {
            string name=Part<TextBox>("RoomName").Text.Trim();
            if (!RoomJournal.ValidName(name)) { Label("RoomEditNote","请填 1 至 12 个有效字符。"); return; }
            int prior=SavedOutfit;
            var before=OriginalDesign();
            var moved=previewDesign.Offsets[selectedItem]!=roomStyle.Saved.Offsets[selectedItem];
            if (!roomStyle.Save(previewDesign,()=>room.Customize(name,previewDesign.Rug)))
            { Label("RoomEditNote","保存失败，请检查文件权限或重新打开面板。"); return; }
            roomFailure=null;
            if (bond.Habits.Remember(before,previewDesign,DateTime.Now)) bond.Mind.Event("layout",DateTime.Now);
            // On save a trial interaction can finish in its current pose.
            bool visit=moved && !tryingPiece;
            tryingPiece=false;
            EndEdit();
            if (visit) interior.VisitAfterMove(selectedItem);
            if (prior!=SavedOutfit) RefreshOutfit();
        }

        private void ClearRoom()
        {
            if (MessageBox.Show(this,L("将清除昵称、装扮、星光、相册、传星纪录、小屋日记、画夹和养成的性格与偏好。已导出的照片、计时、图鉴和消息都会保留。确定重置吗？",
                "Reset nickname, decor, stars, album, toss records, journal, drawings, traits and preferences? Exported photos, timers, fish collection and messages will stay."),
                L("重置小屋","Reset room"),MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes) return;
            int prior=SavedOutfit;
            resetRoom=roomStyle.Save(new RoomDesign(),room.Reset,true);
            roomFailure=resetRoom ? null : "重置失败，之前的记录仍在。请稍后重试。";
            if (resetRoom)
            {
                HideAlbum();
                if (!ForgetBond()) roomFailure="小屋已重置，部分性格记忆未能清除。";
                if (prior!=SavedOutfit) RefreshOutfit();
                if (!SaveRibbon(false)) roomFailure="小屋已重置，发带偏好未能清除。";
                if (!souvenirs.Reset()) roomFailure=L("小屋已重置，纪念品偏好未能清除。","Room reset. Souvenir preferences could not be cleared.");
                interior.BeginVisit();
                if (!interior.Score.Reset()) roomFailure="小屋已重置，传星纪录未能清除。";
            }
            lastDay=null;
            UpdateRoom(DateTime.UtcNow);
            DrawDiary();
        }

        private void Interact(string key)
        {
            if (editingRoom || readingDiary) return;
            if (timerMenu!=TimerMenu.None) HideTimerMenu();
            if (key=="play") { StartToss(); return; }
            EndToss();
            if (key=="garden") { OpenGarden(); return; }
            if (key!="water" || (!interior.WaterPending && interior.PreviewSeconds==0)) bond.Interact(key);
            if (key=="water")
            {
                interior.Water();
                if (!floating) Part<Viewbox>("RoomFrame").BringIntoView();
            }
            else interior.Act(key);
            UpdateRoom(DateTime.UtcNow,key=="pat" || key=="tea" ? key : null);
        }

        internal void RoomQuietChanged(DateTime until)
        {
            roomQuiet=until;
            if (interior!=null && until>DateTime.UtcNow) interior.EndCelebration();
            if (until>DateTime.UtcNow && timerMenu==TimerMenu.Result) HideTimerMenu();
        }

        private void UpdateRoom(DateTime utc,string action=null)
        {
            if (current!=PanelPage.Room || interior==null) return;
            // The regular panel heartbeat also runs while animation is paused.
            // Let the preview expire in an unfocused window without moving the pet.
            if ((!roomLive || interior.DraggingFurniture) && effectTimer.IsRunning &&
                (interior.PreviewSeconds>0 || interior.Watering))
            {
                interior.AdvanceEffects(effectTimer.Elapsed.TotalSeconds);
                effectTimer.Restart();
            }
            var date=utc.ToLocalTime();
            interior.ExpireSketch(DateTime.Now);
            var data=RoomData;
            int oldStars=data.Stars, oldLevel=data.Level, oldDays=data.TotalDays;
            bool hadData=!data.Unavailable;
            if (utc>=nextQuietCheck || (nextQuietCheck-utc).TotalSeconds>5)
            {
                roomQuiet=Messages.QuietUntil();
                nextQuietCheck=utc.AddSeconds(5);
            }
            if (context.Locked) interior.ClearMoment();
            else if (context.Suppress || roomQuiet>utc) interior.EndCelebration();
            UpdatePlayroom(utc);
            // Credit today's work while the floating room is alongside other apps.
            // An unattended window must not earn new visits after midnight.
            bool focusToday=floating && lastDay!=null && lastDay.Date==date.Date &&
                lastDay.FocusMinutes!=model.Clock.TodayMinutes(utc) && !model.Clock.Unavailable;
            if (!resetRoom && (!IsVisible || ((IsActive || focusToday) && WindowState!=WindowState.Minimized)))
            {
                RoomDay previous=null;
                if (model.Clock.Unavailable || Collection.Unavailable)
                    previous=data.Days.FirstOrDefault(d=>d.Date==date.Date);
                int minutes=model.Clock.Unavailable && previous!=null ? previous.FocusMinutes : model.Clock.TodayMinutes(utc);
                int species=Collection.Unavailable && previous!=null ? previous.Species : Collection.Discovered;
                bool ok=data.Visit(date,minutes,species,journal.Starfish,action);
                if (action!=null) roomFailure=ok ? null : "本次互动没有保存，请稍后再试。";
                if (ok && hadData && !readingDiary && !editingRoom && data.Stars>oldStars && !context.Suppress &&
                    model.RoomResult==null && timerMenu==TimerMenu.None && roomQuiet<=utc &&
                    (action!=null || oldLevel!=data.Level || data.Stars-oldStars>1 || oldDays==data.TotalDays))
                    interior.Celebrate(data.Stars-oldStars,oldLevel!=data.Level ? Rewards[data.Level-1] : null);
            }
            Part<Button>("RoomDecor").IsEnabled=!editingRoom && !data.Unavailable && !roomStyle.Unavailable;
            Part<Button>("RoomClear").IsEnabled=!data.Unavailable && !roomStyle.Unavailable && (data.TotalDays>0 || interior.Score.Best>0);
            var design=editingRoom ? previewDesign : roomStyle.Saved;
            interior.SetOutfit(design.Outfit);
            design.Rain |= interior.ListeningToRain;
            interior.SetFurniture(design);
            RefreshPlacementEnabled();
            interior.Configure(date.Hour,editingRoom ? design.Rug : data.Rug,data.Level,
                !editingRoom && context.Options.Automatic && !context.Suppress && roomQuiet<=utc,Companion.Focusing(model.Clock),
                model.Clock.Active && model.Clock.IsBreak && !model.Clock.Paused);
            interior.SetGrowth(data.Growth);
            interior.SetVisitDays(data.TotalDays);
            interior.Display(souvenirs);
            interior.ShowRibbon(ribbonOn && data.TotalDays>=7);
            SyncRoom();
            RefreshRoomTimer(utc);
            Label("RoomTitle",albumOpen ? L("成长相册","Album") : readingDiary ? L("相伴日记","Journal") : L(PetName+"的小屋",PetName+" · Room"));
            Part<Button>("VisitAlbum").IsEnabled=!editingRoom && data.TotalDays>0 && !data.Unavailable;
            Label("RoomDays",L("相伴 "+data.TotalDays+" 天",data.TotalDays+(data.TotalDays==1 ? " day" : " days"))+(albumOpen ? "  ‹" : "  ›"));
            Label("RoomPeriod",(PanelTheme.English ? new[]{"Morning","Day","Dusk","Night"} : new[]{"晨光","白天","黄昏","夜色"})[interior.Period]+"  ·  "+date.ToString("HH:mm"));
            if (floating) FloatStatus();
            var error=timerError ?? roomFailure ?? (roomStyle.Unavailable ?
                "外观文件无法读取，已保留原件。请检查 room-style.txt 后重新打开面板。" :
                data.Saved ? null : "小屋记录暂时无法保存，原文件已保留。请稍后重新打开面板。");
            ShowPart("RoomError",!floating && error!=null);
            if (error!=null) Label("RoomError",error);
            UpdateRoomLine();
            var day=data.Days.FirstOrDefault(d=>d.Date==date.Date);
            if (readingDiary && bondClockActive!=model.Clock.Active) RefreshBond();
            if (day==lastDay && day!=null) return;
            lastDay=day;
            Label("RoomStars","★  "+data.Stars+L("  星光",data.Stars==1 ? " star" : " stars"));
            int next=data.NextLevelAt;
            Label("RoomNext",next==0 ? L("三件装饰都已点亮","All three decorations unlocked") :
                L("再收集 "+(next-data.Stars)+" 颗，点亮"+Rewards[data.Level],(next-data.Stars)+" more for "+
                    new[]{"window lights","star lamp","paper crane"}[data.Level]));
            var bar=Part<Grid>("RoomMeter").ColumnDefinitions;
            bar[0].Width=new GridLength(next==0 ? 1 : data.Stars,GridUnitType.Star);
            bar[1].Width=new GridLength(next==0 ? 0 : next-data.Stars,GridUnitType.Star);
            Star("StarVisit",L("到访","Visit"),day!=null);
            Star("StarPat",L("摸头","Pat"),day!=null && day.Pat);
            Star("StarTea",L("喝茶","Tea"),day!=null && day.Tea);
            Star("StarFocus",L("专注","Focus"),day!=null && day.Focused);
            Star("StarPlay",L("派对","Party"),day!=null && day.PuzzleStar);
            if (readingDiary) DrawDiary();
        }

        private void Star(string id,string label,bool earned)
        {
            var b=Part<Button>(id);
            b.Content=(earned ? "✓ " : "")+label;
            b.Background=Tone(earned ? "GoldFill" : "FieldFill");
            b.Foreground=Tone(earned ? "Gold" : "Muted");
        }

        private void UpdateRoomLine()
        {
            RefreshChapter();
            RefreshFlowerPreview();
            if (ShowSketch()) return;
            if (ShowThought()) return;
            if (interior.Playing) { DrawTossInfo(); return; }
            string key=interior.Walking ? "to-"+interior.Activity : interior.Activity;
            if (key=="pat" && interior.Pats>1) key="again";
            if (key=="idle") key=Companion.Focusing(model.Clock) ? "focus" :
                model.Clock.Active && model.Clock.IsBreak && !model.Clock.Paused ? "rest" :
                interior.JustFinished=="tea" ? "sipped" :
                interior.JustFinished=="study" ? "read" :
                interior.JustFinished=="nap" ? "awake" :
                room!=null && room.TotalDays>1 ? "return"+interior.Period : "idle";
            if (interior.WaterPending) key="fetch-can";
            else if (key=="tend" && interior.PreviewSeconds>0) key="bloom"+interior.FlowerStage;
            if (key==roomPhrase) return;
            roomPhrase=key;
            string text=key=="pat" ? "再摸一下嘛，我把头低一点。" :
                key=="again" ? "嗯，就是这里。再靠近你一点。" :
                key=="greet" ? "接住啦，今天的心心送给你！" :
                key=="waving" ? "嗨！从这里也能看见你呀。" :
                key=="to-watchfish" ? "我去鱼缸边看看，谁先游过来？" :
                key=="watchfish" ? "瞧，小鱼又吐了一串泡泡。" :
                key=="fetch-can" ? "我去给窗边花浇点水。" :
                key=="bloom1" ? "看，叶子中间冒出了小花苞！" :
                key=="bloom2" ? "第一朵粉色的花开啦！" :
                key=="bloom3" ? "两朵橘色的小花也开了！" :
                key=="to-tend" ? "让我看看那盆花。" :
                key=="tend" ? "慢慢浇，让每一片叶子都喝到水。" :
                key=="to-light" ? "我想站在灯光下面。" :
                key=="light" ? "连发梢都被照亮了。" :
                key=="to-rugrest" ? "去地毯上歇一会儿。" :
                key=="rugrest" ? "这里软乎乎的，真舒服。" :
                key=="to-study" ? "我去书桌边翻翻上次读的那本书。" :
                key=="to-write" ? "让我找支笔，记下刚才想到的事。" :
                key=="to-fishing" ? "湖面冒泡泡了，去碰碰运气吧。" :
                key=="to-rain" ? "听，窗外是不是下雨了？" :
                key=="rain" ? "这颗雨滴绕了个弯，追上前面那一颗了。" :
                key=="stretch" ? "伸个懒腰，肩膀也放松一下。" :
                key=="groom" ? "咦，怎么又有一绺头发翘起来了？" :
                key=="write" ? "嘘，让我把这一行写完。" :
                key=="fishing" ? "鱼漂动了一下，再等等……" :
                key=="catch" ? "看，它的尾巴像不像一颗星星？" :
                key=="to-nap" ? "困啦，去床边眯一会儿。" :
                key=="to-tea" ? "窗台的茶刚刚泡好。" :
                key=="to-invite" ? "我来啦。" :
                key=="to-waving" ? "听到啦，这就过来。" :
                key=="return0" ? "早呀。窗边的茶还冒着热气呢。" :
                key=="return1" ? "回来啦。陪我看看湖上的小船吧。" :
                key=="return2" ? "来得正好，湖面被晚霞染成了粉色。" :
                key=="return3" ? "月亮出来啦，陪我坐一会儿吧。" :
                key=="focus" ? "我在这里陪你，安心忙吧。" :
                key=="rest" ? "一起歇一会儿，看看窗外的远山吧。" :
                key=="sipped" ? "刚刚还有点烫，现在喝正好。" :
                key=="read" ? "我把书签夹好了，下回从这里接着看。" :
                key=="awake" ? "睡醒啦。梦里那条小鱼还在追着星星跑呢。" :
                key=="tea" ? "我留了杯热茶给你。慢慢喝，小心烫。" :
                key=="nap" ? "借我一小会儿，去梦里看看星湖。" :
                key=="study" ? "你忙你的，我来读完这一页。" :
                key=="invite" ? "书架上那颗星星，想不想一起玩？" :
                L("点地毯叫我过去，拖动家具就能重新布置。","Tap the rug to call me over, or drag furniture to rearrange the room.");
            Label("RoomLine",text);
        }

        private void DrawDiary()
        {
            RefreshAlbum();
            RefreshBond();
            var list=Part<StackPanel>("RoomEntries");
            list.Children.Clear();
            Label("RoomFirst",room.StartDate.HasValue ? L(room.StartDate.Value.ToString("yyyy 年 M 月 d 日")+"，我们第一次见面","First met on "+room.StartDate.Value.ToString("yyyy-MM-dd")) : L("小屋准备好了","The room is ready"));
            Label("RoomKeepsakes",L("★  "+room.Stars+"  星光    ·    "+(room.Level==0 ? "攒到 3 颗就能挂上窗边灯串" :
                "已点亮  "+String.Join("、",Rewards.Take(room.Level)))+
                (interior.Score.Best>0 ? "    ·    传星最佳 "+interior.Score.Best+" 连击" : ""),
                "★  "+room.Stars+(room.Stars==1 ? " star" : " stars")+"  ·  "+room.Level+" / 3 decorations"+
                (interior.Score.Best>0 ? "  ·  Best toss streak "+interior.Score.Best : "")));
            var entries=room.Days.ToList();
            for (int i=0;i<entries.Count;i++)
            {
                var day=entries[i];
                var prior=i+1<entries.Count ? entries[i+1] : null;
                var content=new DockPanel { Margin=new Thickness(14,11,14,11) };
                var date=new StackPanel { Width=90,VerticalAlignment=VerticalAlignment.Center };
                date.Children.Add(new TextBlock { Text=day.Date.ToString("MM / dd"),FontWeight=FontWeights.SemiBold,
                    FontSize=17,Foreground=Tone("Link") });
                date.Children.Add(new TextBlock { Text=L("第 "+day.TotalDays+" 天","Day "+day.TotalDays),FontSize=12,Foreground=Tone("Muted") });
                content.Children.Add(date);
                var story=new StackPanel { VerticalAlignment=VerticalAlignment.Center };
                story.Children.Add(new TextBlock { Text=DiaryLine(day,prior),
                    FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap });
                var stats=(day.Pat ? "摸头    " : "")+(day.Tea ? "喝茶    " : "")+
                    (day.FocusMinutes>0 ? "专注 "+day.FocusMinutes+" 分钟    " : day.Focused ? "完成专注    " : "")+
                    (day.PuzzleStar ? "派对摘星    " : "")+"图鉴 "+day.Species+" / "+LakeBook.Species;
                if (PanelTheme.English) stats=(day.Pat ? "Pat    " : "")+(day.Tea ? "Tea    " : "")+
                    (day.FocusMinutes>0 ? "Focus "+day.FocusMinutes+" min    " : day.Focused ? "Focused    " : "")+
                    (day.PuzzleStar ? "Party star    " : "")+"Fish "+day.Species+" / "+LakeBook.Species;
                story.Children.Add(new TextBlock { Text=stats,FontSize=13,Margin=new Thickness(0,4,0,0),
                    Foreground=Tone("Muted"),TextWrapping=TextWrapping.Wrap });
                content.Children.Add(story);
                list.Children.Add(new Border { Child=content,Style=(Style)view.FindResource("Pane"),Margin=new Thickness(0,0,0,7) });
            }
        }

        internal static string DiaryLine(RoomDay day,RoomDay prior)
        {
            if (day.TotalDays==1) return "第一次见面，欢迎来我的小屋。";
            bool found=prior!=null && day.TotalDays==prior.TotalDays+1 && day.Species>prior.Species;
            if (found && day.Species==LakeBook.Species) return "星湖的鱼终于集齐了！";
            if (day.PuzzleStar && day.Focused) return "专注和鱼群派对，两颗星都拿到了。";
            if (found) return "比上次多认识了 "+(day.Species-prior.Species)+" 种鱼。";
            if (day.PuzzleStar) return "我们一起在鱼群派对摘到了星。";
            if (day.FocusMinutes>0) return "今天陪你专注了 "+day.FocusMinutes+" 分钟。";
            if (day.Pat && day.Tea) return "摸摸头，又一起喝了茶。";
            if (day.Tea) return "我们一起喝了杯热茶。";
            if (day.Pat) return "今天收到了摸摸头。";
            return "来小屋看了看我。";
        }
    }
}
