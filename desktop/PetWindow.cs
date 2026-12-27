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
using System.Windows.Threading;
using Forms = System.Windows.Forms;
using Microsoft.Win32;

namespace XiaobaDesktop
{
    internal sealed class PetWindow : Window
    {
        private readonly Dictionary<string, Animation> motions = Animation.Load();
        private readonly Stopwatch clock = Stopwatch.StartNew();
        private readonly Image character = new Image();
        private readonly MatrixTransform placement = new MatrixTransform(Animation.Rest);
        private readonly PetMood mood = new PetMood();
        private readonly DragMotion drag = new DragMotion();
        private readonly Grid stage = new Grid { Width = PetLayout.Width, Height = PetLayout.Height, ClipToBounds = true };
        private readonly PetOptions options = PetOptions.Load();
        private readonly DesktopContext context;
        private long nextSample;
        private Messages.HeldMail heldMail;
        private DateTime? releaseAt;
        private int attentionStreak;
        private string currentMood;
        private double dragDirection;
        private bool touchedHead;
        private readonly PetActivity activity = new PetActivity { IsHitTestVisible = false, Visibility = Visibility.Collapsed };
        private MessageCenter center;
        private readonly Companion companion = new Companion();
        private readonly EventWaitHandle showCompanion;
        private CompanionWindow desk;
        private long nextTick;
        private long nextRestore;
        private bool ticking;
        private readonly MenuItem companionItem = new MenuItem { Header = "陪伴面板" };
        private RecentBubble recent;
        private readonly EventWaitHandle showCenter;
        private readonly EventWaitHandle recall;
        private readonly Dictionary<string, EventWaitHandle> signals;
        private readonly DispatcherTimer timer = new DispatcherTimer();
        private readonly DispatcherTimer idleWake = new DispatcherTimer(DispatcherPriority.Render);
        private bool rendering;
        private readonly FileSystemWatcher inbox = new FileSystemWatcher(Messages.Inbox, "*.json");
        private readonly Button envelope;
        private readonly Button countdown;
        private readonly MenuItem fishMenu = new MenuItem { Header = Program.Actions["fishing"] };
        private int catches;
        private readonly Random random = new Random();
        private readonly Forms.NotifyIcon tray = new Forms.NotifyIcon();
        private readonly string position = Path.Combine(Messages.Home, "position.txt");
        private readonly string[] idleGestures = { "fishing", "waving", "nap", "running", "jumping", "waiting", "review", "study", "tea" };
        private string motion = "waving";
        private long started, nextPoll, nextGesture, dismissAt;
        private int gesture = -1;
        private bool reading, closed;
        private volatile bool dirty = true;
        private DateTime quietUntil = Messages.QuietUntil();
        private readonly MenuItem quiet = new MenuItem();
        private readonly HashSet<string> deferred = new HashSet<string>();
        private Point pointerStart, windowStart;
        private bool pressed;
        private int clicks;
        private Window bubble;
        private string shownFile;

