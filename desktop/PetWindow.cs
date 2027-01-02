using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Forms = System.Windows.Forms;
using Microsoft.Win32;

namespace XiaobaDesktop
{
    internal sealed partial class PetWindow : Window
    {
        private readonly Dictionary<string, Animation> motions = Animation.Load();
        private PetWardrobe clothes;
        private readonly DayRoutine desktopLife=new DayRoutine();
        private readonly DesktopIntent intent;
        private readonly RoomBond bond=new RoomBond();
        private readonly RoomDelight desktopDelight=new RoomDelight();
        private readonly Viewbox delightLayer = new Viewbox { Width=PetLayout.Width, VerticalAlignment=VerticalAlignment.Top,
            Stretch=Stretch.Uniform, IsHitTestVisible=false };
        private long delightFrame;
        private bool celebrating;
        private bool waitingForUnlock;
        private Animation IdleLook { get { return clothes==null ? motions["idle"] : clothes.DressedIdle(); } }
        private BitmapSource Dress(BitmapSource frame) { return clothes==null ? frame : clothes.Dressed(frame); }
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private long ElapsedMs
        {
            get {
#if TEST_HARNESS
                if (testTime.HasValue) return testTime.Value;
#endif
                return clock.ElapsedMilliseconds;
            }
        }
        private readonly Image character = new Image();
        private BitmapSource[] waveEntry;
        private readonly MatrixTransform placement = new MatrixTransform(Animation.Rest);
        private readonly PetGaze gaze=new PetGaze();
        private readonly PetMood mood = new PetMood();
        private readonly DragMotion drag = new DragMotion();
        private readonly Grid stage = new Grid { Width = PetLayout.Width, Height = PetLayout.Height, ClipToBounds = true };
        private readonly PetOptions options = PetOptions.Load();
        private readonly DesktopContext context;
        private readonly ChatBridge chats = new ChatBridge();
        private long nextSample;
        private Messages.HeldMail heldMail;
        private DateTime? releaseAt;
        private int attentionStreak;
        private string currentMood;
        private StridePose release;
        private readonly RoomStride stride = new RoomStride { IsHitTestVisible = false, Visibility = Visibility.Collapsed };
        private bool touchedHead;
        private readonly PetActivity activity = new PetActivity { DesktopView=true, IsHitTestVisible = false, Visibility = Visibility.Collapsed };
        private readonly Companion companion = new Companion();
        private readonly EventWaitHandle showCompanion;
        private readonly EventWaitHandle showLake;
        private readonly EventWaitHandle showPlayroom;
        private readonly EventWaitHandle showRoom;
        private CompanionWindow desk;
        private long nextTick;
        private long nextRestore;
        private bool ticking;
        private QuickPanel quick;
        private Rect? trayAnchor, trayArea;
        private MonitorSpace traySpace;
        private bool hasUnread;
        private RecentBubble recent;
        private readonly EventWaitHandle showCenter;
        private readonly EventWaitHandle recall;
        private readonly Dictionary<string, EventWaitHandle> signals;
        private readonly DispatcherTimer timer = new DispatcherTimer();
        private readonly DispatcherTimer idleWake = new DispatcherTimer(DispatcherPriority.Render);
        private readonly DispatcherTimer pendingTap = new DispatcherTimer();
        private long pressTime;
        private bool rendering;
        private readonly FileSystemWatcher inbox = new FileSystemWatcher(Messages.Inbox, "*.json");
        private readonly Button envelope;
        private readonly Button countdown;
        private int catches;
        private readonly Random random = new Random();
        private readonly Forms.NotifyIcon tray = new Forms.NotifyIcon();
        private readonly string position = Path.Combine(Messages.Home, "position.txt");
        private readonly string[] idleGestures = { "fishing", "waving", "nap", "write", "stretch", "groom", "study", "tea" };
        private string motion = "waving";
        private long started, nextPoll, nextGesture, dismissAt;
        private int gesture = -1;
        private bool reading, closed;
        private volatile bool dirty = true;
        private DateTime quietUntil = Messages.QuietUntil();
        private readonly HashSet<string> deferred = new HashSet<string>();
        private Point pointerStart, windowStart;
        private bool pressed;
        private int clicks;
        private Window bubble;
        private string shownFile;

