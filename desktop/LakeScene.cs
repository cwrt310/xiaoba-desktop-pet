using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace XiaobaDesktop
{
    // A single fixed stage keeps the line, bobber and control strip aligned at every DPI.
    internal sealed class LakeScene : FrameworkElement
    {
        private readonly LakeGame game;
        private readonly Animation idle, jump;
        private readonly PetActivity angler = new PetActivity();
        internal PetWardrobe Wardrobe { get; set; }
        private static T Freeze<T>(T value) where T : Freezable { value.Freeze(); return value; }
        private static readonly Lazy<ImageSource> Landscape = new Lazy<ImageSource>(Bake);
        private static readonly Geometry Bounds = Freeze(new RectangleGeometry(new Rect(0, 0, 600, 280), 14, 14));
        private static readonly Geometry Star = Geometry.Parse("M0,-1 Q.13,-.12 .86,0 Q.13,.12 0,1 Q-.13,.12 -.86,0 Q-.13,-.12 0,-1Z");
        private static readonly Geometry Alert = Geometry.Parse("M-3,-10 Q0,-12 3,-10 L2,2 Q0,4 -2,2 Z M0,5 A2.5,2.5 0 1 1 -.1,5Z");
        private static readonly Brush Light = PanelTheme.Paint("#FFF4BF"), Gold = PanelTheme.Paint("#FFD567");
        private static readonly Brush Green = PanelTheme.Paint("#55E7BD"), Deep = PanelTheme.Paint("#122652");
        private static readonly Brush Blue = PanelTheme.Paint("#6DCBFF"), Red = PanelTheme.Paint("#FF6251");
        private static readonly Brush Shade = PanelTheme.Paint("#99223564"), Glass = PanelTheme.Paint("#DE102249");
        private static readonly Pen RodEdge = Line(Deep, 4), RodShine = Line(Gold, 1.9);
        private static readonly Pen StringPen = Line(PanelTheme.Paint("#F0FAFF"), 1.35);
        private static readonly Pen Rim = Line(Deep, 1.5), Water = Line(PanelTheme.Paint("#AFF3FF"), 1.3);
        private static readonly Brush Halo = Freeze(new RadialGradientBrush(
            Color.FromArgb(210, 255, 222, 124), Color.FromArgb(0, 255, 218, 135)));

        private static ImageSource Bake()
        {
            // Rasterize only the static scenery once, not the character or the moving art.
            var visual = new DrawingVisual();
            using (var d = visual.RenderOpen()) d.DrawImage(LakeLandscape.Image(), new Rect(0, 0, 600, 280));
            var bitmap = new RenderTargetBitmap(1200, 560, 192, 192, PixelFormats.Pbgra32);
            bitmap.Render(visual);
            bitmap.Freeze();
            return bitmap;
        }

        internal LakeScene(LakeGame model, Dictionary<string, Animation> motions)
        {
            Width = 600; Height = 280;
            game = model;
            idle = motions["idle"]; jump = motions["jumping"];
            RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
        }

        private static Pen Line(Brush color, double width)
        {
            var p = new Pen(color, width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            p.Freeze();
            return p;
        }

        private static Geometry Curve(Point start, Point control, Point end)
        {
            var g = new StreamGeometry();
            using (var ctx = g.Open())
            {
                ctx.BeginFigure(start, false, false);
                ctx.QuadraticBezierTo(control, end, true, true);
            }
            g.Freeze();
            return g;
        }

        private static double Ease(double x)
        {
            x = Math.Max(0, Math.Min(1, x));
            return x * x * (3 - 2 * x);
        }

        private static void Spark(DrawingContext d, double x, double y, double size)
        {
            d.PushTransform(new MatrixTransform(size, 0, 0, size, x, y));
            d.DrawGeometry(Light, null, Star);
            d.Pop();
        }

        private static void Ripple(DrawingContext d, Point at, double time, double spread)
        {
            for (int i = 0; i < 2; i++)
            {
                double p = (time + i * .5) % 1;
                double w = spread * (.21 + .79 * p);
                d.PushOpacity(.93 * (1 - p));
                d.DrawEllipse(null, Water, at, w, w * .19);
                d.Pop();
            }
        }

        private static void Splash(DrawingContext d, Point at, double p)
        {
            if (p < 0 || p >= 1) return;
            d.PushOpacity(1 - p * p);
            for (int i = 0; i < 12; i++)
            {
                double dx = (i % 2 == 0 ? -1 : 1) * (15 + 5 * i) * p;
                double dy = -(12 + 8 * (i % 5)) * 4 * p * (1 - p);
                d.DrawEllipse(i % 3 == 1 ? Brushes.White : Blue, null, new Point(at.X + dx, at.Y + dy), 1.6, 2.6);
            }
            d.Pop();
        }

        protected override void OnRender(DrawingContext d)
        {
            bool quiet=DesktopPreferences.ReduceMotion;
            double t = quiet ? 0 : game.Clock, age = game.Age;
            var phase = game.Phase;
            d.PushClip(Bounds);
            d.DrawImage(Landscape.Value, new Rect(0, 0, 600, 280));
            for (int i = 0; i < 8; i++)
            {
                double x = 35 + (i * 159) % 557 + 6 * Math.Sin(i * 4.3 + t * .71);
                double y = 157 + (i * 47) % 108 + 8 * Math.Sin(i + .93 * t);
                d.PushOpacity(.52 + .44 * Math.Cos(3.9 * i + 1.7 * t));
                d.DrawEllipse(Halo, null, new Point(x,y), 8, 8);
                d.DrawEllipse(Light, null, new Point(x,y), 1.4, 1.4);
                d.Pop();
            }
            for (int i = 0; i < 6; i++)
                Spark(d, 111 + 78 * i, 17 + (i * 29) % 55, 2.35 + 1.75 * Math.Sin(t * 1.5 + i * 2));

            bool landed = phase == LakePhase.Landing || phase == LakePhase.Caught;
            double cast = phase == LakePhase.Cast ? Ease(age / LakeGame.CastTime) : phase == LakePhase.Ready ? 0 : 1;
            double lift = phase == LakePhase.Landing ? Math.Min(1, age / LakeGame.LandingTime) :
                phase == LakePhase.Caught ? 1 : 0;
            double reel = phase == LakePhase.Reel ? game.Progress : landed ? 1 : 0;
            double tug = !quiet && phase == LakePhase.Reel ? Math.Sin(age * 6.2) : 0;
            double dip = phase == LakePhase.Bite ? 3 + 3.5 * Math.Sin(12 * age) : 0;
            double pull = phase == LakePhase.Reel ? .54 + game.Tension * .46 :
                phase == LakePhase.Bite ? .42 : 0;
            double flick = quiet ? 0 : Math.Sin(2 * Math.PI * cast) * 8;
            var pivot = new Point(126, 192);
            double lean = quiet ? 0 : flick + 3.7 * pull - 4.2 * Math.Sin(lift * Math.PI);
            double happy = phase == LakePhase.Landing ? Math.Max(0, age - .42) :
                phase == LakePhase.Caught ? age + LakeGame.LandingTime - .42 : 0;
            // Use a single actor-to-lake transform for the body, rod grips
            // and jump. Both hands remain on the bent rod during a pull.
            var actor=new Matrix(1.32,0,0,143.0/108,60,51);
            actor.RotateAt(lean,pivot.X,pivot.Y);
            var hand=actor.Transform(new Point(55,58-2.4*pull-4*lift));
            var tip = new Point(226 + cast * 37 + flick * 2 - lift * 25, 53 + cast * 35 + pull * 19 + tug * 4 - lift * 34);
            var bend = new Point(189,55 - flick - 22 * lift + pull*12);
            const double u=.087;
            var fore=hand+2*u*(1-u)*(bend-hand)+u*u*(tip-hand);
            double hold=1-Ease(lift/.36);
            d.DrawEllipse(Shade, null, pivot, 32, 5);
            d.PushTransform(new MatrixTransform(actor));
            int pose = (int)jump.FrameAt("jumping", (long)(happy * 1000));
            if (!quiet && happy > 0 && pose < jump.Frames.Length)
            {
                var placement=jump.Placement(pose);
                var margin=Animation.Rest;
                margin.Invert();
                placement.Append(margin);
                d.PushTransform(new MatrixTransform(placement));
                var bitmap=jump.Frames[pose];
                d.DrawImage(Wardrobe==null ? bitmap : Wardrobe.Dressed(bitmap), new Rect(0, 0, 100, 108));
                d.Pop();
            }
            else
            {
                int index = (int)(idle.FrameAt("idle", (long)(t*1000)) % idle.Frames.Length);
                actor.Invert();
                angler.DrawLakePose(d, Wardrobe==null ? idle : Wardrobe.DressedIdle(), index, hold,
                    actor.Transform(hand),actor.Transform(fore),cast);
            }
            d.Pop();

            var water = new Point(380 - reel * 94 + 6 * Math.Sin(t * 2) + tug * 8, 190 + Math.Sin(3 * t) * 1.5);
            var lineEnd = new Point(tip.X + (water.X - tip.X) * cast - 16 * (1-cast),
                (tip.Y + 52) * (1 - cast) + (water.Y + dip) * cast - 295 * cast * (1-cast));
            double arc = Ease(lift);
            lineEnd.X += (337 - lineEnd.X) * arc;
            lineEnd.Y += (124 - lineEnd.Y) * arc - 285 * lift * (1-lift);

            if (lift < 1)
            {
                d.PushOpacity(hold);
                var rod = Curve(hand, bend, tip);
                d.DrawGeometry(null, RodEdge, rod);
                d.DrawGeometry(null, RodShine, rod);
                d.DrawLine(RodEdge, new Point(hand.X-8,hand.Y+10),hand);
                d.DrawEllipse(Gold, Rim, new Point(hand.X + 7, hand.Y), 5, 5);
                d.DrawEllipse(Deep, null, new Point(hand.X + 7, hand.Y), 2, 2);
                d.DrawGeometry(null, StringPen, Curve(tip, new Point((tip.X + lineEnd.X) / 2 - 8,
                    (tip.Y + lineEnd.Y)/2 + 12 * cast),lineEnd));
                d.DrawEllipse(Light, Rim, tip, 2.8, 2.8);
                PetActivity.Grip(d,hand);
                PetActivity.Grip(d,fore);
                d.Pop();
            }
            if (!quiet && cast >= 1 && lift < .65)
            {
                Ripple(d, water, t * (phase == LakePhase.Bite ? 1.75 : .8), 37 + 12 * pull);
                if (phase == LakePhase.Wait || phase == LakePhase.Bite) Splash(d, water, age / .52);
                if (landed) Splash(d, water, lift * 1.85);
            }

            if (!landed)
            {
                if (phase == LakePhase.Wait || phase == LakePhase.Bite || phase == LakePhase.Reel)
                {
                    double approach = phase == LakePhase.Wait ? 1 - Ease(game.WaitProgress) : 0;
                    d.PushOpacity(.41 + .14 * Math.Cos(t * 3));
                    d.DrawImage(LakeFish.Image(game.Kind), new Rect(water.X - 12 + 95 * approach + 7 * Math.Sin(5*t),
                        water.Y + 2 + 3 * Math.Cos(t * 3), 47, 34));
                    d.Pop();
                }
                d.DrawEllipse(Halo, null, lineEnd, 18 + dip, 18 + dip);
                d.DrawLine(StringPen, new Point(lineEnd.X, lineEnd.Y-11), lineEnd);
                d.DrawEllipse(Brushes.White, Rim, lineEnd, 5.5, 7.5);
                d.DrawEllipse(Red, null, new Point(lineEnd.X, lineEnd.Y-2.6), 5, 4.6);
                if (phase == LakePhase.Bite)
                {
                    var at = new Point(water.X, water.Y - 45 + 3 * Math.Sin(age * 6));
                    d.DrawEllipse(Halo, null, at, 33, 33);
                    d.DrawEllipse(Gold, StringPen, at, 16, 16);
                    d.PushTransform(new TranslateTransform(at.X,at.Y));
                    d.DrawGeometry(Deep, null, Alert);
                    d.Pop();
                }
                if (phase == LakePhase.Reel) DrawMeter(d);
            }
            else
            {
                double size = 44 + 73 * arc;
                var c = new Point(lineEnd.X,lineEnd.Y + Math.Sin(t * 3) * 3);
                d.DrawEllipse(Halo, null, c, size * .98, size * .91);
                d.PushTransform(new RotateTransform(-22 * Math.Sin(lift * Math.PI) + 4 * Math.Sin(t*2.1),c.X,c.Y));
                d.DrawImage(LakeFish.Image(game.Kind),new Rect(c.X-size/2, c.Y-size*.36, size, size*.72));
                d.Pop();
                for(int i=0; !quiet && i<8; i++)
                {
                    double angle = i*Math.PI/4 + t*.22;
                    Spark(d, c.X+size*.65*Math.Cos(angle),c.Y+size*.47*Math.Sin(angle),
                        2.9 + 2 * Math.Cos(2.1*t+i*5));
                }
            }
            d.Pop();
        }

        private void DrawMeter(DrawingContext d)
        {
            d.DrawRoundedRectangle(Glass, null, new Rect(136, 232, 328, 39), 14, 14);
            const double x=154, y=247, width=292;
            d.DrawRoundedRectangle(Shade,null,new Rect(x,y-4,width,8),4,4);
            double radius=game.Radius * width;
            double center=x+game.Center * width;
            d.DrawRoundedRectangle(Green,null,new Rect(center-radius,y-6,2*radius,12),6,6);
            var knob = new Point(x+game.Tension*width,y);
            d.DrawEllipse(Brushes.White,Rim,knob,8,8);
            d.DrawRoundedRectangle(Shade,null,new Rect(x,260,width,4),2,2);
            if (game.Progress > 0)
                d.DrawRoundedRectangle(game.InZone ? Gold : Blue,null,new Rect(x,260,width*game.Progress,4),2,2);
        }
    }
}
