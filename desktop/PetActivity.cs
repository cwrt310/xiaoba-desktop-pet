using System;
using System.Windows;
using System.Windows.Media;

namespace XiaobaDesktop
{
    // All mood data is session-local. Only interaction with this pet affects it.
    internal sealed class PetMood
    {
        private long lastTouch, happyUntil, inviteAt = 75000;
        internal void Touch(long now)
        {
            lastTouch = now;
            happyUntil = now + 30000;
            inviteAt = now + 90000;
        }
        internal string Describe(long now)
        {
            if (now < happyUntil) return "开心";
            if (now - lastTouch >= 240000) return "困了";
            if (now - lastTouch >= 60000) return "好奇";
            return "悠闲";
        }
        internal string Suggest(long now)
        {
            if (now < inviteAt) return null;
            if (now - lastTouch >= 240000)
            {
                inviteAt = now + 150000;
                return "nap";
            }
            inviteAt = now + 165000;
            return "invite";
        }
    }

    // All scenes share the pet's 100 x 108 DIP viewport.
    internal sealed partial class PetActivity : FrameworkElement
    {
        private const double FishingSeconds = 8.1, NapSeconds = 7.6;
        private const double StudySeconds = 6.8, TeaSeconds = 5.8;
        private const double BiteStart = 2.8, BiteEnd = 4.35;
        private double? caughtAt;
        internal bool HideBitePrompt { get; set; }
        private bool asleep;
        private string scene;
        private double releaseDirection;
        private double time;
        private ImageSource pose;
        private static readonly Brush Ink = Brushes.MidnightBlue;
        private static readonly Pen Ripple = new Pen(Brushes.LightSkyBlue, 1);
        private static readonly Pen Pole = new Pen(Brushes.SaddleBrown, 1.8);
        private static readonly Pen Line = new Pen(Brushes.SlateGray, .85);
        private static readonly Pen SleepInk = new Pen(Brushes.CornflowerBlue, 1.8);
        private static readonly Geometry SleepMark = Geometry.Parse("M 0,0 H 6 L 0,6 H 6");
        private static readonly Pen Edge = new Pen(Brushes.SteelBlue, 1.05);
        private static readonly Geometry FishTail = Geometry.Parse("M 4,0 L 9,-3.5 Q 8,0 9,3.5 Z");
        private static readonly Geometry Rod = Geometry.Parse("M 44,59 Q 28,43 9,39");
        private static readonly Geometry BiteMark = Geometry.Parse("M-2,-6 Q0,-7 2,-6 L1.25,1 H-1.25 Z");
        private static readonly Brush Scales = new LinearGradientBrush(Colors.LemonChiffon, Colors.Orange, 85);
        private static readonly Pen Amber = new Pen(Brushes.Chocolate, 1);
        private static readonly Geometry Star = Geometry.Parse(
            "M0,-1 Q.15,-.2 .85,0 Q.15,.2 0,1 Q-.15,.2 -.85,0 Q-.15,-.2 0,-1 Z");
        private static readonly Pen StarEdge = new Pen(Brushes.DarkOrange, .25) { LineJoin = PenLineJoin.Round };

        private static readonly Geometry Heart = Geometry.Parse("M 0,4 C -11,-2 -4,-9 0,-5 C 4,-9 11,-2 0,4 Z");