        internal PetWindow(EventWaitHandle recallEvent, EventWaitHandle centerEvent, EventWaitHandle companionEvent,
            EventWaitHandle lakeEvent, EventWaitHandle playroomEvent, EventWaitHandle roomEvent,
            Dictionary<string, EventWaitHandle> playSignals)
        {
            intent=new DesktopIntent(random);
            day=new DesktopDay(bond,random);
            context = new DesktopContext(options, () => DesktopSignals.Sample(options.WatchSystem,options.WatchIdle));
            companion.Assistant.ApplyTo(context);
            int look=new RoomStyle().Saved.Outfit;
            if (look!=0) clothes=new PetWardrobe(look,motions);
            signals = playSignals;
            recall = recallEvent;
            showCenter = centerEvent;
            showCompanion = companionEvent;
            showLake = lakeEvent;
            showPlayroom = playroomEvent;
            showRoom = roomEvent;
            Title = "小巴桌宠";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = options.Pin;
            DesktopPreferences.ReduceMotion=options.Reduced;
            ShowActivated = false;
            ShowInTaskbar = false;
            Width = PetLayout.Width * options.Percent / 100;
            Height = PetLayout.Height * options.Percent / 100;
            var surface = new Grid();
            surface.Children.Add(new Viewbox { Stretch = Stretch.Uniform, Child = stage });
            var actor = new Grid { RenderTransform = placement };
            stage.Children.Add(actor);
            RenderOptions.SetBitmapScalingMode(character, BitmapScalingMode.HighQuality);
            RenderOptions.SetBitmapScalingMode(activity, BitmapScalingMode.HighQuality);
            RenderOptions.SetBitmapScalingMode(stride, BitmapScalingMode.HighQuality);
            actor.Children.Add(character);
            actor.Children.Add(activity);
            actor.Children.Add(stride);
            delightLayer.Child=desktopDelight;
            stage.Children.Add(delightLayer);
            envelope = RecentBubble.ActionButton("", ToggleRecent);
            AutomationProperties.SetName(envelope, "未读消息");
            envelope.ToolTip = "未读消息";
            envelope.Width = 27; envelope.Height = 25; envelope.Padding = new Thickness(0);
            PlaceDelight();
            RenderEnvelope(false);
            envelope.HorizontalAlignment = HorizontalAlignment.Right;
            envelope.VerticalAlignment = VerticalAlignment.Top;
            surface.Children.Add(envelope);
            countdown = RecentBubble.ActionButton("", OpenCompanion);
            countdown.HorizontalAlignment = HorizontalAlignment.Left;
            countdown.VerticalAlignment = VerticalAlignment.Top;
            countdown.Visibility = Visibility.Collapsed;
            countdown.Padding = new Thickness(3,1,3,1);
            countdown.FontSize = 11;
            countdown.FontWeight = FontWeights.SemiBold;
            countdown.ToolTip = "点击打开陪伴面板";
            surface.Children.Add(countdown);
            Content = surface;
            AutomationProperties.SetName(character, "小巴");
            MouseLeftButtonDown += BeginDrag;
            pendingTap.Tick += delegate {
                pendingTap.Stop();
                if (!closed && !folded && !pressed && !context.Locked && quick==null && bubble==null)
                    SingleTap();
            };
            MouseMove += MovePet;
            MouseLeftButtonUp += EndDrag;
            LostMouseCapture += delegate { if (pressed && !IsMouseCaptured) FinishDrag(true); };
            LocationChanged += delegate { PlaceBubble(); PlaceQuick(); };
            // One dirty flag per burst, even if Windows reports several events per move.
            inbox.Created += delegate { dirty = true; };
            inbox.Renamed += delegate { dirty = true; };
            inbox.Deleted += delegate { dirty = true; };
            inbox.Error += delegate { dirty = true; };
            Loaded += delegate {
                RestorePosition();
                Play("waving");
                inbox.EnableRaisingEvents = true;
                WatchAudioSession();
                Poll();
                timer.Start();
                SystemEvents.DisplaySettingsChanged += DisplayChanged;
                SystemEvents.PowerModeChanged += PowerChanged;
                DpiChanged += DisplayChanged;
                UpdateSwap.OnLoaded();
            };
            Closing += delegate(object sender, System.ComponentModel.CancelEventArgs e) {
                if (!e.Cancel && desk != null) e.Cancel = !desk.PrepareExit();
                if (e.Cancel || handoff == null) return;
                try { handoff.Commit(); }
                catch (IOException)
                {
                    e.Cancel = true;
                    if (desk != null) desk.CancelExit();
                    updateResult = "更新程序未响应，请重试";
                }
            };
            Closed += delegate {
                closed = true;
                SystemEvents.DisplaySettingsChanged -= DisplayChanged;
                SystemEvents.PowerModeChanged -= PowerChanged;
                if (watchingAudio) SystemEvents.SessionSwitch -= AudioSessionChanged;
                DpiChanged -= DisplayChanged;
                audio.Dispose();
                desktopDelight.Stop();
                SetRendering(false);
                idleWake.Stop();
                pendingTap.Stop();
                timer.Stop();
                inbox.Dispose();
                tray.Visible = false;
                var icon=tray.Icon;
                tray.Dispose();
                if (icon!=null) icon.Dispose();
            };
            timer.Interval = TimeSpan.FromMilliseconds(140);
            timer.Tick += delegate { Poll(); };
            idleWake.Tick += delegate {
                idleWake.Stop();
                if (!closed && motion == "idle") RenderMotion(this, EventArgs.Empty);
            };

            MouseRightButtonUp += delegate(object sender,MouseButtonEventArgs e) {
                if (!pressed) OpenQuick(false);
                e.Handled = true;
            };
            MouseDown += delegate(object sender,MouseButtonEventArgs e) {
                if (!pressed && e.ChangedButton == MouseButton.Middle) { e.Handled = true; OpenCompanion(); }
            };
            PreviewMouseWheel += delegate(object sender,MouseWheelEventArgs e) {
                if (!pressed && Keyboard.Modifiers == ModifierKeys.Control && e.Delta != 0)
                { e.Handled = true; ResizePet(e.Delta > 0 ? 1 : -1); }
            };

            tray.Icon = System.Drawing.Icon.ExtractAssociatedIcon(
                System.Reflection.Assembly.GetExecutingAssembly().Location);
            tray.Text = "小巴桌宠";
            tray.MouseUp += delegate(object sender, Forms.MouseEventArgs e) {
                if (e.Button == Forms.MouseButtons.Right) OpenQuick(true);
            };
            tray.DoubleClick += delegate { RecallPet(); };
            tray.Visible = true;
        }

        private bool Quiet { get { return DateTime.UtcNow < quietUntil; } }
        private bool Focusing { get { return companion.SilentAt(DateTime.UtcNow); } }

        private void OpenCompanion() { OpenPanel(false); }

        private CompanionWindow GetPanel()
        {
            EndStory(true);
            if (recent != null) recent.Close();
            if (desk == null)
            {
                desk = new CompanionWindow(companion, Dress(motions["idle"].Frames[0]), CompanionChanged,
                    MarkRead, AfterRead, context, chats, motions, bond);
                desk.OpenDesktopPreferences = ShowDesktopPreferences;
                desk.Closed += delegate { desk = null; SyncRoom(); };
            }
            return desk;
        }

        private void OpenPanel(bool mind)
        {
            var panel = GetPanel();
            if (mind) panel.OpenMind(); else panel.Home();
            panel.Present();
        }

        private void OpenRoom()
        {
            var panel = GetPanel();
            panel.OpenRoom();
            panel.Present();
        }

        private void OpenLake(bool fishing = true)
        {
            var panel = GetPanel();
            if (fishing) panel.OpenLake(); else panel.OpenPlayroom();
            panel.Present();
        }

        private void CompanionChanged(string action)
        {
            if (action=="wardrobe")
            {
                int look=desk.SavedOutfit;
                clothes=look==0 ? null : new PetWardrobe(look,motions);
                if (motion=="idle") Play("idle");
                else RenderMotion(this,EventArgs.Empty);
                return;
            }
            if (Focusing) desktopLife.Cancel();
            ObserveContext();
            if (!ShouldPlayRain) audio.SetRain(false);
            dirty = true;
            nextTick = 0;
            if (Focusing) Dismiss();
            if (action=="milestone") CelebrateFocus();
            else if (!pressed && action != null) Play(action);
        }

        private bool SilentDesktop { get { return Quiet || Focusing || context.Suppress || context.Locked; } }
        private bool ShouldPlayRain
        {
            get
            {
                return !audioLocked && DesktopAudio.ShouldRain(options,companion.Clock,context,Quiet,
                    (!folded && motion=="rain") || (desk!=null && desk.AudibleRain),DateTime.UtcNow);
            }
        }

