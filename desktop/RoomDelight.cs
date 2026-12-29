using System;
using System.Windows;
using System.Windows.Media;

namespace XiaobaDesktop
{
    // The host supplies seconds and places (100,180) at the pet's feet.
    // Both scenes share the same frozen artwork, but have independent clocks.
    internal sealed class RoomDelight : FrameworkElement
    {
        private static readonly Drawing Star = Draw(PaintStar);
        private static readonly Drawing Rose = Ribbon("FFF1EE","FF7396","B44A70");
        private static readonly Drawing Sky = Ribbon("E4FDFF","50C8FA","4262B1");
        private static readonly Drawing Mint = Ribbon("FFFED4","69E4B6","278978");
        private static readonly Drawing Lilac = Ribbon("FFF1FD","C299FF","7753A6");
        private static readonly Drawing Wing = Draw(PaintWing);
        private static readonly Drawing Body = Draw(PaintBody);
        private static readonly Brush Halo = new RadialGradientBrush(Tint("FFFFF6CC"),Tint("0059DEFF"));
        private static readonly DrawingImage Glint = new DrawingImage(Draw(delegate(DrawingContext d) {
            d.DrawEllipse(new RadialGradientBrush(Tint("DEFFDC57"),Tint("00FFB62E")),null,new Point(),8,8);
            d.DrawGeometry(Ink("FFFFEF"),Edge("ED9B33",.8),Geometry.Parse(
                "M0,-5.8 Q.8,-.7 4.6,0 Q.8,.7 0,5.8 Q-.8,.7 -4.6,0 Q-.8,-.7 0,-5.8Z"));
        }));

        private sealed class Piece
        {
            internal readonly Drawing Art;
            internal readonly double Delay, Reach, Lift, Size, Lifetime;
            internal readonly MatrixTransform Pose = new MatrixTransform();

            internal Piece(Drawing art, double delay, double reach, double lift, double size, double lifetime)
            {
                Art = art;
                Delay = delay;
                Reach = reach;
                Lift = lift;
                Size = size;
                Lifetime = lifetime;
            }
        }

        private readonly Piece[] shower = {
            new Piece(Star, .06,-79,15,.76,3.83), new Piece(Star, .12, 77,12,.79,4.16),
            new Piece(Star, .25,-57,27,.64,4.44), new Piece(Star, .31, 59,28,.66,4.49),
            new Piece(Rose, .10,-66, 6,1.1,3.78), new Piece(Sky,  .04, 64, 4,.99,3.94),
            new Piece(Sky,  .34,-84,24,.84,4.12), new Piece(Rose, .26, 83,24,.95,3.62),
            new Piece(Mint, .47,-54,10,.92,3.96), new Piece(Lilac,.53, 52,13,1.0,4.02),
            new Piece(Lilac,.67,-71,19,.78,3.53), new Piece(Mint, .79, 72,20,.75,3.46)
        };
        private readonly MatrixTransform center = new MatrixTransform();
        private readonly MatrixTransform left = new MatrixTransform(), right = new MatrixTransform();
        private double elapsed;
        private bool celebration;
        internal bool Active { get; private set; }
        internal bool Celebrating { get { return Active && celebration; } }

        static RoomDelight()
        {
            Glint.Freeze();
            Halo.Freeze();
        }

        internal RoomDelight()
        {
            Width = 200;
            Height = 190;
            Visibility = Visibility.Hidden;
            IsHitTestVisible = false;
        }

        internal void Begin(bool celebrate)
        {
            celebration = celebrate;
            elapsed = 0;
            Active = true;
            Visibility = Visibility.Visible;
            InvalidateVisual();
        }

        internal void Advance(double dt)
        {
            if (!Active || !(dt > 0) || double.IsInfinity(dt)) return;
            elapsed += dt;
            if (elapsed >= (celebration ? 4.8 : 5.5)) Stop();
            else InvalidateVisual();
        }

        internal void Stop()
        {
            if (!Active) return;
            Active = false;
            Visibility = Visibility.Hidden;
            InvalidateVisual();
        }

        private static Color Tint(string hex) { return (Color)ColorConverter.ConvertFromString("#" + hex); }
        private static Brush Ink(string hex) { return new SolidColorBrush(Tint(hex)); }
        private static Brush Fade(string top, string bottom)
        {
            return new LinearGradientBrush(Tint(top),Tint(bottom),90);
        }

