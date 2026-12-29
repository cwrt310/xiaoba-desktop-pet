using System;
using System.Windows;
using System.Windows.Media;

namespace XiaobaDesktop
{
    // Uses the room's own clock and pauses with it. Only the window changes.
    internal sealed class RoomWeather : FrameworkElement
    {
        private static readonly Brush Foam = Ink("91FFFFED"), Shadow = Ink("65414175"),
            Sail = Ink("68FFF6CB"), Jib = Ink("63FF8A7B");
        private static readonly Drawing Boat = MakeBoat();
        private static readonly DrawingImage Spark = Shape(Ink("FFFFE0"),
            "M0,-1 Q.09,-.09 .81,0 Q.09,.09 0,1 Q-.09,.09 -.81,0 Q-.09,-.09 0,-1Z");
        private static readonly DrawingImage Wisp = Shape(Ink("83FFFDEB"),
            "M0,7 Q4,5 9,5 Q12,1 16,3 C20,-2 26,0 28,5 Q35,4 39,7 Q27,8 0,7Z M12,10 L30,9 36,10Z");
        private static readonly DrawingImage Gull = Shape(Ink("99636492"),
            "M0,1 Q3,-.6 6,2.1 Q8,-.6 12,1 Q8,1 6,4 Q4,1 0,1Z");
        private static readonly DrawingImage Trail = Shape(
            new LinearGradientBrush(Colors.White, Color.FromArgb(0, 71, 203, 255), 0),
            "M0,11 L22,0 1,12Z");
        private readonly RectangleGeometry sky = new RectangleGeometry(new Rect(249, 17, 88, 48));
        private static readonly Geometry Panes = RainClip(false, false);
        private static readonly Geometry Flags = RainClip(true, false);
        private static readonly Geometry Crane = RainClip(true, true);
        private static readonly Pen Mist = RainPen("74C3F1FF", .8), Raindrop = RainPen("CAEFFBFF", 1.05);
        private int period, level;
        private double time;
        internal bool Rainy { get; set; }

        internal RoomWeather()
        {
            Width = 600;
            Height = 300;
            IsHitTestVisible = false;
        }

        internal void Configure(int period, int level)
        {
            this.period = period;
            this.level = level;
            InvalidateVisual();
        }

        internal void Advance(double dt)
        {
            if (!(dt > 0) || double.IsInfinity(dt)) return;
            time += dt;
            InvalidateVisual();
        }

        private static Brush Ink(string hex)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#" + hex));
            brush.Freeze();
            return brush;
        }

        private static DrawingImage Shape(Brush brush, string path)
        {
            var image = new DrawingImage(new GeometryDrawing(brush, null, Geometry.Parse(path)));
            image.Freeze();
            return image;
        }

