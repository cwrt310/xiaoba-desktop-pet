using System;
using System.Windows;
using System.Windows.Media;

namespace XiaobaDesktop
{
    // The same drawing order serves both the complete illustration and the
    // individually cached pieces in the live room.
    internal static class RoomArt
    {
        internal static readonly Furnishing[] Order = {
            Furnishing.Rug, Furnishing.Lamp, Furnishing.Desk, Furnishing.Bed,
            Furnishing.Plant, Furnishing.Tea, Furnishing.Tank
        };

        internal static DrawingImage Image(int period, int rug, int extra, int desk = 0,
                                           int aquarium = 0, int light = 0, bool rain = false)
        {
            var group = new DrawingGroup();
            using (var d = group.Open())
            {
                d.PushClip(new RectangleGeometry(new Rect(0, 0, 600, 300)));
                var art = new Illustrator(d, period, desk, aquarium, light, rain);
                art.Draw(null, rug, extra);
                foreach (var item in Order) art.Draw(item, rug, extra);
                d.Pop();
            }
            var image = new DrawingImage(group);
            image.Freeze();
            return image;
        }

        internal static Drawing Layer(Furnishing? item, int period, int rug, int extra,
                                      int desk, int aquarium, int light, bool rain)
        {
            var group = new DrawingGroup();
            using (var d = group.Open())
                new Illustrator(d, period, desk, aquarium, light, rain).Draw(item, rug, extra);
            return group;
        }

        private sealed class Illustrator
        {
            private readonly DrawingContext d;
            private readonly int time;
            private readonly int desk, aquarium, light;
            private readonly bool rain;
            private bool indoors = true;
            private const string Wood = "965658", Brass = "B26A43";
            private const string StarPath = "M0,-10 Q1,-10 3.2,-4 L9,-3 Q10.5,-2.5 9,-1 L5.1,2.2 " +
                "6.1,8 Q6,9.5 4.4,8.7 L0,6.2 -4.4,8.7 Q-6,9.5 -6.1,8 L-5.1,2.2 -9,-1 Q-10.5,-2.5 -9,-3 L-3.2,-4 Q-1,-10 0,-10Z";

            internal Illustrator(DrawingContext context, int period, int desk, int aquarium, int light, bool rain)
            {
                d = context;
                time = period;
                this.desk = desk;
                this.aquarium = aquarium;
                this.light = light;
                this.rain = rain;
            }

            internal void Draw(Furnishing? item, int rug, int extra)
            {
                switch (item)
                {
                    case null:
                        Room();
                        Window();
                        if (extra >= 1) Garland();
                        if (extra >= 3) Crane();
                        Shelves();
                        break;
                    case Furnishing.Rug: Mat(rug); break;
                    case Furnishing.Lamp: Lamps(); break;
                    case Furnishing.Desk:
                        if (desk != 0) d.PushTransform(new MatrixTransform(RoomFurniture.Table(desk)));
                        Desk(extra >= 2);
                        if (desk != 0) d.Pop();
                        break;
                    case Furnishing.Bed: Bed(); break;
                    case Furnishing.Plant: Plant(); break;
                    case Furnishing.Tea: Tea(); break;
                    case Furnishing.Tank: TankShelf(); break;
                }
            }

            private string At(string dawn, string day, string dusk, string night)
            {
                return time == 0 ? dawn : time == 2 ? dusk : time == 3 ? night : day;
            }

            // Paint the furniture under one ambient light. Outside, the screen
            // and the lamps each have their own light source.
            private Color Tint(string hex)
            {
                Color c = (Color)ColorConverter.ConvertFromString("#" + hex);
                if (!indoors || time == 1) return c;
                if (time == 0) return Color.FromArgb(c.A, (byte)(c.R * .93 + 17),
                    (byte)(c.G * .92 + 14), (byte)(c.B * .84 + 38));
                if (time == 2) return Color.FromArgb(c.A, (byte)(c.R * .94 + 15),
                    (byte)(c.G * .76 + 12), (byte)(c.B * .72 + 28));
                return Color.FromArgb(c.A, (byte)(c.R * .49 + 7), (byte)(c.G * .48 + 9), (byte)(c.B * .63 + 33));
            }

            private Brush Ink(string hex) { return new SolidColorBrush(Tint(hex)); }
            private Brush Fade(params string[] colors)
            {
                var b = new LinearGradientBrush { EndPoint = new Point(0, 1) };
                for (int i = 0; i < colors.Length; i++)
                    b.GradientStops.Add(new GradientStop(Tint(colors[i]), i / (colors.Length - 1.0)));
                return b;
            }

