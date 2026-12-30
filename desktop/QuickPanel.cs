using System;
using System.Collections.Generic;
using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shapes;

namespace XiaobaDesktop
{
    // A single surface for tools, actions and preferences. No hover-only flyouts.
    internal sealed class QuickPanel : Window
    {
        internal const double PanelWidth = 312;
        private readonly Grid root;
        private readonly PetOptions options;
        private readonly Action<string> run;
        private readonly Dictionary<string, Button> controls = new Dictionary<string, Button>();
        private readonly int catches;
        private readonly string petName;
        private string page = "Overview";
        private string feeling;
        private bool ended;

        private static readonly Dictionary<string, string> paths = new Dictionary<string, string> {
            {"stretch","M3,4 Q12,19 21,4 M12,12 V21 M9,5 A3,3 0 1 0 15,5 A3,3 0 1 0 9,5"},
            {"write","M4,16 L16,4 Q18,2 20,4 Q22,6 20,8 L8,20 L3,21 Z M14,6 L18,10 M13,21 H21"},
            {"rain","M5,13 Q0,12 3,7 Q4,5 7,5 C10,-1 18,3 18,6 Q24,7 21,12 L19,13 H5 M8,16 L6,19 M13,16 L10,21 M18,16 L16,19"},
            {"groom","M3,8 Q3,4 6,4 H20 V8 L12,9 V20 Q9,23 8,20 V10 H3 Z M5,10 V14 M14,13 L17,16 M17,13 L14,16"},
            {"catch","M7,14 Q14,3 22,14 Q13,25 7,14 L2,10 V18 Z M17,13 V14 M12,3 L13,6 M7,6 L4,4 M18,6 L20,3"},
            {"room","M2,11 L12,3 L22,11 M5,9 V20 H19 V9 M10,20 V14 H14 V20 M16,6 V3 H19 V9"},
            {"tank","M3,5 H21 M5,5 C-1,14 5,20 8,20 H16 C19,20 25,14 19,5 M4,10 Q8,8 12,10 Q16,12 20,10 M11,16 Q12,12 16,13 Q15,17 11,16 Z M8,14 L11,16 9,18"},
            {"lake","M8,5 H16 Q20,5 21,10 L22,16 C23,21 19,21 17,18 L15,15 H9 L7,18 C5,21 1,21 2,16 L3,10 Q4,5 8,5 Z M6,10 H10 M8,8 V12 M15,11 v.4 M18,9 v.4"},
            {"close","M6,6 L18,18 M18,6 L6,18"},
            {"back","M19,12 H5 M12,5 L5,12 12,19"},
            {"options","M3,7 H7 M11,7 H21 M3,17 H13 M17,17 H21 M7,7 A2,2 0 1 0 11,7 A2,2 0 1 0 7,7 M13,17 A2,2 0 1 0 17,17 A2,2 0 1 0 13,17"},
            {"minus","M5,12 H19"}, {"plus","M5,12 H19 M12,5 V19"},
            {"companion","M3,13 A9,9 0 1 0 21,13 A9,9 0 1 0 3,13 M12,9 V13 L15,15 M9,2 H15 M12,2 V4 M18,6 L20,4"},
            {"messages","M5,3 H19 Q22,3 22,6 V15 Q22,18 19,18 H11 L5,22 V18 Q2,18 2,15 V6 Q2,3 5,3 Z M7,9 H17 M7,13 H13"},
            {"mind","M12,21 C10,19 3,14 3,8 A5,5 0 0 1 12,5 A5,5 0 0 1 21,8 C21,14 14,19 12,21 Z M4,12 H8 L10,9 13,15 15,12 H20"},
            {"mail","M4,5 H20 Q22,5 22,7 V17 Q22,19 20,19 H4 Q2,19 2,17 V7 Q2,5 4,5 Z M3,7 L12,13 21,7"},
            {"silent","M5,6 Q3,10 3,17 L2,18 H19 M8,4 Q17,0 19,10 V13 M9,21 Q12,24 15,21 M2,2 L22,22"},
            {"bell","M5,10 Q5,4 12,4 Q19,4 19,10 V14 L21,18 H3 L5,14 Z M12,2 V4 M9,21 Q12,23 15,21"},
            {"waving","M8,13 L4,8 Q3,6 5,6 L10,11 L6,4 Q6,2 8,3 L13,9 L11,3 Q11,1 13,2 L17,9 L16,5 Q17,3 18,5 L21,12 C23,21 13,25 7,20 L2,15 Q2,12 5,14 L9,16 M20,2 Q23,3 23,6 M2,18 Q2,21 6,22"},
            {"fishing","M8,12 C11,6 18,5 22,12 C18,19 11,18 8,12 L2,7 Q4,12 2,17 Z M16,7 Q13,12 16,17 M18,11 V11.4 M11,4 L12,2 M7,5 L6,3"},
            {"nap","M18,16 A8,8 0 0 1 8,5 A8.5,8.5 0 1 0 18,16 Z M14,4 H20 L14,10 H20"},
            {"pat","M12,21 C10,19 2,14 2,8 A5.4,5.4 0 0 1 12,5 A5.4,5.4 0 0 1 22,8 C22,14 14,19 12,21 Z M6,9 Q6,6 9,6"},
            {"tea","M3,9 H17 V14 Q17,20 10,20 Q3,20 3,14 Z M17,10 H19 Q24,13 19,16 H17 M2,22 H19 M7,6 Q9,5 7,2 M12,6 Q14,5 12,2"},
            {"study","M2,5 Q8,3 12,7 Q16,3 22,5 V19 Q16,17 12,21 Q8,17 2,19 Z M12,7 V21 M5,9 L9,10 M15,10 L19,9"},
            {"jumping","M12,17 V3 M6,9 L12,3 18,9 M4,19 Q12,23 20,19"},
            {"running","M8,8 V5 Q8,3 10,3 H14 Q16,3 16,5 V8 M2,8 H22 V20 H2 Z M2,12 Q12,17 22,12 M12,13 V16"},
            {"running-left","M21,12 H3 L9,6 M3,12 L9,18 M13,7 H19 M13,17 H19"},
            {"running-right","M3,12 H21 L15,6 M21,12 L15,18 M5,7 H11 M5,17 H11"},
            {"review","M3,12 A9,9 0 1 0 21,12 A9,9 0 1 0 3,12 M8,12 L11,15 16,9"},
            {"waiting","M5,3 H19 Q19,9 13,12 Q19,15 19,21 H5 Q5,15 11,12 Q5,9 5,3 Z M9,7 H15"},
            {"failed","M3,12 A9,9 0 1 0 21,12 A9,9 0 1 0 3,12 M8,10 V11 M16,10 V11 M8,17 Q12,13 16,17"},
            {"invite","M3,12 A9,9 0 1 0 21,12 A9,9 0 1 0 3,12 M8,10 V11 M16,10 V11 M8,15 Q12,19 16,15"},
            {"idle","M4,15 Q1,10 6,8 Q10,1 17,6 Q25,7 21,15 Q18,20 12,20 Q6,20 4,15 M8,12 Q9,14 10,12 M14,12 Q15,14 16,12"}
        };