        private static readonly Pen Outline = new Pen(Brushes.MidnightBlue, .95);
        private static readonly Pen Fold = new Pen(Brushes.SlateBlue, .85);
        private static readonly Pen Gold = new Pen(Brushes.Goldenrod, .85);
        private static readonly Pen HandEdge = new Pen(Brushes.RosyBrown, .8);
        private static readonly Brush Porcelain = new LinearGradientBrush(Colors.LightSkyBlue, Colors.RoyalBlue, 55);
        private static readonly Brush Cuff = new LinearGradientBrush(Colors.White, Colors.LightSteelBlue, 80);
        private static readonly Geometry BodyClip = new RectangleGeometry(new Rect(0, 43, 100, 65));
        private static readonly Brush ShoulderFade = new LinearGradientBrush(Colors.Black, Colors.Transparent,
            new Point(0, 43), new Point(0, 51)) { MappingMode = BrushMappingMode.Absolute };
        private static readonly Geometry Cover = Geometry.Parse(
            "M29,55 Q40,52 50,56 Q60,52 71,55 L74,71 Q62,69 50,73 Q38,69 26,71 Z");
        private static readonly Geometry Paper = Geometry.Parse(
            "M30,54 Q40,52 50,56 Q60,52 70,54 L72,69 Q61,67 50,71 Q39,67 28,69 Z");
        private static readonly Geometry Bookmark = Geometry.Parse("M61,67 L65,67 66,75 63.5,73 62,75 Z");
        private static readonly Geometry BookLeft = new RectangleGeometry(new Rect(24, 51, 26, 25));
        private static readonly Geometry BookRight = new RectangleGeometry(new Rect(50, 51, 26, 25));
        private static readonly Geometry BookBack = Geometry.Parse("M50,56 Q60,52 71,55 L74,71 Q62,69 50,73 Z");
        private static readonly Geometry Pencil = Geometry.Parse("M0,0 L-1.65,-4 V-19 H1.65 V-4 Z");
        private static readonly Geometry Cup = Geometry.Parse("M-8,0 Q-8,14 -4,14 H4 Q8,14 8,0 Z");
        private static readonly Geometry Handle = Geometry.Parse("M7,3 C16,-1 14,10 6,10");
        private static readonly Pen HandleEdge = new Pen(Brushes.MidnightBlue, 3.7);
        private static readonly Pen HandleLight = new Pen(Brushes.LightBlue, 1.8);
        private static readonly Geometry Moon = Geometry.Parse("M-1,4 A3.6,3.6 0 1 0 3.5,8 Q-1,9 -1,4 Z");
        private static readonly Geometry Curl = Geometry.Parse("M0,0 C3,-4 -5,-5 -1,-10");
        private static readonly Pen VapourEdge = new Pen(Brushes.SlateBlue, 2.1);
        private static readonly Pen Vapour = new Pen(Brushes.AliceBlue, 1.35);

        internal static double Duration(string name)
        {
            switch (name)
            {
                case "nap": return NapSeconds;
                case "fishing": return FishingSeconds;
                case "study": return StudySeconds;
                case "stretch": return 5.6;
                case "groom": return 4.8;
                case "rain": return 6.4;
                case "catch": return 4.6;
                case "write": return 6.2;
                case "watchfish": return 6.4;
                case "tend": return 6.8;
                case "light": return 5.6;
                case "rugrest": return 7.2;
                case "tea": return TeaSeconds;
                case "pat": return 2.35;
                case "invite": return 3.3;
                case "settle": return .76;
                default: return 0;
            }
        }

        internal static bool CanCatch(double elapsedSeconds)
        {
            return elapsedSeconds >= BiteStart && elapsedSeconds <= BiteEnd;
        }

        internal bool TryCatch(double elapsedSeconds)
        {
            if (scene != "fishing" || caughtAt.HasValue || !CanCatch(elapsedSeconds)) return false;
            caughtAt = elapsedSeconds;
            InvalidateVisual();
            return true;
        }

        internal void SetFrame(string name, double seconds, Animation idle, double direction = 0)
        {
            if (name != "fishing" || seconds == 0) caughtAt = null;
            scene = name;
            releaseDirection = direction;
            asleep = name == "nap";
            time = seconds;
            // Hold the closed-eye sample of the original blink, then play the shallow wake-up in reverse.
            double ms = asleep ? 2230 + 290 * Ease((Math.Min(time, NapSeconds - time) - .25) / .95)
                : seconds * 1000;
            if (name == "pat") ms = 2200 + 320 * Ease((Math.Min(seconds, Duration(name) - seconds) - .18) / .43);
            if (name == "invite") ms = seconds * 1300;
            if (name == "study" || name == "write" || name == "rain" || name == "catch" || name == "groom" ||
                RoomVisits.IsVisit(name))
                ms = Math.Min(1, Math.Max(0, seconds / Duration(name))) * idle.Interval * (idle.Frames.Length - 1);
            if (name == "rugrest")
                ms = 2520 * Ease(seconds / 2.3) * Ease((Duration(name) - seconds) / 2.3);
            if (name == "stretch")
            {
                // A long blink over the top of the stretch, then a slower exhale.
                ms = 2520 * Ease(seconds / 1.8) * Ease((Duration(name) - seconds) / 2.1);
            }
            if (name == "tea")
            {
                // Close the eyes just as the rim reaches the lips, then open them on the way down.
                double progress = Math.Min(seconds, TeaSeconds - seconds);
                ms = 2350 * Ease(progress / 1.82) + 170 * Ease((progress - 1.82) / .27);
            }
            pose = idle.Frames[(int)(ms / idle.Interval) % idle.Frames.Length];
            InvalidateVisual();
        }

