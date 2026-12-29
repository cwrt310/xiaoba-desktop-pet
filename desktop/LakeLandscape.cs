using System;
using System.Windows;
using System.Windows.Media;

namespace XiaobaDesktop
{
    // The fishing overlay shares this 600 x 280 coordinate system. Keep the
    // pier's walking surface at y=183..201 and the middle of the lake quiet.
    internal static class LakeLandscape
    {
        private static readonly Lazy<DrawingImage> Scene = new Lazy<DrawingImage>(Paint);

        internal static DrawingImage Image() { return Scene.Value; }

        private static Color ColorOf(string hex)
        {
            return (Color)ColorConverter.ConvertFromString("#" + hex);
        }

        private static SolidColorBrush Ink(string hex)
        {
            return new SolidColorBrush(ColorOf(hex));
        }

        private static LinearGradientBrush Bands(params string[] colors)
        {
            var brush = new LinearGradientBrush { EndPoint = new Point(0, 1) };
            for (int i = 0; i < colors.Length; i++)
                brush.GradientStops.Add(new GradientStop(ColorOf(colors[i]), (double)i / (colors.Length - 1)));
            return brush;
        }

        private static void Shape(DrawingContext d, Brush brush, string path)
        {
            d.DrawGeometry(brush, null, Geometry.Parse(path));
        }

