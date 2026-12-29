using System;
using System.Windows;
using System.Windows.Media;

namespace XiaobaDesktop
{
    // RoomArt owns the pot and foliage. The four shoots start just behind
    // its foreground leaves, in the same coordinates as the pot.
    internal sealed class RoomBloom : FrameworkElement
    {
        private sealed class Shoot
        {
            internal readonly Point Root, Bend, Tip;
            internal readonly double Size, Tilt, Delay;
            internal readonly int OpensAt;
            internal double From, Phase;

            internal Shoot(double x, double y, double cx, double cy, double tx, double ty,
                           double size, double tilt, double delay, int opensAt)
            {
                Root = new Point(x,y);
                Bend = new Point(cx,cy);
                Tip = new Point(tx,ty);
                Size = size;
                Tilt = tilt;
                Delay = delay;
                OpensAt = opensAt;
            }

            // Continuous from leaf (0) through bud (1) to open flower (2).
            internal double At(int growth) { return growth == 0 ? 0 : growth < OpensAt ? 1 : 2; }
        }

        private readonly Shoot[] shoots = {
            new Shoot(385,178.3,386,164,376,157,.79,-32,.43,4), // stays in bud
            new Shoot(401,185,404,176,401,168,1.12,9,0,2),
            new Shoot(388,195,385,186,378,183,.94,-22,.15,3),
            new Shoot(411.4,199,412,193,416,189,.86,25,.36,3)
        };
        private const double WaterTime = 2.95, ReturnTime = .72;
        private int lighting = -1, stage;
        private double elapsed;
        private bool returning;
        private Drawing sprout, bud, rosePetal, peachPetal, pollen, rose, peach, drop, glint;
        private Pen stem, vein, ripple;
        private Brush glow;
        internal bool Active { get; private set; }

        internal RoomBloom()
        {
            Width = 600;
            Height = 300;
            IsHitTestVisible = false;
        }

        internal void Configure(int period, int growth)
        {
            growth = Math.Max(0,Math.Min(3,growth));
            if (lighting == period && stage == growth) return;
            if (lighting != period)
            {
                lighting = period;
                MakeDrawings();
            }
            if (stage != growth)
            {
                stage = growth;
                Active = false;
                foreach (var s in shoots) s.Phase = s.At(stage);
            }
            InvalidateVisual();
        }

        internal void Water(int nextStage) { Begin(nextStage,false); }
        internal void Revert(int realStage) { Begin(realStage,true); }

        private void Begin(int target, bool undo)
        {
            stage = Math.Max(0,Math.Min(3,target));
            returning = undo;
            elapsed = 0;
            Active = !undo; // A fully grown plant still responds to water.
            foreach (var s in shoots)
            {
                s.From = s.Phase;
                if (s.From != s.At(stage)) Active = true;
            }
            InvalidateVisual();
        }

        private static double Ease(double t)
        {
            return t <= 0 ? 0 : t >= 1 ? 1 : t*t*(3-2*t);
        }

        private static double Pulse(double t)
        {
            return t <= 0 || t >= 1 ? 0 : Math.Sin(Math.PI*t);
        }

        internal void Advance(double dt)
        {
            if (!Active || !(dt > 0) || double.IsInfinity(dt)) return;
            elapsed += dt;
            Active = elapsed < (returning ? ReturnTime : WaterTime);
            foreach (var s in shoots)
            {
                // Fold back in reverse order, starting at the youngest shoot.
                double t = returning ? (elapsed - (.43-s.Delay)*.32)/.57
                                     : (elapsed - .09 - s.Delay)/1.06;
                double target = s.At(stage);
                s.Phase = !Active || t >= 1 ? target : s.From + (target-s.From)*Ease(t);
            }
            InvalidateVisual();
        }

        // Match the ambient tints on the leaves, with a little reflected
        // window light on the pale petal edges at night.
        private Color Tint(string hex)
        {
            var c = (Color)ColorConverter.ConvertFromString("#" + hex);
            if (lighting == 0) return Color.FromRgb((byte)(c.R*.93+17), (byte)(c.G*.92+14), (byte)(c.B*.84+38));
            if (lighting == 2) return Color.FromRgb((byte)(c.R*.94+15), (byte)(c.G*.76+12), (byte)(c.B*.72+28));
            if (lighting == 3) return Color.FromRgb((byte)(c.R*.56+7), (byte)(c.G*.54+9), (byte)(c.B*.69+33));
            return c;
        }

        private Brush Ink(string hex) { return new SolidColorBrush(Tint(hex)); }
        private Brush Fade(string top, string bottom)
        {
            return new LinearGradientBrush(Tint(top), Tint(bottom), 90);
        }

        private static Drawing Draw(Action<DrawingContext> paint)
        {
            var group = new DrawingGroup();
            using (var d = group.Open()) paint(d);
            group.Freeze();
            return group;
        }