        private static Pen Edge(string hex, double width)
        {
            return new Pen(Ink(hex),width) { LineJoin = PenLineJoin.Round,
                StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        }

        private static Drawing Draw(Action<DrawingContext> paint)
        {
            var group = new DrawingGroup();
            using (var d = group.Open()) paint(d);
            group.Freeze();
            return group;
        }

        private static void PaintStar(DrawingContext d)
        {
            var shape = Geometry.Parse(
                "M-1.4,-8.7 Q0,-11.4 1.4,-8.7 L3.6,-4 8.8,-3.3 Q11,-3 9.4,-1.2 " +
                "L5.7,2.4 6.6,7.6 Q6.9,9.7 4.9,8.7 L0,6.2 -4.9,8.7 Q-6.9,9.7 -6.6,7.6 " +
                "L-5.7,2.4 -9.4,-1.2 Q-11,-3 -8.8,-3.3 L-3.6,-4Z");
            d.DrawEllipse(new RadialGradientBrush(Tint("DDFFCB4E"),Tint("00FFAC29")),null,new Point(),16,16);
            d.DrawGeometry(null,Edge("FFFFED",2.8),shape);
            d.DrawGeometry(Fade("FFFCC0","FFB328"),Edge("BC632C",1.2),shape);
            d.DrawGeometry(Ink("FFFF81"),null,Geometry.Parse("M0,-8 L2,-2 7,-2 0,1 -7,-2 -2,-2Z"));
            d.DrawGeometry(null,Edge("FFFFF8",1.45),Geometry.Parse("M-2.3,-3.4 L-.4,-7.4 M-7.4,-1.7 L-5.6,-2"));
            d.DrawGeometry(null,Edge("FF9334",1.1),Geometry.Parse("M-4.9,7.2 L0,4.8 5.2,7.2"));
        }

        private static Drawing Ribbon(string top, string bottom, string shadow)
        {
            return Draw(delegate(DrawingContext d) {
                d.DrawGeometry(Ink(shadow),null,Geometry.Parse(
                    "M-3.2,-6 Q-4,-3 2,-1 L3.2,3 Q-3,1 -3.2,-2Z M-2.6,4 L.7,3 2.9,8 -1.2,7Z"));
                d.DrawGeometry(Fade(top,bottom),Edge(shadow,.85),Geometry.Parse(
                    "M-3.2,-5 Q-2,-9 3,-8 L3.1,-4 Q-.8,-5 -3.2,-2Z M3.2,-1 Q2,1 -2.8,2 " +
                    "Q-4,3 -2.6,6 Q-1,5 2,4 Q4.4,3 3.2,-1Z"));
                d.DrawGeometry(null,Edge("FFFFEF",.9),Geometry.Parse("M-1.8,-5 Q-.4,-6.5 1.6,-6.5 M-2,3 L.5,2.2"));
            });
        }

        private static void PaintWing(DrawingContext d)
        {
            var wing = Geometry.Parse("M0,1 C2,-6 10,-13 13,-10 Q16,-7 11,-.5 Q14,0 10,3 " +
                "C12,12 4,11 1,6Z");
            d.DrawGeometry(null,Edge("EFFFFF",2.8),wing);
            d.DrawGeometry(Fade("DCFFFF","4477EB"),Edge("3C4683",1.25),wing);
            d.DrawGeometry(Fade("A1F9FF","6174DE"),null,Geometry.Parse(
                "M1,1 C4,-5 10,-9 12,-9 Q12,-3 8,-1Z"));
            d.DrawGeometry(Fade("FCE4FF","B782F8"),Edge("5960B3",.8),Geometry.Parse(
                "M1,2 Q6,0 9,2 C11,9 5,10 1,2Z"));
            d.DrawGeometry(null,Edge("F9FFFF",1.3),Geometry.Parse("M5,-4 Q8,-8 11,-8.6 M4,2 Q6,1 8,2"));
            d.DrawEllipse(Ink("FFF69B"),null,new Point(7,5),1.65,1.65);
            d.DrawEllipse(Brushes.White,null,new Point(10,-3.4),1.2,1.2);
        }

        private static void PaintBody(DrawingContext d)
        {
            d.DrawGeometry(null,Edge("43376A",1.05),Geometry.Parse("M0,-2 Q-1,-7 -4,-7 M0,-2 Q1,-7 4,-7"));
            var tip = Ink("FFDC63");
            for (int side = -1; side <= 1; side += 2)
                d.DrawEllipse(tip,Edge("9C5739",.65),new Point(side*4,-7),1,1);
            d.DrawEllipse(Fade("8763AD","48356B"),Edge("463467",1),new Point(0,2),1.45,4.5);
            d.DrawEllipse(tip,Edge("67436A",1.05),new Point(0,-1.9),2.1,2.1);
            d.DrawEllipse(Brushes.White,null,new Point(-.55,-2.6),.8,.8);
        }

        private static double Ease(double t) { return t <= 0 ? 0 : t >= 1 ? 1 : t*t*(3-2*t); }

        private static void Pose(MatrixTransform pose, double x, double y, double sx, double sy, double degrees)
        {
            var m = Matrix.Identity;
            m.Scale(sx,sy);
            m.Rotate(degrees);
            m.Translate(x,y);
            pose.Matrix = m;
        }

        private void Shine(DrawingContext d, double x, double y, double start, double radius)
        {
            double t = (elapsed-start)/.7;
            if (t <= 0 || t >= 1) return;
            double r = radius*Math.Sin(Math.PI*t);
            d.DrawImage(Glint,new Rect(x-r,y-r+6*t,2*r,2*r));
        }

        private void Celebrate(DrawingContext d)
        {
            // The fan opens before gravity brings the pieces past the hair.
            foreach (var p in shower)
            {
                double age = elapsed-p.Delay, t = age/p.Lifetime;
                if (t <= 0 || t >= 1) continue;
                double side = Math.Sign(p.Reach), phase = age*4.6+p.Reach;
                double spread = Math.Max(0,1-age/1.7), rise = Math.Max(0,1-age/.8);
                double x = p.Reach+(15*side-p.Reach)*spread*spread*spread;
                double y = 41-p.Lift*(1-rise*rise)+145*t*t;
                double scale = p.Size*Ease(age/.23)*(1-.35*Ease((t-.6)/.4));
                if (scale < .03) continue; // Skip subpixel, near-singular transforms.
                double turn = Math.Cos(phase);
                bool star = p.Art == Star;
                double width = star ? 1 : .82+.32*Math.Sin(phase*1.45);
                Pose(p.Pose,100+x+7*Math.Sin(phase)*t,y,scale*width,scale,
                    star ? side*(19+age*46) : -62*side*rise+30*turn);
                if (t > .78) d.PushOpacity(1-Ease((t-.78)/.22));
                d.PushTransform(p.Pose);
                d.DrawDrawing(p.Art);
                d.Pop();
                if (t > .78) d.Pop();
            }

            double size = Ease(elapsed/.34)*(1-Ease((elapsed-1.27)/.65));
            if (size >= .03)
            {
                double y = 43-23*Ease(elapsed/.56)+6*Ease((elapsed-.62)/1.3);
                Pose(center,100,y,size,size,16*Math.Sin(5*elapsed-1.5));
                d.PushTransform(center);
                d.DrawDrawing(Star);
                d.Pop();
            }
            Shine(d,79,19,.19,6);
            Shine(d,115,24,.47,7);
            Shine(d,88,29,.91,5.4);
            Shine(d,98,21,1.63,6);
            Shine(d,34,60,1.99,6);
            Shine(d,161,83,2.45,6.5);
            Shine(d,26,110,3.08,5);
            Shine(d,177,135,3.64,5);
        }

        // An orbit, a pause beside her shoulder, then a small upward swoop.
        // Evaluate past points analytically so the trail survives skipped frames.
        private static Point Flight(double t)
        {
            double u = Math.Min(1,t/3.18);
            double angle = Math.PI*2*Ease(u);
            double arc = Math.Sin(angle);
            if (arc > 0) arc += .5*arc*arc*(1-arc*arc); // Round the top corners above her hair.
            double perch = Ease((t-2.92)/.78), lift = Ease((t-4.16)/.97);
            return new Point(100+72*Math.Cos(angle)-13*perch+15*lift,
                93-67*arc+2.3*Math.Sin(t*9)+5*perch-56*lift);
        }

        private void Butterfly(DrawingContext d)
        {
            for (int i = 0; i < 20; i++)
            {
                double start = i*.16;
                if (start >= elapsed || elapsed-start >= .7) continue;
                var dust = Flight(start);
                Shine(d,dust.X,dust.Y,start,i%3 == 0 ? 6 : 4);
            }
            Shine(d,175,93,3.53,5);
            Shine(d,150,81,3.94,6.5);
            Shine(d,163,80,4.57,5);
            Shine(d,170,61,4.8,6.5);

            double opacity = Ease(elapsed/.28)*(1-Ease((elapsed-4.73)/.52));
            if (opacity <= 0) return;
            Point at = Flight(elapsed);
            double rest = Ease((elapsed-3.0)/.6)*(1-Ease((elapsed-4.12)/.56));
            double flutter = Math.Sin(elapsed*19-6*rest);
            double spread = .75+.25*flutter;
            double tilt = .17*(Flight(elapsed+.025).X-Flight(elapsed-.025).X)/.05-15*rest;
            double size = .89+.11*opacity;
            Pose(center,at.X,at.Y,size,size,tilt);
            Pose(left,0,0,-spread,1,6*flutter);
            Pose(right,0,0,spread,1,-6*flutter);
            if (opacity < 1) d.PushOpacity(opacity);
            d.PushTransform(center);
            d.DrawEllipse(Halo,null,new Point(),19,19);
            d.PushTransform(left);
            d.DrawDrawing(Wing);
            d.Pop();
            d.PushTransform(right);
            d.DrawDrawing(Wing);
            d.Pop();
            d.DrawDrawing(Body);
            d.Pop();
            if (opacity < 1) d.Pop();
        }

        protected override void OnRender(DrawingContext d)
        {
            if (!Active) return;
            if (celebration) Celebrate(d);
            else Butterfly(d);
        }
    }
}
