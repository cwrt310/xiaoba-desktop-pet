using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace XiaobaDesktop
{
    // The print and the preview use the same fixed canvas, independent of monitor DPI.
    internal static class RoomPostcard
    {
        internal static BitmapSource Draw(string nickname, int day, DateTime started, DateTime reached,
                                          int stars, int focusDays, ImageSource pet, int memory=0)
        {
            var visual = new DrawingVisual();
            RenderOptions.SetBitmapScalingMode(visual, BitmapScalingMode.HighQuality);
            using (var d = visual.RenderOpen())
            {
                var card = new Illustration(d, day);
                card.Lake(pet);
                card.Letter(nickname, started, reached, stars, focusDays, memory);
            }
            var image = new RenderTargetBitmap(1000, 600, 96, 96, PixelFormats.Pbgra32);
            image.Render(visual);
            image.Freeze();
            return image;
        }

        private sealed class Illustration
        {
            private readonly DrawingContext d;
            private readonly int day;
            private readonly Random random;
            private readonly string night, sky, haze, light, note;
            private const string Paper = "FFF9EF", Cream = "FFF5D9", Gold = "FFDA90";
            private const double Horizon = 328, MoonX = 547;

            internal Illustration(DrawingContext context, int number)
            {
                d = context;
                day = number;
                random = new Random(day);
                switch (day)
                {
                    case 1:
                        night="162457"; sky="465BAA"; haze="CB94CD"; light="FFD399";
                        note="初次见面，湖边这盏灯为你亮着。"; break;
                    case 3:
                        night="31214F"; sky="885289"; haze="F28E89"; light="FFE69D";
                        note="放飞三盏灯，第三盏装着你的愿望。"; break;
                    case 7:
                        night="0C294B"; sky="146C86"; haze="68C6BF"; light="FFECB8";
                        note="数到第七颗星，正好连成一把勺子。"; break;
                    case 14:
                        night="171C51"; sky="344CA8"; haze="839DE7"; light="DEEEFF";
                        note="天上一轮满月，湖里一轮，分你一轮。"; break;
                    case 30:
                        night="321C4F"; sky="644595"; haze="D391C6"; light="FFCCA5";
                        note="攒了三十天的心愿，今晚交给流星。"; break;
                    case 60:
                        night="142E56"; sky="14698F"; haze="69C7C4"; light="FFDEAB";
                        note="折一条小船，去湖心捞月亮。"; break;
                    case 100:
                        night="312048"; sky="854765"; haze="F67F68"; light="FFDD82";
                        note="相伴一百天，请你看一场烟花。"; break;
                    case 365:
                        night="101642"; sky="244789"; haze="8784D1"; light="FFD4BB";
                        note="攒齐了四季的光，织一条极光送你。"; break;
                    default:
                        night="162C55"; sky="2C628D"; haze="81ADBF"; light="FFCD97";
                        note="今天也想和你坐在湖边，等星星。"; break;
                }
            }

            private static Color ColorOf(string hex) { return (Color)ColorConverter.ConvertFromString("#" + hex); }
            private static Brush Ink(string hex) { return new SolidColorBrush(ColorOf(hex)); }
            private static Brush Wash(params string[] bands)
            {
                var b = new LinearGradientBrush { EndPoint = new Point(0,1) };
                for (int i=0; i<bands.Length; i++)
                    b.GradientStops.Add(new GradientStop(ColorOf(bands[i]), i / (bands.Length-1.0)));
                return b;
            }

            private void Place(double x, double y, double scale)
            {
                d.PushTransform(new MatrixTransform(scale, 0, 0, scale, x, y));
            }
            private void Fill(Brush b, string path) { d.DrawGeometry(b, null, Geometry.Parse(path)); }
            private void Stroke(string color, double width, string path)
            {
                var pen = new Pen(Ink(color), width) { StartLineCap=PenLineCap.Round, EndLineCap=PenLineCap.Round, LineJoin=PenLineJoin.Round };
                d.DrawGeometry(null, pen, Geometry.Parse(path));
            }
            private void Oval(Brush b, double x, double y, double rx, double ry)
            {
                d.DrawEllipse(b, null, new Point(x,y), rx, ry);
            }
            private void Glow(string hex, double x, double y, double rx, double ry)
            {
                var c = ColorOf(hex);
                Oval(new RadialGradientBrush(c, Color.FromArgb(0,c.R,c.G,c.B)), x,y,rx,ry);
            }
            private void Spark(double x, double y, double r)
            {
                Place(x,y,r);
                Glow("72FFDC9C",0,0,2,2);
                Fill(Ink(Cream),"M0,-1 Q.08,-.11 .75,0 Q.08,.11 0,1 Q-.08,.11 -.75,0 Q-.08,-.11 0,-1Z");
                d.Pop();
            }

            internal void Lake(ImageSource pet)
            {
                d.DrawRectangle(Ink(Paper),null,new Rect(0,0,1000,600));
                d.PushClip(new RectangleGeometry(new Rect(16,16,968,474),10,10));
                d.DrawRectangle(Wash(night,sky,haze,light),null,new Rect(0,0,1000,Horizon));
                Glow("EE"+light,571,285,337,137);
                Glow("FE"+night,176,133,535,258);
                StarrySky();

                // Reverse the same shoreline below the waterline before painting ripples.
                var shore = new DrawingGroup();
                using (var s = shore.Open())
                {
                    s.DrawGeometry(Ink("80"+sky),null,Geometry.Parse(
                        "M0,220 Q56,224 107,256 L212,275 286,249 339,263 409,237 503,280 559,296 661,249 694,254 819,209 1000,223 V328 H0Z"));
                    s.DrawGeometry(Wash("93"+sky,"D8"+night),null,Geometry.Parse(
                        "M0,246 L72,241 159,286 235,275 358,304 432,276 577,311 634,296 728,268 805,279 932,229 1000,214 V328 H0Z"));
                    s.DrawGeometry(Ink(night),null,Geometry.Parse(
                        "M0,253 Q54,264 78,283 T163,298 Q224,293 261,310 L326,322 415,328 H0Z M590,328 L718,310 Q819,273 863,289 L1000,243 V328Z"));
                }
                d.DrawDrawing(shore);
                d.DrawRectangle(Wash(light,haze,sky,night),null,new Rect(0,Horizon,1000,168));
                d.PushTransform(new MatrixTransform(1,0,0,-.65,0,Horizon*1.65));
                d.PushOpacity(.57);
                d.DrawDrawing(shore);
                d.Pop();
                d.Pop();
                Lighthouse();
                Ripples();
                Pier(pet);
                Reeds();
                d.Pop();
            }

            private void StarrySky()
            {
                var stardust = Ink("ACFFFAE8");
                for (int i=0;i<285;i++)
                {
                    double x=random.Next(18,983), y=random.Next(17,255);
                    if (x<456 && y<231) continue;
                    double r=.4+random.NextDouble()*1.1;
                    Oval(stardust,x,y,r,r);
                }
                if (day==365)
                {
                    Fill(Wash("0084F5DE","7794FFE6","DC65FFCC"),
                        "M280,0 H1000 V120 C741,-16 746,196 564,109 S411,77 280,0Z");
                    Fill(Wash("00B9FFF9","AA88FFE6"),
                        "M509,0 H1000 V147 C806,170 910,17 721,91 Q602,144 509,0Z");
                }
                double radius = day==14 ? 64 : 36;
                Glow("BA"+light,MoonX,169,radius*3.1,radius*3.1);
                Oval(Ink("23"+Cream),MoonX,169,radius+10,radius+10);
                Oval(Wash("FFFFF1",light),MoonX,169,radius,radius);
                Fill(Ink("78"+Cream),"M432,188 Q487,184 502,186 Q515,178 536,184 L605,188Z M533,198 Q605,192 661,198Z");
                Spark(448,89,10);
                Spark(622,220,9);
                Spark(943,205,7);
                if (day==3)
                {
                    Lantern(661,122,.73);
                    Lantern(791,70,.5);
                    Lantern(890,141,1.15);
                }
                else if (day==7)
                {
                    var points=new [] { new Point(594,74), new Point(645,59), new Point(711,80),
                        new Point(744,110), new Point(751,153), new Point(823,142), new Point(831,91) };
                    for (int i=0;i<points.Length;i++)
                    {
                        if (i>0) d.DrawLine(new Pen(Ink("A5"+Cream),1.6), points[i-1],points[i]);
                        Spark(points[i].X,points[i].Y,13);
                    }
                    d.DrawLine(new Pen(Ink("A5"+Cream),1.6),points[3],points[6]);
                }
                else if (day==100)
                {
                    Firework(713,109,83,Gold);
                    Firework(880,84,55,"FFC7CF");
                }
                else if (day==60)
                {
                    // A boat in the stars, with a folded-paper twin on the water.
                    Glow("60FED373",759,107,137,104);
                    Fill(Wash("6AFFFFD8","06FFF4AC"),"M752,44 L699,111 752,129Z M752,44 L815,111 752,129Z");
                    Stroke("CFFFE2A1",1.75,"M666,100 L752,129 851,100 807,161 711,161Z M699,111 L752,44 815,111 M752,44 V129 L807,161 M752,129 L711,161");
                    Spark(666,100,13); Spark(752,129,17); Spark(851,100,14);
                    Spark(807,161,10); Spark(711,161,10);
                    Spark(699,111,7); Spark(752,44,16); Spark(815,111,7);
                    Spark(874,63,8);
                }
                else
                {
                    Meteor(681,124,1);
                    if (day==30) { Meteor(760,161,.65); Meteor(568,81,.6); Meteor(895,109,.85); }
                    else Spark(885,83,14);
                }
            }

            private void Meteor(double x,double y,double size)
            {
                Place(x,y,size);
                var tail = new LinearGradientBrush(ColorOf(Cream),ColorOf("00"+Cream),0);
                Fill(tail,"M0,-2 L163,-80 0,2Z");
                Spark(0,0,12);
                d.Pop();
            }
            private void Lantern(double x,double y,double size)
            {
                Place(x,y,size);
                d.PushTransform(new RotateTransform(-9));
                Glow("9DFFAD5A",0,0,60,60);
                Fill(Wash("FF7948","FFF9B1"),"M-13,-19 Q0,-24 13,-19 L10,15 Q0,20 -10,15Z");
                Stroke("78FFFADE",1.5,"M-6,-19 L-4,14 M6,-19 L4,14");
                Oval(Ink("FF8843"),0,16,10,2.4);
                Oval(Ink(Cream),0,12,3.5,5);
                d.Pop();
                d.Pop();
            }
            private void Firework(double x,double y,double radius,string color)
            {
                Place(x,y,radius/80);
                Glow("54"+color,0,0,100,100);
                for (int i=0;i<24;i++)
                {
                    d.PushTransform(new RotateTransform(15*i));
                    Stroke(color,2,i%2==0 ? "M0,-15 Q0,-45 5,-68" : "M0,-25 L0,-48");
                    Oval(Ink(Cream),6,-random.Next(73,85),2.4,2.4);
                    d.Pop();
                }
                Spark(0,0,19);
                d.Pop();
            }

            private void Lighthouse()
            {
                for (int i=0;i<55;i++)
                {
                    double x=random.Next(1,142);
                    Place(x,257+x*.39,random.Next(14,55)/40.0);
                    Fill(Ink(night),"M0,-40 L-8,-18 -4,-20 -12,-5 -7,-7 -16,8 16,8 7,-7 12,-5 4,-20 8,-18Z");
                    d.Pop();
                }
                Place(213,303,1);
                Fill(new LinearGradientBrush(ColorOf("6A"+Gold),ColorOf("00"+Gold),0),"M0,-58 L182,-80 182,-26 0,-49Z");
                Fill(Ink("FFDEB8"),"M-8,-46 H8 L14,2 H-14Z");
                Fill(Ink("D46960"),"M-10,-31 H10 L11,-20 H-11Z");
                Fill(Ink("7057747F"),"M-8,-46 H0 V2 H-14Z");
                Fill(Ink(night),"M-15,-46 H15 V-42 H-15Z M-14,-58 L0,-70 14,-58Z M-3,0 V-10 Q0,-14 3,-10 V0Z");
                d.DrawRectangle(Ink(Cream),null,new Rect(-8,-58,16,12));
                Glow("FCFFCE5D",0,-52,31,31);
                Spark(0,-52,13);
                d.Pop();
                for (int i=0;i<17;i++)
                {
                    double x=random.Next(37,316), y=random.Next(316,325);
                    Glow("AAFF8D39",x,y,11,6);
                    Oval(Ink(Gold),x,y,1.9,1.4);
                }
            }

            private void Ripples()
            {
                Glow("AC"+Cream,MoonX,349,83,130);
                Glow("B8"+Gold,213,335,25,98);
                Brush water = Ink("49"+Cream), sun = Ink("C8"+Cream), lamp = Ink("D8"+Gold);
                for(int i=0;i<205;i++)
                {
                    double x=random.Next(12,984),y=random.Next(328,490);
                    Oval(water,x,y,random.Next(3,31),random.NextDouble()+.32);
                }
                for (int i=0;i<64;i++)
                {
                    double y=random.Next(330,470);
                    Oval(sun,MoonX+random.Next(-29,30),y,random.Next(4,26),1.1);
                    Oval(lamp,213+random.Next(-11,12),328+(y-328)*.62,random.Next(2,10),.85);
                }
                Spark(505,382,10);
                Spark(583,357,7);
                Spark(242,359,6);
                if (day==14)
                {
                    Oval(Ink("A8"+Cream),MoonX,381,52,29);
                    Stroke(haze,2,"M486,375 H533 M555,392 H612 M512,385 H578");
                }
                if (day==60)
                {
                    Place(376,394,1);
                    Glow("9DFFBD65",0,-9,74,51);
                    Oval(Ink("AA"+sky),0,0,53,3);
                    Fill(Wash("FFFEF0","FFAE91"),"M-31,-15 L-4,-49 26,-15Z");
                    Fill(Ink("ED705F"),"M-4,-49 L-4,-13 26,-15Z");
                    Fill(Wash("FFFCE6","FFBC7A"),"M-49,-25 L-3,-11 51,-27 26,0 -25,0Z");
                    Fill(Ink("C66867"),"M-25,0 L-3,-11 26,0Z");
                    Fill(Wash("99FF8E72","00FFC695"),"M-25,3 H26 L36,23 6,14 -49,32Z");
                    Stroke("D7FFF0BE",1.6,"M-54,3 H-24 M-32,9 H7 M-11,16 H22 M13,5 H54 M29,13 H41");
                    Spark(-4,-29,8);
                    d.Pop();
                }
            }

            private void Pier(ImageSource pet)
            {
                Fill(Wash("E3A179","9D5862"),"M635,403 H1000 V500 H539Z");
                Stroke("673D56",3,"M635,403 H1000 M622,417 H1000 M604,435 H1000 M582,457 H1000 M555,484 H1000");
                Stroke("D9FFD29D",2,"M635,405 H1000 M622,419 H1000 M604,437 H1000 M582,459 H1000 M555,486 H1000");
                Stroke("9B5A4A61",2,"M610,471 Q705,465 810,475 M630,447 Q661,446 682,449 M841,448 H939 M860,476 H920");
                Fill(Wash("83536A",night),"M610,424 H650 V490 H610Z M882,415 H917 V490 H882Z");
                Oval(Ink("F4BA91"),630,424,20,6);
                Oval(Ink("B76656"),630,424,12,3);
                Oval(Ink("F4BA91"),899,415,18,6);
                Stroke("FDCE91",5,"M610,438 Q631,445 650,438 M610,445 Q630,452 650,445");
                // Brass lantern on the outer mooring post.
                Place(899,409,1);
                Stroke(night,4,"M-10,-60 C-18,-88 18,-88 10,-60");
                Fill(Ink(night),"M-26,-47 L0,-67 26,-47 20,-43 16,-5 22,-2 22,5 -22,5 -22,-2 -16,-5 -20,-43Z");
                Fill(Wash("FF963F","FFFFAB"),"M-15,-44 H15 L11,-8 H-11Z");
                Glow("D4FFB843",0,-22,90,90);
                Fill(Ink(Cream),"M-6,-14 Q-10,-21 1,-36 Q0,-30 6,-23 Q11,-9 -6,-14Z");
                d.Pop();
                Glow("C1"+night,761,437,104,15);
                double scale=Math.Min(256/pet.Width,250/pet.Height);
                double w=pet.Width*scale,h=pet.Height*scale;
                d.DrawImage(pet,new Rect(761-w/2,445-h,w,h));
            }

            private void Reeds()
            {
                Fill(Ink(night),"M0,441 Q128,440 294,496 H0Z M846,495 Q930,456 1000,441 V495Z");
                for (int i=0;i<53;i++)
                {
                    double x=i<35 ? random.Next(12,265) : random.Next(897,1000);
                    double y=451+Math.Min(x,1010-x)*.20;
                    Place(x,y,random.Next(26,77)/63.0);
                    d.PushTransform(new RotateTransform(random.Next(-46,46)));
                    Fill(Ink(i%3==0 ? sky : night),"M0,6 Q-17,-24 8,-65 Q-1,-37 0,6Z");
                    if (i%5==0)
                    {
                        Stroke(night,3,"M0,5 Q0,-45 17,-70");
                        Oval(Ink(Gold),17,-69,3,6);
                    }
                    d.Pop();
                    d.Pop();
                }
                Spark(155,389,8);
                Spark(962,382,10);
            }

            private double Type(string text, double x, double y, double size, string ink, double width,
                                string face = "Microsoft YaHei UI", bool bold = false)
            {
                var typeface = new Typeface(new FontFamily(face),FontStyles.Normal,
                    bold ? FontWeights.Bold : FontWeights.Normal,FontStretches.Normal);
                var run = new FormattedText(text,CultureInfo.GetCultureInfo("zh-CN"),FlowDirection.LeftToRight,
                    typeface,size,Ink(ink),1.0);
                if (run.Width>width) run.SetFontSize(size*width/run.Width);
                d.DrawText(run,new Point(x,y-run.Height/2));
                return run.Width;
            }

            internal void Letter(string name, DateTime start, DateTime reached, int stars, int focusDays, int memory)
            {
                Stroke(Gold,2,"M63,51 H94 V72 H63Z M63,52 L78.5,64 94,52");
                Type(name+"的湖畔来信",108,61,22,Gold,333);
                Type("相伴",59,145,53,Paper,121,bold:true);
                double width=Type(day.ToString(CultureInfo.InvariantCulture),184,142,87,Gold,206,"Cambria",true);
                Type("天",197+width,145,53,Paper,59,bold:true);
                Type(note,62,210,23,Paper,390);

                // A postmark painted in the same ink as the sky.
                Place(70,546,1);
                d.PushTransform(new RotateTransform(-11));
                d.DrawEllipse(null,new Pen(Ink(sky),2.5),new Point(),33,33);
                d.DrawEllipse(null,new Pen(Ink(sky),1),new Point(),29,29);
                switch (memory)
                {
                    case RoomDay.PatBit:
                        Stroke(sky,3,"M0,17 C-34,-3 -11,-24 0,-10 C11,-24 34,-3 0,17Z"); break;
                    case RoomDay.TeaBit:
                        Stroke(sky,2.7,"M-16,-3 H11 Q11,13 -2,13 Q-16,13 -16,-3Z M12,-1 C22,-4 21,7 10,7 M-18,16 H14 M-7,-8 Q-12,-12 -6,-17 M1,-8 Q-3,-12 2,-17"); break;
                    case RoomDay.FocusBit:
                        Stroke(sky,2.7,"M0,12 Q-8,7 -17,11 V-12 Q-8,-16 0,-11 Q8,-16 17,-12 V11 Q8,7 0,12Z M0,-11 V12"); break;
                    case RoomDay.PuzzleBit:
                        Stroke(sky,2.7,"M0,-19 L6,-6 19,-5 9,4 12,17 0,10 -12,17 -9,4 -19,-5 -6,-6Z"); break;
                    default:
                        Oval(Ink(sky),8,-10,6,6);
                        Stroke(sky,2,"M-20,3 L-9,-11 2,3 10,-3 20,3 M-20,9 Q-15,6 -10,9 T0,9 10,9 20,9 M-13,15 Q-9,12 -4,15 T5,15 14,15"); break;
                }
                for (int i=0;i<3;i++)
                {
                    Place(25,-4+i*7,1);
                    Stroke(sky,1.7,"M0,0 Q8,-5 16,0 T32,0 48,0");
                    d.Pop();
                }
                d.Pop();
                d.Pop();
                Metric(173,"初遇",start.ToString("yyyy.MM.dd",CultureInfo.InvariantCulture));
                Metric(394,"达成",reached.ToString("yyyy.MM.dd",CultureInfo.InvariantCulture));
                Metric(615,"星光",stars.ToString(CultureInfo.InvariantCulture));
                Metric(800,"专注",focusDays.ToString(CultureInfo.InvariantCulture)+" 天");
                Stroke("D8CBC1",1.2,"M351,523 V568 M572,523 V568 M757,523 V568");
            }
            private void Metric(double x, string label, string value)
            {
                Type(label,x,524,17,"78645E",120);
                Type(value,x,559,25,night,137,"Segoe UI, Microsoft YaHei UI",true);
            }
        }
    }
}