        private static double Ease(double v)
        {
            v = Math.Max(0, Math.Min(1, v));
            return v * v * (3 - 2 * v);
        }

        protected override void OnRender(DrawingContext dc)
        {
            if (pose == null) return;
            if (RoomVisits.IsVisit(scene)) { DrawVisit(dc); return; }
            if (scene == "study") { DrawStudy(dc); return; }
            if (scene == "stretch" || scene == "groom" || scene == "rain" || scene == "catch" || scene == "write")
            {
                DrawLife(dc);
                return;
            }
            if (scene == "tea") { DrawTea(dc); return; }
            if (scene == "pat" || scene == "invite" || scene == "settle")
            {
                double left = Duration(scene) - time;
                double amountIn = Ease(time / .46) * Ease(left / .56);
                double angle = 0, dip = 0;
                if (scene == "settle")
                {
                    double impulse = Math.Sin(14 * time) * Math.Exp(-5 * time) * Ease(left / .22);
                    angle = 7 * releaseDirection * impulse;
                    dip = 6 * impulse;
                }
                else if (scene == "pat")
                {
                    angle = -4 * amountIn;
                    dip = amountIn * (3 + 1.4 * Math.Sin(6 * time));
                }
                else angle = amountIn * (5 * Math.Cos(1.7 * time) - 1.5);
                dc.PushTransform(new RotateTransform(angle, 50, 103));
                dc.DrawImage(pose, new Rect(0, dip, 100, 108 - dip));
                dc.Pop();
                if (scene == "pat")
                {
                    dc.PushOpacity(amountIn);
                    dc.PushTransform(new TranslateTransform(17 + 2 * Math.Sin(4 * time), 30 - 10 * time));
                    dc.DrawGeometry(Brushes.HotPink, null, Heart);
                    dc.Pop(); dc.Pop();
                }
                return;
            }
            if (asleep)
            {
                double settle = Ease(time / 1.4) * Ease((NapSeconds - time) / 1.3);
                double breath = Math.Sin(time * 2.5);
                dc.PushTransform(new RotateTransform((4 + breath) * settle, 50, 100));
                dc.DrawImage(pose, new Rect(0, (3 + breath) * settle, 100, 108 - (3 + breath) * settle));
                dc.Pop();
                for (int i = 0; i < 2; i++)
                {
                    double phase = (time / 2.6 + i * .5) % 1;
                    dc.PushOpacity(settle * Math.Sin(phase * Math.PI));
                    dc.PushTransform(new TranslateTransform(17 - 10 * phase, 39 - 25 * phase));
                    dc.PushTransform(new ScaleTransform(.65 + phase * .6, .65 + phase * .6));
                    dc.DrawGeometry(null, SleepInk, SleepMark);
                    dc.Pop(); dc.Pop(); dc.Pop();
                }
                return;
            }
            // Only the rod choreography uses the original 6.8-second timeline.
            // Clicks and feedback share the caller's elapsed seconds.
            double sample = time * 6.8 / FishingSeconds;
            double amount = Ease(sample / .65) * Ease((6.8 - sample) / .72);
            double lift = Ease((sample - 3.65) / .55) * Ease((5.9 - sample) / .85);
            double tilt = -3.0 + 6 * lift;
            dc.PushTransform(new RotateTransform(tilt * amount, 50, 99));
            dc.DrawImage(pose, new Rect(0, 0, 100, 108));
            dc.PushOpacity(amount);
            DrawFishing(dc, sample, lift);
            dc.Pop();
            dc.Pop();
        }

