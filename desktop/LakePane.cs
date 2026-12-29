using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace XiaobaDesktop
{
    internal sealed partial class CompanionWindow
    {
        private static readonly string[] Stories = {
            "它的尾巴像一小片晚霞。", "它喜欢躲进睡莲的影子里。",
            "数数看，背上有几瓣桃花？", "别紧张，我也会鼓起脸颊！",
            "它一转身，月亮就多了一弯。", "你看，它在水底飞呢。"
        };
        private static readonly string[] Hints = {
            "第一位来打招呼的湖中朋友。", "水草里闪过了一道薄荷色的光。",
            "湖面有花瓣在逆流游动。", "一团小星星，紧张时会变圆。",
            "月亮的倒影好像长出了尾巴。", "听说湖底也有极光。"
        };
        private readonly Stopwatch lakeTime = new Stopwatch();
        private Dictionary<string, Animation> sprites;
        private LakeScene scene;
        internal LakeGame Game { get; private set; }
        private bool lakeLive, lakePaused, lakeKey;
        private UIElement lakeMouse;
        private int highlighted = -1, lastGuide = -1;
        private readonly Button[] tiles = new Button[LakeBook.Species];
        private Button lakeAction;
        private ScrollViewer lakePage;
        private readonly Brush normalAction = PanelTheme.Paint("#365ADC");
        private readonly Brush goAction = PanelTheme.Paint("#087C77");
        private readonly Brush biteAction = PanelTheme.Paint("#C65B1F");

        private void InitLake(Dictionary<string, Animation> shared)
        {
            sprites = shared;
            lakePage = Part<ScrollViewer>("LakeView");
            InitPlayroom();
            lakeAction = Part<Button>("LakeAction");
            lakePage.SizeChanged += delegate { LayoutPlayroom(); };
            Activated += delegate { SyncLake(); };
            Deactivated += delegate { if (activity!=Activity.Garden) StopLake(); };
            StateChanged += delegate { SyncLake(); };
            IsVisibleChanged += delegate { SyncLake(); };
            Closed += delegate { StopLake(); };
            ClickOn("LakePause", ToggleLakePause);
            Part<CheckBox>("LakeHelp").Click += delegate {
                Game.Help = Part<CheckBox>("LakeHelp").IsChecked == true;
                lakeAction.Focus();
                RefreshLake();
            };
            foreach (var element in new FrameworkElement[] { lakeAction, Part<Grid>("LakeBoard") })
            {
                element.PreviewMouseLeftButtonDown += LakeDown;
                element.PreviewMouseLeftButtonUp += delegate(object sender, MouseButtonEventArgs e) {
                    if (lakeMouse != sender) return;
                    e.Handled = true;
                    LakeRelease();
                };
                element.LostMouseCapture += delegate { if (lakeMouse == element) LakeRelease(); };
            }
            // Invoking through accessibility or Enter is a tap. Mouse and Space also support holding.
            lakeAction.Click += delegate { if (Game != null && !Game.Held) { LakePress(); LakeRelease(); } };
            PreviewKeyDown += delegate(object sender, KeyEventArgs e) {
                if (current != PanelPage.Lake || activity != Activity.Fishing || e.Key != Key.Space || Keyboard.Modifiers != ModifierKeys.None) return;
                if (!lakeAction.IsKeyboardFocused && Keyboard.FocusedElement is ButtonBase) return;
                e.Handled = true;
                if (e.IsRepeat || lakeMouse != null || lakeKey) return;
                lakeKey = true;
                LakePress();
            };
            PreviewKeyUp += delegate(object sender, KeyEventArgs e) {
                if (!lakeKey || e.Key != Key.Space) return;
                e.Handled = true;
                LakeRelease();
            };
        }

        internal void OpenLake()
        {
            if (Game == null)
            {
                Game = new LakeGame(Collection, new Random());
                scene = new LakeScene(Game, PlaySprites);
                Part<Viewbox>("LakeFrame").Child = scene;
                var gallery = Part<UniformGrid>("LakeGallery");
                for (int i = 0; i < tiles.Length; i++)
                {
                    int index = i;
                    var tile = tiles[i] = new Button { Padding = new Thickness(0,4,0,5),
                        Margin = new Thickness(2,0,2,0), MinHeight = 68 };
                    tile.Click += delegate { SelectFish(index); };
                    gallery.Children.Add(tile);
                }
                PopulateBook();
                RefreshLake();
            }
            ShowActivity(Activity.Fishing);
        }

        private void SyncLake()
        {
            if (closed || current != PanelPage.Lake || (!IsActive && activity!=Activity.Garden) || !IsVisible ||
                WindowState == WindowState.Minimized || (activity == Activity.Fishing && lakePaused))
            {
                StopLake();
                return;
            }
            if (lakeLive) return;
            lakeLive = true;
            lakeTime.Restart();
            CompositionTarget.Rendering += LakeFrame;
        }

        private void StopLake()
        {
            if (lakeLive) CompositionTarget.Rendering -= LakeFrame;
            lakeLive = false;
            lakeTime.Reset();
            LakeRelease();
        }

        private void LakeFrame(object sender, EventArgs e)
        {
            double elapsed = lakeTime.Elapsed.TotalSeconds;
            // Keep idle scenery inexpensive, and respond to active casts at display cadence.
            bool fast = activity == Activity.Fishing ? Game.Active : activity == Activity.Party && board.Animating;
            if (!lakeLive || elapsed < (fast ? .009 : IsActive ? .031 : .075)) return;
            lakeTime.Restart();
            if (activity == Activity.Garden) tank.Advance(Math.Min(elapsed,.1));
            else if (activity == Activity.Party) TickParty(elapsed);
            else TickLake(elapsed);
        }

        internal void TickLake(double seconds)
        {
            if (lakePaused || current != PanelPage.Lake || activity != Activity.Fishing) return;
            var old = Game.Phase;
            Game.Advance(seconds);
            scene.InvalidateVisual();
            if (old != Game.Phase)
            {
                if (Game.Phase == LakePhase.Landing)
                {
                    if (Game.Saved)
                    {
                        highlighted = Game.Kind;
                        PopulateBook();
                    }
                    if (IsActive && !context.Suppress && !model.SilentAt(DateTime.UtcNow) &&
                        Messages.QuietUntil() <= DateTime.UtcNow) changed("jumping");
                }
                RefreshLake();
            }
            else if (Game.Phase == LakePhase.Reel && Guide() != lastGuide) RefreshLake();
        }

        private void ToggleLakePause()
        {
            lakePaused = !lakePaused;
            SyncLake();
            RefreshLake();
            lakeAction.Focus();
        }

        private void LakeDown(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            if (lakeMouse != null || lakeKey) return;
            lakeAction.Focus();
            var element = (UIElement)sender;
            if (!element.CaptureMouse()) return;
            lakeMouse = element;
            LakePress();
        }

        private void LakePress()
        {
            if (lakePaused) { ToggleLakePause(); return; }
            Game.Press();
            RefreshLake();
        }

        private void LakeRelease()
        {
            lakeKey = false;
            var element = lakeMouse;
            lakeMouse = null;
            if (element != null && element.IsMouseCaptured) element.ReleaseMouseCapture();
            if (Game == null || !Game.Held) return;
            Game.Release();
            RefreshLake();
        }

        private int Guide()
        {
            if (Game.Help) return 3;
            if (Game.InZone) return 0;
            return Game.Tension < Game.Center ? 1 : 2;
        }

        private void RefreshLake()
        {
            Label("LakeSession", "本次 " + Game.Caught + " 条");
            ShowPart("LakeCurtain", lakePaused);
            Part<Button>("LakePause").Content = lakePaused ? "继续" : "暂停";
            lastGuide = Guide();
            string action, line, hint;
            Brush color = normalAction;
            if (lakePaused)
            {
                action = "继续"; line = "我帮你看着浮漂。"; hint = "这一竿还在，随时都能继续。";
            }
            else switch (Game.Phase)
            {
                case LakePhase.Cast:
                    action = "抛竿中"; line = "走你，落到月光旁边！"; hint = "现在可以松手了。";
                    break;
                case LakePhase.Wait:
                    action = "等一等";
                    line = Game.Missed > 0 ? "它又游回来了，再等一下。" : "嘘，水下有个小影子。";
                    hint = Game.Held ? "先松开，等金色感叹号亮起再按。" : "金色感叹号出现时，点一下提竿。";
                    break;
                case LakePhase.Bite:
                    color = biteAction; action = "提竿！"; line = "咬钩啦，就是现在！";
                    hint = Game.Held ? "快松开，再按一下！" : "点击湖面、提竿按钮或按空格。";
                    break;
                case LakePhase.Reel:
                    color = Game.InZone || Game.Help ? goAction : normalAction;
                    action = Game.Help ? "小巴收线中" : Game.Held ? "松开回线" : "按住收线";
                    line = Game.Help ? "交给我，你猜会是哪种鱼？" :
                        lastGuide == 1 ? "按住，白点往右走。" : lastGuide == 2 ? "松开一点，让白点往左。" : "对啦，让白点留在绿色区里！";
                    hint = Game.Help ? "白点进了绿色区，进度条就会增长。" : "按住向右，松开向左，在绿色区攒满进度。";
                    break;
                case LakePhase.Landing:
                    action = "出水啦"; line = "钓到了！"; hint = "让我看看这条有多长……";
                    break;
                case LakePhase.Caught:
                    action = "再来一竿";
                    line = LakeBook.Names[Game.Kind] + "  ·  " + Game.Size + " 厘米" +
                        (!Game.Saved ? "  ·  未保存" : Game.NewFish ? "  ·  新发现" : Game.Best ? "  ·  新纪录" : "");
                    hint = !Game.Saved ? "图鉴暂时无法写入，已保留原文件。" :
                        Game.NewFish && Game.Book.Discovered == LakeBook.Species ? "六种鱼都见过啦！谢谢你陪我逛完星湖。" : Stories[Game.Kind];
                    break;
                default:
                    action = "抛竿";
                    line = "今晚，陪我钓一条星湖的鱼吧。";
                    hint = Game.Help ? "你来抛竿、提竿，我帮你收线。" : "点湖面或按空格，看到金色感叹号再提竿。";
                    break;
            }
            Label("LakeCall", line);
            Label("LakeHint", hint);
            lakeAction.Content = action;
            lakeAction.Background = color;
            AutomationProperties.SetName(lakeAction, action);
            AutomationProperties.SetHelpText(lakeAction, hint);
        }

        private void PopulateBook()
        {
            var book = Game.Book;
            Label("LakeFound", book.Discovered + " / " + LakeBook.Species);
            Label("LakeTotal", "累计钓获 " + book.Total + " 条");
            for (int i=0; i < tiles.Length; i++)
            {
                bool have = book.Count(i) > 0;
                var content = new StackPanel();
                content.Children.Add(new Image { Width=54,Height=39, Source=LakeFish.Image(i,!have),
                    Stretch=Stretch.Uniform, Margin=new Thickness(0,1,0,3) });
                string name = have ? LakeBook.Names[i] : "未发现";
                content.Children.Add(new TextBlock { Text=name, FontSize=12, TextAlignment=TextAlignment.Center,
                    Foreground = PanelTheme.Paint(have ? "#263D66" : "#65779C") });
                tiles[i].Content = content;
                tiles[i].ToolTip = have ? Detail(i) : Hints[i];
                AutomationProperties.SetName(tiles[i], name + " " + tiles[i].ToolTip);
            }
            SelectFish(highlighted);
        }

        private string Detail(int i)
        {
            return LakeBook.Names[i] + "  ·  " + Game.Book.Count(i) + " 条  ·  最长 " + Game.Book.Best(i) + " 厘米";
        }

        private void SelectFish(int index)
        {
            highlighted = index;
            for (int i=0; i<tiles.Length; i++)
            {
                tiles[i].Background = PanelTheme.Paint(i==index ? "#E6F7F3" : Game.Book.Count(i)>0 ? "#EDF4FF" : "#F3F6FC");
                tiles[i].BorderBrush = i==index ? PanelTheme.Paint("#6CCBBA") : Brushes.Transparent;
            }
            Label("LakeDetail", Game.Book.Unavailable ? "暂时无法读取图鉴，已保留原文件。重开面板可重试。" :
                index < 0 ? "点亮六种鱼，点图鉴可看线索和最长纪录。" :
                Game.Book.Count(index) > 0 ? Detail(index) : "小巴的线索  ·  " + Hints[index]);
        }
    }
}
