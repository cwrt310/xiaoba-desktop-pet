using System;
using System.Windows;
using System.Windows.Media;

namespace XiaobaDesktop
{
    internal sealed partial class PetActivity
    {
        // The idle drawing has both hands clasped around a brooch. Fill the
        // space behind them with the dress before moving either wrist away.
        private static readonly Geometry Cape = Geometry.Parse(
            "M32.7,53 Q34,48 40,49 L50,53 60,49 Q66,48 67.3,53 L65,63 Q60,67 55,65 L45,65 Q40,67 35,63 Z");
        private static readonly Geometry Bodice = Geometry.Parse(
            "M40,49 Q50,54 60,49 L57,59 59,66 Q50,64 41,66 L43,59 Z");
        private static readonly Brush Frost = Freeze(new LinearGradientBrush(
            Color.FromRgb(249, 252, 255), Color.FromRgb(176, 190, 243), 90));
        private static readonly Brush Skin = Freeze(new LinearGradientBrush(
            Color.FromRgb(255, 247, 236), Color.FromRgb(255, 211, 199), 90));
        private static readonly Pen Seam = Freeze(new Pen(Brushes.MidnightBlue, .65) { LineJoin = PenLineJoin.Round });
        private static readonly Pen Piping = Freeze(new Pen(Brushes.White, .75));
        private static readonly Geometry Collar = Geometry.Parse("M40,50 L50,55 60,50 M43,60 Q50,63 57,60");
        private static readonly Geometry Smile = Geometry.Parse("M-1.8,0 Q0,2 1.8,0");
        private static readonly Geometry Fingers = Geometry.Parse(
            "M-2,-1.8 C-.7,-3 .3,-4.2 2,-4 Q3,-3.7 1.5,-2.3 L5.1,-2.6 Q6.7,-2.6 6,-1.3 " +
            "Q8,-.9 6.5,.4 Q7,1.8 5.4,1.8 Q5,3 2.3,2.7 L-2,1.8 Z");
        private static readonly Geometry Glove = Geometry.Parse(
            "M-2,-2 Q0,-4 2,-3 Q5,-3 4,-1.2 Q5.5,.8 3.7,1.6 Q3.3,3 1,2.8 L-2,1.7 Z");
        private static readonly Geometry Bell = Geometry.Parse(
            "M-11,-4 Q-7,-3.8 -3,-6 C.2,-6.3 1.5,4.7 -2,6 Q-6,4 -11,4 Q-15,0 -11,-4 Z");
        private static readonly Geometry Band = Geometry.Parse("M-6,-5 Q-3,0 -5,5 L-3,5.8 Q-.8,0 -3.9,-5.8 Z");
        private static readonly Geometry Trim = Geometry.Parse("M-8.9,2.5 L-7,.8 -5.8,2.7 -7.6,3.6 Z");
        private static readonly Geometry Pleats = Geometry.Parse("M-11,2 Q-8,.5 -5,1 M-11,-1 L-8,-2");
        private static readonly Pen PleatInk = Freeze(new Pen(Brushes.LightSteelBlue, .6));
        private static readonly Geometry SideLock = Geometry.Parse(
            "M0,0 C-2,6 4,12 0,17 Q3,16 3,12 Q3.8,17 1,20 C8,15 3,6 0,0 Z");
        // Replacement sleeves and chest cover the original clasped hands.
        // Reuse the selected skirt's dyes on every articulated piece.
        private sealed class Tailoring
        {
            internal readonly Brush Bodice, Sleeve, Cuff, Trim;
            internal readonly Pen Seam, UpperEdge, Upper, Piping;
            private static Color Tone(string hex) { return (Color)ColorConverter.ConvertFromString(hex); }

            internal Tailoring(string ink,string top,string waist,string cloth,string shade,string band,string trim)
            {
                var outline=PanelTheme.Paint(ink);
                Bodice=Freeze(new LinearGradientBrush(Tone(top),Tone(waist),90));
                Sleeve=Freeze(new LinearGradientBrush(Tone(cloth),Tone(shade),75));
                Cuff=Freeze(new LinearGradientBrush(Tone(band),Tone(waist),55));
                Trim=PanelTheme.Paint(trim);
                Seam=Freeze(new Pen(outline,.65) { LineJoin=PenLineJoin.Round });
                Piping=Freeze(new Pen(Trim,.72));
                UpperEdge=Freeze(new Pen(outline,8.8) { StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round });
                Upper=Freeze(new Pen(Sleeve,7.5) { StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round });
            }
        }

