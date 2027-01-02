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
        private int[] displayedFish;
        private readonly Grid pet = new Grid { Width=100, Height=108, IsHitTestVisible=false };
        private readonly PetActivity pose = new PetActivity { HideBitePrompt=true };
        private readonly Image sprite = new Image { Stretch=Stretch.Fill };
        private readonly RoomStride stride = new RoomStride { Visibility=Visibility.Collapsed };
        private BitmapSource departure;
        private double walkDistance;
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
            InitSouvenirs();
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
            pet.Children.Add(sprite); pet.Children.Add(pose); pet.Children.Add(stride);
            pet.Children.Add(ribbon); pet.Children.Add(crown); pet.Children.Add(greeting);
            var transform = new TransformGroup();
            transform.Children.Add(new ScaleTransform(1.36,1.36,50,108));
            transform.Children.Add(movement);
            pet.RenderTransform = transform;
            Children.Add(pet);
            InitForeground();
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
            var front=FrontAt(p);
            if (front.HasValue) return front.Value==Furnishing.Plant ? "water" : RoomBounds.Actions[(int)front.Value];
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
            // Keep the species shown in the tank, including the guest fish.
            // Callers may reuse their array after updating the room.
            displayedFish=species.Length==0 ? new[]{0} : (int[])species.Clone();
            tank.SetFish(displayedFish);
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
                if (personalChoice || focus || onBreak || (PendingSketch && nextSketch.Sketch.Automatic)) ClearMoment();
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
            finishedSketch=null;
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
                stride.Visibility=Visibility.Collapsed;
                waveEntry=null;
                activity=name;
                elapsed=walk=0;
                volleyFromY=FootY;
                Game=new RoomVolley(Position,random);
                SortLayers();
                DrawKeepsakes();
                effects.Visibility=Visibility.Hidden;
                DrawGame(0);
                return;
            }
            bool interrupted=Walking;
            var neutral=Resting ? Undressed(sprite.Source as BitmapSource) : null;
            origin = Position;
            originY=FootY;
            target=SeatX(name);
            targetY=SeatY(name);
            walkDistance=new Vector(target-origin,targetY-originY).Length;
            walk=walkDistance<2 ? 0 : .26+.24*Math.Min(1,walkDistance/55)+walkDistance/123;
            departure=neutral ?? motions["idle"].Frames[0];
            // When a pat stops a stride, release the visible step over the
            // opening of the new pose without delaying the interaction.
            if (!interrupted || walk>0) stride.Visibility=Visibility.Collapsed;
            activity=name=="come" ? "waving" : name;
            waveEntry=Waving && walk==0 && departure!=motions["idle"].Frames[0]
                ? motions["waving"].WaveEntry(departure) : null;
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
            if (fishTime>=.05)
            {
                if (!DesktopPreferences.ReduceMotion) { weather.Advance(fishTime); tank.Advance(fishTime); }
                fishTime=0;
            }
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
                if ((automatic || dayPlan.Pending || PendingSketch) && elapsed>=rest) { NextGesture(); return; }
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
            bool animate=Resting || Waving;
            sprite.Visibility=animate && !Walking ? Visibility.Visible : Visibility.Collapsed;
            pose.Visibility=Walking || animate || asleep ? Visibility.Collapsed : Visibility.Visible;
            shadow.Visibility=asleep ? Visibility.Hidden : Visibility.Visible;
            bed.Visibility=asleep ? Visibility.Visible : Visibility.Collapsed;
            double fraction=Walking ? elapsed/walk : 1;
            double progress=UpdateFeet(fraction);
            SortLayers();
            if (Walking) DrawWalk(progress);
            else if (stride.Visibility==Visibility.Visible)
            {
                if (walk>0 || elapsed>=.105) stride.Visibility=Visibility.Collapsed;
                else stride.Opacity=1-elapsed/.105;
            }
            PlaceDelight();
            DrawKeepsakes();
            if (Walking) return;
            if (EditingLayout && Resting && guide.Visibility!=Visibility.Visible) DrawGuide();
            if (asleep)
            {
                bed.SetFrame(Math.Max(0,elapsed-walk),DressedIdle(),Period);
                return;
            }
            if (!animate)
            {
                if (activity=="watchfish")
                {
                    var glass=RoomFurniture.Aquarium(aquariumSlot);
                    Point fish=tank.WatchTarget;
                    var at=glass.TopLeft+Shift(Furnishing.Tank)+new Vector(fish.X*glass.Width,fish.Y*glass.Height);
                    pose.WatchDirection=PetGaze.Direction(at-new Point(Position,FootY-100));
                }
                bool mirror=activity=="tend" && MirrorTending;
                if (mirror!=(pose.RenderTransform is ScaleTransform))
                    pose.RenderTransform=mirror ? (Transform)new ScaleTransform(-1,1,50,54) : Transform.Identity;
                pose.SetFrame(activity,elapsed-walk,DressedIdle());
                return;
            }
            string key=Waving ? "waving" : activity;
            var animation=motions[key];
            long frame=DesktopPreferences.ReduceMotion && Resting ? 0 : animation.FrameAt(key,(long)((elapsed-walk)*1000));
            if (waveEntry!=null && frame>=waveEntry.Length) waveEntry=null;
            sprite.Source=Dressed(waveEntry!=null ? waveEntry[frame] : animation.Frames[frame%animation.Frames.Length]);
        }

        private void DrawWalk(double progress)
        {
            stride.Visibility=Visibility.Visible;
            stride.Opacity=1;
            double dx=target-origin;
            if (DesktopPreferences.ReduceMotion)
            {
                stride.Shuffle(Dressed(motions["idle"].Frames[0]),0,0,0);
                return;
            }
            if (walkDistance<42 || Math.Abs(dx)<walkDistance*.38)
            {
                // Tiny adjustments and approaches straight into the room use
                // alternating front-facing boots, never a sideways sprint.
                var idle=motions["idle"];
                int sample=(int)(Math.Min(elapsed,walk-elapsed)*1000/idle.Interval)%idle.LoopLength;
                stride.Shuffle(Dressed(idle.Frames[sample]),progress,dx,walkDistance);
                return;
            }
            var gait=motions[dx>0 ? "running-right" : "running-left"];
            // The boots pass under the hips at 1/4 and 3/4 of both sheets.
            // Distribute the distance over a whole number of steps.
            int steps=Math.Max(1,(int)Math.Round(walkDistance/69));
            double phase=.25+.5*steps*progress;
            int index=(int)Math.Round(phase*gait.LoopLength)%gait.LoopLength;
            double turn=Math.Min(1,Math.Min(elapsed,walk-elapsed)/.24);
            var front=elapsed<walk*.5 ? departure : motions["idle"].Frames[0];
            // Lead the pivot with the eyes and reverse the same poses on
            // arrival. The shoulders and planted feet finish the turn later.
            var views=motions["idle"].Directions;
            int depth=Math.Min(4,(int)(turn*8));
            if (views!=null && depth>0 && turn<.65)
                front=views.Look(dx>0 ? 4 : 12,depth);
            stride.Step(turn<1 ? Dressed(front) : null,Dressed(gait.Frames[index]),
                dx>0 ? 1 : -1,turn*turn*(3-2*turn),phase);
        }

        private void WalkRibbon(ref double x,ref double y,ref double tilt)
        {
            x=stride.Pin.X;
            y=stride.Pin.Y;
            tilt+=stride.Tilt;
        }
    }

    // This layer lives in the same 100 x 108 space as PetActivity. All
    // registration is relative to the ankles, leaving hit tests and shadow
    // on the floor. The wardrobe supplies both views before the turn.
    internal sealed class RoomStride : FrameworkElement
    {
        private static readonly Rect View=new Rect(0,0,100,108);
        private readonly RectangleGeometry top=new RectangleGeometry(new Rect(0,0,100,89.5));
        private readonly RectangleGeometry left=new RectangleGeometry(new Rect(0,89,49.5,19));
        private readonly RectangleGeometry right=new RectangleGeometry(new Rect(49.5,89,50.5,19));
        private readonly MatrixTransform frontPose=new MatrixTransform(),profilePose=new MatrixTransform();
        private readonly MatrixTransform leftBoot=new MatrixTransform(),rightBoot=new MatrixTransform();
        private BitmapSource front,profile;
        private double mix;
        internal Point Pin { get; private set; }
        internal double Tilt { get; private set; }

        internal void Step(BitmapSource forward,BitmapSource side,int direction,double turn,double phase)
        {
            front=forward;
            profile=side;
            // Register the eyes and the top of the hair before a very short
            // exposure (about 30 ms). Keep the ribbon moving through the turn.
            double dx=direction>0 ? 9 : -7;
            frontPose.Matrix=Lean(dx*turn,5*turn);
            profilePose.Matrix=Lean(dx*(turn-1),5*(turn-1));
            mix=Math.Min(1,Math.Max(0,(turn-.39)/.22));
            var forwardPin=frontPose.Transform(new Point(34,13));
            var sidePin=profilePose.Transform(new Point(direction>0 ? 49 : 23,
                18+1.2*Math.Sin(phase*4*Math.PI)));
            Pin=forwardPin+(sidePin-forwardPin)*turn;
            Tilt=4*turn*Math.Cos(phase*4*Math.PI);
            InvalidateVisual();
        }

        private static Matrix Lean(double x,double drop)
        {
            return new Matrix(1,0,-x/72,1-drop/72,106*x/72,106*drop/72);
        }

        internal void Shuffle(BitmapSource forward,double progress,double dx,double distance)
        {
            front=forward;
            profile=null;
            double beat=Math.Sin(progress*2*Math.PI);
            double lift=Math.Min(1,distance/16)*beat*beat;
            double spread=Math.Min(4.5,Math.Abs(dx)*.23)*Math.Sin(progress*Math.PI);
            bool leadLeft=dx<0 ? beat>=0 : beat<0;
            leftBoot.Matrix=Boot(-spread,leadLeft ? lift : 0);
            rightBoot.Matrix=Boot(spread,leadLeft ? 0 : lift);
            double sway=1.45*beat*(dx<0 ? 1 : -1);
            frontPose.Matrix=Lean(sway,.85*lift);
            Pin=frontPose.Transform(new Point(34,13));
            Tilt=sway;
            InvalidateVisual();
        }

        private static Matrix Boot(double reach,double lift)
        {
            // Bend at the cuff. The seam stays attached under the hem.
            return new Matrix(1,0,reach/17,1-.22*lift,-89*reach/17,89*.22*lift);
        }

        private void Part(DrawingContext d,Transform transform,Geometry clip)
        {
            d.PushTransform(transform);
            d.PushClip(clip);
            d.DrawImage(front,View);
            d.Pop();
            d.Pop();
        }

        protected override void OnRender(DrawingContext d)
        {
            if (profile==null)
            {
                Part(d,leftBoot,left);
                Part(d,rightBoot,right);
                Part(d,frontPose,top);
                return;
            }
            if (mix<1)
            {
                d.PushTransform(frontPose);
                d.PushOpacity(1-mix*mix);
                d.DrawImage(front,View);
                d.Pop();
                d.Pop();
            }
            if (mix>0)
            {
                d.PushTransform(profilePose);
                d.PushOpacity(mix*(2-mix));
                d.DrawImage(profile,View);
                d.Pop();
                d.Pop();
            }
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
            Say("★  +"+count+PanelTheme.Text(reward==null ? "  星光" : "    点亮了"+reward,
                (count==1 ? " star" : " stars")+(reward==null ? "" : " · Decor unlocked")));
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