        private static void Line(DrawingContext d, Brush brush, double width, double x, double y, double x2, double y2)
        {
            var pen = new Pen(brush, width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            d.DrawLine(pen, new Point(x, y), new Point(x2, y2));
        }

        private static void Oval(DrawingContext d, Brush brush, double x, double y, double rx, double ry)
        {
            d.DrawEllipse(brush, null, new Point(x, y), rx, ry);
        }

        private static void Glow(DrawingContext d, string color, double x, double y, double rx, double ry)
        {
            var center = ColorOf(color);
            Oval(d, new RadialGradientBrush(center, Color.FromArgb(0, center.R, center.G, center.B)), x, y, rx, ry);
        }

        private static void Place(DrawingContext d, double x, double y, double sx, double sy)
        {
            d.PushTransform(new MatrixTransform(sx, 0, 0, sy, x, y));
        }

        private static DrawingImage Paint()
        {
            var landscape = new DrawingGroup();
            var shore = new DrawingGroup();
            using (var d = shore.Open())
                Mountains(d);
            using (var d = landscape.Open())
            {
                d.PushClip(new RectangleGeometry(new Rect(0, 0, 600, 280)));
                Sky(d);
                d.DrawDrawing(shore);
                Water(d, shore);
                Pier(d);
                Banks(d);
                d.Pop();
            }
            var image = new DrawingImage(landscape);
            image.Freeze();
            return image;
        }

        private static readonly Geometry Star = Geometry.Parse(
            "M0,-1 Q.04,-.08 .74,0 Q.04,.08 0,1 Q-.04,.08 -.74,0 Q-.04,-.08 0,-1Z");

        private static void Shine(DrawingContext d, double x, double y, double size)
        {
            Glow(d, "54C4F5FF", x, y, size * 2.4, size * 2.4);
            Place(d, x, y, size, size);
            d.DrawGeometry(Ink("FFFFF4"), null, Star);
            d.Pop();
        }

        private static void Sky(DrawingContext d)
        {
            d.DrawRectangle(Bands("1B225C", "3C4FA2", "8076C9", "EEA4BD", "FFD894"),
                null, new Rect(0, 0, 600, 144));
            Glow(d, "7F509BFF", 405, 37, 175, 85);
            Glow(d, "CCFFBA8F", 315, 130, 180, 55);
            Glow(d, "4856AFFF", 49, 34, 130, 75);

            // A sparse band of stardust follows the arc of the sky.
            var random = new Random(831);
            var stars = new[] { Ink("72D0E4FF"), Ink("B9FFF2DD"), Ink("8BD4FAFF") };
            for (int i = 0; i < 185; i++)
            {
                double x = random.NextDouble() * 600;
                double y = i < 98 ? random.NextDouble() * 85 :
                    76 - x * .22 + 26 * (random.NextDouble() + random.NextDouble() - 1);
                double r = .26 + random.NextDouble() * .6;
                if (y > 0) Oval(d, stars[i % 3], x, y, r, r);
            }
            Shine(d, 54, 33, 4.6);
            Shine(d, 166, 17, 3.5);
            Shine(d, 213, 53, 4.8);
            Shine(d, 260, 27, 2.9);
            Shine(d, 382, 29, 5.4);
            Shine(d, 421, 60, 3.3);
            Shine(d, 525, 24, 4.1);
            Shine(d, 559, 51, 2.8);
            var trail = new LinearGradientBrush(ColorOf("FFFAD7"), ColorOf("008EECFF"), 0);
            Shape(d, trail, "M278,49 L361,7 L279,50Z");
            Shine(d, 279, 49, 3.4);

            Glow(d, "65FFF2CA", 465, 55, 65, 65);
            Glow(d, "64FFE4AA", 465, 55, 32, 32);
            Shape(d, Bands("FFFFF0", "FFF0B6"),
                "M466,35 A20,20 0 1 0 484,62 A18.8,18.8 0 0 1 466,35Z");
            Shine(d, 479, 43, 4.4);

            var vapor = Bands("697975C0", "B5EFA8C8", "D6FFD4BD");
            Shape(d, vapor, "M-3,46 Q8,38 28,44 Q42,32 55,48 Q68,46 74,54 Q91,51 105,57 " +
                "L155,61 Q90,60 63,57 L-3,59Z M144,65 L177,66 185,68 113,67Z");
            Shape(d, vapor, "M610,28 Q592,24 580,35 Q562,32 557,43 Q548,41 539,47 " +
                "L499,52 558,50 610,45Z M499,56 L527,53 549,54Z");
            Shape(d, Bands("8AA580CC", "C8F5ACC4", "E7FFD4B4"),
                "M602,62 Q572,57 565,66 Q552,59 538,71 Q523,68 514,75 L474,79 427,82 " +
                "Q469,86 491,84 L602,83Z M388,87 L454,86 474,88 420,90Z " +
                "M103,76 Q159,73 177,79 Q206,74 220,84 L295,88 L258,90 163,86Z");
            Shape(d, Ink("A3FFE0C6"), "M234,94 L282,93 319,96 281,96Z M321,86 L358,84 390,85Z " +
                "M356,99 L422,96 463,98Z M176,69 L211,71 228,70Z M514,61 L569,56 575,57Z");
        }

        // A single silhouette is reused at different sizes on both shores.
        private static readonly Geometry Fir = Geometry.Parse(
            "M0,-40 L-2,-33 -1,-34 Q-2,-30 -5,-27 L-2,-28 Q-3,-25 -7,-22 L-3,-23 " +
            "Q-4,-20 -8,-17 L-6,-17 -9,-15 -4,-16 Q-6,-12 -10,-10 L-6,-10 -8,-8 " +
            "-4,-9 -11,-4 -6,-5 -8,-3 -1,-5 -1,0 1,0 1,-5 9,-3 6,-6 11,-5 4,-11 " +
            "9,-9 6,-12 10,-11 4,-17 9,-16 3,-23 7,-22 Q4,-25 3,-28 L5,-27 1,-34 2,-33Z");

        private static void Pine(DrawingContext d, Brush brush, double x, double y, double height, double aspect)
        {
            Place(d, x, y, height / 40 * aspect, height / 40);
            d.DrawGeometry(brush, null, Fir);
            d.Pop();
        }

        private static void Mountains(DrawingContext d)
        {
            Shape(d, Bands("A17ABB", "D9A0BD"),
                "M0,94 L91,79 177,107 207,97 224,103 245,95 258,96 276,85 282,87 293,78 " +
                "307,89 312,88 345,108 364,102 372,104 394,93 399,95 418,85 449,105 " +
                "479,91 517,103 600,84 600,143 0,143Z");
            Shape(d, Bands("FFBCAE", "05FFD9B4"),
                "M292,78 L306,89 312,88 345,108 333,111 312,98 316,105 298,91 303,102 " +
                "290,88 284,94Z M418,85 L449,105 419,99 420,94 408,101Z M276,85 L282,87 263,98Z");
            Shape(d, Bands("746AB1", "BA91C6"),
                "M0,76 L74,63 131,92 164,85 207,105 237,102 248,108 266,104 302,117 " +
                "328,109 354,113 364,109 394,115 417,107 450,101 477,90 503,97 533,80 " +
                "600,65 600,143 0,143Z");
            Shape(d, Bands("595DA7", "9184C8"),
                "M0,68 Q51,60 105,87 L128,87 194,115 228,108 261,118 284,115 338,127 " +
                "369,125 392,120 413,121 454,108 474,108 512,91 543,97 600,59 600,144 0,144Z");
            Glow(d, "A7FFBCAC", 338, 139, 184, 27);
            Shape(d, Bands("374C94", "726EAF"), "M0,89 L72,87 126,108 171,109 203,119 250,124 " +
                "291,133 343,139 378,134 406,133 441,121 518,104 575,83 600,83 600,144 0,144Z");
            var random = new Random(107);
            Brush pine = Ink("424F91");
            for (double x = 0; x < 600; x += 2.8 + random.NextDouble() * 4)
            {
                double depth = Math.Abs(x - 355) / 310;
                if (depth > .23) Pine(d, pine, x, 143, 4 + depth * (8 + random.NextDouble() * 28), 1.2);
            }
            Shape(d, Bands("304077", "263A71"), "M0,98 Q78,93 171,131 L239,138 265,143 0,144Z " +
                "M600,109 Q554,121 530,132 L477,138 462,143 600,144Z");
            pine = Bands("263369", "263A71");
            for (int i = 0; i < 45; i++)
            {
                double x = i * 4.8;
                Pine(d, pine, x, 143, 6 + (220 - x) * (.06 + .23 * random.NextDouble()), .94);
            }
            Pine(d, pine, 579, 142, 83, .91);
            Pine(d, pine, 565, 141, 63, 1.1);
            Pine(d, pine, 544, 141, 44, 1.08);
            Pine(d, pine, 502, 142, 36, .86);
            Pine(d, pine, 484, 144, 19, .91);
            Cottage(d);
            var near = Bands("182757", "183461");
            Pine(d, near, 597, 148, 98, .94);
            Pine(d, near, 565, 146, 40, .86);
            Pine(d, near, 495, 147, 22, 1);
            Pine(d, near, 7, 150, 106, .92);
            Pine(d, near, 37, 150, 83, .84);
            Pine(d, near, 54, 150, 62, .92);
            Shape(d, Ink("172D58"), "M460,143 Q486,140 510,138 L562,138 600,128 600,144Z " +
                "M0,125 Q60,130 86,144 L0,144Z");
            Shape(d, Bands("6165A8", "434F8A"), "M228,138 L244,135 267,137 279,136 317,141 " +
                "360,142 418,136 435,137 468,132 460,144 220,144Z");
            Shape(d, Ink("343F79"), "M262,143 L262,139 269,135 278,137 281,140 281,143Z " +
                "M395,143 L395,140 401,136 405,138 410,135 416,139 416,143Z M429,143 V139 L433,136 441,139 V143Z " +
                "M294,143 L300,137 306,141 306,143Z M231,143 V137 L237,133 243,137 V143Z");
            var lamp = Ink("FFE6A4");
            foreach (int x in new[] { 201, 212, 217, 238, 269, 276, 300, 401, 411, 434, 491, 558, 578 })
            {
                double y = x < 250 ? 137 : 140;
                Glow(d, "76FFA06B", x, y, 6, 4);
                Oval(d, lamp, x, y, 1.1, .75);
            }
        }

        private static void Cottage(DrawingContext d)
        {
            Shape(d, Bands("06FFD9DE", "A2FFE7D4"), "M532,106 C528,97 549,102 541,93 " +
                "C535,86 560,94 562,81 C570,97 542,89 545,95 C549,102 534,99 535,106Z");
            var frame = Ink("35294C");
            Shape(d, frame, "M531,110 L531,103 537,103 537,117Z M529,105 V102 H539 V105Z");
            Shape(d, Bands("C26458", "552F4A"), "M508,123 L520,109 534,124 534,139 508,139Z");
            Shape(d, Bands("35264B", "904758"), "M533,123 L554,122 554,139 533,139Z");
            Shape(d, Bands("895175", "443465", "251F47"), "M503,126 L520,106 541,107 559,125 " +
                "L533,126 520,112 506,127Z");
            Shape(d, Ink("F7A57F"), "M502,125 L519,105 542,106 542,108 520,108 506,125Z");
            Shape(d, Ink("AE6573"), "M520,108 L535,124 558,124 557,126 534,126Z");
            Glow(d, "AAFF8B4E", 521, 132, 27, 19);
            Glow(d, "88FF9555", 545, 132, 16, 12);
            var light = Bands("FFFACA", "FFAF4F");
            Oval(d, light, 520, 120, 2.15, 2.15);
            foreach (int x in new[] { 511, 523, 536, 545 })
            {
                d.DrawRectangle(light, new Pen(frame, .8), new Rect(x, 127, 6, 8));
                Line(d, frame, .7, x + 3, 127, x + 3, 135);
                Line(d, frame, .7, x, 130, x + 6, 130);
            }
            Shape(d, Ink("261E40"), "M505,138 H556 V140 H505Z M519,128 H522 V138 H519Z");
        }

        private static void Water(DrawingContext d, DrawingGroup shore)
        {
            d.PushClip(new RectangleGeometry(new Rect(0, 143, 600, 137)));
            d.DrawRectangle(Bands("758ACA", "436FA8", "225793", "1B4078", "151F50"),
                null, new Rect(0, 143, 600, 137));
            Glow(d, "9A299AB1", 372, 203, 205, 83);
            Glow(d, "E8FFBDAD", 330, 140, 172, 36);

            // Flip and compress the same drawing, fading it into the deeper water.
            var mask = Bands("C8FFFFFF", "14FFFFFF", "00FFFFFF");
            mask.MappingMode = BrushMappingMode.Absolute;
            mask.StartPoint = new Point(0, 143);
            mask.EndPoint = new Point(0, 194);
            d.PushOpacityMask(mask);
            Place(d, 0, 143 * 1.75, 1, -.75);
            d.DrawDrawing(shore);
            d.Pop();
            d.Pop();

            Glow(d, "604CD4EA", 455, 168, 78, 72);
            Glow(d, "694466AB", 290, 174, 143, 22);
            Glow(d, "8FFFEBAE", 465, 147, 30, 44);
            Glow(d, "90FFB774", 531, 145, 34, 31);
            Shape(d, Ink("63FFCDC4"), "M264,144 L376,143 405,144 323,145Z " +
                "M279,147 L330,146 316,147Z M331,148 L377,147 388,148Z");
            var random = new Random(402);
            var water = new[] { Ink("40EFD9FD"), Ink("4588E1EF"), Ink("3B1D3874"), Ink("30ABC9FF") };
            for (int i = 0; i < 206; i++)
            {
                double x = random.NextDouble() * 600;
                double depth = random.NextDouble();
                double y = 143 + depth * depth * 137;
                double r = 1 + random.NextDouble() * (9 + depth * 15);
                if (x > 276 && x < 479 && y > 165 && y < 245) r *= .36;
                Oval(d, water[i % 4], x, y, r, .3 + .55 * depth);
            }
            var silver = Ink("ACD7FAFF");
            var moonlight = Ink("DEFFF6C9");
            var gold = Ink("B4FFCB82");
            var copper = Ink("60FFAE8A");
            for (int i = 0; i < 48; i++)
            {
                double t = random.NextDouble();
                double x = 462 + t * 27 + (random.NextDouble() - .5) * (20 + 36 * t);
                double y = 144 + t * t * 105;
                Oval(d, t < .47 ? moonlight : t > .71 ? water[1] : silver,
                    x, y, 1 + 9 * random.NextDouble(), .35 + random.NextDouble() * .55);
            }
            foreach (double x in new[] { 212, 238, 273, 401, 412, 514, 527, 538, 548, 578 })
                for (int i = 0; i < (x > 500 ? 7 : 3); i++)
                    Oval(d, i < 4 ? gold : copper,
                        x + random.NextDouble() * 6 - 3, 144 + random.NextDouble() * 2 + i * i * .46,
                        1 + random.NextDouble() * 3.7, .42 + random.NextDouble() * .4);
            Shine(d, 447, 152, 3.3);
            Shine(d, 482, 168, 3.7);
            Shine(d, 498, 191, 2.8);
            Shine(d, 262, 180, 2.7);
            Shine(d, 225, 215, 3.9);
            d.Pop();
        }

        private static void Pier(DrawingContext d)
        {
            Glow(d, "CF131943", 95, 223, 149, 32);
            Shape(d, Bands("75131642", "05122759"), "M0,218 L205,224 192,237 214,240 118,243 121,255 0,254Z");
            var dark = Ink("261F43");
            var timber = Bands("291F41", "5A3545", "39253E");
            foreach (int x in new[] { 47, 177 })
            {
                PierSupport(d, x, timber);
                Oval(d, Ink("4D0E1B49"), x, 233, 27, 3);
                Oval(d, Ink("715FBADE"), x - 2, 235, 20, .65);
                Oval(d, Ink("7A9CDAFF"), x + 12, 232, 8, .53);
                Oval(d, Ink("769CE4F8"), x - 9, 238, 7, .53);
            }
            Shape(d, dark, "M0,188 L187,188 200,201 199,209 195,212 0,212Z");
            Shape(d, Bands("8B4F54", "44293E"), "M0,202 L200,201 198,209 0,209Z");
            Shape(d, Ink("3F2540"), "M0,181.7 L187,181.7 201,202.5 0,202.5Z");
            var shades = new[] { "BB7767", "BC766A", "AD6F68", "BF806E", "C28271", "B8746B", "AC6C62", "B67566" };
            var edge = Ink("EBA37E");
            var grain = Ink("81643B4E");
            var random = new Random(25);
            d.PushTransform(new MatrixTransform(1, 0, .65, 1, -119, 0));
            var ends = new[] { -11, 15, 39, 67, 90, 114, 141, 164, 187 };
            for (int i = 0; i < shades.Length; i++)
            {
                double a = ends[i], b = ends[i + 1] - 1;
                var board = Bands("E6A689", shades[i], i % 3 == 0 ? "925563" : "A46160");
                d.DrawRoundedRectangle(board, null, new Rect(a, 183, b - a, 18), 1, 1);
                Line(d, edge, .9, a + 1, 200, b - .7, 200);
                Line(d, edge, .7, a + .8, 184, a + .8, 199);
                Line(d, dark, 1.25, b, 202, b - 4.5, 209);
                for (int j = 0; j < 5; j++)
                {
                    double x = a + 2 + random.NextDouble() * (b - a - 4);
                    double y = 184 + random.NextDouble() * 9;
                    Oval(d, j % 2 == 0 ? grain : Ink("83EDB38A"), x, y + 3, .55, 1.7 + random.NextDouble() * 3);
                }
                Oval(d, dark, b - 4, 197, 1.3, .8);
                Oval(d, edge, b - 4, 196.6, .8, .37);
            }
            d.Pop();
            Shape(d, Ink("80351E34"), "M1,205 L48,204 36,206Z M89,208 L100,205 134,206 110,206Z M142,206 L166,204 155,206Z");
            Shape(d, timber, "M168,193 L186,193 185,215 Q178,220 169,215Z");
            Oval(d, dark, 177, 193, 9.5, 3.6);
            Oval(d, Ink("E59D79"), 177, 193, 8.5, 2.7);
            Oval(d, Ink("9C5756"), 177, 193, 5.4, 1.5);
            Oval(d, edge, 176, 193, 3, .75);
            Shape(d, Ink("785059"), "M170,197 L173,197 172,215 170,214Z");
            Shape(d, Ink("D58B63"), "M167,199 Q177,202 187,198 L187,201 Q177,205 167,202Z " +
                "M167,203 Q177,206 187,202 L187,205 Q177,209 167,206Z");

            // The little dock lantern picks up the cottage's amber light.
            Glow(d, "F8FFBD5D", 38, 191, 48, 10);
            Glow(d, "93FFAD4A", 38, 173, 46, 44);
            Glow(d, "A6FFB654", 37, 174, 23, 22);
            Oval(d, Ink("A130273E"), 37, 191, 15, 2);
            var lamp = Ink("3A2638");
            d.DrawEllipse(null, new Pen(lamp, 1.5), new Point(37, 161), 4.5, 5);
            Shape(d, lamp, "M25,169 Q28,168 34,161 L40,161 Q44,167 49,169 L48,171 46,171 " +
                "45,185 48,188 48,191 26,191 26,188 29,185 28,171 25,171Z");
            Shape(d, Bands("FF9239", "FFFAB9", "FFC24D"), "M30,171 H44 L43,185 H31Z");
            Shape(d, Ink("FFFFDB"), "M37,176 Q43,183 37,184 Q32,183 37,176Z");
            Shape(d, Ink("844F2628"), "M32,171 H34 V185 H33Z M40,171 H42 L41,185 H40Z");
            Shape(d, Ink("FFA758"), "M32,164 L37,162 44,168 37,166Z M27,188 L46,187 47,188Z");
            Glow(d, "59FFBE50", 37, 177, 20, 20);
        }

        private static void PierSupport(DrawingContext d, int x, Brush timber)
        {
            Place(d, x, 207, 1, 1);
            Shape(d, Ink("231C3E"), "M-28,2 L-21,2 0,15 19,1 23,2 5,20 -8,20Z");
            Shape(d, timber, "M-8,0 H8 L7,25 Q0,28 -7,25Z");
            Shape(d, Ink("261D3C"), "M-8,1 H8 V6 L-3,7 -2,26 -7,26Z");
            Shape(d, Ink("A95F5F"), "M6,6 L7,6 7,24 5,24Z");
            d.Pop();
        }

        private static void Banks(DrawingContext d)
        {
            Lily(d, 494, 253, 1);
            Lily(d, 129, 259, -.7);
            Shape(d, Bands("22426A", "0E1438"),
                "M0,226 Q23,219 42,242 Q56,236 79,258 Q102,260 102,267 L160,280 0,281Z " +
                "M600,215 Q575,206 555,238 Q532,242 520,269 L445,281 600,281Z");
            var grass = Bands("276F82", "122247");
            var purple = Bands("534F99", "191F4E");
            var near = Bands("141B40", "0A1331");
            Tuft(d, grass, 0, 246, 1.25);
            Tuft(d, purple, 55, 267, -.82);
            Tuft(d, grass, 89, 279, .79);
            Tuft(d, grass, 582, 249, -1.5);
            Tuft(d, purple, 548, 260, .83);
            Tuft(d, grass, 520, 274, -.7);
            var stalk = Ink("181A40");
            Shape(d, stalk, "M554,264 Q558,226 571,208 Q560,230 558,264Z " +
                "M569,262 Q580,230 578,193 Q584,222 572,262Z M20,261 Q19,233 9,210 Q21,227 23,261Z");
            Line(d, stalk, 4.4, 578, 189, 579, 201);
            Line(d, stalk, 4.1, 573, 204, 568, 214);
            Line(d, stalk, 4.1, 7, 205, 12, 217);
            Line(d, Ink("936475"), 1.2, 577, 189, 577.5, 194);
            Line(d, Ink("936475"), 1.2, 572, 205, 570, 209);
            Tuft(d, near, 16, 277, -1.25);
            Tuft(d, near, 58, 289, 1.1);
            Tuft(d, near, 126, 288, -.62);
            Tuft(d, near, 594, 273, .95);
            Tuft(d, near, 556, 285, -1.23);
            Tuft(d, near, 492, 293, .73);
            Shape(d, near, "M0,242 Q31,274 87,272 Q141,278 177,280 H0Z M600,248 Q565,275 514,274 L452,281 H600Z");
            foreach (var p in new[] { new Point(14, 169), new Point(25, 224), new Point(39, 249),
                new Point(74, 232), new Point(174, 264), new Point(460, 261), new Point(521, 230),
                new Point(544, 249), new Point(555, 199), new Point(588, 179), new Point(597, 233) })
            {
                double r = p.X % 3 == 0 ? 1 : 1.55;
                Glow(d, "75FFEC76", p.X, p.Y, 8 * r, 8 * r);
                Oval(d, Ink("FFF9AC"), p.X, p.Y, r, r);
            }
        }

        private static readonly Geometry Grass = Geometry.Parse(
            "M-29,4 Q-34,-5 -43,-8 Q-32,-9 -25,-5 Q-35,-17 -42,-20 Q-28,-18 -18,-7 " +
            "Q-22,-20 -31,-28 Q-21,-24 -12,-12 Q-13,-29 -23,-36 Q-10,-30 -6,-14 " +
            "Q-6,-30 0,-43 Q-3,-29 0,-18 Q6,-32 16,-37 Q5,-24 6,-9 Q10,-20 21,-24 " +
            "Q15,-18 14,-10 Q29,-23 34,-21 Q23,-15 21,-8 Q30,-13 40,-10 Q26,-8 23,1Z");

        private static void Tuft(DrawingContext d, Brush brush, double x, double y, double scale)
        {
            Place(d, x, y, scale, Math.Abs(scale));
            d.DrawGeometry(brush, null, Grass);
            d.Pop();
        }

        private static void Lily(DrawingContext d, double x, double y, double scale)
        {
            Place(d, x, y, scale, Math.Abs(scale));
            Oval(d, Ink("63142252"), 4, 4, 38, 4);
            Shape(d, Bands("3AA5AB", "195270"), "M-10,1 A14,4 0 1 1 -13,4 L-24,2Z " +
                "M18,3 A18,5 0 1 1 15,0 L3,2Z M43,-7 A10,3 0 1 1 42,-5 L36,-6Z");
            Shape(d, Bands("FFCECF", "DA6497"), "M0,1 Q-10,-1 -10,-9 L-4,-6 Q-3,-12 0,-15 " +
                "Q4,-11 4,-7 L10,-10 Q10,-3 0,1Z");
            Shape(d, Bands("FFFAEB", "F99BB9"), "M0,1 Q-10,1 -13,-5 L-4,-4 Q-2,-9 0,-10 " +
                "Q3,-6 3,-4 L13,-6 Q9,1 0,1Z");
            Oval(d, Ink("FFE78D"), 0, -3, 2.5, 1.3);
            Line(d, Ink("5AB3D2FF"), 1, -19, 7, 6, 7);
            Line(d, Ink("7BD8E9FF"), 1, 9, 6, 29, 6);
            d.Pop();
        }
    }
}
