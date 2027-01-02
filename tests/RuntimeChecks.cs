using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Collections.Generic;
using XiaobaDesktop;

internal static class RuntimeChecks
{
    private static void Require(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException(label);
        Console.WriteLine("PASS " + label);
    }

    [STAThread]
    public static int Main(string[] args)
    {
        try
        {
            Directory.CreateDirectory(Profile.Home);
            if (args.Length == 0 || args[0] == "--start-with")
            {
                // A controllable stand-in for a long-running GUI. The sender must close its pipes.
                string done = Path.Combine(Profile.Home,"child.ready");
                File.WriteAllText(done, System.Diagnostics.Process.GetCurrentProcess().Id.ToString());
                for (int i = 0; i < 150 && !File.Exists(done+".release"); i++) Thread.Sleep(50);
                File.WriteAllText(done+".done", "done");
                return 0;
            }
            if (args[0].StartsWith("pet-window-")) PetWindow.TestHost(args[0].Substring(11));
            else if (args[0] == "connections") ConnectionChecks.Run();
            else if (args[0] == "mail") CheckMail();
            else if (args[0] == "inbox") CheckInbox();
            else if (args[0] == "triage") CheckTriage(args.Length == 2 ? args[1] : null);
            else if (args[0] == "revisit" || args[0] == "revisit-en")
                CheckRevisit(args.Length == 2 ? args[1] : null, args[0] == "revisit-en");
            else if (args[0] == "replies") ReplyChecks.Run();
            else if (args[0] == "backlog") ReplyChecks.CheckBacklog();
            else if (args[0] == "chat") ChatChecks.Run();
            else if (args[0] == "lakebook") LakeBookChecks.Run();
            else if (args[0] == "lake-rules") LakeRulesChecks.Run();
            else if (args[0] == "shoal-rules") ShoalChecks.Run();
            else if (args[0] == "playroom") CheckPlayroom(args.Length == 2 ? args[1] : null);
            else if (args[0] == "room-journal") RoomJournalChecks.Run();
            else if (args[0] == "room-postcard") RoomPostcardChecks.Run(args.Length==2 ? args[1] : null);
            else if (args[0] == "room-album") RoomAlbumChecks.Run(args.Length==2 ? args[1] : null);
            else if (args[0] == "room-wardrobe") RoomWardrobeChecks.Run(args.Length==2 ? args[1] : null);
            else if (args[0] == "room-furniture") RoomFurnitureChecks.Run(args.Length==2 ? args[1] : null);
            else if (args[0] == "pet-life") PetLifeChecks.Run(args.Length==2 ? args[1] : null);
            else if (args[0] == "room-life") RoomLifeChecks.Run(args.Length==2 ? args[1] : null);
            else if (args[0] == "room-style") RoomStyleChecks.Run(args.Length==2 ? args[1] : null);
            else if (args[0] == "room-drag") RoomDragChecks.Run(args.Length==2 ? args[1] : null);
            else if (args[0] == "desktop-intent") DesktopIntentChecks.Run();
            else if (args[0] == "desktop-day") DesktopDayChecks.Run(args.Length==2 ? args[1] : null);
            else if (args[0] == "desktop-aside") DesktopAsideChecks.Run(args.Length==2 ? args[1] : null);
            else if (args[0] == "room-walk") RoomWalkChecks.Run(args.Length==2 ? args[1] : null);
            else if (args[0] == "room-sketch") RoomSketchChecks.Run(args.Length==2 ? args[1] : null);
            else if (args[0] == "room-habits") RoomHabitsChecks.Run();
            else if (args[0] == "room-nature") RoomNatureChecks.Run();
            else if (args[0] == "room-delight") RoomDelightChecks.Run(args.Length==2 ? args[1] : null);
            else if (args[0] == "room-bond") RoomBondChecks.Run(args.Length==2 ? args[1] : null);
            else if (args[0] == "room-visits") RoomVisitsChecks.Run(args.Length==2 ? args[1] : null);
            else if (args[0] == "room-design") RoomDesignChecks.Run(args.Length==2 ? args[1] : null);
            else if (args[0] == "room-placement") RoomPlacementChecks.Run();
            else if (args[0] == "room-routine") RoomRoutineChecks.Run();
            else if (args[0] == "room-star-score") RoomStarScoreChecks.Run();
            else if (args[0] == "room-volley") CheckRoomVolley(args.Length == 2 ? args[1] : null);
            else if (args[0] == "assistant") AssistantChecks.Run(args.Length==2 ? args[1] : null);
            else if (args[0] == "build-notice") BuildNoticeChecks.Run();
            else if (args[0] == "today-brief") TodayBriefChecks.Run();
            else if (args[0] == "room-focus") CheckRoomFocus(args.Length == 2 ? args[1] : null);
            else if (args[0] == "room") CheckRoom(args.Length == 2 ? args[1] : null);
            else if (args[0] == "lake") CheckLake(args.Length == 2 ? args[1] : null);
            else if (args[0] == "interaction") CheckInteraction();
            else if (args[0] == "priority") CheckPriority();
            else if (args[0] == "query") QueryChecks.Run();
            else if (args[0] == "commands") CommandChecks.Run();
            else if (args[0] == "signals") SignalChecks.Run();
            else if (args[0] == "memory") MemoryChecks.Run();
            else if (args[0] == "context") ContextChecks.Run();
            else if (args[0] == "mind") CheckMind(args.Length == 2 ? args[1] : null);
            else if (args[0] == "quick") CheckQuick(args.Length == 2 ? args[1] : null);
            else if (args[0] == "feed") FeedChecks.Run();
            else if (args[0] == "updates") UpdateChecks.Run(args.Length == 2 ? args[1] : null);
            else if (args[0] == "navigation") CheckNavigation(args.Length == 2 ? args[1] : null);
            else if (args[0] == "window") CheckSingleWindow();
            else if (args[0] == "focus") FocusChecks.Run();
            else if (args[0] == "companion") CompanionChecks.Run();
            else if (args[0] == "panel") CheckPanel(args.Length == 2 ? args[1] : null);
            else if (args[0] == "start-session")
            {
                var session = new Companion();
                var now = DateTime.UtcNow;
                Require(session.Control(CompanionCommand.Parse("专注1分钟",now.ToLocalTime()),now)==null, "start test round");
            }
            else if (args[0] == "finish-session")
            {
                var session = new Companion();
                var first = Messages.Recent(20).First(i => i.Notice.state == "review");
                Messages.MarkAsRead(first.Id);
                DateTime finish = Environment.GetEnvironmentVariable("XIAOBA_WALL_CLOCK")=="1" ? DateTime.UtcNow : session.Clock.DueUtc;
                Require(session.FinishAsync(finish).GetAwaiter().GetResult(), "complete test round");
            }
            else if (args[0] == "layout") CheckLayout(args.Length == 2 ? args[1] : null);
            else if (args[0] == "motion") CheckMotion(args.Length == 2 ? args[1] : null);
            else return Program.Main(args);
            return 0;
        }
        catch (Exception e) { Console.Error.WriteLine(e); return 1; }
    }