        private static Pen RainPen(string color, double width)
        {
            var pen = new Pen(Ink(color), width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            pen.Freeze();
            return pen;
        }

        // Rain sits behind the mullions, cup, curtains and optional decorations.
        // Build these clips once, outside the room's animation loop.
        private static Geometry RainClip(bool flags, bool crane)
        {
            Geometry area = Geometry.Parse("M232,17 H241 V115 H200 V90 Q224,60 232,17Z " +
                "M248,17 H337 V158 H248Z M344,17 H352 Q361,60 384,90 V158 H344Z");
            if (flags) area = new CombinedGeometry(GeometryCombineMode.Intersect, area,
                new RectangleGeometry(new Rect(190, 40, 205, 118)));
            if (crane) area = new CombinedGeometry(GeometryCombineMode.Exclude, area,
                Geometry.Parse("M330,69 L343,60 352,38 H363 L367,66 384,61 369,90 382,101 " +
                    "366,99 363,118 H353 V94 H338Z"));
            area.Freeze();
            return area;
        }

        private static Drawing MakeBoat()
        {
            // Local origin at the waterline below the mast.
            var group = new DrawingGroup();
            using (var d = group.Open())
            {
                d.DrawGeometry(Ink("583460"), null, Geometry.Parse("M-10,-3 H9 L5,0 H-6Z"));
                d.DrawLine(new Pen(Ink("9E595C"), .9), new Point(0,-19), new Point(0,-3));
                d.DrawGeometry(Ink("FFF8DD"), null, Geometry.Parse("M-1,-18 V-4 H-9Z"));
                d.DrawGeometry(Ink("FF9078"), null, Geometry.Parse("M1,-15 L7,-5 H1Z M0,-19 L-5,-18 0,-16Z"));
                d.DrawGeometry(Ink("FFBB89"), null, Geometry.Parse("M-9,-3 H8 L7,-2 H-8Z"));
            }
            group.Freeze();
            return group;
        }

        protected override void OnRender(DrawingContext d)
        {
            if (Rainy)
            {
                Sailing(d);
                Drizzle(d);
                return;
            }
            if (period == 3) Night(d);
            else Day(d);

            double sun = period == 0 ? 265 : 310;
            for (int i = 0; i < 8; i++)
            {
                double phase = i * 2.4 + time * 1.7;
                double x = sun + Math.Cos(i * 3.9) * (4 + i) + 1.8 * Math.Sin(phase);
                d.DrawEllipse(Foam, null, new Point(x, 117 + i * 4.6), 3 + 2.6 * Math.Cos(phase), .45);
            }
            Glint(d, sun + 6, 130, 3.8, time * 2.2);
            Glint(d, sun - 3, 141, 3.1, 2 + time * 1.7);
            Glint(d, 358, 136, 2.8, 4 + time * 1.9);
            Sailing(d);
        }

        private void Drizzle(DrawingContext d)
        {
            d.PushClip(level == 0 ? Panes : level >= 3 ? Crane : Flags);
            for (int i = 0; i < 68; i++)
            {
                double y = (time * (56 + i * 29 % 59) + i * 101) % 168;
                double x = 207 + i * 73 % 198 - .18 * y;
                double length = 4 + i * 13 % 8;
                d.DrawLine(i % 3 == 0 ? Raindrop : Mist, new Point(x, y), new Point(x - .18 * length, y + length));
            }
            for (int i = 0; i < 9; i++)
            {
                double t = (time * .82 + i * .41) % 1;
                double r = 1 + 6 * t;
                d.PushOpacity((1 - t) * .9);
                d.DrawEllipse(null, Raindrop, new Point(252 + i * 53 % 127, 120 + i * 13 % 36), r, r * .29);
                d.Pop();
            }
            d.Pop();
        }

        private void Day(DrawingContext d)
        {
            // Wisps and the pair of gulls cross behind the central window bars.
            d.PushClip(sky);
            double y = level == 0 ? 24 : 37; // stay below the pennants
            double x = 212 + (76 + time * 1.6) % 126;
            d.DrawImage(Wisp, new Rect(x, y, 35, 8));
            d.DrawImage(Wisp, new Rect(225 + (8 + time * .9) % 113, y + 8, 22, 4));
            double flight = 222 + (36 + time * 4.1) % 116;
            d.DrawImage(Gull, new Rect(flight, 53 + 1.8 * Math.Sin(time), 11, 4));
            d.DrawImage(Gull, new Rect(flight + 15, 47 + 1.2 * Math.Sin(time + 1), 8, 3));
            d.Pop();
        }

        private void Night(DrawingContext d)
        {
            Glint(d, 318, 46, 3.9, time * 1.6);
            Glint(d, 274, 57, 4.1, 1 + time * 2.1);
            Glint(d, 234, 41, 2.5, 2 + time * 1.2);
            Glint(d, 351, 42, 3.3, 3 + time * 1.4);
            Glint(d, 257, 46, 2.6, 5 + time * 1.5);

            // A brief shooting star, low enough to clear the hanging lights.
            double p = (time + 18) % 24 / 1.6;
            if (p >= 1) return;
            double x = 282 - 28 * p, y = 47 + 14 * p;
            d.PushOpacity(Math.Sin(p * Math.PI));
            d.DrawImage(Trail, new Rect(x, y - 10, 20, 10.5));
            d.DrawImage(Spark, new Rect(x - 2, y - 2.5, 4, 5));
            d.Pop();
        }

        private static void Glint(DrawingContext d, double x, double y, double size, double phase)
        {
            double r = size * (.69 + .31 * Math.Sin(phase));
            d.DrawImage(Spark, new Rect(x - .8*r, y - r, 1.6*r, 2*r));
        }

        private void Sailing(DrawingContext d)
        {
            double x = 283 + 17 * Math.Sin(time * .16 - .8);
            double y = 129 + .64 * Math.Sin(time * 2.2) + .3 * Math.Sin(time * 1.4);
            // The two sails break into separately drifting strips on the water.
            d.DrawEllipse(Shadow, null, new Point(x, y + 1), 9, 1.1);
            for (int i = 0; i < 6; i++)
            {
                double shift = Math.Sin(i * 1.55 + time * 2.1) * (1 + i * .25);
                double w = 3.6 - .53 * i, row = y + 3 + 2.1 * i;
                d.DrawEllipse(Sail, null, new Point(x - w + shift, row), w, .65);
                if (i < 4) d.DrawEllipse(Jib, null, new Point(x + w + shift, row), w * .74, .6);
            }
            d.DrawEllipse(Foam, null, new Point(x - 8, y + .25), 4 + Math.Sin(time * 2), .55);
            d.DrawEllipse(Foam, null, new Point(x + 7, y + .25), 3, .5);
            var m = Matrix.Identity;
            m.Rotate(2.4 * Math.Sin(time * 2.2 + 1.1));
            m.Translate(x, y);
            d.PushTransform(new MatrixTransform(m));
            d.DrawDrawing(Boat);
            d.Pop();
        }
    }
}
