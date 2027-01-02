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
        private static readonly Brush LampGlow = Freeze(new RadialGradientBrush(
            Color.FromArgb(205,255,240,156), Color.FromArgb(0,255,182,68)));
        private static readonly Brush Enamel = Freeze(new LinearGradientBrush(
            Color.FromRgb(88,241,214), Color.FromRgb(0,136,144), 76));
        private static readonly Geometry Spout = Geometry.Parse(
            "M8,0 Q14,-.5 27,-12 L29,-9 Q19,3 10,7 Z");
        private static readonly Geometry ShowerHead = Geometry.Parse("M25,-11 L28,-16 Q33,-14 33,-9 L28,-8 Z");
        private static readonly Geometry CanHandle = Geometry.Parse(
            "M-9,-6 C-23,-12 -23,10 -9,6 M-8,-7 C-9,-18 7,-18 7,-7");
        private static readonly Geometry DaisyLeaves = Geometry.Parse(
            "M-4,3 Q-6,-1 -9,1 Q-9,5 -4,3 M4,3 Q6,-1 9,1 Q9,5 4,3");
        private static readonly Pen CanTrim = Freeze(new Pen(Brushes.Aquamarine, 1.8));
        private static readonly Pen StreamEdge = Freeze(new Pen(Brushes.SteelBlue, 3.2));
        private static readonly Pen StreamLight = Freeze(new Pen(Brushes.PaleTurquoise, 2.1));

        // Hold the boots in place while the upper body bends. Leave room at
        // the right edge of the clip for the ends of the hair to swing down.
        private static readonly Geometry Boots = Freeze(new RectangleGeometry(new Rect(0, 88.8, 100, 20)));
        private static readonly Geometry BendingBody = Geometry.Parse("M-10,-10 H120 V99 H62 V89 H-10 Z");

        internal static Matrix TendingPose(double seconds)
        {
            double lean = Ease((seconds - .33) / 1.55) * Ease((Duration("tend") - seconds - .35) / 1.42);
            var body = Matrix.Identity;
            body.RotateAt(lean * (13.2 + .6 * Math.Sin(seconds * 2.8)), 50, 89);
            body.ScaleAt(1, 1 - .056 * lean, 50, 89);
            return body;
        }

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
            angle=(name=="watchfish" ? 2.9*Math.Cos((seconds-1.24)*1.47) :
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
            if (scene == "rugrest")
            {
                if (DesktopView) DeskRug(dc,show);
                SitOnRug(dc, show, reach);
                return;
            }

            // Follow the fish first to one side and then back. For the lamp,
            // look up before reaching; for the can, look down at the spout.
            double follow = Math.Cos((time - 1.24) * 1.47);
            double tilt,nod,sink;
            VisitHead(scene,time,out tilt,out nod,out sink);
            if (scene == "tend")
            {
                WaterCan(dc, show, reach, left, breath, tilt, nod);
                return;
            }
            if (scene=="watchfish")
            {
                // On the desktop the two fish take turns swimming past. In
                // the room the target follows the actual fish inside the glass.
                int direction=DesktopView ? (time<3.2 ? 4 : 12) : WatchDirection;
                double turn=DesktopView ? Ease(Math.Abs(time-3.2)/.46) : 1;
                TurnHead(dc,HeadPose(tilt,nod),direction,reach*turn);
            }
            else LookDown(dc,tilt,nod);
            dc.PushOpacity(show);
            Dress(dc);
            if (scene == "watchfish")
            {
                if (DesktopView) DeskFish(dc,reach);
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
            dc.Pop();
        }

        private void WaterCan(DrawingContext dc, double show, double reach, double left, double breath, double angle, double nod)
        {
            double pour = Ease((time - 1.4) / .63) * Ease((left - 1.23) / .78);
            var can = Matrix.Identity;
            can.Rotate((41 + 2.3 * breath) * pour);
            if (DesktopView)
            {
                can.Scale(.74,.74);
                can.Translate(59+8*reach+pour,66-8*reach+5*pour+.55*breath);
            }
            else can.Translate(65 + 21 * reach + 1.5 * pour, 68 - 11 * reach + 5 * pour + .55 * breath);

            dc.PushClip(Boots);
            dc.DrawImage(pose, new Rect(0, 0, 100, 108));
            dc.Pop();
            var body = TendingPose(time);
            dc.PushClip(BendingBody);
            dc.PushTransform(new MatrixTransform(body));
            LookDown(dc, angle, nod);
            dc.PushOpacity(show);
            Dress(dc);
            // Both hands are fixed to the can. Map them back to the moving shoulders.
            body.Invert();
            var grip = new Point(-17.5, 4.5);
            var support = new Point(-2, 9);
            Arm(dc, -1, body.Transform(can.Transform(grip)), -165, false);
            Arm(dc, 1, body.Transform(can.Transform(support)), -15, false);
            dc.Pop(); dc.Pop(); dc.Pop();

            dc.PushOpacity(show);
            dc.PushTransform(new MatrixTransform(can));
            dc.DrawGeometry(null, HandleEdge, CanHandle);
            dc.DrawGeometry(null, CanTrim, CanHandle);
            dc.DrawGeometry(Enamel, Outline, Spout);
            dc.DrawLine(Piping, new Point(17,-2.4), new Point(26,-9.8));
            dc.DrawGeometry(Scales, Outline, ShowerHead);
            for (int i = 0; i < 3; ++i)
                dc.DrawEllipse(Brushes.Teal, null, new Point(28 + i * 1.65, -13.5 + i * 1.8), .68, .68);
            dc.DrawRoundedRectangle(Enamel, Outline, new Rect(-11,-7.5,22,17), 3, 3);
            dc.DrawEllipse(Brushes.Teal, Outline, new Point(0,-7.5), 10, 1.8);
            dc.DrawLine(CanTrim, new Point(-10,6.6), new Point(10,6.6));
            dc.DrawGeometry(Brushes.GreenYellow, null, DaisyLeaves);
            for (int i = 0; i < 6; ++i)
            {
                double a = i * Math.PI / 3;
                dc.DrawEllipse(Brushes.FloralWhite, null, new Point(3.4 * Math.Sin(a), .5 + 3.4 * Math.Cos(a)), 1.85, 1.85);
            }
            dc.DrawEllipse(Brushes.Gold, Amber, new Point(0, .5), 2, 2);
            dc.DrawEllipse(Skin, HandEdge, grip, 2.7, 3.1);
            dc.DrawEllipse(Skin, HandEdge, support, 3.9, 2.2);
            dc.Pop(); dc.Pop();
            if (DesktopView) DeskFlower(dc,show);
            PourWater(dc, can.Transform(new Point(31, -12)));
        }

        private void PourWater(DrawingContext dc, Point tip)
        {
            const double fall = .26;
            double end = Math.Min(1, 1 + (time - RoomFurniture.WaterContact) / fall);
            double start = Math.Max(0, 1 + (time - 5) / fall);
            if (start >= end) return;

            // Convert the centre of the soil (397,216) to the pet's local frame.
            // The room mirrors the entire pose, including the stream, at the left wall.
            var soil = DesktopView ? PotSoil : new Point(50 + RoomFurniture.TendDistance / 1.36, 108 - (245 - 216) / 1.36);
            Vector span = soil - tip;
            var speed = new Vector(span.X, span.Y * .22);
            var gravity = span - speed;
            Point from = tip + speed * start + gravity * (start * start);
            Point to = tip + speed * end + gravity * (end * end);
            var path = new StreamGeometry();
            using (var curve = path.Open())
            {
                curve.BeginFigure(from, false, false);
                curve.QuadraticBezierTo(from + (.5 * speed + gravity * start) * (end - start), to, true, false);
            }
            path.Freeze();
            dc.DrawGeometry(null, StreamEdge, path);
            dc.DrawGeometry(null, StreamLight, path);
            for (int i = 0; i < 3; ++i)
            {
                double u = (time / fall + i / 3.0) % 1;
                if (u < start || u > end) continue;
                Point bead = tip + speed * u + gravity * (u * u);
                dc.DrawEllipse(Water, RainEdge, bead, 1.55, 1.9);
                dc.DrawEllipse(Brushes.White, null, bead - new Vector(.4, .5), .6, .8);
            }
        }

        private static readonly Geometry SkirtClip = Freeze(new RectangleGeometry(new Rect(0, 0, 100, 75.5)));
        private static readonly Geometry HemClip = Freeze(new RectangleGeometry(new Rect(0, 75, 100, 14.5)));
        private static readonly Geometry LeftShoe = Freeze(new RectangleGeometry(new Rect(0,89,49.5,19)));
        private static readonly Geometry RightShoe = Freeze(new RectangleGeometry(new Rect(49.5,89,50.5,19)));

        private void SitOnRug(DrawingContext dc, double show, double reach)
        {
            double angle,drop,sink;
            VisitHead(scene,time,out angle,out drop,out sink);
            // The knees tuck under the hem while the boots turn out onto the
            // rug. Keep the toes full-sized and on a common contact line.
            double ankle=89+2.3*reach;
            double scale=1-.48*reach;
            dc.PushTransform(new MatrixTransform(1,0,0,scale,0,75+sink-75*scale));
            dc.PushClip(HemClip);
            dc.DrawImage(pose, new Rect(0, 0, 100, 108));
            dc.Pop(); dc.Pop();
            for (int side=-1;side<=1;side+=2)
            {
                // Keep the rounded knees between the turned-out cuffs and
                // the skirt. The leg bends while the shoe retains its volume.
                double ankleX=49.5+side*5.6;
                dc.PushOpacity(reach);
                dc.DrawEllipse(Skin,HandEdge,new Point(ankleX+side*1.25,ankle),4.4,4.75);
                dc.Pop();
                var shoe=Matrix.Identity;
                shoe.ScaleAt(1,1-.15*reach,ankleX,89);
                shoe.RotateAt(-side*12*reach,ankleX,89);
                shoe.Translate(side*1.25*reach,ankle-89);
                dc.PushTransform(new MatrixTransform(shoe));
                dc.PushClip(side<0 ? LeftShoe : RightShoe);
                dc.DrawImage(pose,new Rect(0,0,100,108));
                dc.Pop(); dc.Pop();
            }
            dc.PushTransform(new TranslateTransform(0, sink));
            dc.PushClip(SkirtClip);
            LookDown(dc,angle,drop);
            dc.Pop();
            dc.PushOpacity(show);
            Dress(dc);
            for (int side = -1; side <= 1; side += 2)
                Arm(dc, side, new Point(50 + side * (6 + 3.5 * reach), 56 + 14 * reach), -165, false);
            dc.Pop(); dc.Pop();
        }
    }
}