        // The two layers overlap at the shoulders. Only the head turns, so the
        // original boots stay planted and the page doesn't move with the eyes.
        private void LookDown(DrawingContext dc, double angle, double drop)
        {
            Rect body = new Rect(0, 0, 100, 108);
            if (angle == 0 && drop == 0) { dc.DrawImage(pose, body); return; }
            dc.PushClip(BodyClip);
            dc.DrawImage(pose, body);
            dc.Pop();
            dc.PushOpacityMask(ShoulderFade);
            dc.PushTransform(new TranslateTransform(0, drop));
            dc.PushTransform(new RotateTransform(angle, 50, 46));
            dc.DrawImage(pose, body);
            dc.Pop(); dc.Pop(); dc.Pop();
        }

        private void DrawStudy(DrawingContext dc)
        {
            double show = Ease(time / .65) * Ease((StudySeconds - time) / .46);
            double close = Ease((time - 5.86) / .56);
            double first = Ease((time - 1.05) / 2.05), second = Ease((time - 3.93) / 1.65);
            double change = Ease((time - 3.1) / .83);
            double finish = Ease((time - 5.58) / .54);
            double raise = 1 - Ease((time - .54) / .51) + Math.Sin(Math.PI * change) + finish;
            double read = Ease((time - .38) / .75) * Ease((6.37 - time) / .84);
            LookDown(dc, read * (-3.8 + 2.5 * (first - change + second)), read * (2.3 - .85 * raise));
            if (show == 0) return;

            dc.PushOpacity(show);
            // The right hand follows the fore-edge all the way over the spine.
            double spread = Math.Cos(Math.PI * close);
            double arc = Math.Sin(Math.PI * close);
            Point hand = new Point(50 + 19.5 * spread, 61 - 5 * arc);
            Vector offset = new Vector(10 * close, 6 * (1 - show) + 2 * close);
            Arm(dc, 1, hand + offset + new Vector(2, 1), -155, false);
            dc.PushTransform(new TranslateTransform(offset.X, offset.Y));
            // One pass for the open book. Split the pages only during the fold.
            if (close>0) dc.PushClip(BookLeft);
            dc.DrawGeometry(Porcelain, Outline, Cover);
            dc.DrawGeometry(Brushes.Ivory, Fold, Paper);
            if (close>0) dc.Pop();
            Point a = Write(dc, 58, first);
            Point b = Write(dc, 63, second);
            if (Math.Abs(spread) > .01)
            {
                if (close>0) dc.PushTransform(new ScaleTransform(spread, 1, 50, 56));
                if (spread > 0)
                {
                    if (close>0)
                    {
                        dc.PushClip(BookRight);
                        dc.DrawGeometry(Porcelain, Outline, Cover);
                        dc.DrawGeometry(Brushes.Ivory, Fold, Paper);
                    }
                    dc.DrawGeometry(Brushes.LightCoral, null, Bookmark);
                    for (int i = 0; i < 3; ++i)
                    {
                        double y = 58 + 3.6 * i;
                        dc.DrawEllipse(Brushes.Coral, null, new Point(54, y + .4), .85, .85);
                        dc.DrawLine(Fold, new Point(56.5, y), new Point(i == 2 ? 62 : 65, y - .7));
                    }
                    if (close>0) dc.Pop();
                }
                else
                {
                    dc.DrawGeometry(Brushes.LightCoral, null, Bookmark);
                    dc.DrawGeometry(Porcelain, Outline, BookBack);
                    dc.DrawRoundedRectangle(null, Gold, new Rect(54, 57, 14, 11), 2, 2);
                    dc.PushTransform(new TranslateTransform(61, 56));
                    dc.DrawGeometry(Brushes.LemonChiffon, null, Moon);
                    dc.Pop();
                }
                if (close>0) dc.Pop();
            }
            dc.DrawLine(Fold, new Point(50, 56), new Point(50, 71));
            dc.DrawEllipse(Brushes.SeaShell, HandEdge, hand, 2.5, 3.1);

            // The tip follows the same curve as the ink. Lift clear of the page
            // on the return stroke and pause briefly to read the finished line.
            double x = a.X + (b.X - a.X) * change - 13 * finish - 7 * close;
            double yTip = a.Y + (b.Y - a.Y) * change - 4.5 * raise - 4 * finish;
            var tilt = new RotateTransform(-41 - 12 * raise - 5 * Math.Sin(22 * (first + second)));
            Point wrist = tilt.Transform(new Point(-3.7, -7));
            dc.Pop();
            Arm(dc, -1, new Point(x + wrist.X, yTip + wrist.Y) + offset, -158, false);
            dc.PushTransform(new TranslateTransform(offset.X, offset.Y));
            dc.PushTransform(new TranslateTransform(x, yTip));
            dc.PushTransform(tilt);
            dc.DrawGeometry(Brushes.Wheat, Outline, Pencil);
            dc.DrawRectangle(Brushes.Orange, null, new Rect(-1.15, -16, 2.3, 12));
            dc.DrawRectangle(Brushes.LightCoral, null, new Rect(-1.15, -18.5, 2.3, 2.6));
            dc.DrawEllipse(Brushes.SeaShell, HandEdge, new Point(-1.2, -7), 2.3, 2.8);
            dc.Pop(); dc.Pop(); dc.Pop(); dc.Pop();
        }