        internal PetWindow(EventWaitHandle recallEvent, EventWaitHandle centerEvent, EventWaitHandle companionEvent,
            Dictionary<string, EventWaitHandle> playSignals)
        {
            context = new DesktopContext(options, DesktopSignals.Sample);
            signals = playSignals;
            recall = recallEvent;
            showCenter = centerEvent;
            showCompanion = companionEvent;
            Title = "小巴桌宠";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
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
            actor.Children.Add(character);
            actor.Children.Add(activity);
            envelope = RecentBubble.ActionButton("✉", ToggleRecent);
            AutomationProperties.SetName(envelope, "未读消息");
            envelope.ToolTip = "未读消息";
            envelope.Width = 25; envelope.Height = 22; envelope.Padding = new Thickness(0);
            envelope.Foreground = Brushes.MidnightBlue; envelope.Background = Brushes.AliceBlue;
            envelope.BorderBrush = Brushes.LightSteelBlue; envelope.BorderThickness = new Thickness(1);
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
            MouseMove += MovePet;
            MouseLeftButtonUp += EndDrag;
            LostMouseCapture += delegate { if (pressed && !IsMouseCaptured) FinishDrag(true); };
            LocationChanged += delegate { PlaceBubble(); };
            // One dirty flag per burst, even if Windows reports several events per move.
            inbox.Created += delegate { dirty = true; };
            inbox.Renamed += delegate { dirty = true; };
            inbox.Error += delegate { dirty = true; };
            Loaded += delegate {
                RestorePosition();
                Play("waving");
                inbox.EnableRaisingEvents = true;
                Poll();
                timer.Start();
                SystemEvents.DisplaySettingsChanged += DisplayChanged;
            };
            Closed += delegate {
                closed = true;
                SystemEvents.DisplaySettingsChanged -= DisplayChanged;
                SetRendering(false);
                idleWake.Stop();
                timer.Stop();
                inbox.Dispose();
                tray.Visible = false;
                tray.Dispose();
            };
            timer.Interval = TimeSpan.FromMilliseconds(140);
            timer.Tick += delegate { Poll(); };
            idleWake.Tick += delegate {
                idleWake.Stop();
                if (!closed && motion == "idle") RenderMotion(this, EventArgs.Empty);
            };

            var menu = new ContextMenu();
            var history = new MenuItem { Header = "消息中心" };
            history.Click += delegate { OpenCenter(null); };
            menu.Items.Add(history);
            var recentItem = new MenuItem { Header = "未读消息" };
            recentItem.Click += delegate { ToggleRecent(); };
            menu.Items.Insert(0, recentItem);
            companionItem.Click += delegate { OpenCompanion(); };
            menu.Items.Insert(0, companionItem);
            var memory = new MenuItem { Header = "感知与记忆" };
            memory.Click += delegate { OpenCompanion(); desk.OpenMind(); };
            menu.Items.Insert(1, memory);
            var actions = new MenuItem { Header = "更多动作" };
            foreach (var action in Program.Actions)
            {
                string key = action.Key;
                var item = key == "fishing" ? fishMenu : new MenuItem { Header = action.Value };
                if (key == "fishing") item.ToolTip = "看到金色提示时，点一下小巴试试";
                item.Click += delegate { Play(key); };
                if (key == "fishing" || key == "nap" || key == "waving" || key == "pat") menu.Items.Add(item);
                else actions.Items.Add(item);
            }
            menu.Items.Add(actions);
            var sizes = new MenuItem { Header = "小巴大小" };
            foreach (int size in PetOptions.Sizes)
            {
                int percent = size;
                var item = new MenuItem { Header = size + "%" + (size == 125 ? "  默认" : ""),
                    IsCheckable = true, IsChecked = options.Percent == size };
                item.Click += delegate {
                    foreach (MenuItem other in sizes.Items) other.IsChecked = other == item;
                    var resized = PetLayout.Resize(WorkArea(), new Rect(Left, Top, Width, Height), percent);
                    options.Percent = percent;
                    Width = resized.Width; Height = resized.Height;
                    Left = resized.X; Top = resized.Y;
                    PlaceBubble();
                    SavePosition();
                    SaveOptions();
                };
                sizes.Items.Add(item);
            }
            menu.Items.Add(sizes);
            var automatic = new MenuItem { Header = "空闲时自己玩", IsCheckable = true, IsChecked = options.Automatic };
            automatic.Click += delegate { options.Automatic = automatic.IsChecked; SaveOptions(); Play("idle"); };
            menu.Items.Add(automatic);
            var priority = new MenuItem { Header = "优先提醒失败和待处理任务", IsCheckable = true, IsChecked = options.Prioritize };
            priority.Click += delegate { options.Prioritize = priority.IsChecked; attentionStreak = 0; SaveOptions(); };
            menu.Items.Add(priority);
            quiet.Click += delegate {
                try
                {
                    DateTime until = Quiet ? DateTime.MinValue : DateTime.UtcNow.AddHours(1);
                    Messages.SetQuiet(until);
                    quietUntil = until;
                    if (Quiet) Dismiss();
                    dirty = true;
                    UpdateQuietLabel();
                }
                catch (IOException) { MessageBox.Show("无法保存免打扰设置。", Title); }
                catch (UnauthorizedAccessException) { MessageBox.Show("无法写入免打扰设置。", Title); }
            };
            menu.Items.Add(quiet);
            menu.Opened += delegate { UpdateQuietLabel(); };
            var exit = new MenuItem { Header = "退出小巴" };
            exit.Click += delegate { Close(); };
            menu.Items.Add(exit);
            ContextMenu = menu;

            tray.Icon = System.Drawing.Icon.ExtractAssociatedIcon(
                System.Reflection.Assembly.GetExecutingAssembly().Location);
            tray.Text = "小巴桌宠";
            tray.ContextMenuStrip = new Forms.ContextMenuStrip();
            tray.ContextMenuStrip.Items.Add("陪伴面板", null, delegate { OpenCompanion(); });
            tray.ContextMenuStrip.Items.Add("感知与记忆", null, delegate { OpenCompanion(); desk.OpenMind(); });
            tray.ContextMenuStrip.Items.Add("消息中心", null, delegate { OpenCenter(null); });
            tray.ContextMenuStrip.Items.Add("找回小巴", null, delegate { RecallPet(); });
            tray.ContextMenuStrip.Items.Add("退出小巴", null, delegate { Close(); });
            tray.DoubleClick += delegate { RecallPet(); };
            tray.Visible = true;
        }