        private static Brush Paint(string hex)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            brush.Freeze();
            return brush;
        }

        internal new static Viewbox Icon(string key, Brush color, double size)
        {
            var box = new Canvas { Width=24, Height=24, IsHitTestVisible=false };
            box.Children.Add(new Path { Data=Geometry.Parse(paths[key]), Stroke=color,
                StrokeThickness=size<19 ? 1.95 : 1.7, StrokeLineJoin=PenLineJoin.Round,
                StrokeStartLineCap=PenLineCap.Round, StrokeEndLineCap=PenLineCap.Round });
            return new Viewbox { Width=size, Height=size, Child=box, IsHitTestVisible=false };
        }

        private T Get<T>(string name) where T:FrameworkElement { return (T)root.FindName(name); }
        private Button Wire(string name, Action click)
        {
            var b=Get<Button>(name);
            b.Click += delegate { click(); };
            return b;
        }

        private void Choose(string key)
        {
            if (IsVisible) Close();
            run(key);
        }

        private void Navigate(string name)
        {
            page=name;
            bool home=page=="Overview";
            foreach(string key in new[]{"Overview","Activities","Preferences"})
                Get<FrameworkElement>(key).Visibility = page==key ? Visibility.Visible : Visibility.Collapsed;
            foreach(string key in new[]{"Identity","Unread","Options"})
                Get<FrameworkElement>(key).Visibility=home ? Visibility.Visible : Visibility.Collapsed;
            Get<Button>("Back").Visibility=home ? Visibility.Collapsed : Visibility.Visible;
            Get<TextBlock>("Heading").Text=home?petName:name=="Activities"?"全部动作":"偏好设置";
            Get<TextBlock>("Status").Text=home?feeling:name=="Activities"?
                "本次钓到 " + catches + " 条金鱼":"调整互动、提醒与更新";
            Get<ScrollViewer>("Scroll").ScrollToTop();
            if(IsVisible && IsActive) (home ? Get<Button>("More") : Get<Button>("Back")).Focus();
        }

