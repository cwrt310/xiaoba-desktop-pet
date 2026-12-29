using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace XiaobaDesktop
{
    // Coordinates are shared with RoomArt. The room is a static two-density
    // layer; only the small aquarium and character repaint on animation ticks.
    internal sealed partial class RoomScene : Canvas
    {
        private readonly Image background = new Image { Width=600, Height=300 };
        private readonly Viewbox bowl;
        private readonly RoomWeather weather = new RoomWeather();
        private readonly RoomBloom flowers = new RoomBloom();
        private readonly RoomBed bed = new RoomBed();
        private readonly Ellipse shadow = new Ellipse { Width=86, Height=13, Fill=PanelTheme.Paint("#48342257") };
        private readonly RoomFeedback effects = new RoomFeedback();
        private readonly FishGarden tank = new FishGarden { Width=560, Height=245, IsHitTestVisible=false };
        private readonly Grid pet = new Grid { Width=100, Height=108, IsHitTestVisible=false };
        private readonly PetActivity pose = new PetActivity { HideBitePrompt=true };
        private readonly Image sprite = new Image { Stretch=Stretch.Fill };
        private readonly TranslateTransform movement = new TranslateTransform();
        private readonly Dictionary<string,Animation> motions;
        private BitmapSource[] waveEntry;
        private readonly Action<string> interact;
        private int backdrop = -1;
        private readonly RoomRoutine routine=new RoomRoutine();
        internal Func<double> Closeness { set { routine.Closeness=value; } }
        internal void BeginVisit() { JustFinished=null; }
        internal string JustFinished { get; private set; }
        private double elapsed, fishTime, walk, origin, target, rest=6;
        private bool automatic, focusing, takingBreak;
        private string queued;
        private double exitFrom,exitElapsed;
        internal int Pats { get; private set; }
        private string activity = "idle";
        internal int Period { get; private set; }
        internal double Position { get; private set; }
        internal bool Walking { get { return elapsed < walk; } }
        internal string Activity { get { return activity; } }
        internal bool Resting { get { return activity == "idle"; } }

        internal RoomScene(Dictionary<string,Animation> animations, Action<string> pick)
        {
            motions = animations;
            interact = pick;
            Width = 600; Height = 300;
            Clip = new RectangleGeometry(new Rect(0,0,600,300),18,18);
            UseLayoutRounding = false;
            RenderOptions.SetBitmapScalingMode(this,BitmapScalingMode.HighQuality);
            Children.Add(background);
            SetLeft(whale,64); SetTop(whale,68);
            Children.Add(whale);
            Children.Add(weather);
            InitLayers();
            flowers.RenderTransform=potMove;
            bed.RenderTransform=quiltMove;
            Children.Add(flowers);
            bowl = new Viewbox { Child=tank, Width=126, Height=60, Stretch=Stretch.Fill, IsHitTestVisible=false };
            Children.Add(bowl);
            SetLeft(bowl,433); SetTop(bowl,66);
            shadow.RenderTransform=movement;
            Children.Add(shadow);
            SetLeft(shadow,-43); SetTop(shadow,259);
            pet.Children.Add(sprite); pet.Children.Add(pose);
            pet.Children.Add(ribbon); pet.Children.Add(greeting);
            var transform = new TransformGroup();
            transform.Children.Add(new ScaleTransform(1.36,1.36,50,108));
            transform.Children.Add(movement);
            pet.RenderTransform = transform;
            Children.Add(pet);
            Children.Add(bed);
            InitStar();
            Children.Add(delight);
            Children.Add(effects);
            SetLeft(pet,-50); SetTop(pet,161);
            Position=target=origin=292;
            FootY=269;
            InitFurnitureInput();
            MouseMove += delegate(object s, MouseEventArgs e) {
                if (HandleFurnitureMove(e)) return;
                if (Playing) { MoveStar(e.GetPosition(this)); return; }
                string key=Hit(e.GetPosition(this));
                Cursor=key==null ? Cursors.Arrow : Cursors.Hand;
                effects.Hint(key);
            };
            MouseLeave+=delegate { effects.Hint(null); };
            IsHitTestVisibleChanged+=delegate { if (!IsHitTestVisible) effects.Hint(null); };
            MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) {
                var point=e.GetPosition(this);
                if (Playing)
                {
                    e.Handled=true;
                    var frame=Parent as Viewbox;
                    if (frame!=null) frame.Focus();
                    if (PickStar(point) && !CaptureMouse()) ReturnStar();
                    return;
                }
                if (BeginFurnitureInput(point)) { e.Handled=true; return; }
                if (EditingLayout || Hit(point)==null) return;
                e.Handled=true;
                ClickRoom(point,Hit(point));
            };
            DrawPet();
        }

        internal string Hit(Point p)
        {
            if ((p-shelf).LengthSquared<=26*26) return "play";
            if (bed.Visibility==Visibility.Visible && bed.TouchArea.Contains(p-Shift(Furnishing.Bed))) return "pat";
            if (HitTank(p)) return "garden";
            if (bed.Visibility!=Visibility.Visible && new Rect(Position-45,FootY-146,90,150).Contains(p)) return "pat";
            if (new Rect(197,120,48,53).Contains(p-Shift(Furnishing.Tea))) return "tea";
            Point flower=p-Shift(Furnishing.Plant);
            if (new Rect(355,148,82,67).Contains(flower) || new Rect(374,216,48,38).Contains(flower)) return "water";
            if (new Rect(410,142,190,111).Contains(p-Shift(Furnishing.Bed))) return "nap";
            if (RoomBounds.Contains(arrangement,Furnishing.Lamp,p)) return "light";
            if (HitDesk(p)) return "study";
            if (new Rect(187,22,217,137).Contains(p)) return Rainy ? "rain" : "waving";
            if (RoomBounds.Contains(arrangement,Furnishing.Rug,p) ||
                (Shift(Furnishing.Rug)==default(Vector) && p.X>=110 && p.X<=490 && p.Y>=239 && p.Y<=300)) return "come";
            return null;
        }

        internal void SetFish(int[] species)
        {
            tank.SetFish(species.Length==0 ? new[]{0} : species);
        }

        internal void Configure(int hour,int rug,int level,bool play,bool focus,bool onBreak=false)
        {
            Period=hour<6 || hour>=19 ? 3 : hour<11 ? 0 : hour<17 ? 1 : 2;
            if (automatic && !play && !dayPlan.Manual)
            {
                dayPlan.Cancel();
                if (Resting) rest=elapsed+routine.RestSeconds();
            }
            if (!play || focus || onBreak)
            {
                firstVisit=null;
                if (personalChoice || focus || onBreak) ClearMoment();
            }
            automatic=play;
            if (focus!=focusing || onBreak!=takingBreak)
            {
                routine.Mode(focus,onBreak);
                dayPlan.ChangeMode();
                // Finish the current gesture before settling into a new routine.
                if (Resting) rest=Math.Min(rest,elapsed+1.2);
            }
            focusing=focus;
            takingBreak=onBreak;
            var key=Period*12 + rug*4 + level;
            if (backdrop==key) return;
            weather.Configure(Period,level);
            PaintLayers(Period,rug,level);
            ApplyOffsets(arrangement.Offsets);
            backdrop=key;
        }

        internal void Celebrate(int count,string reward)
        {
            effects.Earn(count,reward);
        }

        private bool Waving { get { return activity=="waving" || activity=="greet"; } }
        private double Duration
        {
            get { return Waving ? motions["waving"].DurationMs("waving")/1000.0 : PetActivity.Duration(activity); }
        }

        internal void Act(string name)
        {
            if (name=="greet" && (visitDays<3 || Playing)) return;
            dayPlan.Cancel();
            routine.Remember(name=="come" ? "waving" : name);
            RequestAction(name);
        }

        private void RequestAction(string name,bool restart=false)
        {
            if (personalChoice && moment!=null && moment.FreeChoice && name!=activity && Interrupted!=null &&
                (!Walking && elapsed-walk>=.8 && elapsed-walk<Duration*.85)) Interrupted(moment);
            ClearMoment();
            // Cancel before scrubbing through an outro, not when the next walk begins.
            if (name!="tend") waterPending=false;
            if (name=="pat")
            {
                Pats=(activity=="pat" || queued=="pat") ? Pats+1 : 1;
                if (bed.Visibility==Visibility.Visible)
                    effects.Heart(bed.TouchArea.Left+bed.TouchArea.Width*.5+Shift(Furnishing.Bed).X,Pats);
                else if (Pats>1) effects.Heart(Position,Pats);
            }
            if (queued!=null) { queued=name; return; }
            if (name==activity && !Resting && (!restart || Walking))
            {
                if (name=="pat") elapsed=Math.Min(elapsed,.94);
                return;
            }
            // Put the book/cup away, or sit up first. Advance the natural outro
            // instead of instantly switching from a horizontal pose to a walk.
            if (!Walking && (activity=="nap" || activity=="tea" || activity=="study" ||
                DayRoutine.Describe(activity)!=null || activity=="fishing"))
            {
                double t=elapsed-walk;
                if (t>.06 && Duration-t>.06)
                {
                    queued=name;
                    exitFrom=t;
                    exitElapsed=0;
                    return;
                }
            }
            BeginAction(name);
        }

        private void BeginAction(string name)
        {
            moment=requestedMoment;
            requestedMoment=null;
            personalChoice=butterflyLaunched=false;
            queued=null;
            if (name!="tend") waterPending=false;
            if (name=="play") EndFlowerPreview();
            firstVisit=null;
            JustFinished=null;
            if (name=="play")
            {
                waveEntry=null;
                activity=name;
                elapsed=walk=0;
                volleyFromY=FootY;
                Game=new RoomVolley(Position,random);
                DrawKeepsakes();
                effects.Visibility=Visibility.Hidden;
                DrawGame(0);
                return;
            }
            bool wave=name=="waving" || name=="greet";
            var neutral=wave && Resting ? Undressed(sprite.Source as BitmapSource) : null;
            waveEntry=neutral!=null && neutral!=motions["idle"].Frames[0]
                ? motions["waving"].WaveEntry(neutral) : null;
            origin = Position;
            originY=FootY;
            target=SeatX(name);
            targetY=SeatY(name);
            double distance=new Vector(target-origin,targetY-originY).Length;
            walk=distance<2 ? 0 : .5 + distance/123;
            activity=name=="come" ? "waving" : name;
            if (activity=="idle") rest=routine.RestSeconds();
            elapsed=0;
            DrawPet();
        }

        internal void AdvanceEffects(double dt)
        {
            effects.Advance(dt);
            AdvanceFlowers(dt);
        }

        internal void Advance(double seconds,double? wallSeconds=null)
        {
            // A just-started flourish should not consume time spent hidden.
            delight.Advance(seconds);
            if (Resting && moment!=null && moment.Butterfly && !delight.Active) ClearMoment();
            AdvanceEffects(wallSeconds ?? seconds);
            elapsed+=seconds;
            fishTime+=seconds;
            if (fishTime>=.05) { weather.Advance(fishTime); tank.Advance(fishTime); fishTime=0; }
            if (Game!=null) { DrawGame(seconds); return; }
            if (queued!=null)
            {
                double duration=activity=="nap" ? .75 : .64;
                exitElapsed+=seconds;
                if (exitElapsed>=duration)
                {
                    double remainder=exitElapsed-duration;
                    BeginAction(queued);
                    if (Game!=null) { DrawGame(remainder); return; }
                    elapsed=remainder;
                }
                else
                {
                    double t=exitElapsed/duration;
                    double end=exitFrom<Duration*.5 ? 0 : Duration;
                    double start=exitFrom;
                    // Scrub only the release portion of a held pose, avoiding the
                    // whole middle sequence at fast-forward speed on interruption.
                    if (activity=="nap") start=end==0 ? Math.Min(start,1.75) : Math.Max(start,end-1.75);
                    else if (activity=="tea") start=end==0 ? Math.Min(start,2.35) : Math.Max(start,end-2.35);
                    elapsed=walk+start+(end-start)*t*t*(3-2*t);
                    DrawPet();
                    return;
                }
            }
            if (waterPending && activity=="tend" && elapsed-walk>=RoomFurniture.WaterContact)
                WaterReachedPot();
            if (Resting)
            {
                if ((automatic || dayPlan.Pending) && elapsed>=rest) { NextGesture(); return; }
            }
            else if (elapsed>=walk+Duration)
            {
                UpdateFeet(1);
                CompleteGesture();
            }
            DrawPet();
        }

        private void DrawPet()
        {
            bool asleep=activity=="nap" && !Walking;
            bool animate=Walking || Resting || Waving;
            sprite.Visibility=animate ? Visibility.Visible : Visibility.Collapsed;
            pose.Visibility=animate || asleep ? Visibility.Collapsed : Visibility.Visible;
            shadow.Visibility=asleep ? Visibility.Hidden : Visibility.Visible;
            bed.Visibility=asleep ? Visibility.Visible : Visibility.Collapsed;
            double fraction=Walking ? elapsed/walk : 1;
            UpdateFeet(fraction);
            PlaceDelight();
            DrawKeepsakes();
            if (EditingLayout && Resting && guide.Visibility!=Visibility.Visible) DrawGuide();
            if (asleep)
            {
                bed.SetFrame(Math.Max(0,elapsed-walk),DressedIdle(),Period);
                return;
            }
            if (!animate)
            {
                bool mirror=activity=="tend" && MirrorTending;
                if (mirror!=(pose.RenderTransform is ScaleTransform))
                    pose.RenderTransform=mirror ? (Transform)new ScaleTransform(-1,1,50,54) : Transform.Identity;
                pose.SetFrame(activity,elapsed-walk,DressedIdle());
                return;
            }
            string key=Walking ? (target>origin ? "running-right" : "running-left") : Waving ? "waving" : activity;
            var animation=motions[key];
            // Anchor the gait to travelled distance; slow feet while arriving.
            // The final sample of each two-step cycle repeats the first.
            long frame=Walking ? (long)(new Vector(Position-origin,FootY-originY).Length/170*animation.LoopLength) :
                animation.FrameAt(key,(long)((elapsed-walk)*1000));
            if (waveEntry!=null && frame>=waveEntry.Length) waveEntry=null;
            var walkingFrame=frame%animation.LoopLength;
            // Settle back onto the planted feet pose at the end of a stride.
            if (Walking && Math.Min(elapsed,walk-elapsed)<.09)
                sprite.Source=Dressed(motions["idle"].Frames[0]);
            else sprite.Source=Dressed(waveEntry!=null ? waveEntry[frame] : animation.Frames[Walking ? walkingFrame : frame%animation.Frames.Length]);
        }
    }

    // Reuse one unobtrusive status label and a bounded set of tiny particles.
    internal sealed class RoomFeedback : Canvas
    {
        private readonly TextBlock caption=new TextBlock { Foreground=Brushes.White,FontSize=14,FontWeight=FontWeights.SemiBold };
        private readonly Border badge;
        private readonly Path[] hearts=new Path[5];
        private readonly double[] started=new double[5];
        private readonly double[] at=new double[5];
        private int serial;
        private double clock,until;
        private string hint;

        internal RoomFeedback()
        {
            Width=600; Height=300; IsHitTestVisible=false;
            badge=new Border { Background=PanelTheme.Paint("#DD192340"),CornerRadius=new CornerRadius(13),
                Padding=new Thickness(12,5,12,5),Child=caption,Visibility=Visibility.Hidden };
            Children.Add(badge);
            SetLeft(badge,15); SetTop(badge,13);
            var shape=Geometry.Parse("M0,7 C-22,-6 -6,-16 0,-8 C6,-16 22,-6 0,7 Z");
            shape.Freeze();
            for (int i=0;i<hearts.Length;i++)
            {
                var heart=new Path { Data=shape,Fill=PanelTheme.Paint(i%2==0 ? "#FF6991" : "#FF9FB3"),
                    Stroke=Brushes.White,StrokeThickness=1.25, Visibility=Visibility.Hidden };
                Children.Add(heart);
                hearts[i]=heart;
            }
        }

        internal void Heart(double x,int count)
        {
            int slot=serial++%hearts.Length;
            started[slot]=clock;
            at[slot]=x+(count%2==0 ? 37 : -37);
            hearts[slot].Visibility=Visibility.Visible;
            Advance(0);
        }

        internal void Earn(int count,string reward)
        {
            Say("★  +"+count+(reward==null ? "  星光" : "    点亮了"+reward));
        }

        internal void Say(string text)
        {
            until=clock+2.35;
            Show(text);
        }

        internal void Hint(string key)
        {
            hint=key=="play" ? "小星星  ·  和我传星" : key=="come" ? "地毯  ·  叫我过来" :
                key=="water" ? "窗边花  ·  浇花" : key=="study" ? "书桌  ·  陪我读书" : key=="nap" ? "小床  ·  打个盹" :
                key=="light" ? "吊灯  ·  看看灯光" : key=="garden" ? "鱼缸  ·  看看小鱼" : key=="tea" ? "热茶  ·  喝一口" :
                key=="rain" ? "窗边  ·  听雨" : key=="waving" ? "窗边  ·  挥挥手" : key=="pat" ? "摸摸头" : null;
            if (until<=clock) Show(hint);
        }

        private void Show(string text)
        {
            caption.Text=text;
            badge.Opacity=1;
            badge.Visibility=text==null ? Visibility.Hidden : Visibility.Visible;
        }

        internal void Advance(double dt)
        {
            clock+=dt;
            if (until>0)
            {
                if (until<=clock) { until=0; Show(hint); }
                else badge.Opacity=Math.Min(1,(until-clock)*4);
            }
            for (int i=0;i<hearts.Length;i++)
            {
                var heart=hearts[i];
                if (heart.Visibility!=Visibility.Visible) continue;
                double t=(clock-started[i])/1.12;
                if (t>=1) { heart.Visibility=Visibility.Hidden; continue; }
                heart.Opacity=Math.Min(1,(1-t)*2);
                SetLeft(heart,at[i]+8*Math.Sin(t*5+i));
                SetTop(heart,145-54*t);
            }
        }
    }
}