            private Pen Edge(string ink, double w)
            {
                if (ink == null) return null;
                return new Pen(Ink(ink), w) { StartLineCap = PenLineCap.Round,
                    EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
            }
            private void Shape(Brush b, string path, string ink = null, double w = 1)
            {
                d.DrawGeometry(b, Edge(ink, w), Geometry.Parse(path));
            }
            private void Patch(string hex, string path) { Shape(Ink(hex), path); }
            private void Stroke(string hex, double w, string path) { Shape(null, path, hex, w); }
            private void Line(string hex, double w, double x, double y, double x2, double y2)
            {
                d.DrawLine(Edge(hex, w), new Point(x, y), new Point(x2, y2));
            }
            private void Box(Brush b, double x, double y, double width, double height, double r = 0,
                             string ink = null, double w = 1)
            {
                d.DrawRoundedRectangle(b, Edge(ink, w), new Rect(x, y, width, height), r, r);
            }
            private void Oval(Brush b, double x, double y, double rx, double ry, string ink = null, double w = 1)
            {
                d.DrawEllipse(b, Edge(ink, w), new Point(x, y), rx, ry);
            }
            private void Glow(string hex, double x, double y, double rx, double ry)
            {
                Color c = (Color)ColorConverter.ConvertFromString("#" + hex);
                Oval(new RadialGradientBrush(c, Color.FromArgb(0, c.R, c.G, c.B)), x, y, rx, ry);
            }
            private void Place(double x, double y, double sx = 1, double sy = 1, double tilt = 0)
            {
                var m = new Matrix(sx, 0, 0, sy, 0, 0);
                m.Rotate(tilt);
                m.Translate(x, y);
                d.PushTransform(new MatrixTransform(m));
            }
            private void Glint(string color, double x, double y, double size)
            {
                Place(x, y, size, size);
                Patch(color, "M0,-1 Q.09,-.09 .81,0 Q.09,.09 0,1 Q-.09,.09 -.81,0 Q-.09,-.09 0,-1Z");
                d.Pop();
            }

            private void Room()
            {
                Box(Fade("E9BB9C", "FFE7C7", "FFEED4", "F5C69C"), 0, 0, 600, 224);
                if (time == 0) Box(Fade("48D26AB4", "15FFE9D8"), 0, 0, 600, 171);
                Glow(At("91FFF5EF", "BFFFFFE9", "9FFFC057", "653E64DF"), 290, 95, 285, 242);
                for (int i = 0; i < 8; i++)
                    for (int x = 3 + i % 2 * 18; x < 600; x += 36)
                        if (x < 175 || x > 407) Glint("45C47A68", x, 9 + i * 21, 2.8);

                // Tongue and groove wainscot and a narrow picture rail.
                Box(Fade("DC9268", "F1B585", "F9C596", "EDA775"), 0, 171, 600, 50);
                for (int x = 8; x < 600; x += 24)
                {
                    Line("6AAB6660", 1, x, 172, x, 218);
                    Line("79FFE4AE", 1.2, x + 1, 173, x + 1, 218);
                }
                Box(Fade("FFE0A5", "F1B37A", "C17759"), 0, 169, 600, 6, 0, "BB7054");
                Box(Fade("FFDA9F", "D58256", "A35C51"), 0, 213, 600, 9, 0, "AC6453");

                // Foreshortened boards, a few seams, knots and fine grain.
                Box(Fade("C57458", "ECB180", "FFD39D", "F1B37F"), 0, 222, 600, 78);
                var rnd = new Random(431);
                int[] rows = { 222, 231, 243, 259, 280, 307 };
                for (int i = 0; i < rows.Length - 1; i++)
                {
                    int y = rows[i], h = rows[i + 1] - y;
                    Line("81A6574C", 1, 0, y, 600, y);
                    Line("91FFEDB7", .9, 0, y + 1.3, 600, y + 1.3);
                    for (int x = 17 + i * 70 % 147; x < 605; x += 149 + i * 12)
                        Line("6198544C", 1.1, x, y, x + (x - 300) * h / 223, y + h);
                    for (int j = 0; j < 27; j++)
                    {
                        double xx = rnd.Next(600), yy = y + rnd.Next(2, h);
                        Oval(Ink(j % 3 == 0 ? "5DFFEEB6" : "2FA66051"), xx, yy, rnd.Next(3, 30), .64);
                    }
                }
                Patch(At("8BFFF6D7", "82FFFFD5", "70FFD170", "40388CEE"),
                    "M199,222 H241 L181,300 H121Z M247,222 H334 L301,300 H190Z M341,222 H387 L368,300 H310Z");
                Glow(At("74FFF7CB", "8EFFF6BE", "8CFF954C", "634B8DFF"), 269, 224, 211, 61);
            }

            private void Window()
            {
                Box(Ink("3C803E47"), 180, 11, 230, 165, 11);
                Box(Fade("D78353", "F6BF83", "AC5D43"), 178, 5, 229, 160, 8, Wood, 1.6);
                Box(Fade("FFFCE5", "FFE8B9", "FFE7B5"), 183, 10, 219, 151, 4, "BE744F", 1.4);
                d.PushClip(new RectangleGeometry(new Rect(190, 16, 205, 144), 2, 2));
                indoors = false;
                Lake();
                if (rain)
                {
                    Box(Fade(At("CF6673A4", "D45E80A3", "D779678D", "DD16224F"),
                             At("8E95CDE1", "9766B4D3", "929F9CCD", "973D6399"), "57336899"),
                        190, 16, 205, 144);
                    Shape(Fade("5085B5D0", "72DAF1FA"), "M190,16 H395 V53 Q374,50 362,59 Q340,52 321,61 " +
                        "Q298,45 278,57 Q254,47 238,57 Q225,51 190,60Z");
                }
                indoors = true;
                Patch("1CFFFFFF", "M180,78 L240,16 H254 L180,94Z M301,16 H322 L211,154 H192Z " +
                    "M329,16 H335 L228,155 H223Z M393,79 L339,160 H351 L395,94Z");
                d.Pop();
                Box(null, 190, 16, 205, 144, 2, "AC6856", 1.3);
                foreach (int x in new[] { 242, 338 })
                {
                    Box(Ink("608F5652"), x - 1, 16, 7.5, 144);
                    Box(Fade("FFE9BD", "FFFBE3", "FFE0AE"), x, 16, 5, 144, 0, "BE7757", .7);
                    Line("FFFFFC", .95, x + 4, 17, x + 4, 158);
                }
                Box(Ink("50B06C60"), 173, 163, 240, 9, 4);
                Box(Fade("FFF5C7", "FFC98D", "E0905F"), 172, 159, 241, 9.5, 3.5, Wood, 1.2);
                Line("FFFBE4", 1.3, 176, 160.9, 409, 160.9);
                Line("BF7651", 1, 175, 164, 410, 164);
                Line(Wood, 5.8, 165, 9, 419, 9);
                Line("F1AA61", 2.5, 165, 8.5, 419, 8.5);
                foreach (int x in new[] { 163, 421 })
                    Oval(Fade("FFF1B7", "E99F55", "B56A4C"), x, 9, 5.3, 5.3, Wood);
                Place(174, 9);
                Curtain();
                d.Pop();
                Place(410, 9, -1, 1);
                Curtain();
                d.Pop();
                Glow(At("6EFFD7A7", "61FFF3B9", "70FFB04F", "5573CFFF"), 299, 161, 96, 15);
            }

            private void Curtain()
            {
                Patch("35914C5C", "M5,8 L60,8 Q48,57 15,94 Q27,126 31,154 H-11 L0,92Z");
                Shape(Fade("D0F3ED", "72C6CD", "5998AF", "86D4D1", "5C99B3"),
                    "M-1,4 Q6,0 13,5 Q24,0 33,4 Q45,-1 56,4 C50,40 35,70 13,91 " +
                    "Q25,118 26,150 Q21,155 16,151 Q10,158 2,153 Q-6,159 -12,152 Q-8,126 1,91 Q-9,48 -1,4Z",
                    "52668D", 1.3);
                Patch("73E9FFFF", "M3,6 Q9,2 12,6 Q2,57 5,87 Q-3,48 3,6Z M23,6 Q30,2 35,5 Q27,46 10,84 Q20,43 23,6Z " +
                    "M5,96 Q3,122 3,152 Q-2,157 -6,154Z M10,97 Q15,114 17,150 L12,153Z");
                Patch("6557659A", "M15,6 Q20,5 22,5 Q19,51 7,83Z M47,4 L54,5 Q42,57 13,88 Q38,43 47,4Z " +
                    "M7,96 Q8,149 10,154 L5,154Z M15,99 Q22,129 22,152 L18,151Z");
                Stroke("B6FCFFE9", 1.25, "M51,4 Q43,42 31,56 Q23,74 10,89 M12,94 Q21,122 23,148");
                Shape(Fade("FFF5B5", "FFB453"), "M-1,86 Q7,90 15,85 L16,92 Q9,97 -1,93Z", Brass);
                Stroke(Brass, 1.6, "M14,90 Q19,97 18,106");
                Shape(Fade("FFDB67", "E57C45"), "M18,102 Q22,106 22,112 Q18,115 14,112 Q14,107 18,102Z", Brass);
                Oval(Ink("FFE196"), 15, 89, 3.2, 3.2, Brass);
                foreach (int x in new[] { 3, 18, 34, 49 })
                    Box(Fade("FFF2B0", "D58551"), x, -3.5, 3.4, 10, 1.5, Brass, .7);
            }

            // RoomWeather supplies the moving details over this still landscape.
            private void Lake()
            {
                Box(Fade(At("9199E0", "42B1F1", "7879CE", "111B52"),
                         At("FFC4CB", "9BE9FF", "FF998B", "4E5BC4"),
                         At("FFE9B9", "FFFAD1", "FFD676", "E48DB2")), 190, 16, 205, 103);
                double sun = time == 0 ? 265 : 310;
                double y = time == 0 ? 74 : time == 2 ? 83 : 54;
                if (rain)
                {
                    Glow("7D80B4D8", sun, y, 69, 40);
                }
                else if (time == 3)
                {
                    var stars = new Random(381);
                    for (int i = 0; i < 84; i++)
                    {
                        double r = stars.NextDouble() * .66 + .22;
                        Oval(Ink(i % 2 == 0 ? "C5A1E9FF" : "BCFFFDED"), stars.Next(200, 391), stars.Next(17, 90), r, r);
                    }
                    Glow("7BFFF6A7", sun, y, 41, 41);
                    Shape(Fade("FFFFF8", "FFF29B"), "M310,39 A15,15 0 1 0 324,58 A14,14 0 0 1 310,39Z");
                }
                else
                {
                    Glow("D2FFFAAD", sun, y, 60, 60);
                    Oval(Ink("4CFFF39E"), sun, y, 20, 20);
                    Oval(Fade("FFFFF3", "FFF293"), sun, y, 14, 14);
                }
                Brush clouds = Fade(At("EFFFF9E8", "FBFFFFFF", "FFFED2", "97757EC8"),
                                    At("B5FFDECB", "A4ECFCFF", "89FFAB77", "8AFCBACE"));
                Shape(clouds, "M189,72 Q201,62 210,65 C212,52 233,51 235,66 Q247,61 252,73 Q265,72 273,78 " +
                    "L239,78 221,77 189,77Z M191,83 L227,80 251,82 227,84Z M395,56 Q385,54 379,55 " +
                    "Q372,37 361,54 Q349,51 345,64 Q333,61 329,68 L306,71 H393Z M365,76 L340,75 325,77Z");
                Shape(Fade(At("A888B9", "659ED6", "CD749D", "5851A5"),
                           At("DBABC2", "A9D6E7", "FFB38B", "B278B1")),
                    "M189,99 L215,90 230,92 251,80 256,82 274,66 289,80 294,79 320,97 350,79 360,81 396,63 V118 H189Z");
                Patch(At("FFD1D4", "E4F8FF", "FFD19F", "BD9EE8"), "M247,83 L251,80 256,82 274,66 289,80 294,79 " +
                    "308,89 290,83 283,85 276,78 274,83 268,80 260,87 255,84 250,87Z M338,86 L350,79 360,81 382,70 361,87 353,84 350,86 347,84Z");
                Shape(Fade(At("857DB2", "418EB7", "995D97", "41398A"),
                           At("B993B8", "82C4C6", "E38497", "8F72B0")),
                    "M190,78 L218,85 234,95 253,94 297,105 331,97 344,96 373,83 397,81 V116 H189Z");
                Glow(At("C7FFBD97", "9EFFEEDF", "DDFF9E48", "85FF8273"), sun, 111, 76, 20);
                var ridge = Ink(At("6267A0", "216D89", "784678", "252D6A"));
                Shape(ridge, "M189,95 Q223,93 249,109 L278,114 H189Z M394,87 Q368,94 357,103 L322,114 H396Z");
                var rnd = new Random(760);
                for (int i = 201; i < 391; i += 3)
                {
                    double height = (Math.Abs(i - 296) - 34) * (.48 + rnd.NextDouble() * .35);
                    if (height < 3) continue;
                    Place(i, 114, height * .058, height * .1);
                    Shape(ridge, "M0,-10 L-1.8,-6 -1,-6 -3,-3 -1.5,-3 -4,0 H4 L1.5,-3 3,-3 1,-6 1.8,-6Z");
                    d.Pop();
                }

                Box(Fade(At("FFF3CE", "C7F8FA", "FFDD92", "9E82CE"),
                         At("90C4DB", "52CAE6", "D57499", "37569C"),
                         At("5E90B6", "2D94C7", "79559B", "203373")), 189, 114, 207, 46);
                Glow(At("A7FFD5B2", "A5FFFDCA", "DCFFB648", "73B0DBFF"), sun, 126, 23, 38);
                for (int i = 0; i < 92; i++)
                {
                    double depth = rnd.NextDouble();
                    double x = i < 18 ? sun + (rnd.NextDouble() - .5) * (11 + depth * 26) : rnd.Next(191, 399);
                    Oval(Ink(i < 18 ? "CDFFFFD7" : i % 3 == 1 ? "50FBFFFF" : "34245587"),
                        x, 114.8 + 44 * depth * depth, rnd.Next(1, 9), .35 + depth * .32);
                }
            }

            private void Garland()
            {
                Stroke("83405C", 1.4, "M177,8 Q230,41 292,9 Q353,41 407,8");
                string[] flags = { "FF9075", "F4BB58", "6BCDC0", "9A93ED" };
                for (int i = 0; i <= 16; i++)
                {
                    double t = i % 8 / 8.0;
                    double x = 177 + i * 14.35, y = 8 + t * (1 - t) * 65;
                    if (i % 2 == 1)
                    {
                        Place(x, y, 1, 1, (1 - 2 * t) * 26);
                        Shape(Ink(flags[i / 2 % 4]), "M-6,0 H6 L0,13Z", "9A615E", .7);
                        Stroke("DBFFF9CC", 1.1, "M-3,3 H3 M-2,5 H2");
                        d.Pop();
                    }
                    else
                    {
                        Box(Ink(Wood), x - 1.8, y - 1, 3.6, 5, 1.4);
                        indoors = false;
                        Glow("D3FFCC47", x, y + 5, 14, 14);
                        Oval(Fade("FFFFFA", "FFF489"), x, y + 5, 3.6, 4.1, "F4AC4E", .9);
                        indoors = true;
                    }
                }
            }

            private void Crane()
            {
                Line("FFF2BC", .85, 358, 26, 358, 74);
                Oval(Ink("FFDA83"), 358, 41, 2.2, 2.2, Brass);
                Place(358, 53, .63, .63);
                Shape(Fade("FFF5AD", "FFAE4C"), StarPath, Brass, 1.3);
                d.Pop();
                Shape(Fade("FFF5D6", "FF8B89"), "M333,73 L341,68 349,78 363,76 380,65 367,86 352,88 340,72Z", "9F516A");
                Shape(Fade("FFFFED", "FFBEA5"), "M349,79 L340,57 360,75 366,86Z", "AC555F");
                Shape(Fade("FFC590", "FF6F7E"), "M358,73 L377,97 354,85Z", "9F516A");
                Patch("ACCC4B71", "M340,60 L353,79 349,78Z M358,74 L375,95 357,80Z");
                Line(Brass, .9, 359, 87, 359, 103);
                Oval(Ink("FFDA72"), 359, 103, 2.3, 2.4, Brass);
                Stroke("D74D63", 1.1, "M359,106 L357,114 M359,106 V115 M359,106 L361,114");
                if (time >= 2)
                {
                    Glow("70FF8854", 355, 77, 32, 30);
                    indoors = false;
                    Stroke("E5FFDDAC", 1, "M335,72 L341,68 345,72 M341,58 L358,73 375,94");
                    indoors = true;
                }
            }

            private void Tea()
            {
                // The cup and saucer share a single hit target at (222,151).
                Glow("7E724653", 222, 162, 25, 4);
                Oval(Fade("FFFFEA", "FFBE98"), 222, 159.5, 18, 3.7, "98505B");
                Stroke("914553", 5, "M230,145 C246,137 245,157 230,154");
                Stroke("FFC1A1", 2.6, "M230,145 C246,137 245,157 230,154");
                Shape(Fade("FFC7B0", "FF8D81", "E25162"), "M209,141 Q207,160 220,160 " +
                    "Q233,161 233,141Z", "954356", 1.35);
                Oval(Ink("833E41"), 221, 141, 12.1, 3.5, "99515C", 1.2);
                Oval(Fade("EEC783", "B96B45"), 221, 141, 11, 2.7, "FFF5D4", 1.4);
                indoors = false;
                if (time >= 2)
                {
                    Glow("79FF9255", 221, 148, 23, 22);
                    Stroke("D4FFD89A", .95, "M209,141 Q213,136 229,139 M212,158 Q220,161 228,158");
                }
                Stroke("DBFFF5D3", 1.45, "M212,146 Q212,151 214,153");
                Patch("E6FFF5D3", "M222,149 C218,144 214,150 222,155 C230,150 226,144 222,149Z");
                Stroke("CFFFFFFD", 1.35, "M218,135 C213,130 224,127 218,120 M224,134 C229,129 222,128 226,124");
                indoors = true;
            }

            private void Shelf(double x, double y, double width)
            {
                Place(x, y);
                Box(Ink("32A25C50"), -2, 5, width + 4, 9, 4);
                foreach (double dx in new[] { 14.0, width - 20 })
                {
                    Box(Fade("9F5346", "DF8853"), dx, 5, 7, 17, 2.5, Wood);
                    Oval(Ink("FFB872"), dx + 3.5, 18.3, 1.25, 1.25, Brass, .65);
                }
                Box(Fade("FFEBAC", "EFB075", "B8694B"), 0, 0, width, 8, 2.2, Wood, 1.1);
                Line("FFF3C9", 1.3, 2, 1.4, width - 3, 1.4);
                Line("DC9159", 1, 6, 4.6, width * .3, 4.6);
                d.Pop();
            }

            private void Shelves()
            {
                if (aquarium == 2)
                {
                    // The whale's cord and the framed star need a fixed support
                    // when the short aquarium shelf moves away.
                    Shelf(77, 65, 75);
                    Shelf(424, 126, 144);
                    Place(427, 61);
                    Books();
                    Pothos();
                    d.Pop();
                    Print();
                }
                else
                {
                    Shelf(4, 65, 148);
                    Books();
                    Print();
                    Pothos();
                }
                if (aquarium == 1) Place(0, 79);
                Photos();
                if (aquarium == 1) d.Pop();
            }

            private void TankShelf()
            {
                Rect glass = RoomFurniture.Aquarium(aquarium);
                if (aquarium == 2) Shelf(4, glass.Bottom, 100);
                else Shelf(424, glass.Bottom, 144);
                if (time >= 2) Glow("6626C4FF", glass.X + glass.Width / 2, glass.Y + 29, 117, 80);
            }

            private void Lamps()
            {
                if (light == 0)
                {
                    if (time >= 2) Glow("77FF8844", 536, 187, 155, 165);
                    Pendant();
                }
                else if (light == 1)
                {
                    if (time >= 2) Glow("D8FFAE54", 102, 134, 147, 148);
                    Glow("63FFB847", 99, 161, 118, 117);
                    ReadingLight();
                }
                else
                {
                    Glow("493AD9FF", 291, 188, 235, 104);
                    WindowLight(178);
                    WindowLight(406);
                }
            }

            private void Books()
            {
                string[] bindings = { "DF786D", "78C5AE", "F3AC58", "B290CE", "6290B5" };
                for (int i = 0; i < bindings.Length; i++)
                {
                    int height = 28 + (i * 5 + 3) % 12;
                    Place(i == 4 ? 98 : 54 + i * 8, 64.5, 1, 1, i == 4 ? -18 : 0);
                    Box(Ink(bindings[i]), 0, -height, 8, height, 1.2, Wood);
                    Line("FFF0CD", 1.25, 1.8, 3 - height, 6, 3 - height);
                    Line("FFDE95", 1.5, 2, -5, 6, -5);
                    Box(Ink("FFE7BE"), 2.1, 7 - height, 3.8, 10, 1);
                    d.Pop();
                }
            }

            private void Print()
            {
                Box(Ink("C57952"), 110, 30, 32, 35, 2.5, Wood);
                Box(Fade("69BBE7", "FFDFB2"), 113, 33, 26, 28, 1, "FFE8B3", 1.8);
                Oval(Ink("FFED96"), 130, 40, 3.8, 3.8);
                Patch("627BB3", "M113,51 L121,40 132,54 139,47 V61 H113Z");
                Patch("FFF7CF", "M117,46 L121,40 126,47 122,45 120,47 120,45Z");
                Patch("509591", "M113,52 Q124,60 139,51 V61 H113Z");
            }

            private void Pothos()
            {
                Shape(Fade("FFF6CC", "F6BC83"), "M15,48 H43 L39,62 Q36,66 21,64 Q18,64 17,60Z", Wood);
                Box(Fade("FFEEBC", "FBA670"), 13, 46, 31, 5, 2, Wood);
                Stroke("417873", 1.4, "M24,46 C0,57 24,81 10,98 M28,46 Q29,31 21,27 M20,47 Q36,28 41,35");
                Leaf(29, 46, -29, .74);
                Leaf(24, 47, 39, .88);
                Leaf(24, 46, -75, .69);
                Leaf(29, 46, 76, .66);
                for (int i = 0; i < 7; i++)
                    Leaf(i < 4 ? 14 : 16, 49 + i * 7, i % 2 == 0 ? -148 : 131, .54 - i * .035);

            }

            private void Photos()
            {
                Stroke("B0775E", 1.3, "M436,10 Q492,33 570,9");
                foreach (int x in new[] { 436, 570 }) Oval(Ink("FFBF63"), x, 10, 2.5, 2.5, Brass);
                Place(467, 18, 1, 1, 9);
                Box(Ink("36A6465A"), -16, 2, 33, 38, 2);
                Box(Ink("FFF9DB"), -17, -1, 33, 38, 1.5, "C4876A");
                Box(Fade("8DC8E8", "FFC6C0"), -14, 2, 27, 27);
                Patch("7A7BAB", "M-14,24 L-6,14 0,19 5,12 13,21 V29 H-14Z");
                Oval(Ink("FFFFC9"), -6, 8, 3, 3);
                Box(Ink("FBA065"), -2, -5, 4, 11, 1.2, Brass, .75);
                d.Pop();
                Place(509, 22, 1, 1, -6);
                Box(Ink("39BA6746"), -13, 2, 32, 30, 2);
                Box(Ink("FFDF9F"), -15, -1, 32, 30, 1.7, "C4876A");
                Blossom(1, 14, 8.7, "FFEFE0", "FF856D");
                Box(Ink("FC9C72"), -2, -6, 4, 11, 1.2, Brass, .75);
                d.Pop();
                Line(Brass, .85, 547, 15, 547, 30);
                Place(547, 36, .93, .93, 10);
                Shape(Fade("FFF4B0", "FFBC54"), StarPath, Brass);
                d.Pop();
                if (time >= 2)
                {
                    Glow("B6FF9148", 547, 36, 57, 55);
                    indoors = false;
                    Place(547, 36, .76, .76, 10);
                    Shape(Fade("FFFFF0", "FFCA4F"), StarPath);
                    d.Pop();
                    indoors = true;
                }
            }

            // The room clips the excess cord above the ceiling even when a
            // light is lowered. No new geometry is needed while dragging.
            private const double CordLength = 300;

            private void ReadingLight()
            {
                Place(129, 91);
                Line("644155", 2, 0, -CordLength, 0, 0);
                Box(Fade("FFE09E", "E17B45"), -4, -12, 8, 9, 2, Wood);
                indoors = false;
                Glow("CBFFAD43", 0, 13, 59, 60);
                Shape(Fade("95FFF5AB", "08FFDE82"), "M-19,7 H19 L52,87 H-64Z");
                Shape(Fade("FFF6C4", "FFBA55", "EB674C"), "M-21,6 L-12,-7 Q0,-11 12,-7 L21,6Z", "974D52", 1.4);
                Stroke("FFF2C1", 1.3, "M-15,2 L-10,-5 M-6,3 L-4,-6 M6,3 L4,-6 M15,2 L10,-5");
                Oval(Fade("FFDE85", "FFFFD0"), 0, 6, 21, 3.8, "914B4B", 1.2);
                Glow("FFFFED88", 0, 9, 20, 18);
                Oval(Ink("FFFFE9"), 0, 8, 6, 5);
                Line("995053", .9, 17, 8, 17, 19);
                Oval(Ink("FFBD59"), 17, 20, 2.2, 2.2, Brass);
                indoors = true;
                d.Pop();
            }

            private void WindowLight(double x)
            {
                Place(x, 65);
                Line("594F81", 1.8, 0, -CordLength, 0, -11);
                Oval(Fade("FFED9A", "EF9761"), 0, -27, 2.8, 3.8, Wood);
                Box(Fade("FFDD8C", "F29352"), -5, -19, 10, 8, 2.4, Wood);
                indoors = false;
                Glow("DC76E6FF", 0, 0, 57, 59);
                Oval(Fade("BAFFF9", "61CCF5", "7989E8"), 0, 0, 14, 14, "5D548E", 1.5);
                Oval(null, 0, 0, 11.5, 11.5, "BEF6FF", .95);
                Glow("FFF2FDFF", 0, 0, 15, 15);
                Place(0, 0, .84, .84, 12);
                Shape(Fade("FFFFED", "FFE087"), StarPath, "B37D5D");
                d.Pop();
                Stroke("FFFFFF", 1.7, "M-10,-4 Q-9,-8 -5,-9");
                Oval(Ink("FFE681"), 0, 15, 3, 2, Brass);
                Glint("FFFFE0", 12, 8, 4.7);
                indoors = true;
                d.Pop();
            }

            private void Pendant()
            {
                Place(581, 71);
                Line("71435E", 1.65, 0, -CordLength, 0, -15);
                Oval(Fade("FFFFD2", "E8A259"), 0, -24, 2.8, 4, Wood);
                Box(Fade("F9BF68", "C8734A"), -4, -17, 8, 9, 2.2, Wood);
                if (time >= 2)
                {
                    indoors = false;
                    Glow("E2FF9D36", 0, 3, 55, 58);
                    Glow("95FFA246", 2, 38, 35, 77);
                }
                Oval(Fade("FFFFFF", "FFF797", "F79C51"), 0, 6, 6.9, 9.5, "B36248", 1.15);
                Shape(Fade("FFF6CF", "FFC568", "F39163"), "M-17,7 Q-10,0 -9,-9 Q0,-14 9,-9 Q10,0 17,7 " +
                    "Q11,11 6,8 Q0,11 -6,8 Q-10,11 -17,7Z", "995162", 1.15);
                Stroke("E8FCAE61", 1.1, "M-3,-10 Q-4,1 -6,8 M3,-10 Q4,1 6,8");
                if (time >= 2)
                {
                    Glow("E8FFFBA8", 0, 11, 23, 23);
                    Oval(Ink("FFFFDF"), 0, 12, 4.3, 3.2);
                }
                indoors = true;
                d.Pop();
            }

            private void Blossom(double x, double y, double radius, string petals, string center)
            {
                for (int i = 0; i < 5; i++)
                {
                    Place(x, y, radius, radius, i * 72);
                    Oval(Ink(petals), 0, -.56, .36, .51);
                    d.Pop();
                }
                Oval(Ink(center), x, y, radius * .37, radius * .37);
            }

            private void Mat(int style)
            {
                string top = style == 1 ? "85D9BE" : style == 2 ? "FFBB9C" : "9EACF5";
                string bottom = style == 1 ? "45B4A7" : style == 2 ? "F78283" : "7578CB";
                string edge = style == 1 ? "438E86" : style == 2 ? "C56172" : "675DA4";
                Oval(Ink("4E954E49"), 292, 268, 126, 32);
                Oval(Ink(edge), 292, 266, 124, 31.5);
                Oval(Fade(top, bottom), 292, 264, 124, 31, edge, 1.25);
                Oval(null, 292, 264, 118, 28.7, "F9DBB7", 1.45);
                Oval(null, 292, 264, 113.5, 27, "76FFF7DF", .75);
                Oval(Ink("2BFFFFEC"), 292, 264, 80, 19.3, "B8FFF6C5", 1.1);
                for (int i = 0; i < 22; i++)
                {
                    double t = i * Math.PI / 11;
                    double x = 292 + Math.Cos(t) * 97, y = 264 + Math.Sin(t) * 23;
                    if (i % 2 != 0)
                    {
                        Oval(Ink("CAFFF2C7"), x, y, 1.85, 1.15);
                        continue;
                    }
                    Place(x, y, 1, .69, Math.Sin(t) * 8);
                    if (style == 1)
                    {
                        Stroke("36856B", 2.2, "M0,0 Q-1,5 -5,7");
                        for (int j = 0; j < 3; j++)
                        {
                            Place(0, 0, .96, .96, j * 115 - 5);
                            Shape(Ink("EEFFCA"), "M0,0 C-9,-4 -4,-11 0,-6 C4,-11 9,-4 0,0Z", "399E80", .9);
                            d.Pop();
                        }
                    }
                    else if (style == 2) Blossom(0, 0, 8.4, "FFF5E3", "D86551");
                    else
                    {
                        Place(0, 0, .79, .79, 12);
                        Shape(Ink("FFEEAB"), StarPath);
                        d.Pop();
                    }
                    d.Pop();
                }
            }

            private void Desk(bool starLamp)
            {
                Glow("5B86444A", 94, 165, 103, 54);
                if (time >= 2 && light != 1) Glow("A8FF8940", 21, 134, 147, 148);
                Glow("92632F43", 79, 245, 142, 28);
                Box(Ink("703B2D4B"), -3, 233, 64, 10, 2);
                Box(Fade("9D5051", "C97C56"), 6, 179, 162, 23, 2.5, Wood);
                Box(Fade("B16247", "E8A065", "D08651"), 151, 183, 14, 58, 2.7, Wood, 1.4);
                Line("F9C289", 2, 162, 191, 162, 237);
                Box(Fade("BD674D", "DC9760", "C1754F"), -4, 181, 62, 58, 2, Wood, 1.4);
                for (int i = 0; i < 3; i++)
                {
                    int y = 186 + 16 * i;
                    Box(Fade("FFC789", "E9925F"), 0, y, 53, 15.5, 2, Wood);
                    Line("FFDF9D", 1.3, 4, y + 1.8, 49, y + 1.8);
                    Oval(Fade("EDD783", "B46644"), 27, y + 7.3, 4.1, 2.7, Wood);
                }
                Shape(Fade("FFE6B2", "F9BD80"), "M-5,168 H171 L189,180 H-5Z", Wood, 1.2);
                Box(Fade("FFCA86", "D77B52"), -4, 179.5, 193, 8, 2.5, Wood, 1.2);
                Line("FFEDA9", 1.5, 0, 181, 185, 181);
                Oval(Ink("55B76752"), 93, 174, 72, 4);
                Monitor();
                DeskLamp();
                for (int i = 0; i < 3; i++)
                {
                    Place(146 + (i == 1 ? -4 : 0), 166 - 7 * i);
                    string cover = i == 0 ? "D85866" : i == 1 ? "7294BA" : "54AEA8";
                    Box(Ink(cover), 0, 0, 32, 7, 1.8, Wood, .85);
                    Box(Fade("FFF7CF", "F5C386"), 3, 1.2, 29, 4.2, .75);
                    Line("D99875", .65, 16, 3.7, 31, 3.7);
                    if (i == 1) Patch("F08259", "M21,3 H25 V10 L23,8 21,10Z");
                    d.Pop();
                }
                if (starLamp)
                {
                    Oval(Fade("FFC572", "AF5353"), 162, 149, 13.5, 3.5, Wood);
                    indoors = false;
                    Glow("F8FFA943", 162, 132, 43, 48);
                    Place(162, 132, 1.6, 1.6, 7);
                    Shape(Fade("FFFCBB", "FFD22F", "FF9E2D"), StarPath, "D77837", .95);
                    Stroke("FFFAD8", .8, "M-5,-2 H-2.5 L0,-8");
                    d.Pop();
                    Glint("FFFFDD", 176, 119, 4);
                    Glint("FFFFDD", 149, 111, 2.8);
                    indoors = true;
                }
                Chair();
            }

            private void Monitor()
            {
                Box(Fade("36304B", "646684"), 88, 159, 13, 13, 1.2, "403954");
                Box(Ink("515379"), 74, 170, 41, 3.1, 1.4, "332D47");
                Box(Fade("665C79", "383452", "505176"), 51, 114, 87, 51, 4.7, "493955", 1.45);
                Box(Ink("211F38"), 53, 116, 83, 45, 3);
                indoors = false;
                Box(Fade("222360", "645ADB", "F299B5"), 54.5, 117, 80, 42.5, 2.1);
                Place(95, 138, 1, 1, -18);
                Oval(null, 0, 0, 22, 5, "FFEEBD", 1.8);
                Oval(Fade("FFF4C7", "FCA76C", "C7458E"), 0, 0, 12, 12, "FFD39A", .7);
                Patch("6CFFEB9A", "M-11,-4 Q0,0 11,-5 L12,-2 Q0,3 -12,-1Z");
                Stroke("FFF3C7", 1.9, "M-22,0 Q-22,5 0,5 Q22,5 22,0");
                d.Pop();
                Glint("FFF3CE", 71, 130, 3.6);
                Glint("FDECEA", 122, 148, 2.7);
                Glint("FFFDE3", 110, 123, 2.4);
                var rnd = new Random(25);
                for (int i = 0; i < 21; i++)
                    Oval(Ink("AEFFFFFF"), rnd.Next(56, 132), rnd.Next(118, 158), .58, .58);
                Patch("28FFFFFF", "M55,117 H81 L57,159 H55Z M88,117 H93 L70,159 H64Z");
                Oval(Ink("88FAE6"), 130, 162.5, 1, .75);
                indoors = true;
                Shape(Fade("FFF8DE", "DB9EAE"), "M68,172 H113 L117,178 H62Z", "7F6475");
                for (int i = 0; i < 9; i++)
                    Line("866A93", 1.35, 70 + i * 5, 174, 72 + i * 5, 174);
                Line("BC7C92", 1.3, 79, 176, 96, 176);
                Oval(Fade("FFFBF0", "D8B4CE"), 127, 175, 5.7, 3.4, "7F6475");
                Line("977486", .9, 126, 172.8, 126.5, 174.4);
                if (time == 3) Glow("61698BFF", 94, 153, 79, 61);
            }

            private void DeskLamp()
            {
                Oval(Fade("F7CB7B", "C3784F"), 19, 171.5, 15.5, 4, Wood, 1.3);
                Stroke("663E54", 5, "M19,170 L11,125 L34,110");
                Stroke("FFCE80", 2.5, "M19,170 L11,125 L34,110");
                Oval(Fade("FFE094", "E48D5C"), 11, 125, 4.6, 4.6, Wood);
                if (time >= 2)
                {
                    indoors = false;
                    Shape(Fade("78FFF1A0", "1CFDA944"), "M28,134 L56,123 92,176 H30Z");
                    Glow("A6FF9941", 35, 136, 57, 66);
                    Glow("B2FFC757", 49, 172, 52, 12);
                    indoors = true;
                }
                Place(38, 121, 1, 1, -22);
                Box(Ink("FFD57C"), -4, -14, 8, 10, 2.3, Wood);
                Shape(Fade("B4F0D7", "5EC4AE", "327E81"), "M-14,8 Q-9,-12 0,-10 Q10,-10 14,8Z", "455268", 1.35);
                Stroke("B6FFF1", 1.7, "M-7,2 Q-5,-5 -1,-6");
                if (time >= 2) indoors = false;
                Oval(Fade("FFF9C5", "FFB54A"), 0, 8, 14.5, 3.6, "A5634B");
                Oval(Fade("FFFFFF", "FFE787"), 0, 9, 6, 4);
                if (time >= 2) Glow("E2FFF9A9", 0, 11, 19, 19);
                indoors = true;
                d.Pop();
            }

            private void Chair()
            {
                Glow("B4693847", 81, 265, 59, 10);
                Stroke(Wood, 8, "M58,222 L52,262 M108,223 L114,262 M68,218 L65,247 M99,218 L103,247");
                Stroke("D58856", 5, "M58,222 L52,262 M108,223 L114,262 M68,218 L65,247 M99,218 L103,247");
                Stroke("FBBB86", 1.1, "M59,229 L54,262 M109,231 L115,262");
                Box(Fade("FFD195", "CA7354"), 46, 219, 73, 10, 4, Wood, 1.4);
                Box(Fade("C3EECE", "67BBA6"), 47, 210, 71, 13, 6, "487081", 1.25);
                Stroke(Wood, 7, "M58,224 L54,195 M107,224 L110,193");
                Stroke("EFA76B", 4.5, "M58,224 L54,195 M107,224 L110,193");
                Shape(Fade("FED397", "D5764E"), "M48,202 Q42,179 55,178 Q77,174 104,178 Q118,179 114,199 " +
                    "Q113,210 105,212 Q81,216 57,212 Q50,211 48,202Z", Wood, 1.4);
                Shape(Fade("C7F7DA", "87DCC4", "65B2B3"), "M52,200 Q47,184 57,182 Q81,177 104,182 " +
                    "Q113,182 110,199 Q109,207 105,208 Q84,212 58,208 Q53,207 52,200Z", "567D85");
                Stroke("CFF7CE", 1.3, "M54,189 Q55,185 60,185 Q87,181 103,185");
                for (int i = 0; i < 3; i++)
                {
                    int x = 64 + i * 17;
                    Place(x, 196);
                    Stroke("605CA093", 1.2, "M-4,-4 L4,4 M-4,4 L4,-4");
                    Oval(Ink("C4F8D7"), 0, 0, 2, 2, "46999A", .8);
                    d.Pop();
                }
                if (time >= 2) Glow("8EFFAF52", 47, 180, 62, 65);
            }

            private void Bed()
            {
                Glow("52812241", 531, 215, 148, 83);
                Glow("B06F3144", 508, 242, 147, 19);
                Shape(Fade("FFCF88", "E3985D", "B15D53"),
                    "M542,204 V171 Q541,149 557,149 Q583,140 593,154 V220Z", Wood, 1.5);
                Stroke("FFE39B", 2.3, "M547,176 Q544,155 560,153 Q584,145 592,160");
                foreach (int x in new[] { 428, 565, 588 })
                {
                    Box(Fade("9C4A4D", "D17D52"), x, 211, 11, 33, 3.5, Wood, 1.4);
                    Line("F2A163", 1.2, x + 2, 232, x + 2, 240);
                }
                Box(Fade("FFDE9C", "E9A15F", "B8664A"), 410, 204, 190, 26, 3.2, Wood, 1.4);
                Line("FEDB98", 1.6, 414, 215, 599, 215);
                Stroke("B66549", 1, "M423,224 Q465,220 477,224 M560,222 Q571,220 594,221");
                Box(Fade("FFFEEB", "FFF3D9", "EAA291"), 417, 183, 177, 30, 10, "B96066", 1.25);
                Shape(Fade("FFF9DD", "FFD6C6"), "M509,187 L531,160 Q536,152 555,158 L569,156 Q566,169 557,183 Q551,194 522,191Z",
                    "B76865", 1.3);
                Stroke("EEA19A", 1.2, "M537,157 Q538,164 534,167 M565,158 Q559,163 558,169");
                Shape(Fade("FFFBEC", "FFDEDC", "F5AEAA"), "M516,186 Q525,178 535,172 Q544,166 560,169 L579,166 " +
                    "Q583,176 573,191 Q567,202 543,195 L526,195Z", "AC5963", 1.3);
                Stroke("FFFFF4", 1.65, "M536,177 Q543,173 556,173 L574,170");
                Stroke("CE7D7A", 1.2, "M576,168 Q569,173 573,181 M563,194 Q562,189 569,185");

                // A cloud-shaped bolster peeks over the turned-down duvet.
                Shape(Fade("FFFDE5", "FFE1AC"), "M483,188 Q477,169 493,169 Q501,146 519,165 " +
                    "Q536,159 536,175 Q546,182 535,192Z", "C37B5F", 1.2);
                foreach (int x in new[] { 503, 519 })
                {
                    Oval(Ink("674457"), x, 174, 1.65, 2.25);
                    Oval(Ink("FFFFFF"), x + .45, 173.3, .63, .67);
                }
                Oval(Ink("FFAEA4"), 498, 177, 3, 1.45);
                Oval(Ink("FFAEA4"), 524, 177, 3, 1.45);
                Stroke("845267", 1.15, "M508,176 Q511,180 514,176");

                Shape(Fade("BCDAFE", "8C9CEF", "6875CB", "8E92E5"), "M409,217 Q408,184 431,180 " +
                    "Q464,173 500,180 Q523,179 533,194 Q538,206 535,221 Q525,227 505,224 " +
                    "Q486,232 458,225 Q438,230 424,225 L410,224Z", "545798", 1.4);
                Patch("5B3C4DB3", "M428,224 Q425,215 436,199 Q431,214 436,226Z M457,225 Q460,206 468,201 " +
                    "Q460,214 468,226Z M498,226 Q496,199 506,197 Q503,207 512,224Z");
                Stroke("E4EDFF", 1.35, "M419,219 Q438,225 458,220 Q482,226 505,219 Q529,223 535,216");
                Stroke("F8FEFB", 1.3, "M422,189 Q458,183 492,189");
                foreach (int x in new[] { 440, 472, 511 })
                {
                    Place(x, x == 472 ? 212 : 201, .65, .65, x * 3 % 32);
                    Shape(Ink("FFECB0"), StarPath);
                    d.Pop();
                }
                Glint("EFEFFF", 454, 211, 3.6);
                Glint("FFFFF7", 484, 196, 3.6);
                Glint("FFDD8B", 436, 213, 2.2);
                Glint("FFECB0", 494, 210, 3);
                Shape(Fade("EBF6FF", "ABC4FC"), "M492,179 Q516,171 534,187 Q545,197 544,222 " +
                    "Q536,227 525,226 Q529,206 519,194 Q513,187 492,186 Q488,182 492,179Z", "545798", 1.2);
                Stroke("FFFFFF", 1.6, "M502,179 Q530,181 535,197 Q539,209 538,220");
                Box(Fade("FFD787", "EC9E62", "C46D4C"), 583, 154, 14, 90, 4.2, Wood, 1.3);
                Line("FFD790", 1.5, 586, 160, 586, 234);
                Oval(Fade("FFEDA2", "F7BA65", "CD7253"), 590, 152, 9, 9, Wood, 1.2);
                Oval(Ink("FFF2BA"), 587, 149, 2, 2);
                if (time >= 2)
                {
                    Glow("76FF9256", 571, 165, 90, 73);
                    indoors = false;
                    Stroke("C6FFCF8A", 1.2, "M548,158 Q555,155 569,156 M563,172 L578,167 M583,148 Q588,141 596,147");
                    Stroke("99F5D8FF", 1, "M478,177 Q490,178 501,179 M525,179 Q542,189 543,207");
                    indoors = true;
                }
            }

            private void Leaf(double x, double y, double tilt, double scale)
            {
                Place(x, y, scale, scale, tilt);
                Shape(Fade("ABD976", "57BB8A", "23857B"), "M0,0 C-15,-3 -11,-23 0,-32 C13,-16 12,-5 0,0Z",
                    "327878", 1.2);
                Patch("8FABEC91", "M-1,-3 Q-13,-10 0,-31 Q-3,-16 -1,-3Z");
                Stroke("428B71", 1.05, "M0,0 Q-2,-14 0,-25 M-1,-13 L-6,-18 M-1,-9 L6,-14");
                d.Pop();
            }

            private void Plant()
            {
                Oval(Ink("61904242"), 397, 252, 29, 5);
                Stroke("3B8267", 2.5, "M397,224 Q392,192 377,181 M399,224 Q392,196 399,172 " +
                    "M400,221 Q410,195 422,189 M403,221 Q408,179 420,174 M394,221 Q390,205 374,199");
                Leaf(382, 185, -39, .92);
                Leaf(397, 181, -7, 1.04);
                Leaf(416, 178, 36, .83);
                Leaf(409, 201, 60, 1.06);
                Leaf(402, 195, -53, .87);
                Leaf(385, 204, -62, 1.04);
                Leaf(398, 215, 20, .96);
                Shape(Fade("C46649", "F1A163", "E18B5D"), "M376,219 H420 L414,247 Q411,254 398,254 " +
                    "Q382,254 381,246Z", Wood, 1.4);
                Stroke("FFDC91", 2, "M381,232 Q397,237 416,232 M383,242 Q398,247 414,242");
                Stroke("FFE6B5", 1.3, "M382,236 L387,243 393,236 399,244 405,236 411,243 416,236");
                Box(Fade("FFF1B4", "EDA16B"), 374, 216, 48, 11, 5.1, Wood, 1.3);
                Oval(Ink("8C5540"), 398, 217, 22, 3, "FFE1A3", 1.3);
                Leaf(398, 216, -72, .83);
                Leaf(398, 215, 80, .84);
                Leaf(400, 212, -36, .64);
            }
        }
    }
}