        private void ReturnOrClose()
        {
            if(page=="Overview") Close();
            else Navigate("Overview");
        }

        private Button Tile(string key, string label, string glyph, string color, string background, bool wide)
        {
            var button = new Button { Background=Paint(background), Margin=new Thickness(2),
                Padding=wide ? new Thickness(9,3,2,3) : new Thickness(1,2,1,2),
                HorizontalContentAlignment=wide ? HorizontalAlignment.Left : HorizontalAlignment.Center };
            var content = new StackPanel { Orientation=wide ? Orientation.Horizontal : Orientation.Vertical };
            var icon=Icon(glyph,Paint(color),wide?17:22);
            icon.Margin = wide?new Thickness(0,0,7,0):new Thickness(0,0,0,4);
            content.Children.Add(icon);
            content.Children.Add(new TextBlock { Text=label,FontSize=12.5,VerticalAlignment=VerticalAlignment.Center });
            button.Content=content;
            button.Tag=key;
            button.Click+=delegate { Choose(key); };
            AutomationProperties.SetName(button,label);
            if(key=="fishing") button.ToolTip="浮漂旁出现金色感叹号时点小巴，可钓起金鱼";
            if(key=="lake") button.ToolTip="鱼群派对 · 星湖夜钓 · 水族箱";
            return button;
        }

        private Button Toggle(string key,string label)
        {
            var btn=new Button { MinHeight=32, Padding=new Thickness(7,2,7,2), HorizontalContentAlignment=HorizontalAlignment.Stretch,Tag=key };
            btn.Click += delegate { run(key); };
            AutomationProperties.SetName(btn,label);
            controls[key]=btn;
            var row=new DockPanel();
            var toggle=new Border { Height=19, Width=33, CornerRadius=new CornerRadius(10), Padding=new Thickness(3),
                Child=new Border { Width=13, Height=13, CornerRadius=new CornerRadius(7), Background=Brushes.White } };
            DockPanel.SetDock(toggle,Dock.Right);
            row.Children.Add(toggle);
            row.Children.Add(new TextBlock { Text=label, VerticalAlignment=VerticalAlignment.Center,
                TextWrapping=TextWrapping.Wrap, Margin=new Thickness(0,0,6,0) });
            btn.Content=row;
            return btn;
        }

        private void SetFlag(string key,bool enabled)
        {
            var btn=controls[key];
            var toggle=(Border)((DockPanel)btn.Content).Children[0];
            toggle.Background=Paint(enabled?"#3F64D7":"#9AA9C1");
            ((Border)toggle.Child).HorizontalAlignment=enabled?HorizontalAlignment.Right:HorizontalAlignment.Left;
            AutomationProperties.SetItemStatus(btn,enabled?"开":"关");
        }

        private void RefreshSpeech(bool muted)
        {
            var status=Get<TextBlock>("SpeechStatus");
            status.Text=options.Speech==0 ? "" : muted ? "今天已暂停" : !options.Automatic ? "随上方开关暂停" : "";
            status.Visibility=status.Text.Length>0 ? Visibility.Visible : Visibility.Collapsed;
            for(int mode=0; mode<=2; mode++)
            {
                var choice=Get<RadioButton>("Speech"+mode);
                choice.IsChecked=mode==options.Speech;
                AutomationProperties.SetItemStatus(choice,mode==options.Speech ? status.Text : "");
            }
        }

