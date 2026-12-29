using System;
using System.Windows;
using System.Windows.Media;

namespace XiaobaDesktop
{
    internal static class RoomVisits
    {
        private static readonly string[] Daytime = { "watchfish", "tend", "light", "rugrest" };
        internal static bool IsVisit(string action) { return Array.IndexOf(Daytime, action) >= 0; }
        internal static string Day(int turn) { return Daytime[turn % Daytime.Length]; }
        internal static string Night(int turn) { return turn % 2 == 0 ? "light" : "rugrest"; }
    }

    internal sealed partial class PetActivity
    {
        private static readonly Brush LampGlow = new RadialGradientBrush(
            Color.FromArgb(205,255,240,156), Color.FromArgb(0,255,182,68));
        private static readonly Brush Enamel = new LinearGradientBrush(Colors.Honeydew, Colors.LightSeaGreen, 80);
        private static readonly Geometry Spout = Geometry.Parse(
            "M6,2 Q13,1 19,-8 L21,-6 Q16,4 6,6 Z M18,-9 L21,-11 24,-7 21,-5 Z");
        private static readonly Geometry CanHandle = Geometry.Parse("M-7,-4 C-18,-9 -18,5 -7,4");

        // The character and the optional bow must follow the same head pose.
        internal static void VisitHead(string name,double seconds,out double angle,out double drop,out double sink)
        {
            double left=Duration(name)-seconds;
            double breath=Math.Sin(2.8*seconds);
            sink=0;
            if (name=="rugrest")
            {
                double sit=Ease((seconds-.27)/1.68)*Ease((left-.38)/1.64);
                sink=sit*(15+.55*breath);
                angle=(3+1.6*breath)*sit;
                drop=(2+.5*breath)*sit;
                return;
            }
            double show=Ease(seconds/.56)*Ease(left/.64);
            angle=(name=="watchfish" ? 6.8*Math.Cos((seconds-1.24)*1.47) :
                name=="tend" ? 5+breath : 5.5+1.8*breath)*show;
            drop=(name=="tend" ? 2+.5*breath : -.65+.32*breath)*show;
        }

        private void DrawVisit(DrawingContext dc)
        {
            double left = Duration(scene) - time;
            double show = Ease(time / .56) * Ease(left / .64);
            if (show <= 0) { dc.DrawImage(pose, new Rect(0, 0, 100, 108)); return; }
            double reach = scene == "rugrest"
                ? Ease((time - .27) / 1.68) * Ease((left - .38) / 1.64)
                : Ease((time - .27) / 1.16) * Ease((left - .38) / 1.19);
            double breath = Math.Sin(2.8 * time);
            if (scene == "rugrest") { SitOnRug(dc, show, reach); return; }

            // Follow the fish first to one side and then back. For the lamp,
            // look up before reaching; for the can, look down at the spout.
            double follow = Math.Cos((time - 1.24) * 1.47);
            double tilt,nod,sink;
            VisitHead(scene,time,out tilt,out nod,out sink);
            LookDown(dc,tilt,nod);
            dc.PushOpacity(show);
            Dress(dc);
            if (scene == "watchfish")
            {
                // Rest both hands under the chin as the shoal passes overhead.
                for (int side = -1; side <= 1; side += 2)
                    Arm(dc, side, new Point(50 + 6 * side + 2 * follow * reach,
                        56 - (9 + side * follow + .35 * breath) * reach), -157 + 25 * reach, false);
                for (int i = 0; i < 4; ++i)
                {
                    double u = (time / 2.18 + i * .25) % 1;
                    double x = 50 + (i % 2 == 0 ? 1 : -1) * (35 + 4 * Math.Sin(u * 5 + i));
                    double y = 49 - 43 * u;
                    double size = 1.8 + 2.5 * u;
                    dc.PushOpacity(Math.Sin(Math.PI * u));
                    dc.DrawEllipse(Water, RainEdge, new Point(x, y), size, size);
                    dc.DrawEllipse(Brushes.White, null, new Point(x - 1, y - 1), .85, .75);
                    dc.Pop();
                }
            }
            else if (scene == "light")
            {
                Point palm = new Point(56 + 21 * reach, 56 - (19 + breath) * reach);
                Arm(dc, -1, new Point(44, 56 + .35 * breath), -155, false);
                Arm(dc, 1, palm, -157 + (117 + 7 * breath) * reach, true);
                dc.PushOpacity(reach);
                dc.DrawEllipse(LampGlow, null, new Point(77, 18), 23, 25);
                for (int i = 0; i < 3; ++i)
                {
                    double u = (time / 2.4 + i / 3.0) % 1;
                    double x = 81 + 6 * Math.Sin(u * 4 + i) * (1 - u);
                    double size = Math.Sin(Math.PI * u) * (i == 1 ? 4.6 : 3.2);
                    dc.PushTransform(new TranslateTransform(x, 6 + (palm.Y - 12) * u));
                    dc.PushTransform(new ScaleTransform(size, size));
                    dc.DrawGeometry(Brushes.LemonChiffon, StarEdge, Star);
                    dc.Pop(); dc.Pop();
                }
                dc.Pop();
            }
            else WaterCan(dc, reach, left, breath);
            dc.Pop();
        }