        private bool FreeForGesture
        {
            get { return motion=="idle" && options.Automatic && !folded && !companion.Muted && !companion.Finishing &&
                !pressed && bubble==null && recent==null && quick==null; }
        }

        private bool CanVisitDesktop
        {
            get { return !companion.Clock.Active && bond.Habits.Enabled && (desk==null || !desk.RoomVisible); }
        }

        private bool CanPlan
        {
            get { return options.Automatic && CanVisitDesktop && !SilentDesktop && !companion.Finishing; }
        }

        private void ConsiderResponse(bool focus)
        {
            if (!CanPlan || day.Active || pressed || motion=="settle" || motion=="nap" || desktopLife.Pending) return;
            long now=ElapsedMs;
            int hour=DateTime.Now.Hour;
            intent.Interrupt(now,bond.Generation,true,hour);
            intent.Respond(now,bond.Mind.Preference(DateTime.Now),hour,focus);
        }

        private void PlaceDelight()
        {
            // The envelope keeps its size when the pet shrinks. Leave room for
            // the butterfly's upper turn, 13 DIPs below the layer's top edge.
            double top=Math.Max(0,envelope.Height*100/options.Percent-13);
            delightLayer.Margin=new Thickness(0,top,0,0);
        }

        private void CelebrateFocus()
        {
            if (closed || SilentDesktop) return;
            if (desk!=null && desk.CelebrateFocus()) { desktopDelight.Stop(); return; }
            if (!pressed && motion!="settle") BeginDelight(true);
        }

        private void BeginDelight(bool celebrate)
        {
            // A summary notice can change the pose on the same tick. Keep the
            // overlay on its own timeline while sharing the pet's render loop.
            celebrating=celebrate;
            delightFrame=ElapsedMs;
            desktopDelight.Begin(celebrate);
            idleWake.Stop();
            SetRendering(true);
        }

        private void ObserveContext()
        {
            var now = ElapsedMs;
            nextSample = now + 1500;
            bool muted = heldMail != null && !releaseAt.HasValue;
            var utc = DateTime.UtcNow;
            context.Observe(utc, now, Quiet);
            if (desktopDelight.Active && SilentDesktop) desktopDelight.Stop();
            if (context.Locked)
            {
                waitingForUnlock=true;
                idleWake.Stop();
                SetRendering(false);
            }
            else if (waitingForUnlock)
            {
                waitingForUnlock=false;
                Play("idle");
            }
            if (muted == context.Suppress) return;
            dirty = true;
            if (context.Suppress)
            {
                if (heldMail == null) heldMail = new Messages.HeldMail();
                releaseAt = null;
                if (recent != null) recent.Close();
                Dismiss();
                if (!pressed && motion != "settle") Play("idle");
            }
            else
            {
                releaseAt = utc;
                mood.Touch(now);
                nextGesture = now + 20000;
            }
        }

        private async void TickCompanion()
        {
            ticking = true;
            nextTick = ElapsedMs + 900;
            var utc = DateTime.UtcNow;
            var c = companion.Clock;
            try
            {
                if (ElapsedMs >= nextRestore)
                {
                    nextRestore = ElapsedMs + 5000;
                    if (companion.RestoreList() && desk != null) desk.Restored();
                }
                bool delivered = false;
                try { delivered = companion.Deliver(utc); }
                catch (IOException) { RetryCompanion(); }
                catch (UnauthorizedAccessException) { RetryCompanion(); }
                bool wasBreak = c.IsBreak;
                var due = c.DueUtc;
                bool finished = await companion.FinishAsync(utc, CanShowRoomResult);
                if (closed) return;
                if (finished) utc=DateTime.UtcNow;
                bool longFocus = finished && companion.TakeLongFocus(utc);
                if (finished && !wasBreak && bond.FocusDelivered(due))
                {
                    if (utc>=due && utc-due<TimeSpan.FromMinutes(2)) ConsiderResponse(true);
                }
                if (finished || delivered)
                {
                    dirty = true;
                    if (desk != null) desk.OnDelivery(finished);
                }
                string status = c.Active ? (c.Paused ? "已暂停" : c.IsBreak ? "休息" : "专注") + " " +
                    CompanionWindow.Time(c.RemainingSeconds(utc)) : null;
                countdown.Visibility = c.Active ? Visibility.Visible : Visibility.Collapsed;
                if (c.Active)
                {
                    countdown.Content = CompanionWindow.Time(c.RemainingSeconds(utc));
                    countdown.Background = c.Paused ? Brushes.LightGray : c.IsBreak ? Brushes.PaleTurquoise : Brushes.Lavender;
                    countdown.Foreground = Brushes.MidnightBlue;
                    AutomationProperties.SetName(countdown, status + " 打开陪伴面板");
                }
                string thought=day.Active ? day.Scene.Name : intent.Playing && CanPlan ? intent.Thought : null;
                string feeling = status ?? (context.Suppress ? "静默收件" : thought ?? bond.Mind.Mood(DateTime.Now) ?? mood.Describe(ElapsedMs));
                if (currentMood != feeling)
                {
                    currentMood = feeling;
                    if (!updates.Installing) tray.Text = "小巴 · " + feeling;
                    stage.ToolTip = "小巴 · " + feeling + "　点头顶摸摸，点身体挥手，双击跳跃，右键打开菜单";
                }
                if (desk != null) desk.Refresh(utc);
                if (longFocus) CelebrateFocus();
                RefreshQuick();
            }
            catch (IOException) { RetryCompanion(); }
            catch (UnauthorizedAccessException) { RetryCompanion(); }
            finally { ticking = false; }
        }

        private bool CanShowRoomResult(TimerResult result)
        {
            return !closed && !Quiet && !context.Suppress && desk!=null &&
                desk.CanShowRoomResult(result,DateTime.UtcNow);
        }

        private void RetryCompanion()
        {
            nextTick = ElapsedMs + 5000;
            if (desk != null) desk.ShowFailure();
        }

        private static readonly Brush UnreadBadge = PanelTheme.Paint("#3859D9");