        private string state;
        internal void Refresh(string mood, bool unread, DateTime quietUntil)
        {
            feeling = String.IsNullOrWhiteSpace(mood) ? "悠闲" : mood;
            if (page=="Overview") Get<TextBlock>("Status").Text=feeling;
            bool quiet=quietUntil>DateTime.UtcNow;
            bool muted=options.SpeechMutedOn.Date==DateTime.Today;
            string id = unread+"|"+quiet+"|"+quietUntil.Ticks+"|"+options.Percent+"|"+options.Automatic+
                "|"+options.Prioritize+"|"+options.Aware+"|"+options.AutoUpdate+"|"+options.Speech+"|"+muted;
            if(state==id) return;
            state=id;
            var read=Get<Button>("Unread");
            read.Content=unread?"● 未读":"未读";
            read.Foreground=Paint(unread?"#284DB9":"#617298");
            AutomationProperties.SetName(read,unread?"有未读消息":"查看未读消息");
            var mute=Get<Button>("Quiet");
            string text=quiet ? "至 "+quietUntil.ToLocalTime().ToString("HH:mm") : "免打扰 1 小时";
            var content=new StackPanel {Orientation=Orientation.Horizontal};
            var bell=Icon(quiet?"silent":"bell",Paint(quiet?"#3557CB":"#5B6F97"),17);
            bell.Margin=new Thickness(0,0,5,0);
            content.Children.Add(bell);
            content.Children.Add(new TextBlock {Text=text,VerticalAlignment=VerticalAlignment.Center,FontSize=12.5});
            mute.Content=content;
            mute.Background=quiet?Paint("#EAF0FF"):Brushes.Transparent;
            mute.ToolTip=quiet?"点击恢复提醒":"暂停提醒与主动动作一小时";
            AutomationProperties.SetName(mute,quiet?"恢复提醒，当前免打扰"+text:text);
            Get<Button>("Smaller").IsEnabled=options.Percent>100;
            Get<Button>("Bigger").IsEnabled=options.Percent<200;
            Get<Button>("Size").Content=options.Percent+"%";
            SetFlag("auto",options.Automatic);
            RefreshSpeech(muted);
            SetFlag("priority",options.Prioritize);
            SetFlag("sense",options.Aware);
            SetFlag("autoUpdate",options.AutoUpdate);
            Get<System.Windows.Shapes.Ellipse>("Presence").Fill=Paint(quiet?"#E69D45":"#20B494");
        }

        internal void RefreshUpdate(string status, string availableVersion, bool busy)
        {
            Version target;
            bool available=Version.TryParse(availableVersion,out target) && UpdateFeed.CanUpgrade(Program.Version,Program.DisplayVersion,target);
            var overview=Get<Button>("OverviewUpdate");
            var install=Get<Button>("InstallUpdate");
            var message=Get<TextBlock>("UpdateStatus");
            bool hasStatus=!String.IsNullOrWhiteSpace(status);
            message.Text=status;
            message.Visibility=hasStatus ? Visibility.Visible : Visibility.Collapsed;
            Get<Button>("CheckUpdate").IsEnabled=!busy;
            overview.Visibility=install.Visibility=available ? Visibility.Visible : Visibility.Collapsed;
            Get<DockPanel>("NewRelease").Visibility=install.Visibility;
            overview.IsEnabled=install.IsEnabled=available && !busy;
            string label=available ? "新版本 "+availableVersion : "";
            Get<TextBlock>("AvailableVersion").Text=label;
            bool retry=available && !busy && hasStatus;
            overview.ToolTip=retry ? status : null;
            if(!available) overview.Content=null;
            else if(busy) overview.Content=status;
            else overview.Content=retry ? "更新未完成  ·  点击重试" : label+"  ·  更新并重启";
        }