        private static readonly Tailoring[] Clothes = {
            new Tailoring("#192451","#243B76","#151632","#FAFCFF","#A2BAF3","#7CCBFF","#FAFFFF"),
            new Tailoring("#813459","#F4879F","#A33361","#FFF8EC","#F9A1B7","#F87394","#FFE6A7"),
            new Tailoring("#153658","#42CDB4","#126579","#F9FFFD","#8CE6DE","#63E8C3","#FFFFE9"),
            new Tailoring("#36225C","#925CBF","#291E47","#EDE6FF","#9574D3","#A579E6","#FFE18A")
        };
        private Tailoring cloth=Clothes[0];

        private void Dress(DrawingContext dc)
        {
            dc.DrawGeometry(cloth.Sleeve, cloth.Seam, Cape);
            dc.DrawGeometry(cloth.Bodice, null, Bodice);
            dc.DrawGeometry(null, cloth.Piping, Collar);
            dc.DrawEllipse(Porcelain, cloth.Piping, new Point(50, 54), 3.65, 3.45);
            dc.DrawEllipse(Brushes.White, null, new Point(49, 53), .95, .95);
            dc.DrawLine(Gold, new Point(50, 57.4), new Point(50, 59));
            dc.DrawEllipse(Brushes.LightCyan, RainEdge, new Point(50, 59.6), .85, 1.2);
        }

        // Mirror a two-link arm about the centre. The elbow bends down and
        // out, then straightens as the wrist reaches its arc's highest point.
        private void Arm(DrawingContext dc, int side, Point wrist, double handAngle, bool open, bool covered = false)
        {
            dc.PushTransform(new ScaleTransform(side, 1, 50, 0));
            wrist.X = 50 + side * (wrist.X - 50);
            Point shoulder = new Point(60, 51);
            Vector reach = wrist - shoulder;
            double bend = Math.Sqrt(Math.Max(0, 144 - reach.LengthSquared * .25));
            double lower = Ease((reach.Y - 6) / 9);
            Vector outward = new Vector(1, (1 - lower) * (1 + Math.Max(0, reach.X) / 12)
                - lower * reach.X / Math.Max(1, reach.Y));
            outward.Normalize();
            Point elbow = shoulder + .5 * reach + bend * outward;
            dc.DrawLine(cloth.UpperEdge, shoulder, elbow);
            dc.DrawLine(cloth.Upper, shoulder, elbow);
            Vector forearm = wrist - elbow;
            double tilt = Math.Atan2(forearm.Y, forearm.X) * 180 / Math.PI;
            dc.PushTransform(new TranslateTransform(wrist.X, wrist.Y));
            dc.PushTransform(new RotateTransform(tilt));
            dc.PushTransform(new ScaleTransform(Math.Max(.6, forearm.Length / 11), 1));
            dc.DrawGeometry(cloth.Sleeve, cloth.Seam, Bell);
            dc.DrawGeometry(null, PleatInk, Pleats);
            dc.DrawGeometry(cloth.Cuff, cloth.Piping, Trim);
            dc.DrawGeometry(cloth.Cuff, null, Band);
            dc.DrawLine(cloth.Piping, new Point(-10, -2), new Point(-6.5, -2.5));
            dc.Pop();
            dc.DrawEllipse(cloth.Bodice, cloth.Seam, new Point(-1.4, 0), 2.2, 5.6);
            dc.DrawEllipse(Brushes.LightCyan, Gold, new Point(-3.4, 3.4), 1.15, 1.15);
            dc.Pop();
            if (!covered)
            {
                dc.PushTransform(new RotateTransform(handAngle));
                dc.DrawGeometry(Skin, HandEdge, open ? Fingers : Glove);
                dc.DrawLine(HandEdge, new Point(.1, -1.3), new Point(1.7, -1.1));
                dc.Pop();
            }
            dc.Pop(); dc.Pop();
        }