        private bool Quiet { get { return DateTime.UtcNow < quietUntil; } }
        private bool Focusing { get { return companion.SilentAt(DateTime.UtcNow); } }

        private void OpenCompanion()
        {
            if (desk == null)
            {
                desk = new CompanionWindow(companion, motions["idle"].Frames[0], CompanionChanged,
                    delegate(string query, bool unread, bool attention, string id) { OpenCenter(id, unread, query, attention); }, context);
                desk.Closed += delegate { desk = null; };
            }
            desk.Present();
        }

        private void CompanionChanged(string action)
        {
            ObserveContext();
            dirty = true;
            nextTick = 0;
            if (Focusing) Dismiss();
            if (!pressed && action != null) Play(action);
        }

        private void ObserveContext()
        {
            var now = clock.ElapsedMilliseconds;
            nextSample = now + 1500;
            bool muted = heldMail != null && !releaseAt.HasValue;
            var utc = DateTime.UtcNow;
            context.Observe(utc, now, Quiet);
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
            nextTick = clock.ElapsedMilliseconds + 900;
            var utc = DateTime.UtcNow;
            var c = companion.Clock;
            try
            {
                if (clock.ElapsedMilliseconds >= nextRestore)
                {
                    nextRestore = clock.ElapsedMilliseconds + 5000;
                    if (companion.RestoreList() && desk != null) desk.Restored();
                }
                bool delivered = false;
                try { delivered = companion.Deliver(utc); }
                catch (IOException) { RetryCompanion(); }
                catch (UnauthorizedAccessException) { RetryCompanion(); }
                bool finished = await companion.FinishAsync(utc);
                if (closed) return;
                if (finished || delivered)
                {
                    dirty = true;
                    if (desk != null) desk.OnDelivery(finished);
                }
                string status = c.Active ? (c.Paused ? "已暂停" : c.IsBreak ? "休息" : "专注") + " " +
                    CompanionWindow.Time(c.RemainingSeconds(utc)) : null;
                companionItem.Header = status == null ? "陪伴面板" : "陪伴面板  ·  " + status;
                countdown.Visibility = c.Active ? Visibility.Visible : Visibility.Collapsed;
                if (c.Active)
                {
                    countdown.Content = CompanionWindow.Time(c.RemainingSeconds(utc));
                    countdown.Background = c.Paused ? Brushes.LightGray : c.IsBreak ? Brushes.PaleTurquoise : Brushes.Lavender;
                    countdown.Foreground = Brushes.MidnightBlue;
                    AutomationProperties.SetName(countdown, status + " 打开陪伴面板");
                }
                string feeling = status ?? (context.Suppress ? "静默收件" : mood.Describe(clock.ElapsedMilliseconds));
                if (currentMood != feeling)
                {
                    currentMood = feeling;
                    tray.Text = "小巴 · " + feeling;
                    stage.ToolTip = tray.Text + "　点头顶摸摸，点身体挥手，双击跳跃，右键打开菜单";
                }
                if (desk != null) desk.Refresh(utc);
            }
            catch (IOException) { RetryCompanion(); }
            catch (UnauthorizedAccessException) { RetryCompanion(); }
            finally { ticking = false; }
        }

        private void RetryCompanion()
        {
            nextTick = clock.ElapsedMilliseconds + 5000;
            if (desk != null) desk.ShowFailure();
        }

