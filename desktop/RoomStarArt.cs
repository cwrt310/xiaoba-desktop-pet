using System;
using System.Windows;
using System.Windows.Media;

namespace XiaobaDesktop
{
    // All motion uses the room's game clock, including the last sparks after
    // the star disappears. No independent timer or per-particle visual tree.
    internal sealed class RoomStarArt : FrameworkElement
    {
        private static readonly Drawing Body = Draw(PaintBody);
        private static readonly Drawing Awake = Draw(delegate(DrawingContext d) { PaintFace(d, false); });
        private static readonly Drawing Blink = Draw(delegate(DrawingContext d) { PaintFace(d, true); });
        private static readonly Drawing Comet = Draw(PaintComet);
        private static readonly DrawingImage Ring = Image(PaintRing);
        private static readonly DrawingImage Glint = Image(delegate(DrawingContext d) {
            d.DrawGeometry(Ink("FFFFEA"), Edge("F9B442", .8), Geometry.Parse(
                "M0,-6 Q.65,-.65 5,0 Q.65,.65 0,6 Q-.65,.65 -5,0 Q-.65,-.65 0,-6Z"));
        });
        private static readonly DrawingImage Heart = Image(delegate(DrawingContext d) {
            d.DrawGeometry(Fade("FFADC4","FF517B"), Edge("FFFAEB", 1.25), Geometry.Parse(
                "M0,6 C-12,-1 -4,-9 0,-4 C4,-9 12,-1 0,6Z"));
            d.DrawEllipse(Brushes.White, null, new Point(-3,-2.8), 1.2, .9);
        });

        private readonly MatrixTransform bodyPose = new MatrixTransform();
        private readonly MatrixTransform facePose = new MatrixTransform();
        private readonly MatrixTransform tailPose = new MatrixTransform();
        private Point at, tail, burstAt;
        private double now, size, burstStart;
        private bool catching, flying, bursting, success;
        private int streak;

        internal RoomStarArt()
        {
            Width = 600;
            Height = 300;
            IsHitTestVisible = false;
        }

        internal void Frame(Point center, double angle, double clock, double scale, bool catchable, bool trail, int combo)
        {
            double dt = clock - now;
            // Lag the tip behind the actual flight so the taper follows the arc
            // in either direction. Discard old positions on a new throw.
            if (!trail || !flying || dt < 0 || dt > .25) tail = center;
            else tail += (center - tail) * (1 - Math.Exp(-dt / .15));
            flying = trail;
            at = center;
            now = clock;
            size = scale;
            catching = catchable;
            streak = combo;
            if (bursting && (now < burstStart || now - burstStart >= .8)) bursting = false;

            if (size > 0)
            {
                Pose(bodyPose, center, angle, size, size);
                // Keep the face legible through full spins, with a small lean.
                Pose(facePose, center, .21 * Math.Sin(angle), size, size);
                if (trail)
                {
                    Vector v = center - tail;
                    Pose(tailPose, center, Math.Atan2(v.Y, v.X), Math.Min(size, v.Length / 66), size);
                }
            }
            InvalidateVisual();
        }

        internal void Burst(Point center, bool success)
        {
            burstAt = center;
            burstStart = now;
            this.success = success;
            bursting = true;
            InvalidateVisual();
        }

        internal void Clear()
        {
            size = now = 0;
            flying = catching = bursting = false;
            InvalidateVisual();
        }

        private static void Pose(MatrixTransform pose, Point center, double angle, double sx, double sy)
        {
            double c = Math.Cos(angle), s = Math.Sin(angle);
            pose.Matrix = new Matrix(c*sx, s*sx, -s*sy, c*sy, center.X, center.Y);
        }

        private static Drawing Draw(Action<DrawingContext> paint)
        {
            var group = new DrawingGroup();
            using (var d = group.Open()) paint(d);
            group.Freeze();
            return group;
        }

        private static DrawingImage Image(Action<DrawingContext> paint)
        {
            var image = new DrawingImage(Draw(paint));
            image.Freeze();
            return image;
        }

        private static Color Tint(string hex) { return (Color)ColorConverter.ConvertFromString("#" + hex); }
        private static Brush Ink(string hex) { return new SolidColorBrush(Tint(hex)); }
        private static Brush Fade(string top, string bottom)
        {
            return new LinearGradientBrush(Tint(top), Tint(bottom), 90);
        }