        private static Point Write(DrawingContext dc, double y, double length)
        {
            var p = new Point(34, y);
            for (int i = 0; i < length * 12; ++i)
            {
                var end = new Point(35 + i, y + .14 * (i + 1) + .85 * Math.Sin(2.55 * (i + 1)));
                Point next = p + (end - p) * Math.Min(1, length * 12 - i);
                dc.DrawLine(Fold, p, next);
                p = next;
            }
            return p;
        }

        private void DrawTea(DrawingContext dc)
        {
            double show = Ease(time / .6) * Ease((TeaSeconds - time) / .65);
            double lift = Ease((time - 1.04) / 1.06) * Ease((4.84 - time) / 1.05);
            double sip = Ease((time - 2.04) / .56) * Ease((3.85 - time) / .61);
            double breathe = Math.Sin((time - 2) * 4.2);
            LookDown(dc, -2.2 * lift + 4 * sip, 1.2 * lift - sip);
            if (show == 0) return;

            dc.PushOpacity(show);
            // The original idle sprite clasps a pendant. The folded sleeves
            // cover those fingers as the hands lift away from the chest.
            dc.DrawEllipse(Ink, null, new Point(49.5, 56), 8, 4.2);
            dc.PushTransform(new TranslateTransform(49.5 - .65 * lift,
                51.5 + 4 * (1 - show) - 9.45 * lift - sip + .38 * breathe));
            for (int i = 0; i < 2; ++i)
            {
                double phase = (time / 1.67 + .5 * i) % 1;
                dc.PushOpacity((1 - lift) * Math.Sin(phase * Math.PI));
                dc.PushTransform(new TranslateTransform(-5 - phase * (12 + 5 * i), 1 - phase * 9));
                dc.DrawGeometry(null, VapourEdge, Curl);
                dc.DrawGeometry(null, Vapour, Curl);
                dc.Pop(); dc.Pop();
            }
            dc.PushTransform(new RotateTransform(4.5 * sip));
            dc.DrawGeometry(null, HandleEdge, Handle);
            dc.DrawGeometry(null, HandleLight, Handle);
            dc.DrawGeometry(Porcelain, Outline, Cup);
            dc.DrawEllipse(Brushes.Cornsilk, Gold, new Point(), 8, 2.1 - 1.2 * sip);
            dc.DrawEllipse(Brushes.Chocolate, null, new Point(0, .3), 6.7, 1.45 - sip);
            dc.DrawGeometry(Brushes.LemonChiffon, null, Moon);
            dc.DrawEllipse(Brushes.White, null, new Point(2.1, 5.2), 1, 1);
            for (int side = -1; side <= 1; side += 2)
            {
                dc.DrawEllipse(Cuff, Outline, new Point(side * 10, 8 + 4 * lift), 3.7, 4.4 + 2 * lift);
                dc.DrawEllipse(Brushes.SeaShell, HandEdge, new Point(side * 7.6, 7.2), 2.5, 3);
            }
            dc.Pop(); dc.Pop(); dc.Pop();
        }