        private void UpdateQuietLabel()
        {
            quiet.Header = Quiet ? "恢复提醒（已暂停至 " + quietUntil.ToLocalTime().ToString("HH:mm") + "）" : "免打扰 1 小时";
        }

        private void OpenCenter(string id) { OpenCenter(id, false); }

        private void OpenCenter(string id, bool onlyUnread, string query = "", bool attention = false)
        {
            if (recent != null) recent.Close();
            if (center == null)
            {
                center = new MessageCenter(MarkRead, AfterRead, delegate(string title) {
                    OpenCompanion(); desk.Draft(title);
                });
                center.Closed += delegate { center = null; };
            }
            center.Present(id, onlyUnread, query, attention);
        }

        private void ToggleRecent()
        {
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
            var area = screen.WorkingArea;
            var source = PresentationSource.FromVisual(this);
            if (source == null || source.CompositionTarget == null) return SystemParameters.WorkArea;
            var transform = source.CompositionTarget.TransformFromDevice;
            return new Rect(transform.Transform(new Point(area.Left, area.Top)),
                transform.Transform(new Point(area.Right, area.Bottom)));
        }

        private void DisplayChanged(object sender, EventArgs e)
        {
            Dispatcher.BeginInvoke(new Action(delegate {
                if (closed || pressed) return;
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
            var area = SystemParameters.WorkArea;
            Left = area.Right - Width - 28;
            Top = area.Bottom - Height - 24;
            SavePosition();
            Play("waving");
        }

        private void RestorePosition()
        {
            try
            {
                var values = File.ReadAllText(position).Split(' ');
                double x, y;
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
            try { File.WriteAllText(position, String.Format(CultureInfo.InvariantCulture, "{0} {1}", Left, Top)); }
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
            if (rendering == enabled) return;
            rendering = enabled;
            if (enabled) CompositionTarget.Rendering += RenderMotion;
            else CompositionTarget.Rendering -= RenderMotion;
        }

        private void ScheduleIdleFrame(long elapsed)
        {
            int delay = IdlePlayback.Delay(motions["idle"], elapsed);
            // Dense sequences such as the blink stay synchronized to display refresh.
            // Held poses need no per-refresh callbacks.
            if (delay <= 24) { SetRendering(true); return; }
            SetRendering(false);
            idleWake.Interval = TimeSpan.FromMilliseconds(delay);
            idleWake.Start();
        }

        private void Play(string name)
        {
            if (closed) return;
            idleWake.Stop();
            motion = name;
            started = clock.ElapsedMilliseconds;
            if (name == "idle") nextGesture = started + random.Next(16000, 31001);
            bool scene = PetActivity.Duration(name) > 0;
            placement.Matrix = Animation.Rest;
            if (name == "pat") mood.Touch(started);
            activity.Visibility = scene ? Visibility.Visible : Visibility.Collapsed;
            character.Visibility = scene ? Visibility.Hidden : Visibility.Visible;
            AutomationProperties.SetItemStatus(character, name == "settle" ? "站稳" : Program.Actions[name]);
            if (scene) activity.SetFrame(name, 0, motions["idle"], dragDirection);
            else character.Source = motions[name].Frames[0];
            if (name == "idle") ScheduleIdleFrame(0);
            else SetRendering(true);
        }

        private Point ScreenPointer(MouseEventArgs e)
        {
            return PresentationSource.FromVisual(this).CompositionTarget.TransformFromDevice.Transform(
                PointToScreen(e.GetPosition(this)));
        }

        private void BeginDrag(object sender, MouseButtonEventArgs e)
        {
            pointerStart = ScreenPointer(e);
            var local = e.GetPosition(stage);
            touchedHead = local.Y < 53 && local.X >= 21 && local.X <= 79;
            dragDirection = 0;
            windowStart = new Point(Left, Top);
            drag.Reset();
            clicks = e.ClickCount;
            pressed = CaptureMouse();
        }

        private void MovePet(object sender, MouseEventArgs e)
        {
            if (!pressed) return;
            var delta = ScreenPointer(e) - pointerStart;
            if (!drag.Track(delta)) return;
            var x = windowStart.X + delta.X;
            dragDirection = drag.Direction;
            var direction = dragDirection < 0 ? "running-left" : dragDirection > 0 ? "running-right" : "idle";
            if (motion != direction) Play(direction);
            Left = x;
            Top = windowStart.Y + delta.Y;
        }

        private void EndDrag(object sender, MouseButtonEventArgs e)
        {
            if (!pressed) return;
            FinishDrag(false);
        }

        private void FinishDrag(bool cancelled)
        {
            pressed = false;
            if (IsMouseCaptured) ReleaseMouseCapture();
            if (drag.Moving) FitToScreen();
            if (cancelled && !drag.Moving) return;
            mood.Touch(clock.ElapsedMilliseconds);
            double elapsed = (clock.ElapsedMilliseconds - started) / 1000.0;
            if (!drag.Moving && motion == "fishing" && PetActivity.CanCatch(elapsed))
            {
                if (activity.TryCatch(elapsed)) fishMenu.Header = Program.Actions["fishing"] + "  ·  本次钓到 " + (++catches) + " 条金鱼";
                return;
            }
            Play(drag.Moving ? "settle" : clicks > 1 ? "jumping" : touchedHead ? "pat" : "waving");
        }

        private void Poll()
        {
            long now = clock.ElapsedMilliseconds;
            if (now >= nextSample) ObserveContext();
            if (!ticking && now >= nextTick) TickCompanion();
            if (!pressed && recall.WaitOne(0)) RecallPet();
            if (showCenter.WaitOne(0)) OpenCenter(null);
            if (showCompanion.WaitOne(0)) OpenCompanion();
            if (!pressed && motion != "settle")
                foreach (var pair in signals) if (pair.Value.WaitOne(0)) Play(pair.Key);
            if (bubble != null && now >= dismissAt && !bubble.IsMouseOver) Dismiss();
            if (!reading && !companion.Finishing && (dirty || now >= nextPoll)) ReadNext();
        }

        private void RenderMotion(object sender, EventArgs e)
        {
            if (closed) return;
            long now = clock.ElapsedMilliseconds;
            long elapsed = Math.Max(0, now - started);
            if (PetActivity.Duration(motion) > 0)
            {
                double t = elapsed / 1000.0;
                if (t >= PetActivity.Duration(motion)) Play("idle");
                else activity.SetFrame(motion, t, motions["idle"], dragDirection);
                return;
            }
            var animation = motions[motion];
            long frame = animation.FrameAt(motion, elapsed);
            bool dragging = pressed && drag.Moving && (motion == "running-left" || motion == "running-right");
            if (frame >= animation.Frames.Length && motion != "idle" && !dragging)
            {
                Play("idle");
                return;
            }
            if (motion == "idle" && options.Automatic && !Quiet && !Focusing && !context.Suppress && !pressed && bubble == null && recent == null &&
                !ContextMenu.IsOpen && now >= nextGesture)
            {
                string suggestion = mood.Suggest(now);
                if (suggestion != null) { Play(suggestion); return; }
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
                var choice = idleGestures[gesture++];
                if (currentMood == "困了" && (choice == "jumping" || choice == "running"))
                    choice = "waiting";
                Play(choice);
                return;
            }
            var next = animation.Frames[frame % animation.Frames.Length];
            if (motion == "jumping") placement.Matrix = animation.Placement((int)(frame % animation.Frames.Length));
            if (character.Source != next) character.Source = next;
            if (motion == "idle") ScheduleIdleFrame(elapsed);
        }

        private async void ReadNext()
        {
            if (closed) return;
            reading = true;
            dirty = false;
            nextPoll = clock.ElapsedMilliseconds + 5000;
            bool ready = bubble == null && recent == null;
            bool silent = Quiet || Focusing || context.Suppress;
            bool archive = Quiet;
            var batch = heldMail;
            var cutoff = releaseAt;
            // Keep the held IDs when the user returns mid-focus. A manual end
            // should not silently discard a pending return summary.
            bool waitForFocus = Focusing && !Quiet && options.Aware && options.ReturnBrief;
            bool completeBatch = batch != null && cutoff.HasValue && !waitForFocus;
            DateTime captureUntil = cutoff ?? DateTime.UtcNow;
            bool report = completeBatch && context.TakeReturn().HasValue && !silent && ready;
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
                if (file != null || returned != null) ObserveContext();
                if (completeBatch && batch == heldMail && !context.Suppress)
                {
                    heldMail = null; releaseAt = null; dirty = true;
                }
                if (ready) deferred.IntersectWith(pending);
                deferred.UnionWith(pending);
                envelope.Background = unread ? Brushes.RoyalBlue : Brushes.AliceBlue;
                envelope.Foreground = unread ? Brushes.White : Brushes.MidnightBlue;
                envelope.ToolTip = (Quiet ? "免打扰中 · " : Focusing ? "专注中 · " : context.Suppress ? "静默收件 · " : "") +
                    (unread ? "你有未读消息" : "暂无未读消息");
                if (Quiet || Focusing || context.Suppress || bubble != null || recent != null || generation != context.Generation) return;
                if (returned != null)
                {
                    dirty = true;
                    if ((returned.Unread > 0 || returned.Incomplete) && context.Options.ReturnBrief)
                        ShowNotice(new Notice { source = "小巴", state = "review", title = "静默期间的消息",
                            text = returned.Summary() }, true);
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

        private void ShowNotice(Notice n, bool summary = false)
        {
            var stack = new StackPanel();
            stack.Children.Add(new TextBlock { Text = n.Status + "  ·  " + n.source, FontSize = 11,
                Foreground = n.state == "failed" ? Brushes.Firebrick : Brushes.RoyalBlue,
                TextTrimming = TextTrimming.CharacterEllipsis });
            stack.Children.Add(new TextBlock { Text = n.title, FontSize = 14, FontWeight = FontWeights.SemiBold,
                TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 2) });
            if (n.text.Length > 0) stack.Children.Add(new TextBlock { Text = n.text, TextWrapping = TextWrapping.Wrap });
            var actions = new WrapPanel { Margin = new Thickness(0,5,0,0) };
            if (summary) actions.Children.Add(RecentBubble.ActionButton("收起", Dismiss));
            else actions.Children.Add(RecentBubble.ActionButton("已读", MarkShownRead));
            actions.Children.Add(RecentBubble.ActionButton("未读消息", ToggleRecent));
            if (n.SourceLink() != null)
            {
                var link = n.SourceLink();
                var back = RecentBubble.ActionButton("", delegate { if (n.OpenSource()) MarkShownRead(); });
                back.Content = new TextBlock { Text = n.SourceCaption(link), MaxWidth = 186, TextTrimming = TextTrimming.CharacterEllipsis };
                back.ToolTip = n.SourceCaption(link);
                AutomationProperties.SetName(back, n.SourceCaption(link));
                actions.Children.Add(back);
            }
            var panel = new DockPanel();
            DockPanel.SetDock(actions, Dock.Bottom);
            panel.Children.Add(actions);
            panel.Children.Add(new ScrollViewer { MaxHeight = n.SourceLink() == null ? 155 : 128,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = stack });
            var card = new Border { CornerRadius = new CornerRadius(12), Background = Brushes.White,
                BorderBrush = Brushes.LightSteelBlue, BorderThickness = new Thickness(1), Padding = new Thickness(12),
                Child = panel };
            bubble = new Window { Title = "小巴消息 · " + n.source, Owner = this, Width = 236,
                SizeToContent = SizeToContent.Height, WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize,
                AllowsTransparency = true, Background = Brushes.Transparent, ShowActivated = false, ShowInTaskbar = false,
                Topmost = true, Content = card, Left = Left, Top = Top };
            bubble.MouseRightButtonUp += delegate { Dismiss(); };
            bubble.MouseLeftButtonUp += delegate(object sender, MouseButtonEventArgs e) {
                if (e.OriginalSource is TextBlock && shownFile != null)
                    OpenCenter(Path.GetFileNameWithoutExtension(shownFile));
            };
            bubble.SizeChanged += delegate { PlaceBubble(); };
            if (!pressed && motion != "settle") Play(n.source == "小巴" && n.state == "review" ? "tea" : n.state);
            dismissAt = clock.ElapsedMilliseconds + Math.Max(7000, Math.Min(25000, n.text.Length * 130));
            bubble.Show();
            PlaceBubble();
        }

        private void PlaceBubble()
        {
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
            if (center != null) center.RequestRefresh();
            if (desk != null) desk.RequestBrief();
            dirty = true;
            if (shownFile != null && ids.Contains(Path.GetFileNameWithoutExtension(shownFile)))
            {
                shownFile = null;
                Dismiss();
            }
        }
    }
}