    private static void CheckMail()
    {
        Directory.CreateDirectory(Messages.Inbox);
        Directory.CreateDirectory(Messages.History);
        File.WriteAllText(Path.Combine(Messages.History, "bad.json"),"{");
        Require(!Messages.HasUnread(), "no phantom unread flag");
        File.WriteAllText(Path.Combine(Messages.Inbox, "0000.json"),
            @"{""source"":{""a"":1},""title"":""t"",""text"":"""",""state"":""review""}");
        var msg = new Notice { source="Build", title="OK", text="ready", state="review" };
        Require(Messages.Send(msg), "sender asks for wake");
        Notice item;
        string next = Messages.Next(out item);
        Require(item != null && item.title == "OK" &&
            Directory.GetFiles(Messages.Inbox, "*.invalid").Length == 1, "isolate damaged record");
        Messages.Archive(next);
        var cache = new Dictionary<string,HistoryEntry>();
        Require(Messages.LoadHistory(cache).Single().Unread, "timeout remains unread");
        Messages.MarkAsRead(Path.GetFileNameWithoutExtension(next));
        Require(!Messages.LoadHistory(cache).Single().Unread && !Messages.HasUnread(), "history retained, unread removed");
        Messages.SetQuiet(DateTime.UtcNow.AddHours(1));
        Require(!Messages.Send(msg) && Messages.HasUnread() && Messages.Next(out item) == null, "silent delivery");
        Messages.SetQuiet(DateTime.MinValue);
        Require(Messages.Next(out item) == null && Messages.Recent(3).Count == 1, "no replay on resume");
        for (int i=0; i<24; ++i)
        {
            Messages.Send(msg);
            string path = Messages.Next(out item);
            string id = Path.GetFileNameWithoutExtension(path);
            Parallel.Invoke(
                () => { try { Messages.Archive(path); } catch (FileNotFoundException) { } },
                () => Messages.MarkAsRead(id), () => Messages.MarkAsRead(id));
            var entry = Messages.LoadHistory(cache).Single(e => e.Id == id);
            if (entry.Unread || File.Exists(path)) throw new Exception("archive/read race");
        }
        Require(Messages.LoadHistory(cache).Count == 26, "concurrent read and archive preserve one copy");
    }

    private static void CheckInbox()
    {
        foreach (var folder in new[] { Messages.Inbox, Messages.History, Messages.ReadHistory })
        {
            Require(MessageCenter.IsMessageChange(new FileSystemEventArgs(WatcherChangeTypes.Created,folder,"item.JSON")) &&
                MessageCenter.IsMessageChange(new FileSystemEventArgs(WatcherChangeTypes.Deleted,folder,"item.json")) &&
                !MessageCenter.IsMessageChange(new FileSystemEventArgs(WatcherChangeTypes.Created,folder,"item.tmp")),
                "watch only published messages in " + Path.GetFileName(folder));
        }
        Func<string,string,bool> rename=(from,to)=>MessageCenter.IsMessageChange(
            new RenamedEventArgs(WatcherChangeTypes.Renamed,Messages.Home,to,from));
        Require(rename(@"inbox\n.tmp",@"inbox\n.json") && rename(@"history\n.json",@"read\n.json") &&
            rename(@"READ\n.json",@"superseded\n.bak") && rename(@"superseded\n.bak",@"history\n.json"),
            "watch publication, read and moves in both directions");
        Require(!rename("focus.tmp","focus.json") && !rename(@"inbox\n.tmp","companion.json") &&
            !rename(@"history-old\n.json",@"history\subfolder\n.json") && !rename("room.json","memory.json"),
            "ignore unrelated JSON, sibling folders and nested copies");
        Directory.CreateDirectory(Messages.Inbox);
        Directory.CreateDirectory(Messages.History);
        string old = Path.Combine(Messages.History, "001.json");
        File.WriteAllText(old, @"{""source"":""test"",""title"":""t"",""text"":""stored"",""url"":""https://a\uffff.test/""}");
        var saved = Messages.Read(old);
        Require(saved.text == "stored" && saved.SourceLink() == null && File.Exists(old),
            "legacy invalid IDN loses only the link");
        for (int i=2; i<=6; ++i)
        {
            var item = new Notice { source=i==3 ? "外部" : "Build", title="测试 "+i,
                state=i==4 ? "review" : "failed", text="回归检查" };
            string dir = i%2==0 ? Messages.Inbox : Messages.History;
            File.WriteAllText(Path.Combine(dir, "00"+i+".json"),
                new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(item));
        }
        File.WriteAllText(Path.Combine(Messages.Inbox, "008.json"), "[");
        string locked = Path.Combine(Messages.Inbox, "006.json");
        var cache = new Dictionary<string, HistoryEntry>();
        bool incomplete;
        using (File.Open(locked, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Require(String.Join("/", Messages.Recent(3).Select(x => x.Id)) == "005/004/003",
                    "locked and broken recent files do not hide older mail");
            Require(Messages.LoadHistory(cache, out incomplete).Count == 5 && incomplete, "retry locked search result");
        }
        Require(String.Join("/", Messages.Recent(3).Select(x => x.Id)) == "006/005/004",
            "retry after lock release");
        var all = Messages.LoadHistory(cache, out incomplete);
        Require(!incomplete && all.Count == 6, "stop retrying when unlocked");
        var selected = MessageCenter.Filter(all,"Build",2,MessageQuery.Parse("build 测试 回归",DateTime.Now));
        var ids = selected.Where(x=>x.Unread).Select(x=>x.Id).ToArray();
        Require(new HashSet<string>(ids).SetEquals(new[] {"002","005","006"}), "source, status and search intersect");
        Messages.Send(new Notice { source="Build", title="测试 arrival", text="回归检查", state="failed" });
        Require(MessageCenter.MarkSnapshot(ids).Count == 3, "batch marks only captured IDs");
        all = Messages.LoadHistory(cache);
        var unread = MessageCenter.Filter(all,null,1,MessageQuery.Parse("",DateTime.Now));
        Require(all.Count == 7 && unread.Count == 4 && unread.Any(x=>x.Title=="测试 arrival") &&
            unread.All(x=>!ids.Contains(x.Id)), "new arrivals and out-of-filter entries stay unread");
        Require(MessageCenter.Filter(all,null,3,MessageQuery.Parse("",DateTime.Now)).Count==2,
            "needs attention excludes successful or read tasks");
        Require(MessageCenter.Filter(all,"Build",0,MessageQuery.Parse("\"测试 5\"",DateTime.Now)).Single().Unread == false,
            "read entries remain searchable");
    }

    private static void CheckPriority()
    {
        Directory.CreateDirectory(Messages.Inbox);
        for (int i=0;i<=13;i++)
        {
            var item = new Notice { source="test", title="task", text="",
                state=i==2 ? "waiting" : i==4 || i==13 ? "failed" : "review" };
            File.WriteAllText(Path.Combine(Messages.Inbox,i.ToString("D3")+".json"),
                new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(item));
        }
        Notice n;
        var first = Messages.Next(out n, null, true);
        Require(n.state=="waiting", "priority respects arrival order among actionable tasks");
        Messages.Archive(first);
        var second = Messages.Next(out n, null, true);
        Require(n.state=="failed", "failure can precede a routine completion");
        Require(Path.GetFileName(Messages.Next(out n,null,false))=="000.json", "FIFO when priority is disabled");
        Require(Path.GetFileName(Messages.Next(out n,new HashSet<string> {second},true))=="013.json",
            "skip deferred notifications");
        Messages.Archive(second);
        var source = Path.Combine(Messages.Inbox,"013.json");
        File.Copy(source, Path.Combine(Messages.Inbox,"099.json"));
        File.Copy(Path.Combine(Messages.Inbox,"000.json"),Path.Combine(Messages.Inbox,"012b.json"));
        Require(Path.GetFileName(Messages.Next(out n,null,true))=="000.json","bound priority lookahead");
    }

    private static void CheckInteraction()
    {
        var drag = new DragMotion();
        Require(!drag.Track(new Vector(2,2)), "ordinary click tolerance");
        Require(drag.Track(new Vector(0,6)) && drag.Direction==0, "vertical motion stays neutral");
        for (int i=1;i<=20;i++) drag.Track(new Vector(i*.25,6));
        Require(drag.Direction==1,"subpixel movement accumulates");
        drag.Track(new Vector(4,6));
        Require(drag.Direction==1,"ignore small direction jitter");
        for (int i=16;i>=0;i--) drag.Track(new Vector(i*.25,6));
        Require(drag.Direction==-1,"slow reversal turns left");
        drag.Reset();
        Require(!drag.Moving && drag.Direction==0, "no carry-over on next press");
        var screen = new Rect(-1600,-180,1600,900);
        var preferences=PetOptions.Load();
        Require(preferences.Percent==125 && preferences.Automatic && preferences.Prioritize,"larger default");
        var start=new Rect(-900,200,100,108);
        foreach(int percent in PetOptions.Sizes)
        {
            var next=PetLayout.Resize(screen,start,percent);
            Require(next.Bottom==start.Bottom && next.Left+next.Width/2==start.Left+start.Width/2 &&
                next.Width==percent && next.Height==108.0*percent/100,"preserve foot anchor at "+percent+"%");
            preferences.Percent=percent; preferences.Automatic=false; preferences.Prioritize=false;
            preferences.Save();
            var saved=PetOptions.Load();
            if (saved.Percent!=percent || saved.Automatic || saved.Prioritize) throw new Exception("settings lost");
        }
        File.WriteAllText(Path.Combine(Profile.Home,"preferences.txt"),"size=-20");
        Require(PetOptions.Load().Percent==125,"invalid size falls back safely");
        var corner = PetLayout.Fit(screen,100,108,50,800);
        Require(corner == new Point(-100,612), "pet stays inside negative-coordinate monitor");
        foreach (var p in new[] { new Point(-1600,-180), corner })
        {
            var pet = new Rect(p,new Size(100,108));
            var bubble = new Rect(PetLayout.Bubble(screen,pet,250,195),new Size(250,195));
            Require(screen.Contains(bubble) && !bubble.IntersectsWith(pet),"bubble fits at screen corner");
        }
    }

    internal static RenderTargetBitmap Render(FrameworkElement view, int w, int h, string output, string name)
    {
        view.Measure(new Size(w,h));
        view.Arrange(new Rect(0,0,w,h));
        view.UpdateLayout();
        var bmp = new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
        bmp.Render(view);
        if (output != null)
        {
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(bmp));
            using (var f=File.Create(Path.Combine(output,name+".png"))) png.Save(f);
        }
        return bmp;
    }

    private static void CheckLayout(string output)
    {
        foreach (int n in new[] {46,120})
        {
            Grid root = PanelTheme.Load();
            PanelTheme.Select(root, PanelPage.Messages);
            Grid g = (Grid)((Border)root.FindName("MessageHost")).Child;
            var back=(Button)g.FindName("BackToSource");
            var body=(TextBox)g.FindName("Body");
            var reading=(ScrollViewer)g.FindName("Reading");
            var sources=(ComboBox)g.FindName("Sources");
            sources.Items.Add("全部来源"); sources.SelectedIndex=0;
            var results=(ListBox)g.FindName("Results");
            var noon = new DateTime(2026,12,28,12,0,0,DateTimeKind.Local).ToUniversalTime();
            Func<string,string,string,int,bool,HistoryEntry> sample = (source,state,title,minute,unread) =>
                new HistoryEntry { Notice = new Notice { source=source, state=state, title=title },
                    ReceivedUtc=noon.AddMinutes(minute), Unread=unread };
            results.ItemsSource = new[] {
                sample("GitHub","failed","Windows 构建需要检查",12,false),
                sample("项目提醒","waiting","确认本周演示时间",5,true),
                sample("小巴","review","专注结束 · 写实验报告",-12,false),
                sample("项目脚本","running","正在打包 Windows 安装文件",-21,false),
                sample("Codex","review","消息搜索支持组合筛选",-30,false) };
            results.SelectedIndex=0;
            ((TextBlock)g.FindName("Count")).Text="全部未读 1  ·  显示 5/5 条";
            ((Button)g.FindName("MarkAll")).IsEnabled=true;
            ((TextBlock)g.FindName("Metadata")).Text="GitHub  ·  失败  ·  2026-12-28 12:12";
            ((TextBlock)g.FindName("Headline")).Text=String.Concat(Enumerable.Repeat("自动构建测试记录",16)).Substring(0,n);
            body.Text="任务中止，请查看日志。"+new string('文',1400);
            back.Visibility=Visibility.Visible;
            Render(root,474,300,output,"layout-"+n);
            double y=back.TranslatePoint(new Point(),root).Y;
            Require(body.ActualHeight>0 && body.TranslatePoint(new Point(),reading).Y < reading.ViewportHeight &&
                reading.ViewportHeight>40 && reading.ScrollableHeight>0 &&
                y > 0 && y+back.ActualHeight<=300, "scrollable body and fixed link at "+n);
            reading.ScrollToBottom();
            Render(root,474,300,output,"scroll-"+n);
            Require(reading.VerticalOffset>0 && Math.Abs(y-back.TranslatePoint(new Point(),root).Y)<.1,
                "fixed link while scrolling at "+n);
            if (n==46)
            {
                ((TextBlock)g.FindName("Headline")).Text="Windows 构建需要检查";
                ((TextBlock)g.FindName("Destination")).Text="打开 github.com";
                body.Text="Windows 构建未通过。请检查最近一次提交中的动画目录。\n\n自动测试记录已保存，可返回项目查看详细日志。";
                reading.ScrollToTop();
                Render(root,620,670,output,"center");
            }
        }
    }

    internal static int CardHeight(FrameworkElement view,int width)
    {
        view.Measure(new Size(width,double.PositiveInfinity));
        return (int)Math.Ceiling(view.DesiredSize.Height);
    }

    private static void CheckQuick(string output)
    {
        var options=new PetOptions();
        var idle=Animation.Load()["idle"].Frames[0];
        string chosen="";
        var quick=new QuickPanel(options,idle,2,s=>chosen=s);
        var root=(Grid)quick.Content;
        Action<string> click = name => ((Button)root.FindName(name)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        int width=(int)QuickPanel.PanelWidth;
        Action<string> shot= name=>{
            int h=CardHeight(root,width);
            Render(root,width,h,output,name);
            Require(h<418 && h>210,"compact menu "+name+" "+h);
        };
        quick.Refresh("悠闲",true,DateTime.MinValue);
        shot("quick-menu");
        foreach(var key in new[]{"Tools","Shortcuts"})
        {
            var grid=(System.Windows.Controls.Primitives.UniformGrid)root.FindName(key);
            foreach(Button button in grid.Children)
            {
                Require(button.ActualHeight>=44 && button.ActualWidth>=48,"touchable "+button.Tag);
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Require(chosen==(string)button.Tag,"trigger "+chosen);
            }
        }
        click("More"); shot("quick-actions");
        var all=(System.Windows.Controls.Primitives.UniformGrid)root.FindName("Activities");
        Require(all.Children.Count==Program.Actions.Count,"every action remains accessible");
        foreach(Button action in all.Children)
        {
            action.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Require(chosen==(string)action.Tag && Program.Actions.ContainsKey(chosen),"action "+chosen);
        }
        click("Back"); click("Options"); shot("quick-settings");
        Require(((StackPanel)root.FindName("Preferences")).Visibility==Visibility.Visible,"preferences page");
        click("Back"); click("Quiet"); Require(chosen=="quiet","quiet from first page");
        options.Percent=200;
        quick.Refresh("专注 120:00",false,DateTime.UtcNow.AddHours(1));
        shot("quick-quiet");
        Require(!((Button)root.FindName("Bigger")).IsEnabled,"disable upper size boundary");
        options.Percent=100;
        quick.Refresh("开心",false,DateTime.MinValue);
        Require(!((Button)root.FindName("Smaller")).IsEnabled,"disable lower size boundary");
        click("Size"); Require(chosen=="resetSize","one-click reset");
        foreach(Rect screen in new[]{new Rect(0,0,1280,720),new Rect(-1920,-360,1920,1080),new Rect(60,0,760,1024)})
        foreach(double x in new[]{screen.Left,screen.Right-125,screen.Left+(screen.Width-125)/2})
        foreach(double y in new[]{screen.Top,screen.Bottom-135,screen.Top+(screen.Height-135)/2})
        {
            var pet=new Rect(x,y,125,135);
            var point=PetLayout.Beside(screen,pet,width,349);
            var bounds=new Rect(point,new Size(width,349));
            var overlap=Rect.Intersect(pet,bounds);
            if(!screen.Contains(bounds) || overlap.Width>0 && overlap.Height>0)
                throw new InvalidOperationException("menu placement "+bounds+" pet "+pet);
        }
        if(output!=null)
        {
            options.Percent=150;
            quick.Refresh("悠闲",true,DateTime.MinValue);
            quick.Content=null;
            var scene=new Canvas {Background=new SolidColorBrush(Color.FromRgb(24,24,27))};
            var box=new Grid {Width=100,Height=108};
            var picture=new Image {Source=idle,RenderTransform=new MatrixTransform(Animation.Rest)};
            RenderOptions.SetBitmapScalingMode(picture,BitmapScalingMode.HighQuality);
            box.Children.Add(picture);
            var tile=new Grid {Width=150,Height=162};
            tile.Children.Add(new Viewbox {Child=box});
            var envelope=RecentBubble.ActionButton("",delegate{});
            envelope.Background=new SolidColorBrush(Color.FromRgb(56,89,217));
            envelope.Content=QuickPanel.Icon("mail",Brushes.White,16);
            envelope.HorizontalAlignment=HorizontalAlignment.Right; envelope.VerticalAlignment=VerticalAlignment.Top;
            envelope.Width=27; envelope.Height=25; envelope.Padding=new Thickness(0);
            tile.Children.Add(envelope); scene.Children.Add(tile);
            int h=CardHeight(root,width);
            var actor=new Rect(14,(h+24-162)/2,150,162);
            var pos=PetLayout.Beside(new Rect(0,0,496,h+24),actor,width,h);
            Canvas.SetLeft(tile,actor.Left); Canvas.SetTop(tile,actor.Top);
            Canvas.SetLeft(root,pos.X); Canvas.SetTop(root,pos.Y);
            root.Width=width; scene.Children.Add(root);
            Render(scene,496,h+24,output,"quick-desktop");
        }
        quick.Close();
        // Exercise WPF's actual popup lifetime without activating a desktop window or using the live profile.
        bool closed=false;
        var popup=new QuickPanel(options,idle,0,s=>chosen=s) {
            ShowActivated=false, Opacity=0, Topmost=false, Left=0, Top=0
        };
        popup.Closed += delegate { closed=true; };
        var surface=(Grid)popup.Content;
        popup.Show();
        popup.UpdateLayout();
        Require(popup.ActualHeight>250 && popup.ActualHeight<400,"quick window measures after opening");
        ((Button)surface.FindName("Options")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        ((Button)((StackPanel)surface.FindName("Flags")).Children[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Require(chosen=="auto" && !closed,"changing an option keeps the menu open");
        ((Button)surface.FindName("Back")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        ((Button)surface.FindName("Bigger")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Require(chosen=="bigger" && !closed,"resize without reopening");
        ((Button)((System.Windows.Controls.Primitives.UniformGrid)surface.FindName("Tools")).Children[1])
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Require(closed && chosen=="messages","dismiss the menu before opening a new panel");
        var entries=new[]{"构建未通过","实验报告已整理好","需要确认下一步","上周的记录"}.Select((title,i)=>
            new HistoryEntry{Id=i.ToString(), ReceivedUtc=DateTime.UtcNow.AddMinutes(-2-7*i),
                Notice=new Notice {title=title,source=new[]{"GitHub","Codex","小巴","GitHub"}[i],
                    text="任务已结束，请查看运行日志。",state=new[]{"failed","review","waiting","review"}[i]}}).ToList();
        foreach (var count in new[]{0,1,4})
        {
            var view=RecentBubble.Preview(entries.Take(count));
            int h=CardHeight(view,(int)RecentBubble.CardWidth);
            Render(view,(int)RecentBubble.CardWidth,h,output,"recent-"+count);
            Require(h>60 && h<440,"compact unread "+count+" "+h);
        }
        var example=entries[1].Notice;
        example.threadId="11111111-1111-1111-1111-111111111111";
        example.text="测试结果和修改记录已整理好，可以回到原对话查看。";
        var notice=RecentBubble.NoticeCard(example,false,delegate{},delegate{},delegate{});
        int w=(int)RecentBubble.CardWidth;
        Render(notice,w,CardHeight(notice,w),output,"notice");
        example.text=new string('长',1500);
        var longCard=RecentBubble.NoticeCard(example,false,delegate{},delegate{},delegate{});
        Require(CardHeight(longCard,w)<425,"long notification scrolls without covering screen");
    }

    // Pump the same dispatcher used by the reader's typing debounce and async file reloads.
    internal static void WaitForView(Func<bool> ready, string label)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(20) };
        var start = System.Diagnostics.Stopwatch.StartNew();
        timer.Tick += delegate { if (ready() || start.ElapsedMilliseconds > 7000) frame.Continue = false; };
        timer.Start();
        try { Dispatcher.PushFrame(frame); }
        finally { timer.Stop(); }
        Require(ready(), label);
    }

    private static void CheckNavigation(string output)
    {
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        Directory.CreateDirectory(Messages.History);
        Directory.CreateDirectory(Messages.Inbox);
        File.WriteAllText(Path.Combine(Messages.History, "001.json"),
            @"{""source"":""Build"",""state"":""failed"",""title"":""测试失败"",""text"":""检查编译日志""}");
        File.WriteAllText(Path.Combine(Messages.History, "002.json"),
            @"{""source"":""Codex"",""state"":""review"",""title"":""测试通过"",""text"":""完成""}");
        int reads = 0;
        var state = new Companion();
        var panel = new CompanionWindow(state, Animation.Load()["idle"].Frames[0], a=>{}, id=>reads++, ids=>{});
        var desk = (Grid)panel.Content;
        var grid = (Grid)((Border)desk.FindName("MessageHost")).Child;
        Action<Button> press = button=>button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Action<string> click = name=>press((Button)desk.FindName(name));
        Action<string> inbox = name=>press((Button)grid.FindName(name));
        var input = (TextBox)desk.FindName("Input");
        var editor = (TextBox)desk.FindName("NewFact");
        var query = (TextBox)grid.FindName("Query");
        var source = (ComboBox)grid.FindName("Sources");
        var mode = (ComboBox)grid.FindName("Mode");
        var results = (ListBox)grid.FindName("Results");
        var heading = (TextBlock)grid.FindName("Headline");
        Render(desk,474,400,output,"navigation-small");
        var header = desk.FindName("Navigation");
        var width = panel.Width;
        var height = panel.Height;
        Action<string> visible = name => {
            var displayed = new[] {"HomeView","MessageHost","MindView"}
                .Where(n=>((FrameworkElement)desk.FindName(n)).Visibility==Visibility.Visible).ToArray();
            Require(displayed.SequenceEqual(new[]{name}) && desk.FindName("Navigation")==header &&
                Window.GetWindow(query)==panel && Window.GetWindow(input)==panel && Window.GetWindow(editor)==panel &&
                panel.Width==width && panel.Height==height, "one stationary window and one selected page " + name);
        };
        visible("HomeView");
        foreach (string name in new[] { "BackHome", "MessagesTab", "Mind" })
        {
            var link = (Button)desk.FindName(name);
            Require(link.ActualWidth>=100 && link.ActualHeight>=32 && grid.FindName(name)==null,
                "shared keyboard-accessible navigation " + name);
        }
        input.Text="专注25分钟";
        click("Standard");
        Require(input.Text=="专注25分钟" && state.Clock.Active, "preset cannot consume a matching draft");
        click("End"); input.Clear();
        click("Help");
        Render(desk,366,600,output,"examples");
        var examples = (System.Windows.Controls.Primitives.UniformGrid)desk.FindName("Examples");
        press((Button)examples.Children[0]);
        Require(input.Text.Contains("提醒") && !state.Items.Any() && panel.HasDraft, "example fills a draft only");
        click("Mind"); editor.Text="保留的记忆草稿";
        click("BackHome"); input.Clear();
        Require(panel.HasDraft, "hidden memory draft participates in close confirmation");
        click("MessagesTab"); visible("MessageHost");
        WaitForView(()=>results.Items.Count==2 && source.Items.Count==3 && results.IsEnabled, "async inbox navigation");
        source.SelectedItem="Build"; mode.SelectedIndex=2; query.Text="日志";
        Require(!results.IsEnabled, "stale results disabled while typing");
        WaitForView(()=>results.IsEnabled && results.Items.Count==1, "source, keyword and status in reader");
        Require(reads==0, "navigation and filtering do not mark messages");
        results.SelectedIndex=0;
        click("Mind"); visible("MindView");
        Require(editor.Text=="保留的记忆草稿" && ((ScrollViewer)desk.FindName("MindView")).Visibility==Visibility.Visible,
            "reader switches to memory without overwriting text");
        click("MessagesTab");
        Require(query.Text=="日志" && (string)source.SelectedItem=="Build" && mode.SelectedIndex==2 &&
            heading.Text=="测试失败" && reads==1, "reader resumes filters and detail without a second read");
        inbox("ToMemo"); visible("HomeView");
        Require(input.Text=="待办 测试失败" && !state.Items.Any(), "draft from reader remains editable");
        click("MessagesTab");
        inbox("ClearQuery");
        Require(query.Text=="" && source.SelectedIndex>0 && mode.SelectedIndex==2, "clear keyword keeps filters");
        query.Text="没有这个结果";
        WaitForView(()=>results.IsEnabled && results.Items.Count==0, "no-match state");
        Render(desk,474,300,output,"center-empty");
        var showAll = (Button)grid.FindName("ShowAll");
        Require(showAll.Visibility==Visibility.Visible && showAll.TranslatePoint(new Point(),desk).Y+showAll.ActualHeight<300,
            "reset reachable at minimum size");
        inbox("ShowAll");
        WaitForView(()=>results.IsEnabled && results.Items.Count==2, "restore messages in one click");
        Require(query.Text=="" && source.SelectedIndex==0 && mode.SelectedIndex==0, "full reset clears three filters");
        click("BackHome"); click("Priority");
        Require(mode.SelectedIndex==3, "explicit attention request replaces previous view");
        panel.OpenMessages(id:"002");
        click("Mind"); click("MessagesTab");
        WaitForView(()=>results.IsEnabled && results.Items.Count==2, "reload after cancelled jump");
        Require(reads==1 && heading.Text=="", "rapid tab change cancels pending mark-read");
        panel.OpenMessages(id:"002");
        WaitForView(()=>heading.Text=="测试通过" && reads==2, "open requested message in the same window");
        click("Mind"); click("MessagesTab"); visible("MessageHost");
        Require(input.Text=="待办 测试失败" && editor.Text=="保留的记忆草稿","both drafts survive round trip");
        input.Clear(); editor.Clear();
        Require(!panel.HasDraft,"empty editors do not block exit");
        panel.Close();
    }

    private static string TriageNotice(int daysAgo, string source, string title, string state, bool read)
    {
        var time = daysAgo == 0 ? DateTime.UtcNow : DateTime.Today.AddDays(-daysAgo).ToUniversalTime();
        var token = Guid.NewGuid();
        var id = Messages.NoticeKey(time.Ticks, token);
        Messages.SaveNotice(new Notice { source=source, title=title, state=state, text="" }, time, token, daysAgo>0);
        if (read) Messages.MarkAsRead(id);
        return id;
    }

    private static void CheckTriage(string output)
    {
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        string recent = TriageNotice(6,"小巴","专注结束","review",true);
        string older = TriageNotice(7,"构建","归档报告","review",true);
        string failed = TriageNotice(8,"构建","检查编译日志","failed",true);
        string waiting = TriageNotice(9,"项目提醒","确认演示时间","waiting",true);
        string archived = TriageNotice(10,"构建","安装包已生成","review",false);
        string queued = TriageNotice(0,"Codex","检查完成","review",false);
        int opened = 0;
        var batches = new List<HashSet<string>>();
        var panel = new CompanionWindow(new Companion(), Animation.Load()["idle"].Frames[0],
            a=>{}, id=>opened++, ids=>batches.Add(new HashSet<string>(ids)));
        var desk = (Grid)panel.Content;
        var grid = (Grid)((Border)desk.FindName("MessageHost")).Child;
        var query = (TextBox)grid.FindName("Query");
        var source = (ComboBox)grid.FindName("Sources");
        var mode = (ComboBox)grid.FindName("Mode");
        var results = (ListBox)grid.FindName("Results");
        var count = (TextBlock)grid.FindName("Count");
        var all = (Button)grid.FindName("MarkAll");
        var filtered = (Button)grid.FindName("MarkResults");
        var undo = (Button)grid.FindName("UndoRead");
        Action<Button> click = button => {
            Require(button.IsEnabled && button.Visibility==Visibility.Visible, "available action " + button.Name);
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        };
        Func<IEnumerable<HistoryEntry>> rows = ()=>results.Items.Cast<HistoryEntry>();
        Func<HashSet<string>> unread = ()=>new HashSet<string>(Messages.LoadHistory(new Dictionary<string,HistoryEntry>())
            .Where(e=>e.Unread).Select(e=>e.Id));

        panel.OpenMessages();
        WaitForView(()=>results.IsEnabled && results.Items.Count==5, "recent reader loaded");
        Require(mode.SelectedIndex==0 && !filtered.IsEnabled && !undo.IsEnabled &&
            new HashSet<string>(rows().Select(e=>e.Id)).SetEquals(new[]{recent,failed,waiting,archived,queued}),
            "seven local dates include older unread, failed and waiting messages");
        click((Button)grid.FindName("ShowAll"));
        WaitForView(()=>results.IsEnabled && mode.SelectedIndex==4 && results.Items.Count==6 &&
            rows().Any(e=>e.Id==older), "all history includes older read messages");
        click((Button)grid.FindName("ResetFilters"));
        query.Text="归档报告";
        WaitForView(()=>results.IsEnabled && mode.SelectedIndex==0 && results.Items.Count==1 &&
            rows().Single().Id==older, "search reaches older read messages from recent mode");

        query.Clear();
        source.SelectedItem="构建";
        WaitForView(()=>results.IsEnabled && filtered.IsEnabled && results.Items.Count==3,
            "source filter includes older matches");
        click(filtered);
        WaitForView(()=>undo.IsEnabled && all.IsEnabled && !filtered.IsEnabled && rows().All(e=>!e.Unread),
            "filtered batch leaves other sources actionable");
        Require(batches.Count==1 && batches[0].SetEquals(new[]{archived}) && unread().SetEquals(new[]{queued}),
            "filtered read skips previous reads and other sources");
        source.SelectedItem="Codex";
        WaitForView(()=>filtered.IsEnabled && undo.IsEnabled && all.IsEnabled, "undo survives source changes");
        Render(desk,474,300,output,"center-triage-small");
        foreach (var action in new[] {undo,filtered,all})
        {
            var p = action.TranslatePoint(new Point(),desk);
            Require(action.ActualWidth>0 && action.ActualHeight>=30 && p.X>=0 && p.X+action.ActualWidth<=474 &&
                p.Y>=0 && p.Y+action.ActualHeight<=300, "batch action fits narrow reader " + action.Name);
        }
        click(undo);
        WaitForView(()=>all.IsEnabled && undo.Visibility==Visibility.Collapsed && batches.Count==2,
            "filtered undo completes once");
        Require(batches[1].Count==0 && unread().SetEquals(new[]{archived,queued}),
            "filtered undo restores only the changed message");

        query.Text="没有匹配项";
        WaitForView(()=>results.IsEnabled && results.Items.Count==0 && all.IsEnabled, "global read works with zero matches");
        Require(!filtered.IsEnabled && count.Text.Contains("全部未读 2") && count.Text.Contains("当前未读 0"),
            "zero matches distinguish global and filtered unread counts");
        click(all);
        string arrival = TriageNotice(0,"Codex","新的检查报告","review",false);
        WaitForView(()=>undo.IsEnabled && all.IsEnabled && count.Text.Contains("全部未读 1"),
            "post-click arrival stays unread");
        Require(batches.Count==3 && batches[2].SetEquals(new[]{archived,queued}) && unread().SetEquals(new[]{arrival}),
            "global batch captures all loaded unread IDs across sources");
        Render(desk,474,300,output,"center-triage-undo");
        click(undo);
        WaitForView(()=>all.IsEnabled && !undo.IsEnabled && count.Text.Contains("全部未读 3"), "global undo refreshes counts");
        Require(opened==0 && batches.Count==4 && batches[3].Count==0 &&
            unread().SetEquals(new[]{archived,queued,arrival}), "undo leaves old reads intact without opening messages");
        Require(Directory.GetFiles(Messages.Inbox,"*.json").Select(Path.GetFileNameWithoutExtension)
            .SequenceEqual(new[]{arrival}), "only the new arrival is queued for a bubble");
        panel.Close();
    }

    private static void CheckRevisit(string output, bool english)
    {
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        if (english) PanelTheme.SetStyle(new Grid(),true,true);
        var token = Guid.NewGuid();
        var time = DateTime.UtcNow;
        var id = Messages.NoticeKey(time.Ticks,token);
        var title = english ? "Desktop build failed" : "桌面构建未通过";
        Messages.SaveNotice(new Notice { source="GitHub", title=title, state="failed",
            text=english ? "Check the animation timeline and retry the Windows build." :
                "请核对动画时间轴，再重新运行 Windows 构建。", url="https://github.com/cwrt310/xiaoba-desktop-pet" },
            time,token,false);
        var other=TriageNotice(0,"Codex",english ? "Review finished" : "代码审查已完成","review",false);
        var old=TriageNotice(10,"Build",english ? "Archive test" : "归档测试","failed",true);
        TriageNotice(11,"Build","Release","review",true);
        int opened=0;
        var updates=new List<string[]>();
        var panel=new CompanionWindow(new Companion(),Animation.Load()["idle"].Frames[0],a=>{},
            key=>{ opened++; Messages.MarkAsRead(key); },ids=>updates.Add(ids.ToArray()));
        var root=(Grid)panel.Content;
        var grid=(Grid)((Border)root.FindName("MessageHost")).Child;
        var results=(ListBox)grid.FindName("Results");
        var query=(TextBox)grid.FindName("Query");
        var mode=(ComboBox)grid.FindName("Mode");
        var source=(ComboBox)grid.FindName("Sources");
        var toggle=(Button)grid.FindName("ToggleRead");
        var undo=(Button)grid.FindName("UndoRead");
        var widen=(Button)grid.FindName("ShowAll");
        var heading=(TextBlock)grid.FindName("Headline");
        var reading=(ScrollViewer)grid.FindName("Reading");
        var meta=(TextBlock)grid.FindName("Metadata");
        var desired=english ? "Mark unread" : "标为未读";
        var restored=english ? "Mark read" : "标为已读";
        string suffix=english ? "-en" : "";
        Action<string> click=name=>{
            var b=(Button)grid.FindName(name);
            Require(b.IsEnabled && b.Visibility==Visibility.Visible,"available "+name);
            b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        };
        Func<string,bool> contains=key=>results.Items.Cast<HistoryEntry>().Any(x=>x.Id==key);
        Func<string,bool> at=caption=>toggle.IsEnabled && (string)toggle.Content==caption;
        Action checkFit=()=>{
            Render(root,474,300,output,"revisit-small"+suffix);
            var body=(TextBox)grid.FindName("Body");
            var back=(Button)grid.FindName("BackToSource");
            var before=body.Text;
            heading.Text=new string(english ? 'W' : '图',120);
            body.Text=new string(english ? 'W' : '文',1400);
            Render(root,474,300,null,"");
            var p=toggle.TranslatePoint(new Point(),root);
            Require(meta.ActualWidth>30 && meta.TranslatePoint(new Point(),root).X+meta.ActualWidth<=p.X &&
                p.X+toggle.ActualWidth<=474 && toggle.ActualHeight>=20 && reading.ViewportHeight>40 &&
                body.TranslatePoint(new Point(),reading).Y<reading.ViewportHeight,
                "metadata, read action and first line fit compact inbox");
            var bottom=back.TranslatePoint(new Point(),root);
            reading.ScrollToBottom();
            Render(root,474,300,null,"");
            Require(reading.VerticalOffset>0 && p==toggle.TranslatePoint(new Point(),root) &&
                bottom==back.TranslatePoint(new Point(),root) && bottom.Y+back.ActualHeight<=300,
                "long messages keep source and single read action reachable");
            heading.Text=title;
            body.Text=before;
            reading.ScrollToTop();
        };
        panel.OpenMessages();
        WaitForView(()=>results.IsEnabled && contains(id),"inbox snapshot");
        Render(root,620,540,output,"inbox-overview"+suffix);
        click("FocusPriority");
        WaitForView(()=>results.IsEnabled && results.Items.Count==1 && contains(id),"only unread priority");
        results.SelectedIndex=0;
        Require(!toggle.IsEnabled && opened==1,"no stale toggle during automatic read");
        WaitForView(()=>at(desired) && results.Items.Count==0 && heading.Text==title,"read detail stays open");
        click("ToggleRead");
        WaitForView(()=>at(restored) && contains(id),"restored message stays selected");
        Require(TodayBrief.Read(DateTime.UtcNow).Failed==1 && opened==1 && updates.Single().Length==0 &&
            File.Exists(Path.Combine(Messages.History,id+".json")) && !File.Exists(Path.Combine(Messages.Inbox,id+".json")),
            "restore refreshes counts without a second alert or auto-read");
        ((Button)root.FindName("BackHome")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        panel.OpenMessages();
        WaitForView(()=>at(restored) && opened==1 && results.SelectedIndex==0,"returning does not auto-read again");
        checkFit();
        click("ResetFilters");
        WaitForView(()=>results.IsEnabled && results.Items.Count==3,"two unread and one past failure");
        click("MarkAll");
        WaitForView(()=>undo.IsEnabled && results.IsEnabled,"batch read complete");
        results.SelectedItem=results.Items.Cast<HistoryEntry>().Single(x=>x.Id==id);
        WaitForView(()=>at(desired),"batch row can be restored");
        checkFit();
        Render(root,640,530,output,"inbox-detail"+suffix);
        click("ToggleRead");
        WaitForView(()=>at(restored) && undo.IsEnabled,"single restore preserves unrelated undo");
        click("ToggleRead");
        WaitForView(()=>at(desired) && undo.IsEnabled,"manual re-read");
        click("UndoRead");
        WaitForView(()=>results.IsEnabled && !undo.IsEnabled && results.Items.Cast<HistoryEntry>()
            .Where(e=>e.Unread).Select(e=>e.Id).SequenceEqual(new[]{other}),"undo excludes explicitly revisited ID");
        mode.SelectedIndex=3;
        source.SelectedItem="GitHub";
        string term=english ? "Archive" : "归档";
        query.Text=term;
        WaitForView(()=>results.IsEnabled && results.Items.Count==0 && widen.IsEnabled &&
            (string)widen.Content==(english ? "Search all history" : "在全部历史中搜索"),"hidden archive match offered");
        Render(root,474,300,output,"inbox-widen"+suffix);
        Require(widen.TranslatePoint(new Point(),root).Y+widen.ActualHeight<=300,"widen fits compact window");
        click("ShowAll");
        WaitForView(()=>results.IsEnabled && mode.SelectedIndex==4 && source.SelectedIndex==0 &&
            query.Text==term && contains(old),"widen preserves terms and removes restrictions");
        results.SelectedIndex=0;
        click("ToggleRead");
        WaitForView(()=>at(restored),"restore archived message");
        var today=TodayBrief.Read(DateTime.UtcNow);
        Require(today.OlderAttention==1 && today.Failed==0 && today.Items.Count==0,"old failure counted separately");
        mode.SelectedIndex=3;
        WaitForView(()=>results.IsEnabled && contains(old) && opened==1,"old failure back in priority");
        query.Text="no-such-report";
        WaitForView(()=>results.IsEnabled && results.Items.Count==0 && widen.IsEnabled,"genuine miss");
        click("ShowAll");
        Require(query.Text.Length==0 && source.SelectedIndex==0 && mode.SelectedIndex==0,"a true miss resets to recent");
        WaitForView(()=>results.IsEnabled && contains(old),"restored priority in recent view");
        click("MarkAll");
        WaitForView(()=>undo.IsEnabled && results.IsEnabled,"second batch can be undone");
        var fresh=TriageNotice(0,"Build","New build","failed",false);
        panel.OpenMessages(id:fresh);
        WaitForView(()=>opened==2,"targeted entry automatically marked");
        var markAll=(Button)grid.FindName("MarkAll");
        Require(!markAll.IsEnabled,"targeted automatic read never re-enables a stale batch");
        WaitForView(()=>undo.IsEnabled && at(desired),"batch undo survives targeted read");
        click("UndoRead");
        WaitForView(()=>results.IsEnabled && !undo.IsEnabled && new HashSet<string>(results.Items.Cast<HistoryEntry>()
            .Where(e=>e.Unread).Select(e=>e.Id)).SetEquals(new[]{old,other}),
            "undo excludes the newly opened notification");
        panel.Close();
    }

    private static void CheckSingleWindow()
    {
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        Directory.CreateDirectory(Messages.Inbox);
        Directory.CreateDirectory(Messages.History);
        File.WriteAllText(Path.Combine(Messages.History,"001.json"),
            @"{""source"":""Build"",""state"":""review"",""title"":""长消息"",""text"":""" + new string('长',1500) + "\"}");
        var panel = new CompanionWindow(new Companion(), Animation.Load()["idle"].Frames[0],
            a=>{}, id=>Messages.MarkAsRead(id), ids=>{}) {
            ShowActivated=false, ShowInTaskbar=false, Opacity=0, WindowStartupLocation=WindowStartupLocation.Manual,
            Left=0, Top=0, Width=620, Height=480
        };
        var root = (Grid)panel.Content;
        var grid = (Grid)((Border)root.FindName("MessageHost")).Child;
        var list = (ListBox)grid.FindName("Results");
        var reading = (ScrollViewer)grid.FindName("Reading");
        var title = (TextBlock)grid.FindName("Headline");
        var handle = new System.Windows.Interop.WindowInteropHelper(panel);
        panel.Show(); panel.UpdateLayout();
        var hwnd = handle.Handle;
        var bounds = panel.RestoreBounds;
        Action<string> navigate = name => {
            ((Button)root.FindName(name)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            panel.UpdateLayout();
            Require(hwnd!=IntPtr.Zero && hwnd==handle.Handle && app.Windows.Count==1 &&
                panel.RestoreBounds==bounds && panel.IsVisible, "same native handle and bounds " + name);
        };
        navigate("MessagesTab");
        WaitForView(()=>list.Items.Count==1 && list.IsEnabled,"live message page loaded");
        list.SelectedIndex=0;
        WaitForView(()=>reading.ScrollableHeight>250 && !((HistoryEntry)list.Items[0]).Unread,"read long message");
        reading.ScrollToVerticalOffset(180);
        WaitForView(()=>reading.VerticalOffset>170,"long article scrolled");
        double offset = reading.VerticalOffset;
        navigate("BackHome"); navigate("Mind");
        navigate("RoomTab");
        ((Button)root.FindName("RoomFloat")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        panel.UpdateLayout();
        Require(panel.Topmost && panel.ActualWidth<=365 && panel.ActualHeight<=220 &&
            app.Windows.Count==1 && hwnd==handle.Handle,"floating room uses same native window");
        var mini=(Viewbox)root.FindName("RoomFrame");
        Require(mini.ActualHeight>=174 && mini.TranslatePoint(new Point(0,mini.ActualHeight),root).Y<=root.ActualHeight,
            "floating room is fully visible");
        navigate("BackHome");
        Require(!panel.Topmost && panel.WindowStyle==WindowStyle.SingleBorderWindow,"tab restores normal panel");
        File.WriteAllText(Path.Combine(Messages.History,"002.json"),
            @"{""source"":""Build"",""state"":""waiting"",""title"":""稍后查看"",""text"":""新消息""}");
        navigate("MessagesTab");
        WaitForView(()=>list.Items.Count==2 && list.IsEnabled,"arrival on another tab is loaded on return");
        Require(title.Text=="长消息" && Math.Abs(reading.VerticalOffset-offset)<2 &&
            list.Items.Cast<HistoryEntry>().Single(x=>x.Id=="002").Unread,"reading offset and new unread preserved");
        panel.Close();
        Require(app.Windows.Count==0,"close releases the only panel");
    }

    private static void CheckRoom(string output)
    {
        Require(Profile.Home==Environment.GetEnvironmentVariable("XIAOBA_TEST_PROFILE") &&
            !Directory.EnumerateFileSystemEntries(Profile.Home).Any(),"isolated room profile");
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        var log=new RoomJournal();
        var today=DateTime.Today;
        Require(log.Visit(today.AddDays(-7),25,1,false,"pat") && log.Visit(today.AddDays(-4),0,1,true,"tea") &&
            log.Visit(today.AddDays(-2),50,2,true,"pat") && log.Visit(today.AddDays(-1),15,3,false,"tea"),"demo diary");
        var book=new LakeBook();
        foreach (int id in new[]{1,2,4}) Require(book.Record(id,17),"room collection");
        var sprites=Animation.Load();
        var panel=new CompanionWindow(new Companion(),sprites["idle"].Frames[0],a=>{},id=>{},ids=>{},lakeMotions:sprites);
        var root=(Grid)panel.Content;
        Action<string> click=name=>((Button)root.FindName(name)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        click("RoomTab");
        var room=(RoomScene)((Viewbox)root.FindName("RoomFrame")).Child;
        Require(panel.Title.Contains("小屋") && room.Hit(new Point(292,164))=="pat" &&
            room.Hit(new Point(220,146))=="tea" && room.Hit(new Point(101,135))=="study" &&
            room.Hit(new Point(481,190))=="nap" && room.Hit(new Point(500,100))=="garden","room hotspots");
        click("RoomTea"); click("RoomPat"); click("RoomPat");
        var saved=new RoomJournal();
        Require(saved.TotalDays==5 && saved.Stars==log.Stars+3 && saved.Days.First().Species==3 &&
            saved.Days.First().Tea && saved.Days.First().Pat,"repeat interactions give one daily star");
        Require(room.Pats==2,"second pat has feedback");
        room.Advance(.47);
        Render(root,620,670,output,"room-reaction");
        room.Advance(2.5);
        panel.Refresh(DateTime.UtcNow);
        Render(root,620,670,output,"room");
        Render(root,474,300,output,"room-small");
        Require(room.Hit(new Point(278,77))=="waving","window greeting");
        click("RoomWave"); room.Advance(1.43);
        Require(room.Activity=="waving" && !room.Walking,"room wave");
        Render(root,620,670,output,"room-wave");
        room.Advance(1.8);
        Require(room.Resting,"wave finishes");
        click("RoomFloat");
        Require(panel.Topmost && panel.WindowStyle==WindowStyle.None && panel.Width==364 &&
            ((Border)root.FindName("Navigation")).Visibility==Visibility.Collapsed,"compact single window");
        click("FloatClock");
        Require(((Button)root.FindName("FloatClock")).ToolTip.ToString().Contains("暂停"),"start timer from floating room");
        Render(root,(int)panel.Width,(int)panel.Height,output,"room-float");
        click("FloatClock");
        Require(((Button)root.FindName("FloatClock")).ToolTip.ToString().Contains("继续"),"pause timer from floating room");
        click("FloatSize"); click("FloatSize");
        Render(root,(int)panel.Width,(int)panel.Height,output,"room-tiny");
        Require(panel.Width==288 && ((Viewbox)root.FindName("RoomFrame")).ActualHeight>=137 &&
            ((ScrollViewer)root.FindName("RoomView")).ScrollableHeight<2,"compact room fits at smallest size");
        click("FloatExpand");
        Require(!panel.Topmost && panel.Width>=490 && ((Border)root.FindName("Navigation")).Visibility==Visibility.Visible,
            "restore panel chrome");
        click("RoomFloat"); click("FloatClock"); click("FloatClock"); click("BackHome");
        Require(!panel.Topmost && panel.Title.Contains("陪伴") && ((Button)root.FindName("Pause")).Content.ToString().Contains("继续"),
            "timer and full layout survive tab navigation");
        click("End"); click("RoomTab");
        click("RoomLog");
        Render(root,620,670,output,"room-diary");
        Require(((StackPanel)root.FindName("RoomEntries")).Children.Count==5,"diary summary");
        click("RoomLog");
        click("RoomDecor");
        var nameBox=(TextBox)root.FindName("RoomName");
        nameBox.Text="  "; click("RoomSave");
        Require(panel.HasDraft && panel.PetName=="小巴","empty nickname rejected");
        nameBox.Text="小星"; click("Rug1");
        Render(root,620,670,output,"room-edit");
        click("BackHome"); click("RoomTab");
        Require(panel.HasDraft && nameBox.Text=="小星" && new RoomJournal().Rug==0,"preserve draft without saving");
        click("RoomCancel");
        Require(!panel.HasDraft && panel.PetName=="小巴","cancel nickname");
        click("RoomDecor"); click("Rug2"); nameBox.Text="小星"; click("RoomSave");
        Require(!panel.HasDraft && panel.PetName=="小星" && new RoomJournal().Rug==2,"persist decor");
        click("RoomBook");
        room.Advance(.65);
        Require(room.Walking && room.Position>146 && room.Position<290,"walk to desk");
        room.Advance(2);
        Require(!room.Walking && room.Position==146 && room.Activity=="study","read at desk");
        panel.Refresh(DateTime.Today.AddHours(8).ToUniversalTime());
        Render(root,620,670,output,"room-morning");
        click("RoomNap"); room.Advance(4);
        Require(!room.Walking && room.Position==475 && room.Activity=="nap","walk to bed");
        room.Advance(2.6); panel.Refresh(DateTime.UtcNow);
        Render(root,620,670,output,"room-bed");
        Require(room.Hit(new Point(529,180))=="pat","tucked-in pet can be patted");
        click("RoomPat");
        Require(room.Activity=="nap","no instant pop to standing");
        room.Advance(.79);
        Require(room.Activity=="pat","wakes before pat");
        room.Advance(3); room.Advance(2.45);
        click("RoomWave");
        room.Advance(.12);
        Require(room.Activity=="waving" && !room.Walking,"wave from the current rest pose");
        room.Advance(3.2);
        room.Configure(18,0,3,false,false); room.Advance(8); room.Advance(15);
        Require(room.Period==2 && room.Resting,"automatic disabled");
        room.Configure(21,1,3,true,true); room.Advance(.1);
        Require(room.Activity=="study","focus time favors reading");
        room.Advance(15); room.Advance(12);
        Require(room.Resting,"extra breathing room while focusing");
        room.Advance(20); room.Advance(15); room.Advance(30); room.Advance(15); room.Advance(30);
        Require(room.Activity=="tea","occasionally have tea during focus");
        room.Advance(15); room.Configure(21,1,3,true,false,true); room.Advance(2);
        Require(room.Activity=="tea","break starts with a drink");
        room.Advance(15); room.Advance(25);
        Require(room.Activity=="nap","break alternates with a nap");
        click("RoomTank");
        Require(panel.Title.Contains("水族箱"),"shared aquarium");
        click("RoomTab"); click("StarPlay");
        Require(panel.Title.Contains("派对"),"jump to playroom");
        click("RoomTab"); click("StarFocus");
        Require(panel.Title.Contains("陪伴") && !Messages.HasUnread(),"focus shortcut without notification spam");
        panel.Close();

        // A locked save must not offer to overwrite a real nickname with defaults.
        var retry=new CompanionWindow(new Companion(),sprites["idle"].Frames[0],a=>{},id=>{},ids=>{},lakeMotions:sprites);
        var shell=(Grid)retry.Content;
        var edit=(Button)shell.FindName("RoomDecor");
        using (var locked=File.Open(Path.Combine(Profile.Home,"room.json"),FileMode.Open,FileAccess.Read,FileShare.None))
        {
            retry.OpenRoom();
            Require(!edit.IsEnabled && ((TextBlock)shell.FindName("RoomError")).Visibility==Visibility.Visible,"locked diary blocks edits");
        }
        retry.Refresh(DateTime.UtcNow);
        Require(edit.IsEnabled && retry.PetName=="小星" && new RoomJournal().Rug==2,"temporary lock recovery preserves decor");
        var tomorrow=today.AddDays(1);
        retry.Refresh(tomorrow.AddHours(8).ToUniversalTime());
        var afterMidnight=new RoomJournal().Days.First();
        Require(afterMidnight.Date==tomorrow && !afterMidnight.Pat && !afterMidnight.Tea && !afterMidnight.PuzzleStar,
            "new local day starts with fresh interactions");
        retry.Close();
    }

    private static void CheckRoomVolley(string output)
    {
        Require(Profile.Home==Environment.GetEnvironmentVariable("XIAOBA_TEST_PROFILE") &&
            !Directory.EnumerateFileSystemEntries(Profile.Home).Any(),"isolated star game");
        var app=new Application { ShutdownMode=ShutdownMode.OnExplicitShutdown };
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        var state=new Companion();
        var sprites=Animation.Load();
        var panel=new CompanionWindow(state,sprites["idle"].Frames[0],a=>{},id=>{},ids=>{},lakeMotions:sprites);
        var root=(Grid)panel.Content;
        var now=DateTime.Today.AddHours(14).ToUniversalTime();
        Action<string> click=name=>((Button)root.FindName(name)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        click("RoomTab");
        var room=(RoomScene)((Viewbox)root.FindName("RoomFrame")).Child;
        int stars=new RoomJournal().Stars;
        Require(room.Hit(new Point(126,48))=="play" && room.Hit(new Point(423,275))=="come","discoverable shelf and rug");
        Action<double> advance=dt=>{
            while (dt>.000001)
            {
                double step=Math.Min(.0333333333,dt);
                room.Advance(step);
                dt-=step;
            }
            panel.Refresh(now);
        };
        click("RoomToss");
        var g=room.Game;
        Require(room.Playing && !g.Catchable && !room.PickStar(g.Star),"no catch while preparing");
        advance(1.98);
        Require(g.Catchable && g.Star.Y<145 && g.Star.Y>65,"catches open along a clear arc");
        Render(root,620,670,output,"room-star");
        Render(root,474,370,output,"room-star-small");
        Require(!room.PickStar(new Point(0,0)) && room.PickStar(g.Star),"catch only near the star");
        room.MoveStar(new Point(140,215));
        advance(.25);
        Require(g.Star==new Point(140,215) && g.Phase==RoomVolley.Step.Held,"aim without a time limit");
        Render(root,620,670,output,"room-aim");
        room.ReturnStar(); room.ReturnStar(); room.TapStar();
        advance(.8);
        Require(g.Running && room.Position>140 && room.Position<292 && room.Score.Best==1 &&
            new RoomStarScore().Best==1,"run towards the player throw and score just once");
        Render(root,620,670,output,"room-chase");
        advance(.99);
        Require(g.Jump>.3 && Math.Abs(room.Position-140)<.01,"meet the star at the top of a jump");
        Render(root,620,670,output,"room-jump");
        advance(1.72);
        Require(g.Catchable,"a return pass");
        click("RoomFloat"); click("FloatSize"); click("FloatSize");
        panel.Refresh(now);
        Render(root,(int)panel.Width,(int)panel.Height,output,"room-star-mini");
        var bar=(Border)root.FindName("RoomGameBar");
        Require(panel.Width==288 && bar.Visibility==Visibility.Visible && bar.Child.DesiredSize.Width<260,"compact controls fit");
        var frame=(Viewbox)root.FindName("RoomFrame");
        var bottom=bar.TranslatePoint(new Point(0,bar.ActualHeight),root).Y;
        Require(room.TranslatePoint(new Point(g.Star.X,g.Star.Y-35),root).Y>bottom,"catch halo clears the toolbar");
        click("FloatTimes"); panel.Refresh(now);
        Require(bar.Visibility==Visibility.Collapsed && !frame.IsHitTestVisible,"timer controls have priority");
        click("RoomChoiceClose"); panel.Refresh(now);
        Require(bar.Visibility==Visibility.Visible && frame.IsHitTestVisible,"resume after timer controls");
        room.TapStar();
        Require(g.Streak==2 && room.Score.Best==2,"keyboard return");
        advance(6.4);
        Require(g.Phase==RoomVolley.Step.Waiting && g.Last==2 && g.Streak==0 && g.Catchable,"miss waits for player");
        Render(root,(int)panel.Width,(int)panel.Height,output,"room-star-retry");
        room.TapStar(); advance(2.9);
        Require(g.Catchable && g.Streak==0 && room.PickStar(g.Star),"resting star restarts without farming points");
        g.Drop();
        Require(g.Catchable && room.Score.Best==2,"lost capture recovers");
        click("RoomEndToss");
        Require(!room.Playing && room.Resting && panel.Topmost && !Messages.HasUnread(),"end in the same compact window");
        click("FloatExpand");
        // The last pass has a random landing. Always call her across the rug.
        double destination=room.Position<300 ? room.Position+115 : room.Position-115;
        room.CallTo(destination); advance(.44);
        Require(room.Walking,"called to rug");
        advance(2.2);
        Require(!room.Walking && Math.Abs(room.Position-destination)<.01 && room.Activity=="waving","greet after arriving");
        advance(3.5);
        click("RoomNap"); advance(3.9);
        click("RoomToss");
        Require(room.Playing && room.Game==null,"wait for natural wake before starting");
        advance(.91);
        Require(room.Game!=null,"awake to play");
        click("RoomTea");
        Require(!room.Playing && room.Activity=="tea","other actions cleanly replace game");
        click("RoomToss"); advance(1);
        click("RoomLog");
        Require(!room.Playing && ((Border)root.FindName("RoomGameBar")).Visibility==Visibility.Collapsed,"diary stops game");
        click("RoomLog"); click("RoomToss"); click("BackHome");
        Require(!room.Playing && !state.Clock.Active && new RoomJournal().Stars==stars+1 &&
            new RoomStarScore().Best==2,"leaving the room keeps only the best streak and tea credit");
        panel.Close();
        Require(app.Windows.Count==0,"game opens no extra windows");

        // Route keys through the actual WPF scene on a non-activating test window.
        var live=new CompanionWindow(state,sprites["idle"].Frames[0],a=>{},id=>{},ids=>{},lakeMotions:sprites) {
            ShowActivated=false,ShowInTaskbar=false,Opacity=0,WindowStartupLocation=WindowStartupLocation.Manual,
            Left=0,Top=0,Width=620,Height=480
        };
        root=(Grid)live.Content;
        live.OpenRoom(); live.Show(); live.UpdateLayout();
        click("RoomToss");
        frame=(Viewbox)root.FindName("RoomFrame");
        room=(RoomScene)frame.Child;
        room.Advance(1.8);
        Func<UIElement,Key,bool> press=(target,key)=>{
            var e=new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(live),0,key) {
                RoutedEvent=Keyboard.PreviewKeyDownEvent
            };
            target.RaiseEvent(e);
            return e.Handled;
        };
        press((Button)root.FindName("RoomClock"),Key.Space);
        Require(room.Game.Catchable && press(frame,Key.Space) && room.Game.Streak==1,"only room playfield handles Space");
        Require(press(frame,Key.Escape) && !room.Playing && live.IsVisible,"Escape returns to the same room");
        live.Close();
    }

    private static void CheckRoomFocus(string output)
    {
        Require(Profile.Home==Environment.GetEnvironmentVariable("XIAOBA_TEST_PROFILE") &&
            !Directory.EnumerateFileSystemEntries(Profile.Home).Any(),"isolated focus room");
        var app=new Application { ShutdownMode=ShutdownMode.OnExplicitShutdown };
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        new FocusClock().ClearStats();
        Companion state;
        using (File.Open(Path.Combine(Profile.Home,"focus.json"),FileMode.Open,FileAccess.Read,FileShare.None))
            state=new Companion();
        var sprites=Animation.Load();
        var panel=new CompanionWindow(state,sprites["idle"].Frames[0],a=>{},id=>{},ids=>{},lakeMotions:sprites);
        var root=(Grid)panel.Content;
        var today=DateTime.Today;
        var now=today.AddHours(11).ToUniversalTime();
        Action<string> click=name=>((Button)root.FindName(name)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var prompt=(Border)root.FindName("RoomPrompt");
        var journal=new RoomJournal();
        Require(journal.Visit(today.AddDays(-4),15,0,false) && journal.Visit(today.AddDays(-1),25,0,false) &&
            journal.Growth==2 && journal.FocusDays==2,"earlier focus days grow flowers");
        click("RoomTab");
        var clock=(Button)root.FindName("RoomClock");
        var row=(StackPanel)clock.Content;
        var glyph=(System.Windows.Shapes.Path)row.Children[0];
        var label=(TextBlock)row.Children[1];
        var binding=glyph.GetBindingExpression(System.Windows.Shapes.Shape.FillProperty);
        Require(!clock.IsEnabled && glyph.Visibility==Visibility.Collapsed && label.Text=="计时不可用" &&
            state.Clock.TryRestore(),"unavailable clock hides the control glyph until the file can be read");
        panel.Refresh(now);
        var play=glyph.Data;
        var dayColor=clock.Foreground;
        Require(clock.IsEnabled && glyph.Visibility==Visibility.Visible && play!=null && binding!=null &&
            label.Text=="专注  25:00" && clock.Content==row,"room clock recovers in place");
        click("Mind"); click("Theme"); click("Language"); click("SettingsBack");
        WaitForView(()=>clock.Foreground!=dayColor && glyph.Fill==clock.Foreground && label.Foreground==clock.Foreground &&
            label.Text=="Focus  25:00" && System.Windows.Automation.AutomationProperties.GetName(clock)=="Start focus",
            "clock icon and caption follow theme and language changes");
        click("Mind"); click("Theme"); click("Language"); click("SettingsBack");
        var scene=(RoomScene)((Viewbox)root.FindName("RoomFrame")).Child;
        Require(scene.FlowerStage==2 && scene.Hit(new Point(391,186))=="water","plant hit area and past growth");
        int before=new RoomJournal().Stars;
        click("RoomWater"); scene.Advance(.64);
        Require(scene.FlowerStage==2 && scene.WaterPending && !scene.Watering,"no bloom before water reaches the pot");
        for(int i=0;i<150 && scene.WaterPending;i++) scene.Advance(.05);
        Require(scene.Activity=="tend" && scene.FlowerStage==3 && scene.Watering && scene.PreviewSeconds==15 &&
            new RoomJournal().Stars==before,"watering previews the bloom");
        scene.Advance(1.65);
        panel.Refresh(now);
        var badge=(Border)root.FindName("FlowerPreview");
        Require(badge.Visibility==Visibility.Visible && ((TextBlock)root.FindName("PreviewStages")).Text=="初开 → 盛开" &&
            ((TextBlock)root.FindName("RoomGrowth")).Text.Contains("初开") &&
            ((TextBlock)root.FindName("FlowerCountdown")).Text=="14 秒","flower preview and saved stage stay distinct");
        Render(root,620,670,output,"room-water");
        var guide=(ToolTip)((TextBlock)root.FindName("RoomGrowth")).ToolTip;
        Render((FrameworkElement)guide.Content,350,215,output,"flower-guide");
        click("RoomFloat");
        for (int i=0;i<3;i++)
        {
            int width=(int)panel.Width;
            Render(root,width,(int)panel.Height,output,"flower-float-"+width);
            var frame=(Viewbox)root.FindName("RoomFrame");
            var shelf=scene.TranslatePoint(new Point(152,47),root);
            Require(badge.TranslatePoint(new Point(),root).X>shelf.X && badge.ActualWidth<frame.ActualWidth,
                "floating preview leaves the star reachable");
            click("FloatSize");
        }
        click("FloatExpand");
        click("RoomLog");
        Require(badge.Visibility!=Visibility.Visible,"no preview over the diary");
        click("RoomLog");
        Require(badge.Visibility==Visibility.Visible,"preview visible on return");
        click("RoomTimes");
        panel.Refresh(now);
        Require(badge.Visibility!=Visibility.Visible,"no overlapping timer and flower badges");
        click("RoomChoiceClose");
        scene.Advance(.1,15);
        scene.Advance(.8);
        panel.Refresh(now);
        Require(scene.FlowerStage==2 && !scene.Watering && badge.Visibility!=Visibility.Visible &&
            new RoomJournal().Stars==before,"watering preview expires without extra credit");
        scene.Advance(5);
        click("RoomWater"); scene.Advance(2.5); panel.Refresh(now);
        Require(badge.Visibility==Visibility.Visible,"watering can be repeated");
        click("EndFlowerPreview");
        Require(scene.FlowerStage==2 && badge.Visibility!=Visibility.Visible &&
            ((Button)root.FindName("RoomWater")).IsEnabled,"close preview immediately");
        click("RoomTimes");
        Render(root,620,670,output,"room-options");
        click("RoomChoice1");
        Require(state.Clock.Active && state.Clock.Minutes==15 && !state.Clock.IsBreak,"start short focus");
        var pause=glyph.Data;
        Require(pause!=null && pause!=play && clock.ToolTip.ToString().Contains("暂停"),"running clock shows pause");
        click("RoomClock");
        Require(state.Clock.Paused && glyph.Data==play && label.Text.StartsWith("继续"),"full room pauses");
        click("RoomTimes"); click("RoomChoice2");
        Require(state.Clock.Active && prompt.Visibility==Visibility.Visible,"early end requires confirmation");
        click("RoomChoice1");
        Require(state.Clock.Active && state.Clock.Paused,"cancel early end");
        click("RoomTimes"); click("RoomChoice2"); click("RoomChoice2");
        Require(!state.Clock.Active && state.RoomResult==null && state.Clock.TodayRounds(now)==0,"cancelled timer never blooms");

        // A simulated deadline is deterministic even when the wall clock is near midnight.
        state.Clock.Start(25,"",false,now.AddMinutes(-25));
        panel.Refresh(now.AddMinutes(-9));
        Require(label.Text=="专注  09:00" && glyph.Data==pause,"room timer resumes its countdown");
        panel.Refresh(now.AddMinutes(-9).AddSeconds(1));
        Require(clock.Content==row && row.Children[0]==glyph && row.Children[1]==label && label.Text=="专注  08:59" &&
            glyph.GetBindingExpression(System.Windows.Shapes.Shape.FillProperty)==binding,
            "countdown reuses its visual tree and binding");
        scene.Advance(6.2);
        Render(root,620,670,output,"room-study");
        click("RoomFloat"); click("FloatSize"); click("FloatSize");
        panel.Refresh(now.AddMinutes(-9));
        var compact=(Button)root.FindName("FloatClock");
        var miniRow=(StackPanel)compact.Content;
        var miniGlyph=(System.Windows.Shapes.Path)miniRow.Children[0];
        var miniLabel=(TextBlock)miniRow.Children[1];
        Require(miniRow!=row && miniGlyph.Data==pause && miniGlyph.Fill==compact.Foreground &&
            miniLabel.Text=="专注  09:00","floating clock owns its visuals and foreground");
        Render(root,(int)panel.Width,(int)panel.Height,output,"room-clock-small");
        panel.Refresh(now);
        Require(!compact.IsEnabled && miniGlyph.Visibility==Visibility.Collapsed && miniLabel.Text=="正在结算",
            "expired clock hides actions while awaiting settlement");
        var pending=state.FinishAsync(now,r=>r.Fresh(now));
        WaitForView(()=>pending.IsCompleted,"report saved");
        Require(pending.GetAwaiter().GetResult() && state.RoomResult!=null && !state.RoomResult.WasBreak &&
            state.RoomResult.Minutes==25 && !state.RoomResult.Fresh(now.AddMinutes(2)),"short-lived completion");
        panel.Refresh(now);
        Require(compact.IsEnabled && compact.Content==miniRow && miniGlyph.Visibility==Visibility.Visible &&
            miniGlyph.Data==play && miniLabel.Text=="专注  25:00","floating clock restores play after settlement");
        Require(prompt.Visibility==Visibility.Visible && new RoomJournal().Growth==3 &&
            new RoomJournal().Stars==before+1,"finish grows a permanent flower");
        Render(root,(int)panel.Width,(int)panel.Height,output,"room-done-small");
        Require(prompt.ActualWidth<=panel.Width-16 && prompt.ActualHeight<52 &&
            prompt.Child.DesiredSize.Width<panel.Width-28,"small choices fit");
        Require((!Directory.Exists(Messages.Inbox) || Directory.GetFiles(Messages.Inbox,"*.json").Length==0) &&
            Directory.GetFiles(Messages.History,"*.json").Length==1 && Messages.HasUnread(),"inline completion keeps a single unread report");
        panel.Refresh(now.AddMinutes(3));
        Require(prompt.Visibility!=Visibility.Visible && !state.Clock.Active && state.RoomResult==null,"stale result never auto-starts");
        panel.Close();

        var live=new CompanionWindow(state,sprites["idle"].Frames[0],a=>{},id=>{},ids=>{},lakeMotions:sprites) {
            ShowActivated=false,ShowInTaskbar=false,Opacity=0,WindowStartupLocation=WindowStartupLocation.Manual,
            Left=0,Top=0,Width=620,Height=480
        };
        root=(Grid)live.Content;
        prompt=(Border)root.FindName("RoomPrompt");
        live.OpenRoom(); live.Show(); live.UpdateLayout(); click("RoomFloat"); live.UpdateLayout();
        Require(live.Width==288,"floating size survives reopening");
        var deadline=DateTime.UtcNow;
        var result=new TimerResult(false,25,deadline);
        Require(live.CanShowRoomResult(result,deadline) && !live.CanShowRoomResult(result,deadline.AddHours(1)),"inactive room can show only fresh completions");
        Messages.SetQuiet(deadline.AddHours(1));
        live.Refresh(deadline.AddSeconds(-8));
        live.Refresh(deadline);
        Require(!live.CanShowRoomResult(result,deadline),"respect quiet time even while a compact room is visible");
        Messages.SetQuiet(DateTime.MinValue);
        state.Clock.Start(1,"",false,deadline.AddMinutes(-1));
        pending=state.FinishAsync(deadline,r=>live.CanShowRoomResult(r,deadline));
        WaitForView(()=>pending.IsCompleted,"background focus done");
        Require(pending.GetAwaiter().GetResult(),"visible room completion");
        live.Refresh(deadline); live.UpdateLayout();
        Require(prompt.Visibility==Visibility.Visible && !state.Clock.Active,"offer break without auto-start");
        Require((string)((Button)root.FindName("RoomChoice2")).Tag=="专注1分钟","repeat uses the duration that just finished");
        click("RoomChoice1");
        Require(state.Clock.Active && state.Clock.IsBreak && state.Clock.Minutes==5 && state.RoomResult==null,"start preferred break");
        DateTime end=state.Clock.DueUtc;
        click("RoomChoice1");
        Require(state.Clock.DueUtc==end && !state.Clock.Paused,"ignore repeat click on dismissed action");
        Require(state.FinishAsync(end,r=>live.CanShowRoomResult(r,end)).GetAwaiter().GetResult(),"break completes");
        live.Refresh(end); live.UpdateLayout();
        Require(prompt.Visibility==Visibility.Visible && state.RoomResult.WasBreak,"offer a fresh focus");
        click("RoomChoiceClose");
        Require(state.RoomResult==null && !state.Clock.Active,"dismiss stays idle");
        click("FloatTimes"); click("RoomChoice3");
        Require(state.Clock.Active && state.Clock.IsBreak,"quick break shortcut");
        state.Clock.Cancel();
        live.Close();
        Require(app.Windows.Count==0,"floating timer closes cleanly");
    }

    private static void CheckPlayroom(string output)
    {
        Require(Profile.Home==Environment.GetEnvironmentVariable("XIAOBA_TEST_PROFILE") &&
            !Directory.EnumerateFileSystemEntries(Profile.Home).Any(),"isolated playroom profile");
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        var state=new Companion();
        var sprites=Animation.Load();
        var panel=new CompanionWindow(state,sprites["idle"].Frames[0],a=>{},id=>{},ids=>{},lakeMotions:sprites);
        var root=(Grid)panel.Content;
        Action<string> click = name => ((Button)root.FindName(name)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Action settle = () => { for(int i=0;i<34;i++) panel.TickParty(1.0/60); };
        var entry=(TextBox)root.FindName("Input");
        entry.Text="暂存的文字";
        click("LakeTab");
        var journal=panel.Party;
        Require(panel.Title.Contains("派对") && journal.Daily && panel.Game==null,"playroom starts on puzzle only");
        Render(root,620,670,output,"shoal");
        Render(root,474,300,output,"shoal-small");
        foreach (var name in new[]{"PartyGrid","PartyUndo","PartyHint"})
        {
            var item=(FrameworkElement)root.FindName(name);
            var at=item.TranslatePoint(new Point(item.ActualWidth,item.ActualHeight),root);
            Require(at.Y<=301 && at.X<=474 && item.ActualHeight>30,"minimum layout fits "+name);
        }
        click("PartyHint");
        Render(root,620,670,output,"shoal-hint");
        Require(journal.Game.MovesLeft==10,"hint is free");
        panel.PlayFish(journal.Game.Hint());
        panel.PlayFish(journal.Game.Hint());
        panel.TickParty(.09); panel.TickParty(.09);
        Render(root,620,670,output,"shoal-drop");
        Require(journal.Game.MovesLeft==9,"no repeated tap during fall");
        settle();
        click("PartyUndo");
        Require(!journal.CanUndo && journal.Game.MovesLeft==10,"undo in panel");
        click("FreeShoal");
        panel.PlayFish(journal.Game.Hint()); settle();
        click("DailyShoal");
        Require(journal.Game.MovesLeft==10,"separate free board");
        click("GardenTab");
        Render(root,620,670,output,"garden-start");
        Require(((TextBlock)root.FindName("GardenCount")).Text.Contains("做客") && new LakeBook().Total==0,"a guest without fake catch");
        click("GardenTimer");
        Require(state.Clock.Active && !state.Clock.IsBreak,"garden shares home focus");
        click("GardenTimer"); Require(state.Clock.Paused,"garden pause");
        click("GardenTimer"); Require(!state.Clock.Paused,"garden resume");
        click("GardenEnd"); Require(!state.Clock.Active && state.Clock.TotalRounds==0,"no premature focus credit");
        click("GardenFish"); click("LakeAction"); panel.TickLake(.05);
        double age=panel.Game.Age;
        click("PartyTab"); panel.TickLake(.1);
        Require(panel.Game.Age==age && panel.Game.Phase==LakePhase.Cast,"subpage freezes fishing");
        for(int i=0;i<10;i++) {panel.PlayFish(journal.Game.Hint()); settle();}
        Require(journal.Game.Finished && ((Border)root.FindName("PartyResult")).Visibility==Visibility.Visible,"round ends and shows result");
        Render(root,620,670,output,"shoal-end");
        click("PlayAgain");
        Require(journal.Game.MovesLeft==10 && new ShoalJournal(DateTime.Today).DayBest==journal.DayBest,"replay retains record");
        click("FreeShoal");
        Require(journal.Game.MovesLeft==9,"free progress survives restart of daily");
        click("BackHome"); click("LakeTab");
        Require(entry.Text=="暂存的文字" && panel.Party.Game.MovesLeft==9,"preserve drafts and progress on return");
        panel.Close();

        // Populate the private profile as a returning player for the aquarium view.
        var book=new LakeBook();
        for(int i=0;i<LakeBook.Species;i++) Require(book.Record(i,13+i),"populate demo species");
        var utc=DateTime.UtcNow;
        state.Clock.Start(1,"",false,utc.AddMinutes(-1));
        Require(state.Clock.FinishIfDue(utc),"focus session completed");
        panel=new CompanionWindow(state,sprites["idle"].Frames[0],a=>{},id=>{},ids=>{},lakeMotions:sprites);
        root=(Grid)panel.Content;
        ((TextBox)root.FindName("Input")).Text="水族箱"; click("Send");
        Require(panel.Title.Contains("水族箱") && ((Button)root.FindName("GardenPearl")).Content.ToString().Contains("已点亮") &&
            ((TextBlock)root.FindName("GardenCount")).Text.Contains("6 / 6"),"real collection and focus rewards");
        Render(root,620,670,output,"garden");
        click("GardenFeed");
        var tank=(FishGarden)((Border)root.FindName("Tank")).Child;
        for(int i=0;i<25;i++) tank.Advance(1.0/30);
        Render(root,620,670,output,"garden-feed");
        Render(root,474,300,output,"garden-small");
        Require(!Messages.HasUnread(),"playroom does not send messages");
        panel.Close();
    }

    private static void CheckLake(string output)
    {
        Require(Profile.Home == Environment.GetEnvironmentVariable("XIAOBA_TEST_PROFILE") &&
            !Directory.EnumerateFileSystemEntries(Profile.Home).Any(), "private lake profile");
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        var sprites = Animation.Load();
        var panel = new CompanionWindow(new Companion(), sprites["idle"].Frames[0],
            a=>{}, id=>{}, ids=>{}, lakeMotions:sprites);
        var root = (Grid)panel.Content;
        var entry = (TextBox)root.FindName("Input");
        var action = (Button)root.FindName("LakeAction");
        var gallery = (System.Windows.Controls.Primitives.UniformGrid)root.FindName("LakeGallery");
        var help = (CheckBox)root.FindName("LakeHelp");
        Action<string> click = name => ((Button)root.FindName(name)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Action<int> step = ticks => { for (int i=0;i<ticks;i++) panel.TickLake(1.0/60); };
        Action<LakePhase> until = phase => {
            for (int i=0;i<480 && panel.Game.Phase!=phase;i++) step(1);
            Require(panel.Game.Phase==phase,"lake reaches " + phase);
        };
        Require(panel.Game==null,"no lake on the home page");
        entry.Text="一起钓鱼"; click("Send");
        Require(panel.Title.Contains("星湖") && entry.Text=="" && gallery.Children.Count==6 &&
            panel.Game!=null && !panel.Game.Help,"command opens one game, without auto-reeling");
        Render(root,620,670,output,"lake");
        Render(root,474,300,output,"lake-small");
        Require(action.TranslatePoint(new Point(0,action.ActualHeight),root).Y <= 301 &&
            action.ActualWidth>=95, "action fits the minimum panel");
        ((Button)gallery.Children[1]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Require(((TextBlock)root.FindName("LakeDetail")).Text.Contains("线索"),"locked book clue");
        click("LakeAction"); step(24); Render(root,620,670,output,"lake-cast");
        until(LakePhase.Wait); step(66); Render(root,620,670,output,"lake-wait");
        until(LakePhase.Bite); step(12); Render(root,620,670,output,"lake-bite");
        double age=panel.Game.Age;
        click("LakePause"); step(360);
        Require(panel.Game.Age==age,"pause keeps the bite");
        click("LakePause"); click("BackHome"); entry.Text="保留我的草稿"; step(360);
        click("MessagesTab"); step(180); click("LakeTab");
        Require(panel.Game.Age==age && entry.Text=="保留我的草稿","other pages freeze time without losing drafts");
        click("LakeAction"); step(5);
        Require(panel.Game.Phase==LakePhase.Reel,"hook with a tap");
        panel.Game.Press(); step(41);
        Render(root,620,670,output,"lake-reel");
        panel.Game.Release();
        help.IsChecked=true;
        help.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Require(panel.Game.Help,"voluntary help");
        until(LakePhase.Landing); step(28); Render(root,620,670,output,"lake-jump");
        until(LakePhase.Caught); step(12);
        Require(panel.Game.Saved && panel.Game.Book.Total==1 && new LakeBook().Discovered==1 &&
            ((TextBlock)root.FindName("LakeCall")).Text.Contains("橘子金鱼"),"first catch persisted and revealed");
        Render(root,620,670,output,"lake-catch");
        for (int i=0; i<8 && panel.Game.Book.Discovered<6; i++)
        {
            click("LakeAction"); until(LakePhase.Bite); click("LakeAction"); until(LakePhase.Caught);
        }
        Require(panel.Game.Book.Discovered==6 && panel.Game.Caught==new LakeBook().Total &&
            !Messages.HasUnread(),"no duplicate catch or inbox noise");
        Render(root,620,670,output,"lake-book");
        panel.Close();
    }

    private static void CheckMind(string output)
    {
        var state = new Companion();
        var signals = new DesktopSignals { NotificationKnown=true, IdleKnown=true, Presenting=true, IdleSeconds=12 };
        var context = new DesktopContext(new PetOptions(), () => signals);
        context.Observe(DateTime.UtcNow,0,false);
        var panel = new CompanionWindow(state, Animation.Load()["idle"].Frames[0], a => {}, id=>{}, ids=>{}, context);
        var root=(Grid)panel.Content;
        Action<string> click = name => ((Button)root.FindName(name)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var input=(TextBox)root.FindName("Input");
        var finder=(TextBox)root.FindName("FindFact");
        var editor=(TextBox)root.FindName("NewFact");
        var facts=(StackPanel)root.FindName("Facts");
        Action<string> send = text => { input.Text=text; click("Send"); };
        send("记住 临时交图");
        Require(!new MemoryBook().Items.Any() && state.Items.Count()==1,"legacy notes do not create memories");
        send("长期记住 项目名称是小巴");
        send("长期记住 实验室投影接口是 HDMI");
        send("长期记住 默认专注40分钟");
        send("回忆 我的项目叫什么");
        Require(facts.Children.Count==1 && finder.Text=="我的项目叫什么","recall opens original record");
        click("AllFacts");
        Require(facts.Children.Count==3 && ((TextBlock)root.FindName("Decision")).Text.Contains("静默"),"show all and explain quiet");
        Require(((CheckBox)root.FindName("ChatQQ")).IsChecked==false &&
            ((CheckBox)root.FindName("ChatWeChat")).IsChecked==false &&
            !((CheckBox)root.FindName("ChatPhone")).IsEnabled &&
            !File.Exists(Path.Combine(Profile.Home,"chat-sources.txt")), "chat mirror is opt-in");
        var digest = new Briefing();
        foreach (var origin in new[]{"GitHub","微信","QQ","Codex"})
            digest.Include(new HistoryEntry {Id=origin,Notice=new Notice {
                source=origin,title="Private",text="Private",state=origin=="GitHub" ? "failed" : "review" }});
        panel.Display(digest);
        Require(((TextBlock)root.FindName("QuietDigest")).Text.Contains("微信 1 条") &&
            !((TextBlock)root.FindName("QuietDigest")).Text.Contains("Private") &&
            (string)((Button)root.FindName("OpenDigest")).Content=="查看需关注", "anonymous digest points to attention");
        var returnCard=RecentBubble.NoticeCard(new Notice { source="小巴",state="review",
            title="回来啦，先看需要处理的消息",text=digest.ReturnSummary() },true,delegate{},delegate{},delegate{},true);
        int width=(int)RecentBubble.CardWidth;
        Render(returnCard,width,CardHeight(returnCard,width),output,"return-digest");
        Render(root,620,670,output,"mind");
        Render(root,366,455,output,"mind-small");
        var row=(DockPanel)facts.Children[0];
        var edit=(Button)((StackPanel)row.Children[0]).Children[0];
        edit.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        editor.Text="默认专注35分钟";
        ((Button)((StackPanel)((DockPanel)facts.Children[0]).Children[0]).Children[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Require(editor.Text=="默认专注35分钟" && panel.HasDraft,"repeat edit preserves memory draft");
        click("Store");
        Require(new MemoryBook().Items.Count()==3 && MemoryPreferences.From(new MemoryBook()).Focus==35,"persist preference edit");
        editor.Text="默认专注0分钟"; click("Store");
        Require(editor.Text!="" && new MemoryBook().Items.Count()==3,"invalid preset does not overwrite");
        finder.Text="不存在的天文观测站";
        Require(facts.Children.Count==0,"no made-up matching memory");
        click("BackHome");
        click("Standard");
        Require(state.Clock.Minutes==35,"personalized focus button");
        click("End");
        send("专注25分钟 实验室投影");
        Require(state.Clock.Minutes==25 && ((Button)root.FindName("Relevant")).Visibility==Visibility.Visible,
            "explicit duration wins and related memories stay behind a button");
        panel.Display(new Briefing());
        Render(root,620,670,output,"mind-focus");
        click("Relevant");
        Require(finder.Text=="实验室投影" && facts.Children.Count>0,"related memory click");
        click("BackHome"); click("End");
        var advice=(Button)root.FindName("TakeAdvice");
        panel.Recommend(new Briefing(),DateTime.UtcNow);
        Require(advice.Visibility==Visibility.Collapsed,"busy state does not offer a new task");
        signals.Presenting=false;
        context.Observe(DateTime.UtcNow,1000,false);
        context.Observe(DateTime.UtcNow,5000,false);
        var work=new Briefing();
        work.Include(new HistoryEntry{ Id="a",Notice=new Notice{source="CI",title="build",text="",state="failed"} });
        panel.Recommend(work,DateTime.UtcNow);
        Require((string)advice.Content=="查看需关注消息" && !state.Clock.Active,"actionable unread before ordinary tasks");
        var now=DateTime.UtcNow;
        state.Add(CompanionCommand.Parse("20分钟后提醒我开会",now.ToLocalTime()));
        panel.Recommend(new Briefing(),now);
        Require(advice.Visibility==Visibility.Visible && ((string)advice.Content).Contains("19 分钟") && !state.Clock.Active,
            "leave a minute before the next alarm and wait for explicit acceptance");
        click("TakeAdvice");
        Require(state.Clock.Minutes==19 && state.Clock.Label=="临时交图","start suggested task on click");
        click("End");
        panel.Recommend(new Briefing(),now.AddMinutes(14));
        Require((string)advice.Content=="查看清单","imminent alarm before a focus preset");
        for(int i=0;i<6;i++) send("长期记住 测试项目编号"+i);
        click("Mind"); click("AllFacts");
        Require(facts.Children.Count==6,"paginate a long memory list");
        click("PageNext"); Require(facts.Children.Count==3,"last page retains other entries");
        click("BackHome"); click("Mind");
        Require(facts.Children.Count==3 && editor.Text=="默认专注0分钟","switch back to memory page two with draft");
        finder.Text="实验室投影"; Require(facts.Children.Count==1,"search from page two resets pagination");
        click("BackHome"); click("Mind");
        Require(facts.Children.Count==1 && finder.Text=="实验室投影","memory search retained across tabs");
        panel.Close();
    }

    private static void CheckPanel(string output)
    {
        var state = new Companion();
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        string action = null, key = null;
        Directory.CreateDirectory(Messages.History);
        File.WriteAllText(Path.Combine(Messages.History,"001.json"),
            @"{""source"":""构建"",""state"":""failed"",""title"":""单元测试未通过"",""text"":""检查日志""}");
        var panel = new CompanionWindow(state, Animation.Load()["idle"].Frames[0],
            a => action = a, id=>key=id, ids=>{});
        var root = (Grid)panel.Content;
        var reader = (Grid)((Border)root.FindName("MessageHost")).Child;
        Action<string> click = name => ((Button)root.FindName(name)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var input = (TextBox)root.FindName("Input");
        Action<string> send = s => { input.Text=s; click("Send"); };
        panel.Display(new Briefing());
        Render(root,444,650,output,"companion-ready");
        panel.Draft("取消计时\r\n"+new string('模',74)+"🍵");
        Require(!state.Items.Any() && input.Text.StartsWith("待办 取消计时 ") && !input.Text.Contains("\n") &&
            !Char.IsHighSurrogate(input.Text.Last()), "draft is literal, single line and unsaved");
        send("记住 整理测试结果");
        send("10分钟后提醒我喝水");
        Require(state.Items.Count()==2 && state.Items.First().Timed && input.Text=="","save reminder and order");
        send("陪我专注25分钟 写实验报告");
        Require(state.Muted && action=="study" && state.Clock.Label=="写实验报告","focus feedback");
        click("Break");
        Require(state.Muted && state.Clock.Minutes==25,"guard against accidental overwrite");
        var brief = new Briefing();
        foreach (var item in new[] { new[] { "构建", "单元测试未通过", "failed" },
            new[] { "Codex", "等待确认", "waiting" }, new[] { "GitHub", "变更已合并", "review" } })
            brief.Include(new HistoryEntry { Id=item[0]=="构建" ? "001" : item[0], ReceivedUtc=DateTime.UtcNow,
                Notice=new Notice {source=item[0],title=item[1],state=item[2],text=""} });
        panel.Display(brief);
        click("Pick"); WaitForView(()=>key=="001","priority link");
        click("BackHome"); click("Priority"); Require(((ComboBox)reader.FindName("Mode")).SelectedIndex==3,"attention filter");
        click("BackHome"); send("搜 昨天未读的消息");
        Require(((TextBox)reader.FindName("Query")).Text=="昨天未读的消息","query forwarded");
        click("BackHome");
        send("暂停"); Require(state.Clock.Paused && !state.Muted,"pause");
        click("Pause"); Require(state.Muted,"resume");
        var time = state.Clock.DueUtc.AddSeconds(-1102);
        panel.Refresh(time);
        Render(root,620,670,null,"measure");
        panel.Refresh(time);
        Render(root,620,670,output,"companion");
        double progress = ((Border)root.FindName("Fill")).ActualWidth / ((Border)root.FindName("Track")).ActualWidth;
        Require(progress > .26 && progress < .27 && ((Border)root.FindName("Fill")).ActualHeight == 4,
            "progress bar matches elapsed time " + progress);
        Require(((TextBlock)root.FindName("Time")).Text=="18:22","timer display");
        click("End"); click("Break");
        Require(state.Clock.IsBreak && action=="tea" && !state.Muted,"break feedback");
        send("陪我跑个程序"); Require(input.Text!="" && state.Clock.IsBreak,"retain unknown input");
        send("待办 "+new string('测',80));
        Render(root,366,460,output,"companion-small");
        var items = (StackPanel)root.FindName("Items");
        var remove = (Button)((DockPanel)items.Children[0]).Children[0];
        remove.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Require(!state.Items.Any(m => m.Timed) && state.Items.Count()==2,"cancel reminder");
        click("End");
        var start = (Button)((DockPanel)items.Children[0]).Children[1];
        start.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Require(state.Muted && state.Clock.Label=="整理测试结果" && state.Items.Count()==2,"focus from a task retains it");
        click("End"); panel.Close();
    }

    private static void CheckMotion(string output)
    {
        // Shared artwork should be immutable. Leave per-instance animation
        // transforms alone, as the renderer updates those on every frame.
        const System.Reflection.BindingFlags flags=System.Reflection.BindingFlags.Static |
            System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic |
            System.Reflection.BindingFlags.DeclaredOnly;
        foreach (var type in new[]{typeof(PetActivity),typeof(FishGarden),typeof(LakeScene),typeof(RoomBed),
            typeof(RoomDelight),typeof(PetWindow),typeof(DesktopAside),typeof(CompanionWindow)})
        foreach (var field in type.GetFields(flags))
        {
            if (!field.IsInitOnly || !typeof(Freezable).IsAssignableFrom(field.FieldType)) continue;
            var art=(Freezable)field.GetValue(null);
            if (art!=null && !art.IsFrozen) throw new InvalidOperationException(type.Name+"."+field.Name+" is mutable");
        }
        var mood=new PetMood();
        Require(mood.Suggest(75000)=="invite" && mood.Suggest(76000)==null,"invitation cooldown");
        Require(mood.Describe(250000)=="困了" && mood.Suggest(250000)=="nap","sleep after inactivity");
        mood.Touch(260000);
        Require(mood.Describe(260001)=="开心" && mood.Describe(299999)=="悠闲","emotion recovery");
        var motions=Animation.Load();
        Require(Program.Actions["fishing"]=="钓鱼","fishing menu caption");
        MotionChecks.Run(motions,output);
        ActivityChecks.Run(motions);
        var idle = motions["idle"];
        if (output!=null) RenderActivities(output,idle);
        int changes=0;
        for (long t=0;t<idle.Frames.Length*idle.Interval;t+=idle.Interval)
        {
            int delay=IdlePlayback.Delay(idle,t);
            if (delay==idle.Interval) changes++;
            int here=(int)(t/idle.Interval);
            int next=(int)((t+delay)/idle.Interval%idle.Frames.Length);
            if (delay<=0 || idle.Frames[here]==idle.Frames[next] ||
                IdlePlayback.Delay(idle,t+7)!=delay-7)
                throw new Exception("inaccurate idle scheduling at "+t);
        }
        Require(changes>50 && changes<110 && IdlePlayback.Delay(idle,0)==60, "idle holds skip repeat samples");
        var stage=new Grid { ClipToBounds=true };
        var actor=new Grid();
        var pose=new Image();
        var scene=new PetActivity();
        if (output!=null)
        {
            var examples=new StackPanel { Orientation=Orientation.Horizontal, Background=new SolidColorBrush(Color.FromRgb(24,24,27)) };
            foreach(int pct in new[]{100,125,150})
            {
                var tile=new StackPanel { Width=172, VerticalAlignment=VerticalAlignment.Bottom };
                var slot=new Grid { Width=100, Height=108, ClipToBounds=true };
                var sample=new Image { Source=motions["idle"].Frames[0], RenderTransform=new MatrixTransform(Animation.Rest) };
                RenderOptions.SetBitmapScalingMode(sample,BitmapScalingMode.HighQuality);
                slot.Children.Add(sample);
                tile.Children.Add(new Viewbox { Child=slot, Width=pct, Height=pct*1.08 });
                tile.Children.Add(new TextBlock { Text=pct+"%", Foreground=Brushes.White, FontSize=14, TextAlignment=TextAlignment.Center, Margin=new Thickness(0,8,0,18) });
                examples.Children.Add(tile);
            }
            Render(examples,516,225,output,"sizes");
        }
        var placement=new MatrixTransform(Animation.Rest);
        actor.RenderTransform=placement;
        RenderOptions.SetBitmapScalingMode(actor,BitmapScalingMode.HighQuality);
        actor.Children.Add(pose); actor.Children.Add(scene); stage.Children.Add(actor);
        int total=0, top0=0, bottom0=0;
        long area0=0;
        foreach (var name in new[]{"pat","invite","running-right","settle","jumping","nap","fishing","waving","study","tea"})
        {
            bool special=PetActivity.Duration(name)>0;
            pose.Visibility=special?Visibility.Hidden:Visibility.Visible;
            scene.Visibility=special?Visibility.Visible:Visibility.Collapsed;
            placement.Matrix=Animation.Rest;
            var a=special ? motions["idle"] : motions[name];
            Console.WriteLine("Start "+name+" "+total);
            for(int i=0;;i++)
            {
                double t=i/60.0;
                if(special)
                {
                    if(t>=PetActivity.Duration(name)) break;
                    scene.SetFrame(name,t,a,1);
                    if(name=="fishing" && i==211) Require(scene.TryCatch(t),"catch fish while the float dips");
                }
                else
                {
                    int idx=(int)a.FrameAt(name,(long)(t*1000));
                    if(idx>=a.Frames.Length) break;
                    pose.Source=a.Frames[idx]; placement.Matrix=a.Placement(idx);
                }
                if (name=="jumping" || output!=null)
                {
                    var bmp=Render(stage,100,108,output,total.ToString("D4"));
                    if (name=="jumping")
                    {
                        byte[] data=new byte[100*108*4]; bmp.CopyPixels(data,400,0);
                        int top=108,bottom=0; long area=0;
                        for(int j=3;j<data.Length;j+=4)
                        {
                            area+=data[j];
                            if(data[j]>=128){ top=Math.Min(top,j/400); bottom=j/400; }
                        }
                        if (top<1 || bottom>=107) throw new Exception("jump clipped at "+i);
                        if(i==0) { top0=top;bottom0=bottom;area0=area; }
                        if(i==58)
                        {
                            Console.WriteLine("Jump: top "+top0+" to "+top+", bottom "+bottom0+" to "+bottom+", coverage "+(100.0*area/area0).ToString("F1")+"%");
                            Require(top0-top>=6 && bottom0-bottom>=7 && area>=area0*.93 && area<=area0*1.07,"jump translates without shrinking");
                        }
                    }
                }
                total++;
            }
        }
        Console.WriteLine("Frames "+total);
    }

    // Review the actual WPF drawing at 200% with three timelines on the same clock.
    private static void RenderActivities(string output, XiaobaDesktop.Animation idle)
    {
        var bg = new LinearGradientBrush(Color.FromRgb(22,32,67),Color.FromRgb(45,64,120),35);
        var view = new StackPanel { Orientation=Orientation.Horizontal, Background=bg };
        var scenes = new List<PetActivity>();
        var names = new[] { "study","tea","fishing" };
        foreach(string title in names.Select(name => Program.Actions[name]))
        {
            var stack = new StackPanel { Width=220 };
            var actor = new PetActivity { RenderTransform=new MatrixTransform(Animation.Rest) };
            scenes.Add(actor);
            var frame = new Grid { Width=100, Height=108, ClipToBounds=true };
            frame.Children.Add(actor);
            RenderOptions.SetBitmapScalingMode(frame,BitmapScalingMode.HighQuality);
            stack.Children.Add(new Viewbox { Child=frame, Width=200,Height=216,Margin=new Thickness(0,3,0,0) });
            stack.Children.Add(new TextBlock { Text=title, Foreground=Brushes.AliceBlue, FontSize=16,
                FontFamily=new FontFamily("Microsoft YaHei UI"), TextAlignment=TextAlignment.Center,Margin=new Thickness(0,10,0,0) });
            view.Children.Add(stack);
        }
        for (int f=0;f<486;f++)
        {
            double seconds=f/60.0;
            for (int j=0;j<3;j++)
            {
                double local=Math.Max(0,Math.Min(PetActivity.Duration(names[j]), seconds-(j==0?.65:j==1?1.15:0)));
                scenes[j].SetFrame(names[j],local,idle);
            }
            if(f==211) Require(scenes[2].TryCatch(seconds),"gold fish preview");
            Render(view,660,274,output,"preview-"+f.ToString("D4"));
        }
    }
}