        private Drawing Petal(bool pink)
        {
            return Draw(delegate(DrawingContext d) {
                var shape = Geometry.Parse("M0,1 C-2,0 -6,-4 -5.8,-8 C-5.6,-12 -2.8,-14 0,-11.4 " +
                    "C3,-14 6,-11.8 5.8,-8 C5.7,-4 2,0 0,1Z");
                var edge = new Pen(Ink(pink ? "AE4B68" : "BA614E"),1.08) { LineJoin = PenLineJoin.Round };
                d.DrawGeometry(pink ? Fade("FFF2E6","FF608A") : Fade("FFFFE7","FF994F"),edge,shape);
                d.DrawGeometry(Ink(pink ? "F46188" : "F38646"),null,Geometry.Parse(
                    "M-3,-3 Q-2,-4 -2,-7 Q-1,-5 0,-5 Q1,-5 2,-8 Q2,-5 3,-3 L0,0Z"));
                d.DrawGeometry(null,new Pen(Ink("FFFCEE"),1.3),Geometry.Parse("M-4,-8 Q-4,-11 -1.6,-10.8"));
            });
        }

        private static readonly double[] Angles = { -144,144,-72,72,0 };

        // The outside pair peel away first. Use the same artwork for the
        // final cached flower, so the last frame is also the resting pose.
        private void OpenFlower(DrawingContext d, Drawing petal, double open)
        {
            for (int i=0; i<Angles.Length; i++)
            {
                double spread = Ease((open-.045*i)/.82);
                double length = .48 + .52*spread;
                Place(d,petal,0,0,length,Angles[i]*(.21+.79*spread));
            }
            double center = Ease((open-.4)/.5);
            if (center > 0) Place(d,pollen,0,0,center,0);
        }

        private Pen Stroke(string hex, double width)
        {
            var line = new Pen(Ink(hex),width) { StartLineCap=PenLineCap.Round, EndLineCap=PenLineCap.Round };
            line.Freeze();
            return line;
        }

        private void MakeDrawings()
        {
            stem = Stroke("31776B",3);
            vein = Stroke("A2DD80",1.15);
            ripple = Stroke("D3FAFF",1.35);
            glow = new RadialGradientBrush(Color.FromArgb(158,255,238,136),Color.FromArgb(0,255,222,103));
            glow.Freeze();
            rosePetal = Petal(true);
            peachPetal = Petal(false);
            pollen = Draw(delegate(DrawingContext d) {
                d.DrawEllipse(Fade("FFEB79","FFA42D"),new Pen(Ink("B56634"),1.05),new Point(0,0),4.1,3.9);
                d.DrawEllipse(Ink("FFF9D0"),null,new Point(-1,-1.4),1.5,.9);
                d.DrawEllipse(Ink("FFF9D0"),null,new Point(1.7,-.3),.6,.6);
            });
            rose = Draw(delegate(DrawingContext d) { OpenFlower(d,rosePetal,1); });
            peach = Draw(delegate(DrawingContext d) { OpenFlower(d,peachPetal,1); });
            sprout = Draw(delegate(DrawingContext d) {
                d.DrawGeometry(Fade("CDEC81","59BB7E"),new Pen(Ink("31776B"),1),Geometry.Parse(
                    "M0,0 Q-4,.4 -5,-4 Q-1,-4 0,-1 Q1,-4 5,-3.7 Q4,.2 0,0Z"));
            });
            bud = Draw(delegate(DrawingContext d) {
                d.DrawGeometry(Fade("FFDCC9","FA6280"), new Pen(Ink("A2465B"),1.2),
                    Geometry.Parse("M0,-7 C-8,-6 -7,4 0,6 C7,4 8,-6 0,-7Z"));
                d.DrawGeometry(null, new Pen(Ink("FFF9DD"),1.3), Geometry.Parse("M-3.7,-1 Q-4,-4 -1,-5"));
                d.DrawGeometry(null, new Pen(Ink("DC586E"),1), Geometry.Parse("M1,-6 Q-2,-2 1,4"));
                d.DrawGeometry(Fade("A6DA79","46AC7A"), new Pen(Ink("30716C"),1),
                    Geometry.Parse("M-6,0 Q-2,0 0,3 Q2,0 6,0 Q5,6 0,7 Q-5,6 -6,0Z"));
            });
            drop = Draw(delegate(DrawingContext d) {
                d.DrawGeometry(Fade("ECFFFF","5BD1FF"), new Pen(Ink("4183B3"),1),
                    Geometry.Parse("M0,-6 C-1,-4 -3.6,-1 -3.6,1 A3.6,3.6 0 0 0 3.6,1 Q3.6,-1 0,-6Z"));
                d.DrawEllipse(Brushes.White, null, new Point(-1.25,.55), .85, 1.4);
            });
            glint = Draw(delegate(DrawingContext d) {
                d.DrawEllipse(glow,null,new Point(),1.6,1.6);
                d.DrawGeometry(Brushes.LightYellow,new Pen(Brushes.Goldenrod,.09),Geometry.Parse(
                    "M0,-1 Q.12,-.12 .82,0 Q.12,.12 0,1 Q-.12,.12 -.82,0 Q-.12,-.12 0,-1Z"));
            });
        }