        private void RenderEnvelope(bool unread)
        {
            if (hasUnread==unread && envelope.Content is Viewbox) return;
            hasUnread=unread;
            envelope.Visibility=unread ? Visibility.Visible : Visibility.Collapsed;
            envelope.Background = unread ? UnreadBadge : Brushes.White;
            envelope.BorderBrush = unread ? Brushes.Lavender : Brushes.LightSteelBlue;
            envelope.Content = QuickPanel.Icon("mail",unread?Brushes.White:Brushes.SlateBlue,16);
            AutomationProperties.SetName(envelope,unread?"打开未读消息":"暂无未读消息，打开消息列表");
            RefreshQuick();
        }

        private void RefreshQuick()
        {
            if (quick == null) return;
            quick.Refresh(currentMood,hasUnread,quietUntil);
            RefreshUpdate();
        }

        private void OpenQuick(bool fromTray)
        {
            EndStory(true);
            if (closed) return;
            if (quick != null) { quick.Close(); return; }
            if (recent != null) recent.Close();
            Dismiss();
            trayAnchor = trayArea = null;
            if (fromTray)
            {
                var cursor = Forms.Cursor.Position;
                var monitor = MonitorSpace.For(Forms.Screen.FromPoint(cursor),PresentationSource.FromVisual(this).CompositionTarget.TransformFromDevice.M11);
                traySpace=monitor;
                trayArea = monitor.Work;
                trayAnchor = new Rect(monitor.Dip(cursor.X,cursor.Y),new Size(1,1));
            }
            var panel = new QuickPanel(options,Dress(motions["idle"].Frames[0]),catches,QuickAction,
                desk == null ? new RoomJournal().Nickname : desk.PetName) { Owner=this };
            quick = panel;
            panel.Closed += delegate { quick = null; dirty = true; };
            panel.SizeChanged += delegate { PlaceQuick(); };
            RefreshQuick();
            var limits = trayArea ?? WorkArea();
            panel.MaxHeight = limits.Height;
            panel.MaxWidth = limits.Width;
            ((Grid)panel.Content).Measure(new Size(Math.Min(limits.Width,QuickPanel.PanelWidth),limits.Height));
            PlaceQuick();
            panel.Show();
            panel.Activate();
            PlaceQuick();
        }

        private void PlaceQuick()
        {
            if (quick==null) return;
            var anchor = trayAnchor ?? new Rect(Left,Top,Width,Height);
            var desired = ((Grid)quick.Content).DesiredSize;
            double height = quick.ActualHeight>0 ? quick.ActualHeight : desired.Height;
            var p = PetLayout.Beside(trayArea ?? WorkArea(),anchor,Math.Min(quick.Width,quick.MaxWidth),height);
            if (trayArea.HasValue && quick.IsVisible && MonitorSpace.Move(quick,traySpace.Pixel(p))) return;
            quick.Left=p.X; quick.Top=p.Y;
        }

        private void ResizePet(int step)
        {
            int index = Array.IndexOf(PetOptions.Sizes,options.Percent);
            int percent=step==0 ? 125 : PetOptions.Sizes[Math.Min(PetOptions.Sizes.Length-1,Math.Max(0,index+step))];
            if (options.Percent==percent) return;
            var resized = PetLayout.Resize(WorkArea(),new Rect(Left,Top,Width,Height),percent);
            options.Percent=percent;
            Width=resized.Width; Height=resized.Height; Left=resized.X; Top=resized.Y;
            PlaceBubble(); PlaceQuick(); PlaceDelight();
            SavePosition(); SaveOptions();
        }

        private void QuickAction(string key)
        {
            switch(key)
            {
                case "companion": OpenCompanion(); return;
                case "messages": OpenCenter(null); return;
                case "mind": OpenPanel(true); return;
                case "lake": OpenLake(false); return;
                case "room": OpenRoom(); return;
                case "unread": ToggleRecent(); return;
                case "exit": Close(); return;
                case "recall": RecallPet(); return;
                case "smaller": ResizePet(-1); break;
                case "bigger": ResizePet(1); break;
                case "resetSize": ResizePet(0); break;
                case "checkUpdate": CheckUpdate(true); return;
                case "installUpdate": InstallUpdate(); return;
                case "autoUpdate":
                    options.AutoUpdate = !options.AutoUpdate;
                    SaveOptions();
                    updates.Configure(options.AutoUpdate, ElapsedMs);
                    break;
                case "speech0":
                case "speech1":
                case "speech2":
                    int requested=key[key.Length-1]-'0';
                    if (requested==options.Speech && (requested==0 || options.SpeechMutedOn.Date<DateTime.Today)) return;
                    options.Speech=requested;
                    options.SpeechMutedOn=DateTime.MinValue;
                    day.FrequencyChanged(ElapsedMs);
                    SaveOptions();
                    break;
                case "auto": options.Automatic=!options.Automatic; SaveOptions(); Play("idle"); break;
                case "priority": options.Prioritize=!options.Prioritize; attentionStreak=0; SaveOptions(); break;
                case "sense":
                case "quiet":
                    try
                    {
                        if(key=="sense")
                        {
                            context.Configure(!options.Aware,options.AwayMinutes,options.ReturnBrief);
                            if(desk!=null) desk.ShowOptions();
                        }
                        else
                        {
                            var until=Quiet ? DateTime.MinValue : DateTime.UtcNow.AddHours(1);
                            Messages.SetQuiet(until);
                            quietUntil=until;
                            if (desk!=null) desk.RoomQuietChanged(until);
                            if (Quiet) { Dismiss(); Play("idle"); }
                        }
                        CompanionChanged(null);
                    }
                    catch(IOException) { MessageBox.Show("暂时无法保存设置。",Title); }
                    catch(UnauthorizedAccessException) { MessageBox.Show("无法写入设置目录。",Title); }
                    break;
                default:
                    if (Program.Actions.ContainsKey(key))
                    {
                        RestoreActor();
                        desktopDelight.Stop();
                        if (key=="pat") PatPet(); else Play(key);
                    }
                    return;
            }
            RefreshQuick();
        }

        private void OpenCenter(string id) { OpenCenter(id, false); }

        private void OpenCenter(string id, bool onlyUnread)
        {
            var panel = GetPanel();
            panel.OpenMessages(onlyUnread: onlyUnread, id: id);
            panel.Present();
        }

        private void ToggleRecent()
        {
            EndStory(true);
            if (recent != null) { recent.Close(); return; }
            if (bubble != null) Dismiss();
            recent = new RecentBubble(this, OpenCenter, MarkRead, delegate { OpenCenter(null, true); }) { Left = Left, Top = Top };
            recent.Closed += delegate { recent = null; dirty = true; };
            recent.SizeChanged += delegate { PlaceBubble(); };
            recent.Show();
            PlaceBubble();
        }