        private void WaterCan(DrawingContext dc, double reach, double left, double breath)
        {
            double pour = Ease((time - 1.4) / .9) * Ease((left - 1.54) / .86);
            var lift = new TranslateTransform(53 + 12 * reach, 68 - 11 * reach + breath * .48);
            var tilt = new RotateTransform((35 + breath * 3) * pour);
            Point grip = lift.Transform(tilt.Transform(new Point(-14, 0)));
            Point baseAt = lift.Transform(tilt.Transform(new Point(4, 8)));
            Arm(dc, -1, grip, -20, false);
            Arm(dc, 1, baseAt, -157, false);
            dc.PushTransform(lift);
            dc.PushTransform(tilt);
            dc.DrawGeometry(null, HandleEdge, CanHandle);
            dc.DrawGeometry(null, HandleLight, CanHandle);
            dc.DrawGeometry(Enamel, Outline, Spout);
            dc.DrawRoundedRectangle(Enamel, Outline, new Rect(-9,-6,18,14), 3, 3);
            dc.DrawEllipse(Brushes.Teal, Outline, new Point(0,-6), 8, 1.5);
            for (int i = 0; i < 5; ++i)
            {
                double a = i * Math.PI * .4;
                dc.DrawEllipse(Brushes.FloralWhite, null, new Point(2.45 * Math.Sin(a), 1 + 2.45 * Math.Cos(a)), 1.55, 1.55);
            }
            dc.DrawEllipse(Brushes.Orange, Gold, new Point(0, 1), 1.5, 1.5);
            dc.DrawEllipse(Skin, HandEdge, new Point(-14, 0), 2.5, 2.9);
            dc.DrawEllipse(Skin, HandEdge, new Point(4, 7.5), 3.4, 2.1);
            dc.Pop(); dc.Pop();
            // The falling beads are visual only. Never start the plant's growth
            // preview, issue a reminder, or credit a manual watering.
            Point tip = lift.Transform(tilt.Transform(new Point(23, -9)));
            for (int i = 0; i < 3; ++i)
            {
                double u = (time / .82 + i / 3.0) % 1;
                dc.PushOpacity(Ease((pour - .65) / .35) * Math.Sin(Math.PI * u));
                dc.PushTransform(new TranslateTransform(tip.X + u * (4 + 2 * (i - 1)), tip.Y + 3 + 21 * u * u));
                dc.DrawGeometry(Water, RainEdge, Raindrop);
                dc.DrawEllipse(Brushes.White, null, new Point(-.65, -.5), .55, .85);
                dc.Pop(); dc.Pop();
            }
        }

        private static readonly Geometry SkirtClip = new RectangleGeometry(new Rect(0, 0, 100, 75));
        private static readonly Geometry LegsClip = new RectangleGeometry(new Rect(0, 75, 100, 33));

        private void SitOnRug(DrawingContext dc, double show, double reach)
        {
            double angle,drop,sink;
            VisitHead(scene,time,out angle,out drop,out sink);
            // Foreshorten just the legs, keeping the shoes on the rug and the
            // decorated hem attached to the unscaled upper body.
            dc.PushTransform(new ScaleTransform(1, 1 - sink / 33, 50, 108));
            dc.PushClip(LegsClip);
            dc.DrawImage(pose, new Rect(0, 0, 100, 108));
            dc.Pop(); dc.Pop();
            dc.PushTransform(new TranslateTransform(0, sink));
            dc.PushClip(SkirtClip);
            LookDown(dc,angle,drop);
            dc.Pop();
            dc.PushOpacity(show);
            Dress(dc);
            for (int side = -1; side <= 1; side += 2)
                Arm(dc, side, new Point(50 + side * (6 + 2 * reach), 56 + 13 * reach), -165, false);
            dc.Pop(); dc.Pop();
        }
    }
}