        private void DrawFishing(DrawingContext dc, double sample, double lift)
        {
            double nibble = Math.Max(0, 1 - Math.Abs(sample - 2.98) / .65);
            double dip = nibble * 4 * (1 - Math.Cos((sample - 2.33) * 11));
            var rotate = new RotateTransform(29 * lift, 44, 59);
            Point tip = rotate.Transform(new Point(9, 39));
            Point floatAt = new Point(10 + 3 * lift + Math.Sin(sample * 2) * 1.4, 84 + dip - 27 * lift);
            dc.DrawEllipse(null, Ripple, new Point(12, 88), 6 + nibble * 3, 1.6);
            dc.PushTransform(rotate);
            dc.DrawGeometry(null, Pole, Rod);
            dc.Pop();
            dc.DrawLine(Line, tip, floatAt);
            dc.DrawEllipse(Brushes.Coral, null, floatAt, 2, 3);
            dc.DrawEllipse(Brushes.WhiteSmoke, null, new Point(floatAt.X, floatAt.Y + 1), 1.8, 1.4);
            double age = caughtAt.HasValue ? time - caughtAt.Value : 0;
            double glow = Ease(age / .2);
            if (!HideBitePrompt && CanCatch(time) && glow < 1)
            {
                double hint = Ease((time - BiteStart) / .13) * Ease((BiteEnd - time) / .13);
                dc.PushOpacity(hint * (1 - glow));
                dc.PushTransform(new TranslateTransform(floatAt.X + 5, 71 + dip * .3 + 1.3 * Math.Cos(10 * time)));
                dc.PushTransform(new RotateTransform(10));
                dc.DrawGeometry(Brushes.Gold, Outline, BiteMark);
                dc.DrawEllipse(Brushes.Gold, Outline, new Point(0, 4.3), 1.65, 1.65);
                dc.Pop(); dc.Pop(); dc.Pop();
            }
            if (glow > 0)
            {
                dc.PushOpacity(glow);
                dc.DrawEllipse(Brushes.Gold, Amber, floatAt, 2, 3);
                dc.DrawEllipse(Brushes.Ivory, null, new Point(floatAt.X, floatAt.Y + 1), 1.7, 1.25);
                if (age < 1) DrawStars(dc, new Point(10, 85), age);
                dc.Pop();
            }
            if (lift <= .025) return;
            dc.PushOpacity(Ease(lift * 4));
            dc.PushTransform(new TranslateTransform(floatAt.X + 2, floatAt.Y + 8));
            dc.PushTransform(new RotateTransform(-53 + 20 * Math.Sin(sample * 12)));
            if (glow < 1)
            {
                dc.DrawGeometry(Brushes.DeepSkyBlue, Edge, FishTail);
                dc.DrawEllipse(Brushes.LightSkyBlue, Edge, new Point(), 5.8, 3.2);
            }
            if (glow > 0)
            {
                dc.PushOpacity(glow);
                dc.DrawGeometry(Brushes.Orange, Amber, FishTail);
                dc.DrawEllipse(Scales, Amber, new Point(), 5.8, 3.2);
                dc.DrawEllipse(Brushes.White, null, new Point(1, -1.3), 1.65, .65);
                dc.DrawEllipse(Brushes.Coral, null, new Point(-2.4, 1.2), 1.1, .65);
                dc.Pop();
            }
            dc.DrawEllipse(Ink, null, new Point(-3, -.6), .8, .8);
            dc.Pop(); dc.Pop();
            if (glow > 0) DrawStars(dc, new Point(floatAt.X + 2, floatAt.Y + 11), (sample - 3.65) / 1.7);
            dc.Pop();
        }

        private static void DrawStars(DrawingContext dc, Point origin, double progress)
        {
            for (int i = -1; i <= 1; ++i)
            {
                double phase = (progress - (i + 1) * .1) / .8;
                if (phase <= 0 || phase >= 1) continue;
                double size = (i == 0 ? 3.6 : 2.9) * Math.Sin(Math.PI * phase);
                // Keep the leftmost particle inside the tilted stage.
                double x = Math.Max(4.5, origin.X + .7 + i * (6 + phase * 5));
                double y = origin.Y - (i == 0 ? 12 : 0) - 13 * phase;
                dc.PushTransform(new TranslateTransform(x, y));
                dc.PushTransform(new ScaleTransform(size, size));
                dc.DrawGeometry(Brushes.LemonChiffon, StarEdge, Star);
                dc.Pop(); dc.Pop();
            }
        }

    }
}