        internal QuickPanel(PetOptions options, ImageSource portrait, int caught, Action<string> action, string nickname="小巴")
        {
            this.options=options;
            petName=nickname;
            run=action;
            catches=caught;
            WindowStyle=WindowStyle.None;
            ResizeMode=ResizeMode.NoResize;
            AllowsTransparency=true;
            ShowInTaskbar=false;
            Topmost=true;
            Background=Brushes.Transparent;
            Title="小巴 · 快捷菜单";
            Width=PanelWidth; SizeToContent=SizeToContent.Height;
            using (var input=Assembly.GetExecutingAssembly().GetManifestResourceStream("QuickPanel.xaml"))
                root=(Grid)XamlReader.Load(input);
            root.Resources[typeof(ScrollBar)] = RecentBubble.VerticalScrollStyle;
            Content=root;
            Get<Image>("Face").Source=portrait;
            Get<TextBlock>("Heading").Text=petName;
            Wire("Options",delegate { Navigate("Preferences"); }).Content=Icon("options",Paint("#485E89"),19);
            Wire("CloseMenu",Close).Content=Icon("close",Paint("#61759A"),17);
            Wire("Back",ReturnOrClose).Content=Icon("back",Paint("#3F5BC2"),20);
            Wire("Unread",delegate { Choose("unread"); });
            Wire("More",delegate { Navigate("Activities"); });
            Wire("Smaller",delegate { run("smaller"); }).Content=Icon("minus",Paint("#405785"),16);
            Wire("Bigger",delegate { run("bigger"); }).Content=Icon("plus",Paint("#405785"),16);
            Wire("Size",delegate { run("resetSize"); });
            Wire("Quiet",delegate { run("quiet"); });
            Wire("CheckUpdate",delegate { run("checkUpdate"); });
            Wire("InstallUpdate",delegate { run("installUpdate"); });
            Wire("OverviewUpdate",delegate { run("installUpdate"); });
            Get<TextBlock>("CurrentVersion").Text=(Program.DisplayVersion.Contains("-preview.") ? "预览版 " : "正式版 ")+Program.DisplayVersion;
            Get<Button>("CheckUpdate").ToolTip="只检查更新的正式版本，预览版请从 GitHub 发行页下载。";
            Wire("ExitPet",delegate { Choose("exit"); });
            Wire("RecallPet",delegate { Choose("recall"); });
            var tools=Get<UniformGrid>("Tools").Children;
            tools.Add(Tile("companion","陪伴","companion","#305CD3","#EAF0FF",false));
            tools.Add(Tile("messages","消息","messages","#087F87","#E5F7F6",false));
            tools.Add(Tile("mind","感知记忆","mind","#7652BF","#F2EEFF",false));
            tools.Add(Tile("room","小屋","room","#B75555","#FFECE4",false));
            var quick=Get<UniformGrid>("Shortcuts").Children;
            var palette=new[]{"#DB8353","#1A87A2","#DE607F","#6266C4"};
            int index=0;
            foreach(string key in new[]{"waving","lake","pat","nap"})
                quick.Add(Tile(key,key=="lake"?"一起玩":Program.Actions[key],key,palette[index++],"#F6F8FD",false));
            foreach(var item in Program.Actions)
            {
                var button=Tile(item.Key,item.Value,item.Key,"#4163BF","#F5F8FF",true);
                button.Height=29;
                button.Margin=new Thickness(2,1,2,1);
                Get<UniformGrid>("Activities").Children.Add(button);
            }
            var flags=Get<StackPanel>("Flags").Children;
            flags.Insert(0,Toggle("auto","空闲时自己玩"));
            // Click fires even when reselecting today's paused frequency.
            foreach(string key in new[]{"0","1","2"})
            {
                var choice=Get<RadioButton>("Speech"+key);
                AutomationProperties.SetHelpText(choice,(string)Get<DockPanel>("SpeechRow").ToolTip);
                choice.Click+=delegate { run("speech"+key); };
            }
            flags.Add(Toggle("priority","优先提醒失败和待处理任务"));
            flags.Add(Toggle("sense","环境感知"));
            flags.Add(Toggle("autoUpdate","自动检查更新"));
            RefreshUpdate(null,null,false);
            Refresh("悠闲",false,DateTime.MinValue);
            Closing += delegate { ended=true; };
            Deactivated += delegate { if(!ended && IsVisible) Close(); };
            PreviewKeyDown += delegate(object sender,KeyEventArgs e) {
                if(e.Key==Key.Escape || e.Key==Key.Back) { e.Handled=true; ReturnOrClose(); }
            };
        }
    }
}