        // Share a single head matrix with the pin in the room. All offsets
        // are measured above the collar, leaving the feet and props planted.
        internal static Matrix GestureHead(string scene, double time)
        {
            double left = Duration(scene) - time;
            if (RoomVisits.IsVisit(scene))
            {
                double angle, nod, sink;
                VisitHead(scene, time, out angle, out nod, out sink);
                var head = HeadPose(angle, nod + sink);
                if (scene == "tend") head.Append(TendingPose(time));
                return head;
            }
            double show = Ease(time / .52) * Ease(left / .64);
            double reach = Ease((time - .37) / 1.28) * Ease((left - .4) / 1.24);
            double breath = Math.Sin(time * 2.8);
            if (scene == "pat")
            {
                double lean = Ease(time / .41) * Ease(left / .66);
                double press = Ease(time / .38) - Ease((time - .42) / .48)
                    + .62 * (Ease((time - .96) / .38) - Ease((time - 1.36) / .45));
                return HeadPose(-4.4 * lean + 1.3 * press, 1.6 * lean + 1.75 * press);
            }
            if (scene == "invite")
            {
                double peek = Ease(time / .74) * Ease(left / .92);
                double nod = Ease((time - 1.46) / .32) - Ease((time - 1.82) / .52);
                return HeadPose(5.9 * peek - 2.1 * nod, -.36 * peek + 1.62 * nod);
            }
            if (scene == "study" || scene == "write")
            {
                var line = new PenMotion(time, scene == "study");
                double read = Ease((time - .22) / .84) * Ease((left - .32) / .92);
                return HeadPose(read * (-3.8 + 2.75 * (line.First - line.Change + line.Second)),
                    read * (2.3 - .85 * line.Raise + .14 * breath));
            }
            if (scene == "tea")
            {
                var cup = new TeaMotion(time);
                double glance = Ease((time - .24) / .68) * Ease((left - .15) / .81);
                return HeadPose(-2.2 * glance + 4 * cup.Sip,
                    1.25 * glance - cup.Sip + cup.Swallow);
            }
            if (scene == "stretch")
                return HeadPose(reach * (3.2 * Math.Sin(time * 1.6) - 1),
                    1.75 * show - 1.6 * reach + .25 * breath * reach);
            if (scene == "rain")
                return HeadPose(show * (6.1 - 7.2 * Ease((time - 2.2) / 1.8) + 1.4 * breath),
                    show * (.15 + 1.85 * Ease((time - 1.8) / 2.4)));
            if (scene == "groom")
                return HeadPose(reach * (6 + 1.6 * breath), reach * (1 + .85 * breath));
            if (scene == "catch")
                return HeadPose(show * (-3.2 + 2.2 * Math.Sin(time * 2.3)),
                    show * (1.8 + .45 * breath) - 1.3 * reach);
            return Matrix.Identity;
        }

        private void DrawGreeting(DrawingContext dc)
        {
            var head = GestureHead(scene, time);
            LookDown(dc, head);
            double left = Duration(scene) - time;
            double show = Ease(time / .42) * Ease(left / .55);
            if (show == 0) return;
            dc.PushOpacity(show);
            dc.PushTransform(new MatrixTransform(head));
            dc.PushTransform(new TranslateTransform(49.3, 39.6));
            dc.DrawGeometry(null, HandEdge, Smile);
            dc.Pop();
            dc.PushOpacity(scene == "pat" ? .46 : .29);
            dc.DrawEllipse(Brushes.Salmon, null, new Point(40, 38.1), 2.5, 1);
            dc.DrawEllipse(Brushes.Salmon, null, new Point(58.5, 36.7), 2.5, 1);
            dc.Pop(); dc.Pop();
            if (scene == "pat")
            {
                double size = .58 + .46 * Ease((time - .12) / .31) - .21 * Ease((time - .46) / .45);
                dc.PushTransform(new TranslateTransform(17 + 2 * Math.Sin(3.2 * time), 31 - 9 * time));
                dc.PushTransform(new ScaleTransform(size, size));
                dc.DrawGeometry(Brushes.HotPink, null, Heart);
                dc.Pop(); dc.Pop();
            }
            else
            {
                // A tentative reach, a small wave and a quieter return.
                double lift = Ease((time - .26) / .87) * Ease((left - .28) / .81);
                double wave = Ease((time - 1.04) / .32) - 1.52 * Ease((time - 1.4) / .42)
                    + .52 * Ease((time - 1.87) / .36);
                Dress(dc);
                Arm(dc, -1, new Point(44 + lift, 56 + .45 * lift), -160, false);
                var wrist = new Point(56 + 20 * lift + 2.1 * wave + 4 * Math.Sin(Math.PI * lift),
                    56 - 15 * lift - .7 * wave);
                Arm(dc, 1, wrist, -156 + 72 * lift + 23 * wave, true);
            }
            dc.Pop();
        }

