using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace XiaobaDesktop
{
    internal sealed partial class CompanionWindow
    {
        private enum Activity { Party, Fishing, Garden }
        private static readonly string[] Modes = { "鱼群派对", "星湖夜钓", "水族箱" };
        private static readonly string[] Switches = { "PartyTab", "FishingTab", "GardenTab" };
        private Activity activity;
        private ShoalJournal journal;
        private LakeBook collection;
        private FishGarden tank;
        private ShoalBoard board;
        private Image playPet;
        private double petSeconds;
        private string gesture = "idle";
        private string gardenError;
        private int rewardMask = -1;
        private PetWardrobe playClothes;
        private LakeBook Collection { get { return collection ?? (collection = new LakeBook()); } }
        private Dictionary<string, Animation> PlaySprites { get { return sprites ?? (sprites = Animation.Load()); } }
        private string PlayTitle { get { return "小巴 · " + Modes[(int)activity]; } }
        internal ShoalJournal Party { get { return journal; } }

        private void InitPlayroom()
        {
            string[] icons = { "lake","starlake","tank" };
            for (int i=0;i<Modes.Length;i++)
            {
                var b = Part<Button>(Switches[i]);
                var row = new StackPanel { Orientation=Orientation.Horizontal };
                row.Children.Add(QuickPanel.Icon(icons[i],PanelTheme.Paint("#325689"),17));
                row.Children.Add(new TextBlock { Text=Modes[i], Margin=new Thickness(7,0,0,0), VerticalAlignment=VerticalAlignment.Center });
                b.Content=row;
                AutomationProperties.SetName(b,Modes[i]);
            }
            ClickOn("PartyTab",OpenParty);
            ClickOn("FishingTab",OpenLake);
            ClickOn("GardenTab",OpenGarden);
            ClickOn("VisitTank",OpenGarden);
            ClickOn("DailyShoal",delegate { SwitchBoard(true); });
            ClickOn("FreeShoal",delegate { SwitchBoard(false); });
            ClickOn("PartyHint",delegate {
                if (board.Animating || journal.Game.Finished) return;
                board.Hint();
                int count = journal.Game.Group(journal.Game.Hint()).Length;
                React("waving");
                Label("PartyTip",count>=ShoalGame.SweepSize ? "点亮的这一群能清掉全盘同类！" : "看亮起来的 "+count+" 条鱼，点其中一条。");
            });
            ClickOn("PartyUndo",delegate {
                if (!journal.CanUndo) return;
                journal.Undo();
                BindParty("退回一步，试试别的路线吧。");
            });
            ClickOn("PlayAgain",delegate {
                journal.Again();
                BindParty(journal.Daily ? "同一张棋盘，看看能多拿几分。" : "新的一盘，先找找哪群鱼最多。");
            });
            ClickOn("GardenFeed",delegate { tank.Feed(new Point(tank.ActualWidth*.5,tank.ActualHeight*.2)); });
            ClickOn("GardenFish",OpenLake);
            ClickOn("GardenStar",OpenParty);
            ClickOn("GardenPearl",Home);
            ClickOn("GardenTimer",delegate {
                var c=model.Clock;
                GardenControl(!c.Active ? "专注"+preferences.Focus+"分钟" : c.Paused ? "继续" : "暂停");
            });
            ClickOn("GardenEnd",delegate { if (model.Clock.Active) GardenControl("结束计时"); });
        }

        internal void OpenPlayroom()
        {
            if (activity == Activity.Garden) OpenGarden();
            else if (activity == Activity.Fishing) OpenLake();
            else OpenParty();
        }

        private void LayoutPlayroom()
        {
            double height=lakePage.ActualHeight, width=lakePage.ActualWidth;
            bool shortPage=height<372;
            var head=Part<DockPanel>("PartyHeading");
            DockPanel.SetDock(head,shortPage ? Dock.Bottom : Dock.Top);
            head.Margin=shortPage ? new Thickness(1,9,1,0) : new Thickness(1,0,1,10);
            var frame=Part<Grid>("PartyFrame");
            double sidebar=width<568 ? 178 : 200;
            // Leave room for the scroll bar whenever the tips fall below the fold.
            double edge=Math.Min(454,Math.Min(height-(shortPage ? 65 : 112),
                width-sidebar-40-(height<Math.Min(454,width-sidebar-40)+210 ? 19 : 0)));
            frame.Height=Math.Max(178,Math.Floor(edge));
            frame.ColumnDefinitions[0].Width=new GridLength(frame.Height);
            frame.ColumnDefinitions[2].Width=new GridLength(sidebar);
            Part<Border>("PartySide").Padding=new Thickness(frame.Height<290 ? 7 : 12);
            ShowPart("PartyMascot",frame.Height>=300);
            ShowPart("PartyBubble",frame.Height>=232);
            Part<Viewbox>("LakeFrame").MaxHeight=Math.Max(64,Math.Min(355,
                height>=545 ? height-365 : height-189));
            Part<Border>("Tank").Height=Math.Max(155,Math.Min(300,width*.42));
        }

        private static void SelectMode(Button b,bool selected,bool solid)
        {
            b.Background = !selected ? Brushes.Transparent : solid ? PanelTheme.Paint("#22608A") : Brushes.White;
            b.Foreground = PanelTheme.Paint(!selected ? "#516385" : solid ? "#FFFFFF" : "#1D4276");
            b.FontWeight = selected ? FontWeights.SemiBold : FontWeights.Normal;
            AutomationProperties.SetItemStatus(b,selected ? "已选择" : "");
        }

        private void ShowActivity(Activity page)
        {
            StopLake();
            activity=page;
            if ((playClothes==null ? 0 : playClothes.Id)!=SavedOutfit)
                playClothes=SavedOutfit==0 ? null : new PetWardrobe(SavedOutfit,PlaySprites);
            if (page==Activity.Fishing) scene.Wardrobe=playClothes;
            if (page==Activity.Party) ShowPartyPose();
            ShowPart("PartyPage",page==Activity.Party);
            ShowPart("FishingPage",page==Activity.Fishing);
            ShowPart("GardenPage",page==Activity.Garden);
            for (int i=0;i<Modes.Length;i++) SelectMode(Part<Button>(Switches[i]),i==(int)page,false);
            if (!SelectTab(PanelPage.Lake)) return;
            Title=PlayTitle;
            lakePage.ScrollToTop();
            UpdatePlayroom(DateTime.UtcNow);
            SyncLake();
            FocusPlayroom();
        }

        private void FocusPlayroom()
        {
            if (activity == Activity.Fishing) lakeAction.Focus();
            else if (activity == Activity.Garden) Part<Button>("GardenFeed").Focus();
            else if (journal.Game.Finished) Part<Button>("PlayAgain").Focus();
            else board.Focus();
        }

        private void UpdatePlayroom(DateTime utc)
        {
            if (journal == null || (current != PanelPage.Lake && current != PanelPage.Room)) return;
            if (journal.ChangeDay(utc.ToLocalTime()) && board != null)
            {
                if (journal.Daily) board.Bind(journal.Game);
                RefreshParty(journal.Daily ? "新的一天，今天的棋盘来啦。" : null);
                if (journal.Daily && current==PanelPage.Lake && activity==Activity.Party && IsActive) FocusPlayroom();
            }
            if (current==PanelPage.Lake && activity == Activity.Garden) GardenStats(utc);
        }

        private void OpenParty()
        {
            if (journal == null) journal=new ShoalJournal(DateTime.Today);
            if (board == null)
            {
                board = new ShoalBoard(PlayFish);
                Part<Border>("PartyGrid").Child=board;
                playPet=Part<Image>("PlayPet");
                React("idle");
                var stars=Part<StackPanel>("PartyStars");
                var star=Geometry.Parse("M12,1 L15.4,8.3 L23.5,9.3 L17.5,14.9 L19,23 L12,19 L5,23 L6.5,14.9 L.5,9.3 L8.6,8.3 Z");
                star.Freeze();
                for (int i=1;i<=3;i++)
                    stars.Children.Add(new System.Windows.Shapes.Path { Data=star, StrokeThickness=1.3,
                        StrokeLineJoin=PenLineJoin.Round, Margin=new Thickness(5,0,5,0),ToolTip=ShoalGame.Threshold(i)+" 分" });
                board.Bind(journal.Game);
            }
            RefreshParty(null);
            ShowActivity(Activity.Party);
        }

        private void SwitchBoard(bool daily)
        {
            if (journal.Daily == daily) return;
            journal.Daily = daily;
            BindParty(null);
        }

        private void BindParty(string tip)
        {
            board.Bind(journal.Game);
            RefreshParty(tip);
            FocusPlayroom();
        }

        private void React(string name)
        {
            gesture=name;
            petSeconds=0;
            ShowPartyPose();
        }

        private void ShowPartyPose()
        {
            var motion=PlaySprites[gesture];
            long frame=motion.FrameAt(gesture,(long)(petSeconds*1000));
            if (gesture!="idle" && frame>=motion.Frames.Length) { React("idle"); return; }
            var source=DesktopPreferences.ReduceMotion ? PlaySprites["idle"].Frames[0] :
                motion.Frames[frame%motion.Frames.Length];
            playPet.Source=playClothes==null ? source : playClothes.Dressed(source);
        }

        internal void TickParty(double seconds)
        {
            if (current!=PanelPage.Lake || activity!=Activity.Party) return;
            bool moving=board.Animating;
            board.Advance(seconds);
            if (moving && !board.Animating)
            {
                RefreshParty(Part<TextBlock>("PartyTip").Text);
                if (journal.Game.Finished) Part<Button>("PlayAgain").Focus();
            }
            petSeconds+=seconds;
            ShowPartyPose();
        }

        internal void PlayFish(int index)
        {
            if (current!=PanelPage.Lake || activity!=Activity.Party || board.Animating || journal.Game.Finished) return;
            var game=journal.Game;
            if (index<0 || index>=game.Cells.Length) return;
            int kind=game.Cells[index];
            if (!journal.Play(index))
            {
                Label("PartyTip","这条鱼落单了。试试旁边有同伴的鱼。");
                return;
            }
            board.AnimateDrop(index,kind);
            if (game.Swept || game.Finished) React("jumping");
            string tip=game.Reshuffled ? "没有相连的鱼了，我帮你重新排好啦。" :
                (game.Swept ? "整群出动！" : "游走了 ")+game.Cleared.Length+" 条，+"+game.LastPoints+" 分";
            RefreshParty(tip);
        }

        private void RefreshParty(string tip)
        {
            var game=journal.Game;
            bool daily=journal.Daily;
            bool result=game.Finished && !board.Animating;
            SelectMode(Part<Button>("DailyShoal"),daily,true);
            SelectMode(Part<Button>("FreeShoal"),!daily,true);
            Label("PartyDate",daily ? DateTime.Today.ToString("M 月 d 日") : "随机棋盘");
            Label("PartyBest",(daily ? "今日最佳  "+journal.DayBest : "自由玩最佳  "+journal.FreeBest));
            Label("PartyMoves",game.MovesLeft.ToString());
            Label("PartyScore",game.Score.ToString());
            int star=0;
            foreach (System.Windows.Shapes.Path p in Part<StackPanel>("PartyStars").Children)
            {
                bool earned=++star<=game.Stars;
                p.Fill=PanelTheme.Paint(earned ? "#FFD567" : "#D5E4F3");
                p.Stroke=PanelTheme.Paint(earned ? "#E69D37" : "#9FBAD2");
            }
            Label("PartyTarget",game.Stars==3 ? "三星达成" : result ? "本局已结束" :
                "再得 "+(ShoalGame.Threshold(game.Stars+1)-game.Score)+" 分拿到"+new[]{"一","二","三"}[game.Stars]+"星");
            Label("PartyTip",result ? (game.Stars==3 ? "三颗星！这一局太漂亮了。" : "想再试一次吗？我陪你。") :
                tip ?? (game.MovesLeft==ShoalGame.MaxMoves ? "先找一群相同的鱼，点其中一条。" : "棋盘还在，继续上次那一局吧。"));
            Part<Button>("PartyUndo").IsEnabled=journal.CanUndo && !board.Animating;
            Part<Button>("PartyHint").IsEnabled=!game.Finished && !board.Animating;
            ShowPart("PartyResult",result);
            if (result)
            {
                Label("ResultTitle",game.Stars==0 ? "这一局结束啦" : "拿到 "+game.Stars+" 颗星");
                Label("ResultScore",game.Score+" 分");
                Label("ResultNote",!journal.Saved ? "进度暂未保存" : game.Stars>0 && journal.Starfish ?
                    "粉色海星在水族箱等你" : "再试试把五条鱼连在一起吧");
                Part<Button>("PlayAgain").Content=daily ? "再试一次" : "再来一盘";
            }
            Label("PartyPrize",!journal.Saved ? "暂时无法保存，原存档已保留。" : journal.Starfish ?
                "今日已解锁粉色海星，去水族箱看看吧。" : "一局结束时拿到一星，今天水族箱就会多一只海星。");
        }

        private void OpenGarden()
        {
            if (journal==null) journal=new ShoalJournal(DateTime.Today);
            if (tank==null)
            {
                tank=new FishGarden();
                Part<Border>("Tank").Child=tank;
            }
            var ids=Enumerable.Range(0,LakeBook.Species).Where(i=>Collection.Count(i)>0).ToArray();
            tank.SetFish(ids.Length==0 ? new[]{0} : ids);
            Label("GardenCount",ids.Length==0 ? "金鱼来做客" : "星湖居民  "+ids.Length+" / 6");
            Label("GardenResidents",Collection.Unavailable ? "图鉴暂时无法读取，先让小金鱼陪你。" :
                ids.Length==0 ? "小巴带来了一条金鱼。钓到的鱼会在这里安家。" :
                String.Join("  ·  ",ids.Select(i=>LakeBook.Names[i])));
            ShowActivity(Activity.Garden);
        }

        private void GardenControl(string text)
        {
            gardenError=PlayTimerControl(text);
            Refresh(DateTime.UtcNow);
        }

        private string PlayTimerControl(string text)
        {
            var now=DateTime.UtcNow;
            try
            {
                string error=model.Control(CompanionCommand.Parse(text,now.ToLocalTime()),now);
                if (error==null)
                    changed(!model.Clock.Active || model.Clock.Paused ? "idle" : model.Clock.IsBreak ? "tea" : "study");
                return error;
            }
            catch (System.IO.IOException) { return "计时暂时无法保存，请重试。"; }
            catch (UnauthorizedAccessException) { return "无法写入计时文件，请检查权限。"; }
        }

        private void GardenStats(DateTime now)
        {
            var c=model.Clock;
            string state=!c.Active ? "陪你专注" : c.Paused ? "已暂停" : c.IsBreak ? "休息中" : "专注中";
            Label("GardenClock",state+"   "+Time(c.Active ? c.RemainingSeconds(now) : preferences.Focus*60));
            Label("GardenSummary",gardenError ?? (c.Unavailable ? "正在重试读取计时…" :
                "今天完成 "+c.TodayRounds(now)+" 轮专注，共 "+c.TodayMinutes(now)+" 分钟"));
            var timer=Part<Button>("GardenTimer");
            timer.Content=!c.Active ? "开始专注" : c.Paused ? "继续" : "暂停";
            ShowPart("GardenEnd",c.Active);
            timer.IsEnabled=Part<Button>("GardenEnd").IsEnabled=!model.Finishing;
            bool focus=c.TodayRounds(now)>0;
            int mask=(journal.Starfish ? 1 : 0)+(focus ? 2 : 0);
            if (mask==rewardMask) return;
            rewardMask=mask;
            tank.SetRewards(journal.Starfish,focus);
            Reward("GardenStar",journal.Starfish,"粉色海星","鱼群派对拿一星");
            Reward("GardenPearl",focus,"珍珠贝","完成一轮专注");
        }

        private void Reward(string key,bool lit,string name,string goal)
        {
            var button=Part<Button>(key);
            button.Content=name+"  ·  "+(lit ? "已点亮" : goal);
            button.Background=PanelTheme.Paint(lit ? "#E1F7EF" : "#EFF3FB");
            button.Foreground=PanelTheme.Paint(lit ? "#096B64" : "#405A84");
        }
    }
}