        private static Pen Edge(string hex, double width)
        {
            return new Pen(Ink(hex), width) { LineJoin = PenLineJoin.Round,
                StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        }

        private static void PaintBody(DrawingContext d)
        {
            var outline = Geometry.Parse(
                "M-2.5,-15.5 Q0,-20.1 2.5,-15.5 L5.6,-9.4 Q6.2,-8.2 7.5,-8 L14.7,-6.9 " +
                "C18,-6.4 18.5,-3.6 16.2,-1.4 L11.3,3.2 Q10.1,4.3 10.4,5.9 L11.5,12.3 " +
                "C12.1,15.8 9.8,17.1 6.9,15.6 L1.5,12.6 Q0,11.8 -1.5,12.6 L-6.9,15.6 " +
                "C-9.8,17.1 -12.1,15.8 -11.5,12.3 L-10.4,5.9 Q-10.1,4.3 -11.3,3.2 L-16.2,-1.4 " +
                "C-18.5,-3.6 -18,-6.4 -14.7,-6.9 L-7.5,-8 Q-6.2,-8.2 -5.6,-9.4Z");
            d.DrawEllipse(new RadialGradientBrush(Tint("C8FFBB33"),Tint("00FFB340")), null,
                new Point(), 35, 35);
            // A pale rim against night scenes and a caramel edge against daylight.
            d.DrawGeometry(null, Edge("FFF8DD", 3.6), outline);
            var gold = new LinearGradientBrush { EndPoint = new Point(.12, 1) };
            gold.GradientStops.Add(new GradientStop(Tint("FFFBD1"), 0));
            gold.GradientStops.Add(new GradientStop(Tint("FFEB66"), .42));
            gold.GradientStops.Add(new GradientStop(Tint("FFC334"), .8));
            gold.GradientStops.Add(new GradientStop(Tint("FF8F3A"), 1));
            d.DrawGeometry(gold, Edge("B45B2B", 1.65), outline);
            d.DrawGeometry(Ink("A5FF922C"), null, Geometry.Parse(
                "M16,-4 Q15,-2 10,1 Q8,2.4 8.4,5.6 L9.3,11 Q9.6,13.6 6.9,12.4 " +
                "Q.1,8.7 -3,10.7 L-8,13.3 Q-10,14 -10.3,12 Q-11,16.4 -7.3,14.8 " +
                "L-2,11.9 Q0,10.9 2,11.9 L7.3,14.8 Q11.2,16.5 10.6,12.3 L9.5,6 " +
                "Q9.1,4 10.7,2.6 L15.6,-2 Q16.4,-2.9 16,-4Z"));
            d.DrawGeometry(null, Edge("FFFFED", 1.85), Geometry.Parse(
                "M-3.6,-10.2 L-1.3,-14.6 Q-.3,-16.5 .8,-15.2 M-14.6,-4.4 Q-14,-5.1 -10.6,-5.4"));
            d.DrawEllipse(Brushes.White, null, new Point(-5.6,-7.6), 1.1, 1);
        }

        private static void PaintFace(DrawingContext d, bool blink)
        {
            var eye = Ink("492638");
            var blush = Ink("FF8571");
            for (int side = -1; side <= 1; side += 2)
            {
                d.DrawEllipse(blush, null, new Point(7*side,2.6), 2, 1.25);
                if (blink) continue;
                double x = side * 4.5;
                d.DrawEllipse(eye, null, new Point(x,-.75), 1.62, 2.5);
                d.DrawEllipse(Brushes.White, null, new Point(x-.4,-1.8), .65, .77);
            }
            if (blink) d.DrawGeometry(null, Edge("492638",1.7),
                Geometry.Parse("M-6.3,-.2 Q-4.5,-3.2 -2.7,-.2 M2.7,-.2 Q4.5,-3.2 6.3,-.2"));
            d.DrawGeometry(null, Edge("60293A",1.5), Geometry.Parse("M-2.2,2.6 Q0,6 2.2,2.6"));
        }

        private static void PaintComet(DrawingContext d)
        {
            var haze = new LinearGradientBrush(Tint("00FF799B"), Tint("E5FFAF42"), 0);
            var ray = new LinearGradientBrush(Tint("21FFB549"), Tint("FFFFFAD2"), 0);
            d.DrawGeometry(haze, null, Geometry.Parse("M-66,0 Q-30,-5 0,-13 L0,13 Q-37,6 -66,0Z"));
            d.DrawGeometry(ray, null, Geometry.Parse(
                "M-62,0 Q-27,-1 0,-6 L0,4 Q-29,1 -62,0Z M-53,6 Q-26,6 0,8 L0,11Z"));
        }

        private static void PaintRing(DrawingContext d)
        {
            var light = new RadialGradientBrush();
            light.GradientStops.Add(new GradientStop(Tint("36FFF6AE"), 0));
            light.GradientStops.Add(new GradientStop(Tint("8EFFCC49"), .71));
            light.GradientStops.Add(new GradientStop(Tint("00FFA131"), 1));
            d.DrawEllipse(light, null, new Point(), 36, 36);
            d.DrawEllipse(null, Edge("BAAB582B", 3.5), new Point(), 26, 26);
            d.DrawEllipse(null, Edge("FFFFEF", 2.1), new Point(), 26, 26);
        }

        private static void Spark(DrawingContext d, double x, double y, double r)
        {
            d.DrawImage(Glint, new Rect(x-.85*r,y-r,1.7*r,2*r));
        }

        private void PaintBurst(DrawingContext d)
        {
            double t = (now - burstStart) / .8;
            double spread = 1 - (1-t)*(1-t)*(1-t);
            int count = success ? 12 : 7;
            d.PushOpacity(Math.Min(1, (1-t)*2.4));
            for (int i = 0; i < count; i++)
            {
                double a = i*2*Math.PI/count - Math.PI/2 + .14*Math.Sin(i*12.1);
                double reach = 16 + spread * (success ? 28 + (i*17%24) : 15 + (i*11%15));
                double x = burstAt.X + reach*Math.Cos(a);
                double y = burstAt.Y + reach*Math.Sin(a)*.77 - 37*t + 31*t*t;
                double r = (1 - .56*t) * (4 + i%3 + 2.2*Math.Sin(spread*Math.PI));
                if (success && i%4 == 0)
                    d.DrawImage(Heart, new Rect(x-1.35*r,y-1.35*r,2.7*r,2.7*r));
                else if (i%2 == 0) d.DrawEllipse(Brushes.LemonChiffon, null, new Point(x,y), .4*r, .4*r);
                else Spark(d, x, y, r);
            }
            d.Pop();
        }

        protected override void OnRender(DrawingContext d)
        {
            if (bursting) PaintBurst(d);
            if (size <= 0) return;
            if (flying && (at-tail).LengthSquared > 144)
            {
                d.PushTransform(tailPose);
                d.DrawDrawing(Comet);
                d.Pop();
                int dust = 3 + Math.Min(3, streak);
                for (int i = 0; i < dust; i++)
                {
                    double p = (now*2.6 + i/(double)dust) % 1;
                    Point q = tailPose.Transform(new Point(-20 - p*48, Math.Sin(i*4.2+p*3)*(9+p*6)));
                    Spark(d, q.X, q.Y, size * (1 + 4*Math.Sin(p*Math.PI)));
                }
            }
            if (catching)
            {
                double r = size * (36 + 1.7*Math.Sin(now*5));
                d.DrawImage(Ring, new Rect(at.X-r, at.Y-r, 2*r, 2*r));
                double a = .65 + .18*Math.Sin(now*2.3);
                double x = r*.72*Math.Cos(a), y = r*.72*Math.Sin(a);
                Spark(d, at.X+x, at.Y-y, size*(6.6 + 1.8*Math.Sin(now*7)));
                Spark(d, at.X-x, at.Y+y, size*(5.4 - 1.6*Math.Sin(now*7)));
            }
            d.PushTransform(bodyPose);
            d.DrawDrawing(Body);
            d.Pop();
            d.PushTransform(facePose);
            bool happy = bursting && success && now - burstStart < .21;
            d.DrawDrawing(happy || now%3.2 > 3.04 ? Blink : Awake);
            d.Pop();
        }
    }
}