        private Rect WorkArea()
        {
            var screen = Forms.Screen.FromHandle(new WindowInteropHelper(this).Handle);
            var source = PresentationSource.FromVisual(this);
            if (source == null || source.CompositionTarget == null) return SystemParameters.WorkArea;
            return MonitorSpace.For(screen,source.CompositionTarget.TransformFromDevice.M11).Work;
        }

        private void DisplayChanged(object sender, EventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(delegate {
                if (closed || pressed) return;
                if (quick != null) quick.Close();
                FitToScreen();
                PlaceBubble();
            }));
        }

        private void FitToScreen()
        {
            Point p = PetLayout.Fit(WorkArea(), Width, Height, Left, Top);
            Left = p.X;
            Top = p.Y;
            SavePosition();
        }

        private void RecallPet()
        {
            RestoreActor();
            desktopDelight.Stop();
            var monitor=MonitorSpace.For(Forms.Screen.PrimaryScreen,1);
            var area=monitor.Work;
            MonitorSpace.Move(this,monitor.Restored(area.Width-Width-28,area.Height-Height-24,Width,Height));
            SavePosition();
            Play("waving");
        }

        private void RestorePosition()
        {
            try
            {
                var values = File.ReadAllText(position).Split(' ');
                double x, y;
                if (values.Length==4 && values[0]=="v2" &&
                    Double.TryParse(values[2],NumberStyles.Float,CultureInfo.InvariantCulture,out x) &&
                    Double.TryParse(values[3],NumberStyles.Float,CultureInfo.InvariantCulture,out y) &&
                    Math.Abs(x)<100000 && Math.Abs(y)<100000)
                {
                    var screen=Array.Find(Forms.Screen.AllScreens,s=>s.DeviceName==values[1]) ?? Forms.Screen.PrimaryScreen;
                    var monitor=MonitorSpace.For(screen,1);
                    if (MonitorSpace.Move(this,monitor.Restored(x,y,Width,Height))) return;
                }
                if (values.Length == 2 && double.TryParse(values[0], NumberStyles.Float, CultureInfo.InvariantCulture, out x)
                    && double.TryParse(values[1], NumberStyles.Float, CultureInfo.InvariantCulture, out y)
                    && Math.Abs(x) < 100000 && Math.Abs(y) < 100000)
                {
                    Left = x;
                    Top = y;
                    if (WorkArea().Contains(new Point(x + Width / 2, y + Height / 2)))
                    {
                        if (!WorkArea().Contains(new Rect(x, y, Width, Height))) FitToScreen();
                        return;
                    }
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            RecallPet();
        }

        private void SavePosition()
        {
            try {
                var screen=Forms.Screen.FromHandle(new WindowInteropHelper(this).Handle);
                var origin=MonitorSpace.For(screen,1).SavedOrigin(PointToScreen(new Point()));
                Messages.WriteSetting(position,String.Format(CultureInfo.InvariantCulture,
                    "v2 {0} {1:R} {2:R}",screen.DeviceName,origin.X,origin.Y));
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private void SaveOptions()
        {
            try { options.Save(); }
            catch (IOException) { MessageBox.Show("偏好仅在本次运行生效，无法保存到磁盘。", Title); }
            catch (UnauthorizedAccessException) { MessageBox.Show("偏好仅在本次运行生效，无法写入设置目录。", Title); }
        }

        private void SetRendering(bool enabled)
        {
            if (folded || waitingForUnlock) enabled=false;
            if (rendering == enabled) return;
            rendering = enabled;
            if (enabled) CompositionTarget.Rendering += RenderMotion;
            else CompositionTarget.Rendering -= RenderMotion;
        }

        private void ScheduleIdleFrame(long elapsed)
        {
            if (waitingForUnlock || folded) return;
            int delay = IdlePlayback.Delay(motions["idle"], elapsed);
            if (desktopDelight.Active) delay=Math.Min(delay,33);
            if (desktopLife.Pending && nextGesture>started+elapsed)
                delay=(int)Math.Min(delay,nextGesture-started-elapsed);
            // Dense sequences such as the blink stay synchronized to display refresh.
            // Held poses need no per-refresh callbacks.
            if (options.Reduced && !desktopDelight.Active) delay=Math.Max(150,delay);
            else if (options.Aware && !SilentDesktop && !pressed) delay=Math.Min(gaze.Turning ? 45 : 150,delay);
            if (delay <= 24) { SetRendering(true); return; }
            SetRendering(false);
            idleWake.Interval = TimeSpan.FromMilliseconds(delay);
            idleWake.Start();
        }

        private void Play(string name,bool scheduled=false,bool keepIntent=false,bool story=false)
        {
            if (closed) return;
            // Finishing the previous gesture must not swallow a pending single tap.
            if (name != "idle") pendingTap.Stop();
            if (name == "settle" && options.Reduced) name = "idle";
            if (!story) EndStory(false);
            if (name!="postcard") activity.Keepsake=null;
            if (!keepIntent) intent.Cancel();
            if (!scheduled) desktopLife.Cancel();
            idleWake.Stop();
            var previous=name=="waving" && motion=="idle" ? character.Source as BitmapSource : null;
            if (previous!=null && clothes!=null) previous=clothes.Undressed(previous);
            waveEntry=previous!=null && previous!=motions["idle"].Frames[0] ? motions[name].WaveEntry(previous) : null;
            if (name!="idle") gaze.Reset();
            motion = name;
            started = ElapsedMs;
            if (name == "idle") nextGesture = started + (scheduled && desktopLife.Pending ?
                (long)(desktopLife.Pause*1000) : random.Next(36000, 62001));
            bool scene = PetActivity.Duration(name) > 0;
            placement.Matrix = Animation.Rest;
            if (name == "pat")
            {
                mood.Touch(started);
                bond.Feelings.Notice("pat",DateTime.Now);
            }
            bool stepping = !options.Reduced && (Running || name == "settle");
            stride.Visibility = stepping ? Visibility.Visible : Visibility.Collapsed;
            activity.Visibility = scene && !stepping ? Visibility.Visible : Visibility.Collapsed;
            character.Visibility = scene || stepping ? Visibility.Hidden : Visibility.Visible;
            AutomationProperties.SetItemStatus(character, story && day.Playing ? day.Scene.Name :
                name == "settle" ? "站稳" : Program.Actions[name]);
            if (stepping) DrawStride(started, 0);
            else if (scene) activity.SetFrame(name, 0, IdleLook);
            else if (options.Reduced && (Running || name == "jumping")) character.Source = Dress(motions["idle"].Frames[0]);
            else character.Source = Dress(waveEntry == null ? motions[name].Frames[0] : waveEntry[0]);
            if (name == "idle") ScheduleIdleFrame(0);
            else SetRendering(!waitingForUnlock);
        }

        private bool Running { get { return motion == "running-left" || motion == "running-right"; } }

        private void DrawStride(long now, long elapsed)
        {
            StridePose pose;
            if (motion == "settle")
            {
                double seconds = elapsed / 1000.0;
                pose = release.Released(seconds);
                var matrix = StridePose.Cushion(seconds, release.Side, release.Down);
                matrix.Append(Animation.Rest);
                placement.Matrix = matrix;
            }
            else if (pressed && drag.Moving) pose = drag.Sample(now);
            else
            {
                // The menu demo also pivots into and out of the profile.
                var gait = motions[motion];
                double remaining = gait.DurationMs(motion) - elapsed;
                pose = new StridePose {
                    Turn = (motion == "running-left" ? -1 : 1) * StridePose.Ease(Math.Min(elapsed, remaining) / 210),
                    Phase = .25 + elapsed / (double)(gait.Interval * gait.LoopLength)
                };
            }
            pose.Draw(stride, motions, clothes);
        }

        private Point ScreenPointer(MouseEventArgs e)
        {
            return PointToScreen(e.GetPosition(this));
        }

        private void BeginDrag(object sender, MouseButtonEventArgs e)
        {
            StartPress(e.ClickCount);
            // Resolve a bite before cancelling the story on mouse-down.
            bool bite=motion=="fishing" && PetActivity.CanCatch((ElapsedMs-started)/1000.0);
            if (bite && CompleteCatch((ElapsedMs-started)/1000.0)) {
                e.Handled=true;
                return;
            }
            EndStory(motion!="fishing");
            desktopDelight.Stop();
            pointerStart = ScreenPointer(e);
            var local = e.GetPosition(stage);
            touchedHead = local.Y < 53 && local.X >= 21 && local.X <= 79;
            windowStart = PointToScreen(new Point());
            drag.Reset();
            pressed = CaptureMouse();
        }

        private void StartPress(int count)
        {
            pendingTap.Stop();
            pressTime = ElapsedMs;
            clicks = count;
        }

        private void SingleTap()
        {
            if (touchedHead) { PatPet(); return; }
            mood.Touch(ElapsedMs);
            Play("waving");
        }

        private void MovePet(object sender, MouseEventArgs e)
        {
            if (!pressed) return;
            var delta = ScreenPointer(e) - pointerStart;
            long now = ElapsedMs;
            double scale = 100 / (options.Percent * VisualTreeHelper.GetDpi(this).DpiScaleX);
            if (!drag.Track(delta, now, scale)) return;
            var pixels=windowStart+delta;

            var direction = options.Reduced || drag.Rested(now) ? "idle" :
                drag.Direction < 0 ? "running-left" : "running-right";
            if (motion != direction) Play(direction);
            MonitorSpace.Move(this,pixels);
        }

        private void EndDrag(object sender, MouseButtonEventArgs e)
        {
            if (!pressed) return;
            FinishDrag(false);
        }

        private void PatPet()
        {
            bond.Mind.Event("pat",DateTime.Now);
            Play("pat");
            ConsiderResponse(false);
        }

        private void FinishDrag(bool cancelled)
        {
            pressed = false;
            if (IsMouseCaptured) ReleaseMouseCapture();
            if (drag.Moving)
            {
                release = drag.Sample(ElapsedMs);
                FitToScreen();
            }
            if (cancelled && !drag.Moving) return;
            double elapsed = (ElapsedMs - started) / 1000.0;
            if (!drag.Moving && motion == "fishing" && PetActivity.CanCatch(elapsed))
            {
                CompleteCatch(elapsed);
                return;
            }
            if (!drag.Moving && clicks==1)
            {
                // In reduced motion a double click must not start a full wave or
                // count as a head pat before WPF reports the second press.
                long remaining=Forms.SystemInformation.DoubleClickTime-(ElapsedMs-pressTime);
                if (options.Reduced && remaining>0)
                {
                    pendingTap.Interval=TimeSpan.FromMilliseconds(remaining);
                    pendingTap.Start();
                }
                else SingleTap();
                return;
            }
            mood.Touch(ElapsedMs);
            Play(drag.Moving ? "settle" : "jumping");
        }

        private void Poll()
        {
            long now = ElapsedMs;
            CheckResume(now,DateTime.UtcNow);
            if (now >= nextSample) ObserveContext();
            SyncRoom();
            if (closed) return;
            var delay=waitingForUnlock ? 1200 : day.Active || pressed || intent.Active || dirty ? 100 : 320;
            if (timer.Interval.TotalMilliseconds!=delay) timer.Interval=TimeSpan.FromMilliseconds(delay);
            if (now>=nextDesktopDay) CreditDesktop(now);
            audio.SetRain(ShouldPlayRain);
            if (chats.Enabled) chats.Poll(now, () => Quiet || Focusing, delegate {
                dirty = true;
                if (!closed && desk != null) desk.MessagesChanged();
            });
            if (!ticking && now >= nextTick) TickCompanion();
            if (!pressed && recall.WaitOne(0)) RecallPet();
            if (showCenter.WaitOne(0)) OpenCenter(null);
            if (showCompanion.WaitOne(0)) OpenCompanion();
            if (showLake.WaitOne(0)) OpenLake();
            if (showPlayroom.WaitOne(0)) OpenLake(false);
            if (showRoom.WaitOne(0)) OpenRoom();
            if (!pressed && motion != "settle")
                foreach (var pair in signals) if (pair.Value.WaitOne(0)) { RestoreActor(); Play(pair.Key); }
            if (bubble != null && now >= dismissAt && !bubble.IsMouseOver) Dismiss();
            if (!reading && !companion.Finishing && (dirty || now >= nextPoll)) ReadNext();
            PollUpdates(now);
            if (!closed) StoryTick(ElapsedMs);
        }

        private void RenderMotion(object sender, EventArgs e)
        {
            if (closed) return;
            long now = ElapsedMs;
            if (intent.Active && intent.Interrupt(now,bond.Generation,CanPlan,DateTime.Now.Hour) && !pressed)
            {
                Play("idle");
                return;
            }
            if (desktopDelight.Active)
            {
                if (pressed || SilentDesktop || (!celebrating && (!FreeForGesture || !CanVisitDesktop)))
                    desktopDelight.Stop();
                else
                {
                    desktopDelight.Advance((now-delightFrame)/1000.0);
                    delightFrame=now;
                }
            }
            long elapsed = Math.Max(0, now - started);
            if (options.Reduced && (Running || motion == "jumping" || motion == "settle"))
            {
                // A small grounded acknowledgement for explicit actions.
                // Dragging and releasing remain still under reduced motion.
                if (pressed || motion == "settle" || elapsed >= 430) { Play("idle"); return; }
                stride.Visibility = Visibility.Collapsed;
                character.Visibility = Visibility.Visible;
                character.Source = Dress(motions["idle"].Frames[0]);
                double bend = Math.Sin(Math.PI * elapsed / 430);
                var nod = Matrix.Identity;
                nod.ScaleAt(1, 1 - .016 * bend * bend, 50, 105);
                nod.Append(Animation.Rest);
                placement.Matrix = nod;
                return;
            }
            if (Running)
            {
                if (pressed && drag.Moving ? drag.Rested(now) : elapsed >= motions[motion].DurationMs(motion))
                    Play("idle",keepIntent:true);
                else DrawStride(now, elapsed);
                return;
            }
            if (PetActivity.Duration(motion) > 0)
            {
                double t = elapsed / 1000.0;
                if (t >= PetActivity.Duration(motion))
                {
                    bond.Mind.Finished(motion,DateTime.Now);
                    if (day.Playing)
                    {
                        day.Finish(now);
                        if (!day.Showing) CloseAside();
                        Play("idle",story:true);
                        return;
                    }
                    bool follow=desktopLife.Pending && options.Automatic && !Quiet && !Focusing && !context.Suppress;
                    intent.Finish(now);
                    Play("idle",follow,keepIntent:true);
                }
                else if (motion == "settle") DrawStride(now, elapsed);
                else activity.SetFrame(motion, t, IdleLook);
                return;
            }
            var animation = motions[motion];
            long frame = animation.FrameAt(motion, elapsed);
            if (frame >= animation.Frames.Length && motion != "idle")
            {
                Play("idle",keepIntent:true);
                return;
            }
            if (!day.Active && intent.Active && !desktopDelight.Active && FreeForGesture && !reading && !dirty)
            {
                var step=intent.Take(now);
                if (step!=null) { Play(step,keepIntent:true); return; }
            }
            if (!day.Active && !intent.Active && now >= nextGesture && !desktopDelight.Active && FreeForGesture && !SilentDesktop)
            {
                if (desktopLife.Pending) { Play(desktopLife.Continue(),true); return; }
                var local=DateTime.Now;
                if (!reading && !dirty && CanVisitDesktop && bond.DesktopButterfly(local))
                {
                    nextGesture=now+random.Next(16000,31001);
                    BeginDelight(false);
                    return;
                }
                int hour=local.Hour;
                int period=hour<6 || hour>=19 ? 3 : hour<11 ? 0 : hour<17 ? 1 : 2;
                // Visit the whole repertoire in a shuffled order, avoiding back-to-back repeats.
                if (gesture < 0 || gesture == idleGestures.Length)
                {
                    string last = gesture < 0 ? null : idleGestures[gesture - 1];
                    for (int i = idleGestures.Length - 1; i > 0; i--)
                    {
                        int j = random.Next(i + 1);
                        string temp = idleGestures[i]; idleGestures[i] = idleGestures[j]; idleGestures[j] = temp;
                    }
                    if (last == idleGestures[0]) { idleGestures[0] = idleGestures[1]; idleGestures[1] = last; }
                    gesture = 0;
                }
                var choice=bond.Mind.DesktopAction(local,idleGestures[gesture++],mood.Suggest(now));
                // The sequence must begin with the gesture chosen by the shared mind.
                var nextAction=desktopLife.FollowChoice(period,choice,random);
                if (nextAction=="fishing" && !desktopLife.Pending && CanPlan && !reading && !dirty)
                {
                    intent.Interrupt(now,bond.Generation,true,hour);
                    intent.Fishing(now,bond.Mind.Preference(DateTime.Now),hour);
                    if (intent.Take(now)!=null) { Play(nextAction,keepIntent:true); return; }
                }
                Play(nextAction,true);
                return;
            }
            int index = (int)(frame % animation.Frames.Length);
            if (waveEntry != null && index >= waveEntry.Length) waveEntry = null;
            var next = waveEntry == null ? animation.Frames[index] : waveEntry[index];
            if (motion == "jumping") placement.Matrix = animation.Placement(index);
            if (motion=="idle" && !pressed && options.Aware && !options.Reduced && !SilentDesktop && IsVisible && !folded) {
                next=gaze.Follow(motions,next,Mouse.GetPosition(stage),now);
            } else gaze.Reset();
            if (options.Reduced && motion=="idle") next=motions["idle"].Frames[0];
            next=Dress(next);
            if (character.Source != next) character.Source = next;
            if (motion == "idle") ScheduleIdleFrame(elapsed);
        }

        private async void ReadNext()
        {
            if (closed) return;
            reading = true;
            dirty = false;
            nextPoll = ElapsedMs + 5000;
            bool ready = bubble == null && recent == null && quick == null;
            bool silent = Quiet || Focusing || context.Suppress;
            bool archive = Quiet;
            var batch = heldMail;
            var cutoff = releaseAt;
            // Keep the held IDs when the user returns mid-focus. A manual end
            // should not silently discard a pending return summary.
            bool waitForFocus = Focusing && !Quiet && options.Aware && options.ReturnBrief;
            bool completeBatch = batch != null && cutoff.HasValue && !waitForFocus;
            DateTime captureUntil = cutoff ?? DateTime.UtcNow;
            bool report = completeBatch && context.HasReturn && !silent && ready;
            int generation = context.Generation;
            Briefing returned = null;
            bool priority = options.Prioritize && attentionStreak < 2;
            var pending = new HashSet<string>(deferred);
            Notice notice = null;
            string file = null;
            try
            {
                bool unread = await Task.Run(delegate
                {
                    Messages.CompactReplies();
                    foreach (string path in new List<string>(pending))
                    {
                        try { Messages.Archive(path); pending.Remove(path); }
                        catch (FileNotFoundException) { pending.Remove(path); }
                        catch (IOException) { }
                        catch (UnauthorizedAccessException) { }
                    }
                    if (batch != null)
                    {
                        batch.Capture(pending, captureUntil);
                        if (report) returned = batch.Unread();
                    }
                    else if (archive) Messages.SilencePending();
                    else if (!silent && ready) file = Messages.Next(out notice, pending, priority);
                    return file != null || Messages.HasUnread();
                });
                if (closed) return;
                if (shownFile != null && !File.Exists(shownFile))
                {
                    shownFile = null;
                    Dismiss();
                }
                if (file != null || returned != null) ObserveContext();
                bool available = !Quiet && !Focusing && !context.Suppress && bubble == null &&
                    recent == null && quick == null && generation == context.Generation;
                if (completeBatch && batch == heldMail && !context.Suppress &&
                    (!context.HasReturn || (returned != null && available)))
                {
                    if (!context.TakeReturn().HasValue) returned = null;
                    heldMail = null; releaseAt = null; dirty = true;
                }
                else returned = null;
                if (ready) deferred.IntersectWith(pending);
                deferred.UnionWith(pending);
                RenderEnvelope(unread);
                envelope.ToolTip = (Quiet ? "免打扰中 · " : Focusing ? "专注中 · " : context.Suppress ? "静默收件 · " : "") +
                    (unread ? "你有未读消息" : "暂无未读消息");
                if (!available) return;
                if (returned != null)
                {
                    dirty = true;
                    if ((returned.Unread > 0 || returned.Incomplete) && context.Options.ReturnBrief)
                        ShowNotice(new Notice { source = "小巴", state = "review",
                            title = returned.Attention > 0 ? "回来啦，先看需要处理的消息" : "静默期间的消息",
                            text = returned.ReturnSummary() }, true, returned.Attention > 0);
                }
                else if (file != null && File.Exists(file))
                {
                    attentionStreak = priority && notice.NeedsAttention ? attentionStreak + 1 : 0;
                    shownFile = file;
                    ShowNotice(notice);
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            finally { reading = false; }
        }

        private void ShowNotice(Notice n, bool summary = false, bool attention = false)
        {
            var card = RecentBubble.NoticeCard(n, summary, delegate {
                if (summary) Dismiss(); else MarkShownRead();
            }, delegate {
                if (!summary) { ToggleRecent(); return; }
                Dismiss();
                var panel = GetPanel();
                panel.OpenMessages("", true, attention);
                panel.Present();
            }, delegate { if (n.OpenSource()) MarkShownRead(); }, attention);
            ShowCard(card, "小巴消息 · " + n.source, Math.Max(7000, Math.Min(25000, n.text.Length * 130)));
            long ticks;
            if (!summary && shownFile!=null && Messages.TryNoticeTicks(Path.GetFileNameWithoutExtension(shownFile),out ticks))
                bond.Mind.WorkNotice(n.source,n.state,new DateTime(ticks,DateTimeKind.Utc),DateTime.UtcNow);
            if (!pressed && motion != "settle")
            {
                bool review=n.source=="小巴" && n.state=="review";
                // Let the focus report finish first. Other mail replaces the plan.
                Play(review ? "tea" : n.state,keepIntent:review && intent.AfterFocus && !intent.Playing);
            }
        }

        private void ShowCard(FrameworkElement card, string title, int duration)
        {
            EndStory(true);
            bubble = new Window { Title = title, Owner = this, Width = RecentBubble.CardWidth,
                SizeToContent = SizeToContent.Height, WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize,
                AllowsTransparency = true, Background = Brushes.Transparent, ShowActivated = false, ShowInTaskbar = false,
                Topmost = true, Content = card, Left = Left, Top = Top };
            var cardWindow=bubble;
            cardWindow.SourceInitialized+=delegate {
                var source=PresentationSource.FromVisual(cardWindow) as HwndSource;
                if (source!=null) source.AddHook(DesktopAside.KeepFocus);
            };
            if (options.Chime && !audioLocked && !SilentDesktop) audio.Chime();
            bubble.MouseRightButtonUp += delegate { Dismiss(); };
            bubble.PreviewKeyDown += delegate(object sender,KeyEventArgs e) { if(e.Key==Key.Escape) { e.Handled=true; Dismiss(); } };
            bubble.MouseLeftButtonUp += delegate(object sender, MouseButtonEventArgs e) {
                if (e.OriginalSource is TextBlock && shownFile != null)
                    OpenCenter(Path.GetFileNameWithoutExtension(shownFile));
            };
            bubble.SizeChanged += delegate { PlaceBubble(); };
            dismissAt = ElapsedMs + duration;
            bubble.Show();
            PlaceBubble();
        }

        private void PlaceBubble()
        {
            if (aside!=null && aside.IsVisible) aside.Place(new Rect(Left,Top,Width,Height),WorkArea());
            Window attached = (Window)recent ?? bubble;
            if (attached == null || !attached.IsLoaded) return;
            var p = PetLayout.Bubble(WorkArea(), new Rect(Left, Top, Width, Height), attached.Width, attached.ActualHeight);
            attached.Left = p.X;
            attached.Top = p.Y;
        }

        private void Dismiss()
        {
            if (bubble == null) return;
            bubble.Close();
            bubble = null;
            dirty = true;
            if (shownFile == null) return;
            try { Messages.Archive(shownFile); }
            catch (FileNotFoundException) { }
            catch (IOException) { deferred.Add(shownFile); }
            catch (UnauthorizedAccessException) { deferred.Add(shownFile); }
            shownFile = null;
        }

        private void MarkShownRead()
        {
            if (shownFile != null) MarkRead(Path.GetFileNameWithoutExtension(shownFile));
        }

        private void MarkRead(string id)
        {
            try { Messages.MarkAsRead(id); }
            catch (IOException) { MessageBox.Show("未能保存已读状态，请稍后重试。", "小巴桌宠"); return; }
            catch (UnauthorizedAccessException) { MessageBox.Show("小巴无法写入本地已读记录。", "小巴桌宠"); return; }
            AfterRead(new[] { id });
        }

        private void AfterRead(ICollection<string> ids)
        {
            if (desk != null) desk.MessagesChanged();
            dirty = true;
            if (shownFile != null && ids.Contains(Path.GetFileNameWithoutExtension(shownFile)))
            {
                shownFile = null;
                Dismiss();
            }
        }
    }
}
