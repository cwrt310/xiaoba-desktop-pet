using System;
using System.Windows;
using System.Windows.Media;

namespace XiaobaDesktop
{
    internal static class LakeFish
    {
        private static readonly DrawingImage[,] Cache = new DrawingImage[6, 2];

        internal static DrawingImage Image(int index, bool silhouette = false)
        {
            if (index < 0 || index >= Cache.GetLength(0)) throw new ArgumentOutOfRangeException("index");
            int variant = silhouette ? 1 : 0;
            lock (Cache)
            {
                if (Cache[index, variant] != null) return Cache[index, variant];
                var group = new DrawingGroup();
                using (var context = group.Open())
                {
                    // A fixed frame keeps the full-colour fish and its outline registered.
                    context.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 100, 72));
                    new Illustrator(context, silhouette).Draw(index);
                }
                var image = new DrawingImage(group);
                image.Freeze();
                Cache[index, variant] = image;
                return image;
            }
        }

        private sealed class Illustrator
        {
            private readonly DrawingContext canvas;
            private readonly Brush shadow;

            internal Illustrator(DrawingContext context, bool silhouette)
            {
                canvas = context;
                if (silhouette) shadow = Paint("#BED1DF");
            }

            internal void Draw(int index)
            {
                switch (index)
                {
                    case 0: Goldfish(); break;
                    case 1: Bass(); break;
                    case 2: Koi(); break;
                    case 3: Puffer(); break;
                    case 4: Betta(); break;
                    case 5: Ray(); break;
                }
            }

            private static Color Tint(string hex) { return (Color)ColorConverter.ConvertFromString(hex); }
            private static Brush Paint(string hex) { return new SolidColorBrush(Tint(hex)); }

            private static Brush Fade(string from, string to, double angle = 90)
            {
                return new LinearGradientBrush(Tint(from), Tint(to), angle);
            }

            private static Pen Stroke(Brush brush, double width)
            {
                return new Pen(brush, width) { LineJoin = PenLineJoin.Round,
                    StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            }

            // Only outlined shapes define the silhouette. Small details disappear in the album.
            private void Shape(Brush fill, string edge, string path, double width = 2.15)
            {
                canvas.DrawGeometry(shadow ?? fill, Stroke(shadow ?? Paint(edge), width), Geometry.Parse(path));
            }

            private void Patch(string color, string path)
            {
                if (shadow == null) canvas.DrawGeometry(Paint(color), null, Geometry.Parse(path));
            }

            private void Line(string color, double width, string path)
            {
                if (shadow == null) canvas.DrawGeometry(null, Stroke(Paint(color), width), Geometry.Parse(path));
            }

            private void Dot(string color, double x, double y, double rx, double ry)
            {
                if (shadow == null) canvas.DrawEllipse(Paint(color), null, new Point(x, y), rx, ry);
            }

            private void Star(string color, double x, double y, double radius)
            {
                if (shadow != null) return;
                canvas.PushTransform(new TranslateTransform(x, y));
                canvas.PushTransform(new ScaleTransform(radius * .8, radius));
                Patch(color, "M0 -1 Q.12 -.1 1 0 Q.12 .1 0 1 Q-.12 .1 -1 0 Q-.12 -.1 0 -1 Z");
                canvas.Pop();
                canvas.Pop();
            }

            private void Eye(double x, double y, double scale, string iris)
            {
                if (shadow != null) return;
                canvas.PushTransform(new TranslateTransform(x, y));
                canvas.PushTransform(new ScaleTransform(scale, scale));
                Dot("#FFFFF9", 0, 0, 7.1, 7.9);
                Dot("#2C2345", -.25, 0, 5.8, 6.65);
                Dot(iris, -.2, 2.4, 4.65, 3.55);
                Dot("#27213F", -.55, -.9, 4.7, 5.3);
                Dot("#FFFFFF", -2.25, -2.8, 2.02, 2.02);
                Dot("#FFFFFF", 2.7, 1.7, .99, .99);
                canvas.Pop();
                canvas.Pop();
            }

            private void Goldfish()
            {
                const string ink = "#9D4828";
                var fin = Fade("#FFF68223", "#D7FFDB59", 0);
                Shape(fin, ink, "M52 35 C65 31 67 6 91 8 Q98 8 95 15 Q92 19 96 23 C101 31 88 37 81 36 C96 42 97 56 88 56 C81 56 86 67 73 63 Q62 59 54 42 Z");
                Patch("#DEFF8342", "M56 35 C68 27 70 18 85 15 Q76 21 74 28 Q86 25 94 20 Q87 31 72 33 Q80 34 84 34 L65 38 Q81 42 88 51 Q80 47 73 47 Q78 54 78 61 Q66 48 57 44 Z");
                Line("#FFFFAC", 1.8, "M60 35 Q78 28 89 16 M63 36 Q80 32 89 30 M61 41 Q71 47 76 55 M65 40 Q78 42 85 47");
                Star("#FFFFE7", 83, 22, 3.9);
                Shape(fin, ink, "M23 20 C29 8 45 2 50 7 C54 11 47 14 54 17 Q59 21 52 28 Z");
                Line("#FFD66A", 2, "M34 17 Q38 12 43 10 M42 18 L46 14");
                Shape(fin, ink, "M28 51 C25 67 40 72 42 55 Q50 69 57 61 Q58 54 50 47 Z");
                Line("#FFCF65", 1.85, "M34 56 L35 62 M47 54 L52 59");
                Shape(Fade("#FF783F", "#FFCE37"), ink, "M61 33 C52 24 46 14 31 14 C15 14 4 26 5 40 C6 54 20 60 36 58 Q52 56 61 42 Q67 42 65 37 Q66 33 61 33 Z");
                Patch("#FFF09D", "M6.4 41 Q14 36 23 42 Q44 53 59 42 Q50 56 35 57 C20 59 8 53 6.4 41 Z");
                Patch("#FFFACC", "M11 49 Q29 57 46 53 Q25 63 11 49 Z");
                Line("#FFE372", 2.1, "M35 24 Q39 28 42 24 M40 31 Q43 35 47 31 M49 29 Q52 33 55 31");
                Line("#FFF6B6", 3.1, "M14 26 Q17 22 23 21");
                Dot("#FFF4BD", 29, 20, 1.65, 1.65);
                Shape(fin, "#B95826", "M34 40 C42 34 53 39 51 44 C49 47 46 44 46 49 C44 55 34 48 34 40 Z", 1.8);
                Line("#FFDD79", 1.55, "M38 41 L47 42 M38 43 L43 47");
                Eye(20, 36, 1, "#C77846");
                Dot("#FF8A66", 25, 45, 5, 2.4);
                Line("#8E3F26", 2.1, "M8 42 Q11 46 14 42");
                Star("#FFFECD", 32, 31, 4.2);
            }

            private void Bass()
            {
                const string ink = "#126253";
                var fin = Fade("#C4F38D", "#D333C8A9", 78);
                Shape(fin, ink, "M62 31 C76 30 83 14 95 17 Q94 28 87 36 Q94 43 95 56 C84 56 76 43 63 42 Z");
                Patch("#AC269E88", "M68 33 Q85 29 91 20 L83 33 L87 31 L83 36 L87 41 L82 39 L90 52 Q80 43 68 40 Z");
                Line("#C6FFCD", 1.55, "M71 34 L86 27 M71 38 L86 46");
                Shape(fin, ink, "M19 22 Q24 11 33 6 L35 14 Q40 8 46 6 L46 15 Q51 11 57 10 L55 18 Q62 16 66 17 L61 29 Z");
                Line("#3CAF83", 1.5, "M29 20 L32 13 M39 20 L43 13 M48 21 L53 16 M56 24 L60 21");
                Shape(fin, ink, "M27 49 Q31 61 42 64 L40 53 Q53 64 65 59 Q60 53 60 45 Z");
                Line("#7FF2AE", 1.6, "M34 54 L38 59 M47 51 L53 56 M52 49 L59 56");
                Shape(Fade("#1BC597", "#A8F4B9", 78), ink, "M5 34 C19 18 35 11 53 21 Q67 32 72 31 Q76 36 72 41 Q66 41 55 49 C40 60 16 56 7 45 L4 41 L8 38 Z");
                Patch("#21937E", "M23 21 Q27 24 29 30 Q34 32 34 18.4 Q39 17.7 43 19 L42 31 Q45 39 49 31 L52 22 Q55 24 58 26 L55 34 Q55 39 59 36 L64 30 L68 32 Q65 40 58 41 Q43 42 32 33 Q27 26 18 24 Z");
                Patch("#D2F785", "M8 35 Q24 28 38 36 C45 40 50 42 72 36.5 Q56 47 40 47 Q25 40 8 39 Z");
                Patch("#F9FFD9", "M6 41 Q25 37 36 43 Q48 49 63 43 Q53 53 37 54 Q15 55 6 41 Z");
                Line("#BBFFE0", 2.6, "M20 25 Q24 22 30 22");
                Dot("#EEFFF2", 36, 23, 1.5, 1.5);
                Dot("#A1FFCF", 40, 30, 1.55, 1.55);
                Dot("#94FFD3", 52, 34, 1.55, 1.55);
                Line("#40AB81", 1.6, "M28 33 Q33 39 29 44 M51 46 Q54 48 56 45");
                Shape(fin, ink, "M34 40 C40 36 50 41 48 46 Q47 49 44 48 Q44 55 36 49 Q33 45 34 40 Z", 1.8);
                Line("#FFFFBB", 1.65, "M37 42 L44 45");
                Eye(19.5, 35, .89, "#40BB9D");
                Dot("#FFAB89", 24, 43, 4.1, 2);
                Line("#125653", 2.1, "M7.6 38 Q10 42 13 39");
                Star("#FAFFE3", 36, 30, 4);
            }

            private void Koi()
            {
                const string ink = "#804557";
                var fin = Fade("#FCEBD1", "#D6FFAAA0", 8);
                Shape(fin, ink, "M65 31 C83 30 76 9 97 9 Q92 15 94 21 Q97 27 85 33 C98 34 91 45 96 50 C84 53 80 43 68 42 Z");
                Patch("#FA6862", "M82 21 Q85 14 94 11 Q90 15 93 22 Q91 26 86 26 Q82 26 82 21 Z M83 41 Q83 36 89 36 C94 38 90 44 94 49 Q86 47 83 41 Z");
                Line("#FFF8D9", 1.9, "M73 34 Q87 30 90 19 M73 37 Q85 38 89 45");
                Shape(fin, ink, "M26 26 Q35 11 51 11 C50 18 61 14 63 26 Z");
                Line("#FA8F74", 1.7, "M39 22 L46 15 M48 23 L53 19");
                Shape(fin, ink, "M21 49 C25 62 32 68 42 64 L38 52 C45 61 55 59 63 57 Q57 53 58 45 Z");
                Line("#FF9B86", 1.65, "M28 55 Q31 60 36 62 M49 53 L56 56");
                Shape(Fade("#FFFDF0", "#DFECF3"), ink, "M7 40 C9 25 26 16 43 20 Q65 30 72 29 Q77 33 74 40 Q62 40 52 49 C37 60 9 58 7 40 Z");
                Patch("#FF635E", "M10 33 C14 25 24 19 37 20 Q42 27 35 29 Q31 32 29 28 Q23 24 20 29 Q17 36 10 33 Z M39 34 Q38 28 44 27 Q46 27 46 22 L61 28 Q65 34 58 35 Q54 36 54 40 Q53 43 48 43 Q45 41 46 37 Q40 39 39 34 Z M64 33 Q67 30 73 31 L74 39 Q69 39 65 41 Q60 40 64 33 Z");
                Patch("#FFFDF1", "M11 47 C29 53 43 44 54 46 Q42 56 26 54 Q15 52 11 47 Z");
                Patch("#F74D51", "M10 44 Q13 41 16 44 Q21 44 21 52 Q13 50 10 44 Z M45 28 Q47 31 51 28 Q56 26 58 32 Q53 31 51 36 Q46 37 45 28 Z");
                Line("#FFB6A2", 1.8, "M48 28 Q50 31 53 29 M53 34 Q55 36 57 33");
                Line("#FFC8B0", 2.6, "M20 26 Q24 23 29 23");
                Dot("#FFFFFF", 33, 24, 1.45, 1.45);
                Dot("#FF6F62", 37.5, 38, 2.6, 2);
                Dot("#FF7563", 58, 39.5, 1.4, 1.4);
                Shape(fin, ink, "M33 44 C41 40 52 45 53 53 Q49 52 46 54 Q37 58 33 44 Z", 1.85);
                Patch("#FF726C", "M42 49 Q45 44 51 52 Q46 52 44 54 Q41 53 42 49 Z");
                Line("#FFFAE3", 1.5, "M37 45 Q41 47 46 50");
                Eye(22, 37, .92, "#E16B77");
                Dot("#FF9D97", 27, 45.4, 4.5, 2.1);
                Line(ink, 2, "M9 40 Q12 44 15 40");
                Line("#994B5B", 1.45, "M8 41 Q3 40 3 46 M12 43 C9 51 5 45 4 53");
                Star("#FFFFD8", 57, 31, 3.75);
            }

            private void Puffer()
            {
                const string ink = "#99552C";
                var fin = Fade("#FFB238", "#DEFF7B47", 40);
                Shape(fin, ink, "M68 31 C77 32 90 19 94 25 Q99 32 95 36 Q99 41 93 47 C89 52 79 40 68 41 Z");
                Line("#FFDF64", 2.3, "M77 35 L91 29 M78 36 L92 36 M77 38 L90 43");
                Shape(fin, ink, "M46 17 Q60 3 73 12 Q66 16 68 25 Z M47 55 Q61 70 73 59 Q66 56 65 49 Z");
                Shape(Fade("#FFB519", "#FFEF75", 70), ink, "M12 31 L6 24 L16 24 Q18 20 21 18 L19 9 L29 13 Q32 11 37 10 L41 3 L46 10 Q53 10 58 13 L66 9 L65 18 Q69 21 71 25 L79 25 L75 33 Q76 38 75 42 L79 48 L71 48 Q69 53 64 56 L65 63 L57 60 Q52 63 46 63 L42 69 L37 63 Q30 62 25 59 L19 61 L19 55 Q13 50 11 43 L4 40 L10 35 Q10 33 12 31 Z");
                Patch("#FFF5C7", "M12 41 C23 34 28 47 44 44 Q58 39 74 41 L77 47 L70 47 Q68 52 63 55 L63 61 L57 58 Q50 62 45 62 L42 67 L38 62 Q29 61 25 57 L20 59 L20 54 Q14 49 12 41 Z");
                Patch("#FFFDF1", "M18 47 Q26 41 37 48 C48 52 56 45 64 48 C57 61 29 66 18 47 Z");
                Patch("#EF8523", "M21 12 L28 14 L23 16 Z M38 11 L41 5 L45 11 Z M60 14 L65 11 L64 17 Z M71 27 L77 26 L74 31 Z M9 25 L15 25 L13 29 Z");
                Dot("#DE7527", 34, 19.5, 3.6, 3.25);
                Dot("#D86B2A", 50, 17.5, 2.4, 2.4);
                Dot("#E87923", 58.5, 25, 4.05, 3.85);
                Dot("#EC9228", 45, 27, 2, 2);
                Dot("#EB882B", 68, 34, 2.15, 2.15);
                Dot("#FFF5A2", 56, 32.5, 1.75, 1.75);
                Dot("#FFF4A1", 39, 24, 1.35, 1.35);
                Line("#FFF4BB", 3.15, "M19 26 Q22 22 26 21");
                Shape(fin, ink, "M46 40 C48 32 58 32 61 36 Q64 40 60 42 Q61 47 56 47 Q50 47 46 40 Z", 1.8);
                Line("#FFDB74", 1.65, "M50 39 L57 37 M50 40 L57 43");
                Eye(27, 34, 1.04, "#DF9039");
                Dot("#FF9A70", 34, 42.2, 5, 2.5);
                Line("#833E28", 2.1, "M14 40 Q17 44 20 40");
                Star("#FFFBE3", 42, 34, 4.5);
                Star("#FFF9DF", 53, 24, 2.8);
            }

            private void Betta()
            {
                const string ink = "#58328F";
                var fin = Fade("#845CE2", "#D9FF99E1", 19);
                Shape(fin, ink, "M47 32 C60 21 57 7 78 4 Q72 10 73 13 C83 8 92 11 96 18 C89 17 90 26 80 26 Q92 23 97 33 C88 33 86 42 78 39 C86 45 96 39 96 49 Q88 46 87 54 C84 68 65 65 60 54 Q59 60 63 63 C52 60 51 46 47 32 Z");
                Patch("#9D7748D3", "M50 33 Q59 28 67 16 L63 27 Q82 13 91 17 Q80 18 70 28 Q78 24 82 25 L67 32 Q78 28 90 31 Q80 33 76 36 L64 35 Q69 42 88 49 Q75 47 68 44 Q70 54 80 59 Q63 54 59 40 L58 51 Z");
                Line("#FFBAEC", 1.85, "M55 31 Q64 21 68 13 M59 32 Q77 18 85 17 M64 33 Q80 29 87 32 M59 36 Q70 46 81 47 M57 37 Q60 47 68 53");
                Line("#CAEEFF", 1.6, "M72 54 Q80 60 84 54 M85 15 L89 15 M70 10 L72 9");
                Star("#FFF4CF", 74, 34, 4.9);
                Star("#FFF9F7", 84, 49, 3.2);
                Dot("#FAEEFF", 80, 33, 1.45, 1.45);
                Dot("#FAEEFF", 69, 23, 1.65, 1.65);
                Shape(fin, ink, "M17 27 C22 11 41 20 55 6 Q56 17 46 21 Q54 22 59 18 Q54 30 41 30 Z");
                Line("#FFB4F2", 2, "M28 23 Q42 22 49 15");
                Shape(Fade("#937DF9", "#FF9BE1"), ink, "M23 42 Q40 36 50 34 C51 42 54 49 63 53 Q58 54 54 53 Q61 59 72 56 C67 65 55 67 44 60 Q46 65 51 67 Q34 70 23 42 Z");
                Line("#FAD0FF", 1.9, "M31 48 Q37 58 42 60 M37 45 Q45 58 59 60 M44 42 Q49 48 53 49");
                Shape(Fade("#7947DF", "#DB95FF", 82), ink, "M5 35 Q15 19 32 23 Q44 25 54 30 Q58 32 55 37 Q44 38 35 44 Q14 54 5 40 Q3 38 5 35 Z");
                Patch("#FCE4FB", "M6 39 Q14 35 24 41 Q31 45 42 39 Q36 44 29 46 Q11 51 6 39 Z");
                Patch("#8741DD", "M28 24 Q39 26 50 30 Q41 28 33 32 Q34 29 28 24 Z");
                Patch("#FFE69E", "M44 29 C39 30 39 38 45 37 C43 39 37 39 36 34 C36 30 40 27 44 29 Z");
                Star("#FFF6C4", 45, 33, 3.4);
                Star("#F6FBFF", 30, 30, 3.4);
                Dot("#FFF1FB", 34, 26.6, 1.3, 1.3);
                Dot("#FFF1FB", 33, 35, 1.15, 1.15);
                Line("#D5F0FF", 2.6, "M14 30 Q18 26 23 26");
                Shape(fin, ink, "M24 40 Q33 37 37 46 Q32 44 30 48 Q27 57 17 57 Q23 54 24 40 Z", 1.75);
                Line("#FFF0FF", 1.4, "M27 43 Q28 49 24 52");
                Eye(16.5, 35.5, .85, "#A876ED");
                Dot("#FF99C2", 21, 42.2, 3.65, 1.9);
                Line("#613278", 1.9, "M7 38 Q9 42 11.5 39");
            }

            private void Ray()
            {
                const string ink = "#264C90";
                Shape(Fade("#77FFE3", "#4B93FF"), ink, "M49 38 C65 37 66 26 82 26 Q92 26 94 17 C96 34 79 26 69 37 Q62 44 53 45 Z");
                Shape(Fade("#9DFDE1", "#49C7FA"), ink, "M91 21 Q92 15 88 15 Q92 15 95 9 Q94 15 98 16 Q94 17 91 21 Z", 1.6);
                Shape(Fade("#53EBC8", "#545ADB", 68), ink, "M9 30 C19 23 31 27 41 14 Q52 2 65 4 Q57 13 66 25 Q72 34 63 39 Q57 43 55 48 Q53 56 65 66 Q36 66 24 53 Q6 51 5 42 Q2 35 9 30 Z");
                Patch("#77532EDE", "M16 30 Q22 25 32 23 Q49 18 59 9 Q57 16 63 25 Q68 34 57 37 L61 30 Q45 44 53 56 Q42 51 39 37 Z");
                Patch("#76FFED", "M11 30 C21 23 32 29 43 15 Q52 6 62 5 Q55 11 47 18 Q37 28 11 30 Z M33 47 Q38 60 61 65 Q37 62 28 53 Z");
                Patch("#CEFFF3", "M6 38 Q12 42 23 40 Q31 38 38 45 Q43 53 55 61 Q38 58 25 51 Q6 50 6 38 Z");
                Line("#6596DD", 1.45, "M30 46 L28 48 M34 48 L32 50 M38 50 L36 52");
                Line("#86FFEB", 1.8, "M51 16 Q44 27 35 30 M60 27 Q50 32 47 40 M43 46 Q46 54 53 58");
                Line("#B0FFF6", 1.1, "M67 36 Q72 31 78 30");
                Line("#D2FFEA", 2.6, "M14 30 Q19 28 23 28");
                Dot("#A7FFEF", 30, 32, 1.7, 1.7);
                Dot("#ABF8FB", 36, 27, 1.15, 1.15);
                Dot("#8FFCDC", 43, 35, 1.9, 1.9);
                Dot("#D9F9FF", 55, 18, 1.45, 1.45);
                Dot("#87FFEE", 59, 31, 1.5, 1.5);
                Dot("#D9F9FF", 47, 49, 1.1, 1.1);
                Star("#FFF8B0", 51, 26, 6.4);
                Star("#FFF6CF", 36, 36, 4.7);
                Star("#BCFFFF", 55, 39, 3.45);
                Eye(18.5, 37.5, .93, "#5E9BE1");
                Dot("#FE94B9", 24.5, 44.7, 4, 2.25);
                Line("#264279", 2.05, "M7.5 41 Q10 44 13 41");
            }
        }
    }
}