        private static void Place(DrawingContext d, Drawing art, double x, double y, double size, double tilt)
        {
            var m = Matrix.Identity;
            m.Scale(size,size);
            m.Rotate(tilt);
            m.Translate(x,y);
            d.PushTransform(new MatrixTransform(m));
            d.DrawDrawing(art);
            d.Pop();
        }

        private void Grow(DrawingContext d, Shoot s)
        {
            if (s.Phase <= 0) return;
            double age = Active && !returning ? Math.Max(0,elapsed-s.Delay) : 0;
            double motion = Ease(age/.3)*(1-Ease((age-1.15)/1.28));
            double sway = Math.Sin(7.5*age)*motion;
            double nod = Math.Sin(10*age)*motion;

            // Grow along the actual curve. Both control point and endpoint
            // follow the breeze, keeping the head attached as the stem bends.
            double length = Ease(s.Phase/.8);
            Point bend = s.Root+(s.Bend-s.Root)*length;
            Point tip = bend+((s.Bend+(s.Tip-s.Bend)*length)-bend)*length;
            bend.Offset(.95*sway*length,0);
            tip.Offset(2.8*sway*length,2.1*nod*length);
            var stalk = new StreamGeometry();
            using (var path = stalk.Open())
            {
                path.BeginFigure(s.Root,false,false);
                path.QuadraticBezierTo(bend,tip,true,true);
            }
            stalk.Freeze();
            if (s.Phase < .22) d.PushOpacity(Ease(s.Phase/.22));
            d.DrawGeometry(null,stem,stalk);
            d.DrawGeometry(null,vein,stalk);
            Place(d,sprout,s.Root.X,s.Root.Y,s.Size*Ease(s.Phase/.43),s.Tilt+5*sway);
            if (s.Phase < .22) d.Pop();

            double open = Math.Max(0,s.Phase-1);
            double size = s.Size*Ease(s.Phase)*(1+.12*Pulse((age-.4)/1.1));
            double tilt = s.Tilt+11*sway;
            if (open < .46)
            {
                // Swell before parting, then let the sepals tuck underneath.
                double swell = returning ? 1 : 1+.20*Pulse((s.Phase-.52)/.48)+.32*Pulse(open/.46);
                Place(d,bud,tip.X,tip.Y,size*swell*(1-Ease((open-.22)/.24)),tilt);
            }
            if (open <= .1) return;
            bool pink = s.OpensAt == 2;
            if (open >= 1)
            {
                Place(d,pink ? rose : peach,tip.X,tip.Y,size,tilt);
                return;
            }
            double spread = (open-.1)/.9;
            double scale = returning ? size : size*(1+.22*Pulse((spread-.38)/.62));
            var m = Matrix.Identity;
            m.Scale(scale,scale);
            m.Rotate(tilt);
            m.Translate(tip.X,tip.Y);
            d.PushTransform(new MatrixTransform(m));
            if (spread < .22) d.PushOpacity(Ease(spread/.22));
            OpenFlower(d,pink ? rosePetal : peachPetal,spread);
            if (spread < .22) d.Pop();
            d.Pop();
        }

        // The stream itself belongs to the watering can. These short arcs
        // start at its landing point on the soil and stay inside the pot rim.
        private void Splash(DrawingContext d)
        {
            for (int i=0; i<7; i++)
            {
                double t = (elapsed-i*.396)/.56;
                if (t <= 0 || t >= 1) continue;
                double r = 1-(1-t)*(1-t);
                d.PushOpacity(.86*(1-t));
                d.DrawEllipse(null,ripple,new Point(397,216),1+18*r,.6+2.3*r);
                d.Pop();
                for (int side=-1; side<=1; side+=2)
                {
                    bool high = (i%2 == 0) == (side > 0);
                    double x = 397+side*(high ? 16 : 11)*t;
                    double y = 216-(high ? 55 : 33)*t*(1-t);
                    Place(d,drop,x,y,(high ? .57 : .44)*Pulse(t),side*(22+128*t));
                }
            }
        }

        private void Shine(DrawingContext d, double x, double y, double delay, double size)
        {
            double t = (elapsed-delay)/.74;
            if (t <= 0 || t >= 1) return;
            Place(d,glint,x+2*t,y-8*t,size*Pulse(t),22*t-11);
        }

        protected override void OnRender(DrawingContext d)
        {
            if (lighting < 0) return;
            bool wet = Active && !returning;
            if (wet)
            {
                Splash(d);
                double t = elapsed/2.1;
                if (t < 1)
                {
                    d.PushOpacity(Pulse(t));
                    d.DrawEllipse(glow,null,new Point(397,212-47*Ease(t*1.6)),36,26);
                    d.Pop();
                }
            }
            foreach (var s in shoots) Grow(d,s);
            if (!wet) return;
            Shine(d,387,207,.13,4);
            Shine(d,403,194,.42,4.8);
            Shine(d,383,171,.78,6.2);
            Shine(d,412,156,.95,7.4);
            Shine(d,364,186,1.21,5.6);
            Shine(d,426,180,1.46,6.8);
            Shine(d,388,155,1.83,5.4);
            Shine(d,409,170,2.11,4.2);
        }
    }
}