        private void DrawLife(DrawingContext dc)
        {
            double left = Duration(scene) - time;
            double show = Ease(time / .52) * Ease(left / .64);
            double reach = Ease((time - .37) / 1.28) * Ease((left - .4) / 1.24);
            double breath = Math.Sin(time * 2.8);
            var head = GestureHead(scene, time);
            if (scene == "write") FollowPen(dc, head, new PenMotion(time, false));
            else LookDown(dc, head);
            if (show <= 0) return;
            dc.PushOpacity(show);
            dc.PushTransform(new MatrixTransform(head));
            dc.PushTransform(new TranslateTransform(49.3, 39.6));
            if (scene == "stretch") dc.DrawEllipse(Brushes.IndianRed, null, new Point(), 1.1 * reach, 1.65 * reach);
            else if (scene != "write") dc.DrawGeometry(null, HandEdge, Smile);
            dc.Pop();
            if (scene == "rain" || scene == "catch")
            {
                dc.PushOpacity(.32 * reach);
                dc.DrawEllipse(Brushes.Salmon, null, new Point(40, 38.1), 2.1, 1);
                dc.DrawEllipse(Brushes.Salmon, null, new Point(58.5, 36.7), 2.1, 1);
                dc.Pop();
            }
            dc.Pop();
            Dress(dc);
            if (scene == "stretch")
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    double lift = Ease((time - .33 - side * .1) / 1.57) * Ease((left - .3 + side * .12) / 1.52);
                    double radius = 6 + 17 * lift + 10 * Math.Sin(lift * Math.PI);
                    double height = 56 - lift * (25 + side * Math.Sin(time * 1.65) * 1.45);
                    Arm(dc, side, new Point(50 + side * radius, height), -155 + 95 * lift + 6 * breath, true);
                }
            }
            else if (scene == "groom")
            {
                double comb = Ease((time - 1.58) / .62) - .65 * Ease((time - 2.2) / .53)
                    + .65 * Ease((time - 2.73) / .72);
                Point lockAt = head.Transform(new Point(69 - 2 * comb, 29 + 14 * comb));
                Point home = new Point(56, 56);
                Point tip = home + reach * (lockAt - home) + new Vector(10 * Math.Sin(Math.PI * reach), 0);
                // The tucked strand follows the fingers, then falls back a beat later.
                dc.PushOpacity(reach);
                dc.PushTransform(new TranslateTransform(lockAt.X - 3, lockAt.Y - 6 - 9 * comb));
                dc.PushTransform(new RotateTransform(-13 * comb + 3 * Math.Sin(5 * time)));
                dc.DrawGeometry(Frost, PleatInk, SideLock);
                dc.Pop(); dc.Pop(); dc.Pop();
                Arm(dc, -1, new Point(44 + reach, 56 + .5 * breath), -160, false);
                Arm(dc, 1, tip, -142 + 36 * reach - 32 * comb, true);
                DrawStars(dc, new Point(lockAt.X + 2, 32), (time - 2.76) / 1.15);
            }
            else if (scene == "rain") DrawRain(dc, reach, breath);
            else if (scene == "catch") DrawCatch(dc, show, reach);
            else DrawNote(dc, show);
            dc.Pop();
        }

        private static readonly Geometry Raindrop = Geometry.Parse("M0,-4 C.5,-2 2,-1 2,.3 A2,2 0 1 1 -2,.3 Q-2,-1 0,-4 Z");
        private static readonly Pen RainEdge = Freeze(new Pen(Brushes.SteelBlue, .6));
        private static readonly Pen RainLine = Freeze(new Pen(Brushes.SkyBlue, 1.2)
            { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round });

        private void DrawRain(DrawingContext dc, double reach, double breath)
        {
            double phase = (time + .3) % 1.45 / 1.45;
            double bounce = Math.Sin(Math.PI * Ease((phase - .72) / .24)) * reach;
            Point palm = new Point(56 + 25 * reach, 56 - 9 * reach + .6 * breath + 1.8 * bounce);
            Arm(dc, -1, new Point(44, 56 + .3 * breath), -165, false);
            Arm(dc, 1, palm, -164 + 150 * reach + bounce * 13, true);
            for (int i = 0; i < 6; ++i)
            {
                double u = (time / (.85 + .08 * i) + .38 * i) % 1;
                double x = (i < 3 ? 9 : 85) + i % 3 * 5 - 4 * u;
                double y = 5 + (i < 3 ? 76 : 32) * u;
                dc.PushOpacity(.75 * Math.Sin(Math.PI * u));
                dc.DrawLine(RainLine, new Point(x, y), new Point(x - .6, y + 4));
                dc.Pop();
            }
            // Accelerate the nearest bead into her outstretched palm.
            dc.PushOpacity(Ease((reach - .78) / .22));
            double hit = palm.X + 4;
            if (phase < .72)
            {
                double u = phase / .72;
                dc.PushOpacity(Ease(u * 5));
                dc.PushTransform(new TranslateTransform(hit + 4 * (1 - u), 7 + (palm.Y - 11) * u * u));
                dc.DrawGeometry(Porcelain, RainEdge, Raindrop);
                dc.DrawEllipse(Brushes.White, null, new Point(-.75, -.5), .55, .85);
                dc.Pop(); dc.Pop();
            }
            else
            {
                double u = (phase - .72) / .28;
                dc.PushOpacity(1 - u);
                dc.DrawEllipse(null, Ripple, new Point(hit, palm.Y - 3), u * 9, u * 1.8);
                for (int i = -1; i <= 1; ++i)
                    dc.DrawEllipse(Brushes.DeepSkyBlue, RainEdge,
                        new Point(hit + i * u * 8, palm.Y - 3 - (9 - 3 * Math.Abs(i)) * bounce), .75, 1.2);
                dc.Pop();
            }
            dc.Pop();
        }

        private static readonly Geometry Glass = Geometry.Parse(
            "M-12,-10 Q-22,3 -10,12 Q0,14 10,12 Q22,3 12,-10 Z");
        private static readonly Geometry Fin = Geometry.Parse(
            "M5,0 Q10,-5 12,-4 Q10,0 12,4 Q9,5 5,0 M-2,-2 Q2,-7 5,-2");
        private static readonly Brush Water = Freeze(new LinearGradientBrush(
            Color.FromArgb(177, 199, 252, 255), Color.FromRgb(55, 149, 225), 90));
        private static readonly Pen GlassEdge = Freeze(new Pen(Brushes.White, 1.25));
        private static readonly Geometry Shine = Geometry.Parse("M-12,-6 Q-15,-1 -13,3 M12,4 L11,6");

        // A visual follow-up to fishing, with no catch event of its own.
        private void DrawCatch(DrawingContext dc, double show, double reach)
        {
            double dx = 2 * reach * Math.Sin(time * 2.2);
            double y = 67 + 5 * (1 - show) - 9 * reach + .8 * Math.Cos(time * 3.4);
            dc.PushTransform(new TranslateTransform(50 + dx, y));
            dc.DrawGeometry(Brushes.AliceBlue, Outline, Glass);
            dc.PushClip(Glass);
            dc.DrawRectangle(Water, null, new Rect(-17, -4, 34, 18));
            dc.DrawEllipse(Brushes.PaleTurquoise, RainEdge, new Point(0, -4), 15.6, 2.1);
            for (int i = 0; i < 3; ++i)
            {
                double bubble = (time / 1.7 + i / 3.0) % 1;
                dc.DrawEllipse(null, Piping, new Point(-9.7 + Math.Sin(bubble * 8), 6 - bubble * 11),
                    .7 + bubble, .7 + bubble);
            }
            dc.PushTransform(new TranslateTransform(-1.5 + 1.4 * Math.Cos(3 * time), 3 + .9 * Math.Sin(5 * time)));
            dc.PushTransform(new RotateTransform(7 * Math.Sin(4 * time)));
            dc.PushTransform(new RotateTransform(13 * Math.Sin(12 * time), 5, 0));
            dc.DrawGeometry(Brushes.Orange, Amber, Fin);
            dc.Pop();
            dc.DrawEllipse(Scales, Amber, new Point(), 6.6, 4.2);
            dc.DrawEllipse(Ink, null, new Point(-3.4, -.6), 1.15, 1.2);
            dc.DrawEllipse(Brushes.White, null, new Point(-3.7, -1.1), .48, .5);
            dc.DrawEllipse(Brushes.Coral, null, new Point(-3, 1.6), 1.2, .66);
            dc.DrawEllipse(Brushes.DarkOrange, null, new Point(2, .8), 2, 1.2);
            dc.DrawEllipse(Brushes.White, null, new Point(1.3, -2.3), 2, .6);
            dc.Pop(); dc.Pop(); dc.Pop();
            dc.DrawEllipse(Brushes.LightCyan, Edge, new Point(0, -10), 12.5, 1.8);
            dc.DrawGeometry(null, GlassEdge, Shine);
            dc.Pop();
            Arm(dc, -1, new Point(34 + dx, y + 6), -166, false);
            Arm(dc, 1, new Point(66 + dx, y + 6), -166, false);
            DrawStars(dc, new Point(73, 60), (time - 1.04) / 1.75);
        }

        private static readonly Pen Binding = Freeze(new Pen(Brushes.SlateGray, 1.35)
            { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round });

        private void DrawNote(DrawingContext dc, double show)
        {
            var line = new PenMotion(time, false);
            double shift = 5 * (1 - show) - 1.7 * line.Finish;
            Arm(dc, 1, new Point(64, 61 + shift), -169, false);
            dc.PushTransform(new TranslateTransform(7, shift));
            dc.DrawRoundedRectangle(Porcelain, Outline, new Rect(30, 50, 26, 25), 2.2, 2.2);
            dc.DrawRoundedRectangle(Brushes.Cornsilk, Seam, new Rect(31, 49, 23.5, 24), 1.5, 1.5);
            for (int i = 0; i < 5; ++i)
                dc.DrawLine(Binding, new Point(34.5 + 4 * i, 47.8), new Point(34.5 + 4 * i, 51));
            dc.DrawLine(Gold, new Point(33, 54), new Point(52, 54));
            dc.DrawLine(RainEdge, new Point(34, 68), new Point(49, 68));
            dc.DrawEllipse(Skin, HandEdge, new Point(54, 61), 2.3, 3);
            Point a = Write(dc, 57, line.First);
            Point b = Write(dc, 62, line.Second);
            Point pen = a + line.Change * (b - a) + new Vector(-12 * line.Finish, -5 * line.Raise - 2 * line.Finish);
            dc.Pop();
            pen += new Vector(7, shift);
            var tilt = new RotateTransform(-38 - 17 * line.Raise - 3 * Math.Sin(16 * (line.First + line.Second)));
            Point grip = tilt.Transform(new Point(-2.3, -7));
            Arm(dc, -1, pen + new Vector(grip.X - 2.3, grip.Y + 1.3), -160, false);
            dc.PushTransform(new TranslateTransform(pen.X, pen.Y));
            dc.PushTransform(tilt);
            dc.DrawGeometry(Brushes.Wheat, Outline, Pencil);
            dc.DrawRectangle(Brushes.Orange, null, new Rect(-1.15, -16, 2.3, 12));
            dc.DrawRectangle(Brushes.LightCoral, null, new Rect(-1.15, -18.5, 2.3, 2.6));
            dc.DrawLine(Piping, new Point(-.5, -14), new Point(-.5, -9));
            dc.DrawEllipse(Skin, HandEdge, new Point(-1, -6.7), 2, 2.1);
            dc.Pop(); dc.Pop();
        }
    }
}
