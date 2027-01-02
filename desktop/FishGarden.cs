using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace XiaobaDesktop
{
    // Clocked by the host only while visible. Motion and scenery share lake coordinates.
    internal sealed class FishGarden : FrameworkElement
    {
        private const double W = 560, H = 245;
        private static readonly Lazy<ImageSource> Backdrop = new Lazy<ImageSource>(Reef.Paint);
        private static readonly Lazy<DrawingImage> Star = new Lazy<DrawingImage>(Reef.Starfish);
        private static readonly Lazy<DrawingImage> Pearl = new Lazy<DrawingImage>(Reef.Shell);
        private static readonly double[] Sizes = { 68, 61, 73, 55, 76, 69 };
        private static readonly Point[] Places = {
            new Point(109, 77), new Point(356, 145), new Point(443, 68),
            new Point(244, 166), new Point(130, 152), new Point(270, 58) };
        private static readonly Brush Air = Ink("24CEFFFF"), Glint = Ink("D8F6FFFF");
        private static readonly Pen Rim = Stroke("8AB1F7FF", .85);
        private static readonly Brush Light = Ink("FFEE91"), Crumb = Ink("FFA63B");
        private static readonly Pen Crust = Stroke("CEBB6523", .95);
        private static readonly Brush Shine = Glow("B6FFF9B8");
        private static readonly Brush Shadow = Glow("4F102A67");
        private static readonly Brush Glitter = Glow("7DD9FFF9");
        private static readonly Geometry Spark = Geometry.Parse("M0 -1 Q.08 -.06 .85 0 Q.07 .06 0 1 Q-.07 .06 -.85 0 Q-.08 -.06 0 -1Z");

        private sealed class Swimmer
        {
            internal int Id;
            internal double X, Y, Vx, Vy, Depth, Speed, Heading, Turn;
            internal DrawingImage Picture;
        }

        private readonly Swimmer[] fish = new Swimmer[6];
        private int count, collection;
        private bool hasStar, hasPearl;
        private double clock, foodAge = 10, foodLife, approach;
        private Point drop;
        private Swimmer hungry;
        private MatrixTransform scale;
        private Geometry bounds;
        private Size layout;
        private double aspect = 1;

        internal Point WatchTarget
        {
            get
            {
                if (count == 0) return new Point(.5, .5);
                var subject = hungry ?? fish[0];
                return new Point(subject.X / W, subject.Y / H);
            }
        }

        public FishGarden()
        {
            Cursor = Cursors.Hand;
            RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
        }

        internal void SetFish(int[] species)
        {
            int mask = 0;
            if (species != null)
                foreach (int id in species)
                    if (id >= 0 && id < fish.Length) mask |= 1 << id;
            if (collection == mask) return;
            collection = mask;
            hungry = null;
            foodLife = 0;
            count = 0;
            for (int id = 0; id < fish.Length; id++)
            {
                if ((mask & (1 << id)) == 0) continue;
                fish[count++] = new Swimmer { Id = id, Picture = LakeFish.Image(id) };
            }
            for (int i = 0; i < count; i++)
            {
                var f = fish[i];
                var p = count <= 3 ? new Point(W * (i + 1) / (count + 1), i % 2 == 0 ? 98 : 141) : Places[i];
                f.X = p.X;
                f.Depth = f.Y = p.Y;
                f.Heading = f.Turn = p.X < W / 2 ? 1 : -1;
                f.Speed = 15 + f.Id * 7 % 11;
                f.Vx = f.Heading * f.Speed;
            }
            InvalidateVisual();
        }

        internal void SetRewards(bool party, bool focus)
        {
            if (hasStar == party && hasPearl == focus) return;
            hasStar = party;
            hasPearl = focus;
            InvalidateVisual();
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonDown(e);
            Feed(e.GetPosition(this));
            e.Handled = true;
        }

        protected override void OnTouchDown(TouchEventArgs e)
        {
            base.OnTouchDown(e);
            Feed(e.GetTouchPoint(this).Position);
            e.Handled = true;
        }

        private static double Clamp(double v, double lo, double hi)
        {
            return Math.Max(lo, Math.Min(hi, v));
        }

        internal void Feed(Point p)
        {
            if (ActualWidth <= 0 || ActualHeight <= 0) return;
            drop = new Point(p.X * W / ActualWidth, p.Y * H / ActualHeight);
            foodAge = 0;
            foodLife = count == 0 ? .72 : 6;
            // One visitor per pinch keeps the group from piling up on the same spot.
            double best = double.MaxValue;
            for (int i = 0; i < count; i++)
            {
                var f = fish[i];
                double dx = drop.X - f.X;
                double distance = Math.Abs(dx) + 1.2 * Math.Abs(drop.Y - f.Y);
                if (dx * f.Heading < 0) distance += 24;
                if (distance >= best) continue;
                best = distance;
                hungry = f;
                approach = drop.X < 102 ? -1 : drop.X > W - 102 || dx >= 0 ? 1 : -1;
            }
            InvalidateVisual();
        }

        private Point Food()
        {
            double t = foodAge;
            double rise = 1 - Math.Exp(-4 * t);
            double bottom = drop.X < 165 || drop.X > 395 ? 143 : 160;
            return new Point(Clamp(drop.X, 24, W - 24) + Math.Sin(2 * t) * 3,
                drop.Y + (Clamp(drop.Y, 36, bottom) - drop.Y) * rise + 3 * t);
        }

        internal void Advance(double dt)
        {
            if (!(dt > 0)) return;
            dt = Math.Min(.1, dt);
            clock += dt;
            foodAge += dt;
            foodLife -= dt;
            if (foodLife <= 0) hungry = null;
            var food = hungry == null ? new Point() : Food();
            for (int i = 0; i < count; i++)
            {
                var f = fish[i];
                double phase = 2.4 * f.Id + clock;
                double edge = f.Y > 130 ? 94 : 63;
                if (f.X < edge && f.Heading < 0 || f.X > W - edge && f.Heading > 0)
                    f.Heading = -f.Heading;
                double vx = f.Heading * f.Speed * (1 + .21 * Math.Cos(1.3 * phase));
                double vy = .86 * (f.Depth + 17 * Math.Sin(phase * .7) + 14 * Math.Sin(.27 * phase) - f.Y);
                if (f == hungry)
                {
                    f.Heading = approach;
                    double dx = food.X - f.X - approach * Sizes[f.Id] * .39;
                    double dy = food.Y - f.Y - 3;
                    double rate = Math.Min(3, 106 / Math.Max(1, Math.Sqrt(dx * dx + dy * dy)));
                    vx = rate * dx;
                    vy = rate * dy;
                    if (dx * dx + dy * dy < 72) foodLife = Math.Min(foodLife, .55);
                }
                // Pass an approaching neighbour above or below before the noses meet.
                for (int j = 0; j < count; j++)
                {
                    if (j == i || hungry == f) continue;
                    var g = fish[j];
                    double x = g.X - f.X + .58 * (g.Vx - f.Vx);
                    double y = f.Y - g.Y;
                    if (Math.Abs(x) < 100 && Math.Abs(y) < 64)
                        vy += (y > 0 ? 1 : -1) * (64 - Math.Abs(y)) * (1 - Math.Abs(x) / 100) * 2.5;
                }
                f.Vx += (vx - f.Vx) * dt * 5;
                f.Vy += (Clamp(vy, -76, 76) - f.Vy) * dt * 5;
                Move(f, dt * f.Vx, dt * f.Vy);
                f.Turn += Clamp(f.Heading - f.Turn, -dt * 5, dt * 5);
            }
            Separate();
            InvalidateVisual();
        }

        private static void Move(Swimmer f, double dx, double dy)
        {
            f.X = Clamp(f.X + dx, 45, W - 45);
            double bottom = Clamp(Math.Min(f.X, W - f.X) * .6 + 71, 153, 183);
            f.Y = Clamp(f.Y + dy, 36, bottom);
        }

        // Keep an oval of free water around each body, even on a fast detour for food.
        private void Separate()
        {
            double ratio = .74 * Math.Min(aspect, 1.12);
            for (int pass = 0; pass < 3; pass++)
            for (int i = 0; i < count; i++)
            for (int j = 0; j < i; j++)
            {
                var a = fish[i];
                var b = fish[j];
                double x = a.X - b.X, y = (a.Y - b.Y) / ratio;
                double gap = (Sizes[a.Id] + Sizes[b.Id]) * .55;
                if (x * x + y * y >= gap * gap) continue;
                double push = gap / Math.Max(.01, Math.Sqrt(x * x + y * y)) - 1;
                double part = a == hungry ? .1 : b == hungry ? .9 : .5;
                Move(a, x * push * part, y * ratio * push * part);
                Move(b, -x * push * (1 - part), -y * ratio * push * (1 - part));
            }
        }

        protected override void OnRender(DrawingContext d)
        {
            if (ActualWidth <= 0 || ActualHeight <= 0) return;
            if (layout != RenderSize)
            {
                layout = RenderSize;
                aspect = (ActualWidth / W) / (ActualHeight / H);
                scale = new MatrixTransform(ActualWidth / W, 0, 0, ActualHeight / H, 0, 0);
                bounds = new RectangleGeometry(new Rect(RenderSize), 14, 14);
            }
            d.PushClip(bounds);
            d.PushTransform(scale);
            d.DrawImage(Backdrop.Value, new Rect(0, 0, W, H));
            if (hasStar)
            {
                d.DrawImage(Star.Value, new Rect(88, 187, 48, 43));
                Twinkle(d, 125, 196, 1.8);
            }
            if (hasPearl)
            {
                d.DrawEllipse(Shine, null, new Point(428, 209), 36 + 4 * Math.Sin(clock * 2), 29);
                d.DrawImage(Pearl.Value, new Rect(400, 183, 56, 47));
                Twinkle(d, 436, 193, .04);
            }
            for (int i = 0; i < 24; i++)
            {
                double x = 33 + (i * 137) % 492 + Math.Sin(.73 * clock + 3 * i) * 7;
                double y = 15 + (i * 59) % 185 + Math.Cos(.48 * clock + 7 * i) * 5;
                double r = .96 + .56 * Math.Sin(1.5 * clock + i);
                if (i % 3 == 0) d.DrawEllipse(Glitter, null, new Point(x, y), r * 5, r * 5);
                d.DrawEllipse(Glint, null, new Point(x, y), r, r);
            }
            for (int i = 0; i < 21; i++)
            {
                double age = (clock * (.083 + .009 * (i % 5)) + i * .618) % 1;
                double x = (i % 3 == 0 ? 69 : i % 3 == 1 ? 476 : 322) + (i * 37) % 24
                    + 8 * Math.Sin(clock * 1.5 + i) * age;
                double r = (1.3 + i % 4) * Math.Min(1, 10 * Math.Min(age, 1 - age));
                Bubble(d, x, 207 - age * 207, r);
            }
            for (int i = 0; i < 7; i++)
                Twinkle(d, 66 + i * 73, 9 + i * 17 % 23, 2.84 * i);
            for (int i = 0; i < count; i++) Swim(d, fish[i]);
            if (foodLife > 0) DrawFood(d);
            d.Pop();
            d.Pop();
        }

        private void Twinkle(DrawingContext d, double x, double y, double phase)
        {
            double r = 4.8 * Math.Cos(1.91 * clock + phase);
            if (r < .4) return;
            d.DrawEllipse(Shine, null, new Point(x, y), 2.8 * r, 2.8 * r);
            d.PushTransform(new MatrixTransform(r, 0, 0, r, x, y));
            d.DrawGeometry(Brushes.White, null, Spark);
            d.Pop();
        }

        private static void Bubble(DrawingContext d, double x, double y, double r)
        {
            d.DrawEllipse(Air, Rim, new Point(x, y), r, r);
            d.DrawEllipse(Glint, null, new Point(x - .34 * r, y - .44 * r), r * .24, r * .21);
        }

        private void Swim(DrawingContext d, Swimmer f)
        {
            double beat = 5 * clock + 3 * f.Id;
            double width = Sizes[f.Id] / Math.Max(1, aspect * .89);
            double height = width * .72 * aspect;
            double sway = .025 * Math.Sin(beat);
            double angle = Clamp(f.Vy * .006, -.31, .31) + sway;
            double turn = (f.Turn < 0 ? 1 : -1) * (.55 + .45 * Math.Abs(f.Turn));
            double y = f.Y + 2.4 * Math.Cos(beat * .55);
            d.DrawEllipse(Shadow, null, new Point(f.X, y + 8), width * .66, height * .67);
            d.PushTransform(new MatrixTransform(turn * (1 + sway), -angle, angle * turn, 1, f.X, y));
            d.DrawImage(f.Picture, new Rect(-width * .5, -height * .5, width, height));
            d.Pop();
        }

        private void DrawFood(DrawingContext d)
        {
            if (foodAge < .72)
            {
                d.PushOpacity(1 - foodAge / .72);
                d.DrawEllipse(null, Rim, drop, 6 + 52 * foodAge, 2 + 23 * foodAge);
                d.Pop();
            }
            if (count == 0) return;
            Point center = Food();
            double spread = (1 - Math.Exp(-foodAge * 5)) * Math.Min(1, foodLife * 2);
            if (foodLife < .55)
            {
                double t = 1 - foodLife / .55;
                Bubble(d, center.X + 8 * t, center.Y - 25 * t, 3.4 * Math.Sin(Math.PI * t));
                Bubble(d, center.X - 5 * t, center.Y - 18 * t, 2.3 * Math.Sin(Math.PI * t));
            }
            d.PushOpacity(Math.Min(1, foodLife * 2.2));
            for (int i = 0; i < 8; i++)
            {
                double x = center.X + (4 * i - 14) * spread;
                double y = center.Y + Math.Sin(3 * i + foodAge * 2) * 4 + i % 3 * 4;
                d.DrawEllipse(i % 2 == 0 ? Crumb : Light, Crust, new Point(x, y), 2.3, 1.9);
            }
            d.Pop();
        }

        private static Color Tint(string color) { return (Color)ColorConverter.ConvertFromString("#" + color); }
        private static Brush Ink(string color) { var b = new SolidColorBrush(Tint(color)); b.Freeze(); return b; }
        private static Pen Stroke(string color, double width) { var p = new Pen(Ink(color), width); p.Freeze(); return p; }
        private static Brush Glow(string color)
        {
            var tint = Tint(color);
            var b = new RadialGradientBrush(tint, Color.FromArgb(0, tint.R, tint.G, tint.B));
            b.Freeze();
            return b;
        }

        // The reef is painted at 2x once. The two unlockable ornaments remain separate.
        private sealed class Reef
        {
            private readonly DrawingContext d;
            private readonly Random noise = new Random(708);
            private Reef(DrawingContext context) { d = context; }

            internal static ImageSource Paint()
            {
                var visual = new DrawingVisual();
                using (var c = visual.RenderOpen())
                {
                    var reef = new Reef(c);
                    reef.Water();
                    reef.Sand();
                    reef.Shores();
                }
                var image = new RenderTargetBitmap((int)W * 2, (int)H * 2, 192, 192, PixelFormats.Pbgra32);
                image.Render(visual);
                image.Freeze();
                return image;
            }

            private static Brush Bands(params string[] colors)
            {
                var b = new LinearGradientBrush { EndPoint = new Point(0, 1) };
                for (int i = 0; i < colors.Length; i++)
                    b.GradientStops.Add(new GradientStop(Tint(colors[i]), (double)i / (colors.Length - 1)));
                return b;
            }

            private void Shape(Brush fill, string path)
            {
                d.DrawGeometry(fill, null, Geometry.Parse(path));
            }

            private void Line(Brush ink, double width, string path)
            {
                var p = new Pen(ink, width) { StartLineCap = PenLineCap.Round,
                    EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
                d.DrawGeometry(null, p, Geometry.Parse(path));
            }

            private void Oval(Brush ink, double x, double y, double a, double b)
            {
                d.DrawEllipse(ink, null, new Point(x, y), a, b);
            }

            private void Place(double x, double y, double sx, double sy)
            {
                d.PushTransform(new MatrixTransform(sx, 0, 0, sy, x, y));
            }

            private void Water()
            {
                d.DrawRectangle(Bands("249DCA", "247BB7", "1F5B9F", "20387D", "182450"),
                    null, new Rect(0, 0, W, H));
                Oval(Glow("ED18CDBC"), 237, 59, 342, 204);
                Oval(Glow("EE8AF3D8"), 325, 0, 294, 178);
                Oval(Glow("99FFFFDB"), 315, -3, 130, 59);
                Oval(Glow("633F59B9"), 564, 128, 255, 162);
                // Diffuse shafts and the sharper slivers between the wavelets.
                Shape(Bands("36F9FFEA", "12C4FFF9", "00AAEBFF"),
                    "F1 M115 0 L168 0 44 226 -80 226 Z M220 0 H279 L218 228 62 228 Z " +
                    "M305 0 H367 L410 220 264 220 Z M418 0 H471 L619 213 542 213 Z");
                Shape(Bands("4AFFFDD3", "1AECFFC9", "00CEFDF5"),
                    "M199 0 H218 L73 216 45 216 Z M272 0 H289 L223 216 157 216 Z " +
                    "M311 0 H334 L320 224 262 224 Z M370 0 H401 L479 224 426 224 Z");
                Shape(Bands("4AF9FFEC", "00B4FAF7"),
                    "M103 0 H108 L7 129 0 129 Z M195 0 H201 L85 175 66 175 Z " +
                    "M247 0 H255 L136 232 122 232 Z M300 0 H304 L252 200 242 200 Z " +
                    "M346 0 H352 L373 161 357 161 Z M407 0 H417 L515 177 499 177 Z " +
                    "M488 0 H497 L586 96 571 96 Z");
                Oval(Glow("651E267E"), -6, 81, 168, 159);
                Oval(Glow("771E297D"), 575, 98, 170, 163);
                Shape(Bands("6599FDE5", "0099FDE5"), "M0 0 H560 V67 H0Z");
                Line(Ink("80D4FFF4"), 1.25, "M-14 9 Q47 13 77 7 T184 10 Q229 18 307 6 T470 7 Q513 10 576 5 " +
                    "M82 18 Q123 22 153 14 M245 15 Q312 20 376 13 T474 17");
                // Broken fan-shaped ripples of light at the surface.
                for (int i = 0; i < 85; i++)
                {
                    double x = noise.NextDouble() * W, y = noise.NextDouble();
                    Place(x, y * y * 28, .22 + 1.7 * noise.NextDouble(), .4 + 1.3 * noise.NextDouble());
                    Shape(Ink(i % 5 == 0 ? "371070A8" : "50CEFFEB"),
                        "M-21 0 Q-12 -.4 -6 -1.6 Q-1 -2 4 -.9 L22 0 Q12 -.1 0 .9 Q-10 .8 -21 0Z");
                    d.Pop();
                }
                var frost = Ink("A2F3FFEF");
                for (int i = 0; i < 68; i++)
                    Oval(frost, noise.NextDouble() * W, noise.NextDouble() * 18,
                        1 + 11 * noise.NextDouble(), .2 + .58 * noise.NextDouble());
                for (int i = 0; i < 175; i++)
                {
                    double r = .35 + noise.NextDouble();
                    Oval(Ink(i % 4 == 0 ? "72BDFFF3" : "48D8FFFF"), noise.NextDouble() * W,
                        noise.NextDouble() * 203, r, r);
                }

                // Faint, progressively nearer outcrops behind the open swimming area.
                Shape(Bands("42234E90", "591A4780"),
                    "M0 84 Q21 69 38 95 Q62 96 78 131 Q92 123 105 140 Q136 135 143 155 " +
                    "Q166 161 176 173 Q213 158 249 178 Q299 191 319 178 Q362 160 377 166 " +
                    "Q395 141 424 149 Q438 118 462 123 Q467 100 490 106 Q502 78 524 85 " +
                    "Q544 62 560 68 V219 H0Z");
                var far = Bands("50205F94", "BC1D4680");
                for (int x = 7; x < W; x += 14 + noise.Next(18))
                {
                    double size = .08 + Math.Abs(x - 280) / 580;
                    Kelp(far, x, 197, size * (noise.Next(2) == 1 ? 1 : -1), size * (1 + noise.NextDouble()));
                }
                Shape(Bands("61234986", "CF153567"),
                    "M0 113 Q30 100 43 137 Q67 127 78 155 Q107 151 115 169 Q132 171 139 182 " +
                    "Q168 169 195 184 Q224 184 236 196 L317 195 Q325 180 348 187 Q382 169 419 174 " +
                    "Q434 158 460 160 Q470 131 501 137 Q520 109 560 105 V226 H0Z");
                Oval(Glow("9A4CCDDD"), 262, 197, 228, 98);
            }

            private void Sand()
            {
                Shape(Bands("2B7ABB", "3474AA", "294E91", "1C295F"),
                    "M0 164 C90 171 148 198 261 192 Q320 185 382 189 Q429 187 560 158 V245 H0 Z");
                Oval(Glow("CF62DDD5"), 278, 201, 162, 35);
                Oval(Glow("654AFFE8"), 343, 211, 128, 22);
                Shape(Ink("5094F3ED"),
                    "M189 208 Q231 206 237 198 Q245 204 285 202 Q313 200 341 195 Q345 201 387 201 " +
                    "Q355 202 339 205 Q346 200 335 198 Q302 201 283 205 Q235 201 233 211 Q229 206 189 208Z " +
                    "M212 218 Q261 217 275 208 Q280 215 331 210 Q361 209 367 205 Q374 212 438 210 " +
                    "Q381 212 367 209 Q327 213 322 217 Q309 213 276 212 Q242 218 212 218Z");
                Shape(Bands("5C41AED5", "2F7BC6E2"), "M88 192 Q157 198 197 207 T366 210 " +
                    "Q390 206 437 207 Q401 210 376 216 Q239 234 88 192Z");
                Shape(Ink("59213580"), "M0 190 Q67 198 147 216 T308 239 Q203 245 119 224 L0 219Z " +
                    "M370 225 Q439 204 560 186 V221 Q454 211 370 225Z");
                var shimmer = Ink("5098FAF1");
                var dark = Ink("5927458C");
                for (int i = 0; i < 133; i++)
                {
                    double x = 65 + noise.NextDouble() * 430, y = 195 + noise.NextDouble() * 50;
                    double r = .7 + noise.NextDouble() * 5;
                    Oval(i % 3 == 0 ? dark : shimmer, x, y, r * (i % 5 == 1 ? 3 : 1), .24 + r * .069);
                }
                for (int i = 0; i < 42; i++)
                {
                    double x = 80 + noise.NextDouble() * 400, y = 204 + noise.NextDouble() * 41;
                    double r = 1 + noise.NextDouble() * 4;
                    Oval(dark, x, y, r * 1.4, r * .5);
                    Oval(Bands("5089C9", "243E7C"), x, y - r * .32, r, r * .49);
                    Oval(shimmer, x - r * .3, y - r * .66, r * .54, .46);
                }
            }

            private void Kelp(Brush fill, double x, double y, double sx, double sy)
            {
                Place(x, y, sx, sy);
                Shape(fill, "F1 M-3 4 C19 -51 -27 -51 11 -98 C-4 -62 32 -43 1 4 Z " +
                    "M-7 4 C5 -33 -38 -51 -14 -81 C-20 -46 14 -55 -3 4 Z " +
                    "M0 4 C13 -19 2 -48 39 -63 C21 -48 35 -33 17 -20 Q7 -12 5 3 Z " +
                    "M-10 6 C-8 -23 -38 -18 -38 -51 C-32 -30 -3 -33 -4 4 Z");
                d.Pop();
            }

            private void Frond(double x, double y, double sx, double sy, bool bright)
            {
                Place(x, y, sx, sy);
                var leaf = bright ? Bands("5BE2BA", "1C9F9D", "166095") : Bands("3297BA", "1D457F", "1A235A");
                var vein = bright ? Ink("8DC9F8A6") : Ink("734CDBDB");
                Line(leaf, 2.8, "M0 0 Q5 -39 -4 -55 Q-8 -65 0 -92");
                Shape(leaf, "M-4 -70 C-10 -87 1 -97 8 -99 C6 -88 5 -79 -4 -70 Z " +
                    "M-5 -60 Q-21 -64 -21 -85 Q-5 -74 -5 -60 Z " +
                    "M-3 -48 C-2 -65 12 -73 16 -73 Q14 -57 -3 -48 Z " +
                    "M1 -36 Q-20 -42 -24 -65 Q-7 -62 1 -36 Z " +
                    "M2 -26 Q2 -47 24 -55 Q23 -36 2 -26 Z " +
                    "M2 -11 C-9 -15 -22 -28 -22 -43 Q-2 -35 2 -11 Z " +
                    "M0 1 C3 -19 16 -31 30 -33 Q26 -11 0 1 Z");
                Line(vein, 1.1, "M-3 -75 Q-2 -86 3 -92 M-7 -64 L-17 -77 M0 -53 Q3 -61 11 -67 " +
                    "M-2 -41 Q-10 -47 -19 -58 M5 -31 Q8 -40 18 -48 M-1 -16 Q-8 -28 -17 -35 M4 -6 Q10 -18 23 -27");
                d.Pop();
            }

            private void Stone(double x, double y, double w, double h)
            {
                Place(x, y, w / 40, h / 26);
                Oval(Ink("81171C51"), 3, 0, 27, 4.5);
                Shape(Bands("4486B6", "40568A", "212D66", "191B4D"),
                    "M-20 -5 Q-19 -16 -11 -22 Q-6 -26 4 -25 Q14 -24 17 -15 Q24 -3 18 0 Q9 4 -14 2 Q-21 2 -20 -5Z");
                Shape(Ink("6C76DED8"), "M-19 -9 Q-15 -24 -3 -25 Q10 -26 14 -19 Q7 -22 0 -19 Q-11 -20 -19 -9Z");
                Shape(Ink("78273169"), "M-14 -8 L-5 -16 Q5 -15 15 -20 L7 -11 9 -8 0 -5 3 -10Z");
                Oval(Ink("88A6FDE7"), -7.5, -22, 3, .95);
                Oval(Ink("7CE9FFF9"), -12, -19, 1.4, .95);
                d.Pop();
            }

            private void Coral(double x, double y, double sx, double sy, bool pink)
            {
                Place(x, y, sx, sy);
                const string branches = "M0 1 C1 -26 -8 -20 -5 -43 Q-5 -50 -13 -57 " +
                    "M-5 -41 Q7 -45 4 -65 M4 -53 Q18 -55 16 -65 " +
                    "M-2 -16 Q-6 -27 -20 -27 Q-31 -28 -30 -43 M-19 -27 Q-15 -38 -23 -45 " +
                    "M-27 -31 Q-43 -31 -40 -46 M-30 -40 Q-28 -51 -32 -54 " +
                    "M-1 -8 Q3 -20 15 -26 Q21 -32 16 -43 M16 -26 Q35 -27 31 -46 " +
                    "M31 -38 Q24 -42 25 -50 M31 -33 Q43 -36 42 -44";
                Line(Ink("A0323579"), 9, branches);
                var fill = pink ? Bands("FFBEBA", "F85E91", "94437E") : Bands("FFDB82", "FF896A", "B94C70");
                Line(fill, 6.7, branches);
                Shape(fill, "M-12 1 Q-2 -7 -7 -34 L1 -36 Q-2 -21 1 -20 Q5 -21 11 -27 L20 -25 Q2 -16 10 0Z");
                var shine = pink ? Ink("FFDAD6") : Ink("FFF0AB");
                Line(shine, 2.4, "M-14 -58 L-11 -55 M3 -65 L3 -60 M15 -66 L15 -63 M-24 -46 Q-21 -43 -20 -41 " +
                    "M-33 -55 L-31 -51 M-41 -47 L-41 -43 M15 -44 L16 -40 M24 -51 L24 -47 M30 -47 L30 -44 M41 -45 L41 -42");
                Line(Ink("75FFDBCA"), 1.5, "M-6 -25 Q-10 -33 -7 -43 M-3 -2 Q-5 -18 14 -27 M17 -30 Q16 -32 16 -35 M-33 -34 L-32 -40");
                d.Pop();
            }

            private void Shores()
            {
                var jade = Bands("38C4B2", "147795", "193168");
                var teal = Bands("1D95A4", "1A4279", "151C51");
                var violet = Bands("9186EB", "575AAA", "20316E");
                var ink = Bands("1E4784", "101343");
                Kelp(teal, 15, 180, .98, 1.36);
                Kelp(teal, 74, 198, -.94, .93);
                Kelp(teal, 510, 182, 1.17, 1.15);
                Kelp(jade, 550, 171, -1.05, 1.51);
                Frond(520, 190, .9, 1.24, true);
                Frond(14, 173, .86, 1.12, true);
                Frond(79, 192, .67, .61, false);
                Kelp(violet, 37, 190, -.68, .91);
                Kelp(violet, 467, 204, .77, .74);
                Stone(22, 207, 102, 48);
                Stone(84, 209, 58, 28);
                Stone(563, 197, 119, 53);
                Stone(480, 206, 66, 32);
                Coral(62, 203, .82, .98, true);
                Coral(500, 197, -.68, 1.05, false);
                Kelp(jade, 101, 214, -.71, .45);
                Kelp(jade, 449, 215, .61, .52);
                Kelp(violet, 126, 218, .37, .35);
                Kelp(violet, 429, 218, .45, .4);
                Frond(541, 211, -.96, .84, false);
                Frond(12, 222, -.9, .88, false);
                Coral(17, 226, .52, .68, false);
                Coral(547, 220, .8, .78, true);
                Stone(455, 227, 63, 24);
                Stone(103, 227, 70, 26);
                Stone(46, 235, 82, 42);
                Stone(503, 236, 86, 42);
                Stone(148, 233, 53, 20);
                Stone(416, 233, 53, 17);
                Frond(57, 239, -.66, .56, true);
                Frond(502, 244, .68, .67, true);
                Shape(Bands("1D3866", "101641"), "M0 202 Q70 223 104 230 Q159 242 206 245 H0Z " +
                    "M560 209 Q508 220 489 229 Q411 237 361 245 H560Z");
                Kelp(teal, 92, 246, .65, .37);
                Kelp(teal, 466, 247, -.57, .4);
                Kelp(ink, 12, 249, 1.02, .69);
                Kelp(ink, 554, 244, -1.21, .72);
                Kelp(ink, 67, 250, -.94, .47);
                Kelp(ink, 498, 252, .95, .42);
                Kelp(teal, 174, 250, .46, .26);
                Kelp(teal, 389, 250, -.43, .24);
                for (int i = 0; i < 36; i++)
                {
                    double x = noise.NextDouble() * 189;
                    double y = 184 + x * .29 + noise.NextDouble() * 20;
                    if ((i & 1) == 1) x = W - x;
                    double r = .72 + noise.NextDouble() * 1.2;
                    Oval(Glow("8C86FFF2"), x, y, 5 * r, 5 * r);
                    Oval(Ink("BFB3FFF0"), x, y, r, r);
                }
            }

            internal static DrawingImage Starfish()
            {
                var g = new DrawingGroup();
                using (var c = g.Open())
                {
                    var a = new Reef(c);
                    c.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 48, 43));
                    a.Oval(Ink("8B16194E"), 24, 39, 22, 3.5);
                    const string star = "M20 13 Q29 -7 31 8 L32 15 Q52 15 42 23 L35 28 Q39 47 27 36 " +
                        "L22 33 Q0 44 11 29 L13 25 Q-7 7 12 11 Z";
                    a.Line(Ink("723251"), 3.2, star);
                    a.Shape(Bands("FFF1AD", "FF9781", "F65480"), star);
                    a.Line(Ink("FFE0AF"), 1.7, "M22 14 Q25 7 28 6 M8 13 L14 14 M36 17 L41 17 M12 34 L15 30");
                    foreach (int x in new[] { 18, 28 })
                    {
                        a.Oval(Ink("552448"), x, x == 18 ? 20 : 21, 1.64, 2.46);
                        a.Oval(Brushes.White, x - .35, x == 18 ? 19 : 20, .75, .85);
                    }
                    a.Oval(Ink("EC4273"), 15, 23, 2.48, 1.5);
                    a.Oval(Ink("EC4273"), 31, 25, 2.48, 1.5);
                    a.Line(Ink("922B53"), 1.4, "M20 24 Q22 28 25 24");
                }
                var image = new DrawingImage(g);
                image.Freeze();
                return image;
            }

            internal static DrawingImage Shell()
            {
                var g = new DrawingGroup();
                using (var c = g.Open())
                {
                    var a = new Reef(c);
                    c.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 56, 47));
                    a.Oval(Ink("8D16194E"), 28, 42, 25, 3.3);
                    const string lid = "M9 30 Q0 18 10 17 Q8 9 17 11 Q20 4 25 8 Q32 1 37 10 " +
                        "Q45 7 46 17 Q56 16 47 29 Q30 38 9 30Z";
                    a.Line(Ink("704789"), 3.4, lid);
                    a.Shape(Bands("FFF6DF", "EFBDEB", "AC6AB1"), lid);
                    a.Line(Ink("B7CA78BF"), 1.7, "M10 17 L25 30 M17 11 L25 30 M25 8 L27 26 M37 10 L32 27 M46 17 L32 30");
                    a.Oval(Ink("8752A1"), 28, 30, 24, 5.6);
                    a.Oval(Glow("FFFFFFC9"), 28, 23, 23, 23);
                    a.Oval(Bands("FFFFED", "FFFEE3", "5CE6EB", "7F73C1"), 28, 24, 9.4, 9.4);
                    a.Oval(Brushes.White, 24, 20, 2.8, 2.6);
                    const string bowl = "M3 29 Q28 37 53 29 Q46 41 38 41 Q27 46 22 42 Q10 42 3 29Z";
                    a.Line(Ink("634886"), 3, bowl);
                    a.Shape(Bands("FFEDCD", "FFB1C9", "C275C9"), bowl);
                    a.Line(Ink("D588B4"), 1.5, "M13 33 L21 41 M22 35 L25 42 M36 34 L32 42 M46 32 L39 40");
                    a.Shape(Ink("FFFEDE"), "M37 1 Q37 8 44 9 Q37 9 36 15 Q36 9 29 8 Q36 8 37 1Z");
                }
                var image = new DrawingImage(g);
                image.Freeze();
                return image;
            }
        }
    }
}
