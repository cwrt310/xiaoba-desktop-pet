using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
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
            if (args[0] == "mail") CheckMail();
            else if (args[0] == "inbox") CheckInbox();
            else if (args[0] == "interaction") CheckInteraction();
            else if (args[0] == "priority") CheckPriority();
            else if (args[0] == "query") QueryChecks.Run();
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

    private static RenderTargetBitmap Render(FrameworkElement view, int w, int h, string output, string name)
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
            Grid g;
            using (var s = typeof(Program).Assembly.GetManifestResourceStream("MessageCenter.xaml"))
                g = (Grid)XamlReader.Load(s);
            System.Windows.Documents.TextElement.SetFontFamily(g,new FontFamily("Segoe UI, Microsoft YaHei UI"));
            System.Windows.Documents.TextElement.SetFontSize(g,14);
            var back=(Button)g.FindName("BackToSource");
            var body=(TextBox)g.FindName("Body");
            var reading=(ScrollViewer)g.FindName("Reading");
            var sources=(ComboBox)g.FindName("Sources");
            sources.Items.Add("全部来源"); sources.SelectedIndex=0;
            var results=(ListBox)g.FindName("Results");
            results.ItemsSource = new[] {
                new {Source="编译器", Badge="● 未读 · 失败",Failed=true,Title="构建需要检查",Received="12:12"},
                new {Source="Codex",Badge="已完成",Failed=false,Title="Codex 已回答",Received="11:30"} };
            results.SelectedIndex=0;
            ((TextBlock)g.FindName("Count")).Text="显示 2   ·   未读 1   ·   共 2";
            ((Button)g.FindName("MarkResults")).IsEnabled=true;
            ((TextBlock)g.FindName("Metadata")).Text="编译器  ·  失败  ·  12:12";
            ((TextBlock)g.FindName("Headline")).Text=String.Concat(Enumerable.Repeat("自动构建测试记录",16)).Substring(0,n);
            body.Text="任务中止，请查看日志。"+new string('文',1400);
            back.Visibility=Visibility.Visible;
            Render(g,490,300,output,"layout-"+n);
            double y=back.TranslatePoint(new Point(),g).Y;
            Require(body.ActualHeight>0 && body.TranslatePoint(new Point(),reading).Y < reading.ViewportHeight &&
                reading.ViewportHeight>40 && reading.ScrollableHeight>0 &&
                y > 0 && y+back.ActualHeight<=300, "scrollable body and fixed link at "+n);
            reading.ScrollToBottom();
            Render(g,490,300,output,"scroll-"+n);
            Require(reading.VerticalOffset>0 && Math.Abs(y-back.TranslatePoint(new Point(),g).Y)<.1,
                "fixed link while scrolling at "+n);
            if (n==46)
            {
                ((TextBlock)g.FindName("Headline")).Text="构建需要检查";
                ((TextBlock)g.FindName("Destination")).Text="打开 github.com";
                body.Text="Windows 构建未通过。请检查最近一次提交中的动画目录。\n\n自动测试记录已保存，可返回项目查看详细日志。";
                reading.ScrollToTop();
                Render(g,700,455,output,"center");
            }
        }
    }

    private static void CheckMotion(string output)
    {
        var mood=new PetMood();
        Require(mood.Suggest(75000)=="invite" && mood.Suggest(76000)==null,"invitation cooldown");
        Require(mood.Describe(250000)=="困了" && mood.Suggest(250000)=="nap","sleep after inactivity");
        mood.Touch(260000);
        Require(mood.Describe(260001)=="开心" && mood.Describe(299999)=="悠闲","emotion recovery");
        var motions=Animation.Load();
        MotionChecks.Run(motions);
        var idle = motions["idle"];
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
        foreach (var name in new[]{"pat","invite","running-right","settle","jumping","nap","fishing","waving"})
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
}
