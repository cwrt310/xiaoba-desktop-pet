using System;
using System.Windows;
using System.Windows.Media;

namespace XiaobaDesktop
{
    // Small vector drawings for the sketchbook. Every motif is drawn only on
    // first use; the gallery and the in-room paper share the same frozen image.
    internal static class RoomSketchArt
    {
        private static readonly DrawingImage[,] pictures=new DrawingImage[7,2];
        private static Brush Paint(string hex) { return PanelTheme.Paint("#"+hex); }
        private static readonly Brush Ink=Paint("3D4168"), Gold=Paint("FFCA57"), Coral=Paint("FF887B"),
            Leaf=Paint("58BBA3"), Blue=Paint("75B9EE"), Cream=Paint("FFF9E9"), Grape=Paint("A79CE8");

        private static void Draw(DrawingContext d,string path,Brush fill,Brush stroke=null,double width=2.2)
        {
            Pen pen=null;
            if (stroke!=null) pen=new Pen(stroke,width){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,
                LineJoin=PenLineJoin.Round};
            d.DrawGeometry(fill,pen,Geometry.Parse(path));
        }

        private static void Star(DrawingContext d,double x,double y,double scale,Brush color)
        {
            d.PushTransform(new TranslateTransform(x,y));
            d.PushTransform(new ScaleTransform(scale,scale));
            Draw(d,"M0,-10 L3,-3 10,-2 5,3 6,10 0,6 -7,10 -5,3 -10,-2 -3,-4 Z",color,Ink,1.6);
            d.Pop(); d.Pop();
        }

        internal static ImageSource Get(Motif motif,bool joined)
        {
            int i=(int)motif,j=joined ? 1 : 0;
            if (pictures[i,j]!=null) return pictures[i,j];
            var g=new DrawingGroup();
            using (var d=g.Open())
            {
                d.DrawRoundedRectangle(Paint("FFFDF5"),null,new Rect(0,0,164,108),10,10);
                Brush wash=new Brush[]{Paint("DAF3F9"),Paint("6665A6"),Paint("FFEBD9"),Paint("E4DFFD"),
                    Paint("E4F3D9"),Paint("DEE5FF"),Paint("D5F1EF")}[i];
                Draw(d,"M21,64 Q14,36 43,24 C61,9 104,12 124,25 Q149,37 143,65 C141,90 111,94 75,92 Q30,97 21,64 Z",wash);
                switch (motif)
                {
                    case Motif.Fish:
                        Draw(d,"M103,55 Q125,33 138,37 Q128,55 141,73 Q122,77 103,61 Z",Gold,Ink);
                        Draw(d,"M56,40 Q68,20 87,31 L87,49 M72,65 L90,79 Q74,86 64,68",Coral,Ink);
                        Draw(d,"M39,55 C53,27 94,34 110,58 C92,80 53,78 39,55 Z",Coral,Ink);
                        Draw(d,"M39,55 Q49,39 68,39 Q58,56 68,72 Q46,67 39,55",Cream,Ink,1.8);
                        Draw(d,"M77,47 Q91,58 76,67 L71,57 Z",Gold,Ink,1.5);
                        d.DrawEllipse(Ink,null,new Point(51,54),2.5,3.1);
                        d.DrawEllipse(Cream,new Pen(Blue,2),new Point(31,44),4,4);
                        d.DrawEllipse(Cream,new Pen(Blue,2),new Point(40,30),6,6);
                        Draw(d,"M35,82 Q46,78 56,82 M100,82 Q110,78 119,82",null,Blue);
                        break;
                    case Motif.Moon:
                        Draw(d,"M84,23 C35,21 35,84 81,81 Q106,79 110,57 C79,72 63,36 84,23 Z",Gold,Cream,2);
                        Draw(d,"M61,52 Q65,57 69,52 M54,62 L58,60",null,Ink,1.8);
                        Draw(d,"M83,74 Q81,64 94,66 Q102,52 113,64 Q131,60 131,76 Q108,81 83,74 Z",Cream,Ink);
                        Star(d,104,39,.72,Cream); Star(d,35,48,.44,Coral);
                        break;
                    case Motif.Tea:
                        Draw(d,"M46,79 Q79,88 120,77 Q120,93 80,92 Q47,91 46,79",Grape,Ink);
                        Draw(d,"M100,46 C142,30 133,73 101,68",Cream,Ink);
                        Draw(d,"M105,51 C128,44 122,61 106,61 Z",wash,Ink,1.4);
                        Draw(d,"M48,46 Q47,82 77,82 Q109,82 111,45 Z",Cream,Ink);
                        d.DrawEllipse(Gold,new Pen(Ink,2),new Point(79.5,45),31.5,6.5);
                        Draw(d,"M76,42 Q87,38 77,32 Q56,35 62,24 Q51,13 70,16 Q80,4 90,17 Q108,12 109,25 Q107,35 88,30 Q95,41 76,42",Brushes.White,Paint("CE9982"),1.8);
                        Draw(d,"M78,73 C58,62 73,53 79,62 C86,51 99,64 78,73",Coral);
                        break;
                    case Motif.Book:
                        Draw(d,"M32,39 Q77,56 115,40 L128,79 Q98,80 82,89 L35,80 Z",Grape,Ink);
                        Draw(d,"M36,32 Q60,25 80,41 Q101,25 123,30 L121,74 Q99,69 81,82 Q63,70 40,74 Z",Cream,Ink);
                        Draw(d,"M80,41 L81,82 M48,46 L68,49 M48,55 L68,58 M48,63 L60,65 M94,59 L114,54 M94,66 L111,63",null,Ink,1.6);
                        Draw(d,"M94,32 L93,56 100,50 107,53 108,30",Coral,Ink,1.7);
                        Star(d,101,28,1.2,Gold);
                        break;
                    case Motif.Daisy:
                        Draw(d,"M86,86 Q76,63 83,46 M80,77 Q52,81 46,62 Q69,56 80,77 M85,84 Q92,56 122,60 Q109,83 85,84",Leaf,Ink);
                        for (int n=0;n<7;n++)
                        {
                            d.PushTransform(new RotateTransform(n*360.0/7,81,40));
                            d.DrawEllipse(Cream,new Pen(Ink,1.65),new Point(81,24),8.8,12);
                            d.Pop();
                        }
                        d.DrawEllipse(Gold,new Pen(Ink,1.9),new Point(81,40),12,12);
                        Draw(d,"M76,42 Q81,49 86,41",null,Ink,1.5);
                        Draw(d,"M113,63 Q105,59 116,47 Q126,63 113,63 Z",Blue,Ink,1.4);
                        break;
                    case Motif.Rain:
                        Draw(d,"M34,48 Q27,29 49,31 C54,7 88,12 94,26 Q108,17 114,32 Q136,29 131,46 Q86,53 34,48",Cream,Ink);
                        Draw(d,"M44,59 Q41,53 36,65 Q37,74 44,59 M92,61 Q98,68 89,72 Q83,71 92,61",Blue,Ink,1.5);
                        Draw(d,"M60,75 L65,56 82,57 77,75 M105,75 L111,56 Q120,53 118,65",null,Ink,2.8);
                        foreach(int x in new[]{56,74,102}) d.DrawEllipse(x==102 ? Coral : Blue,new Pen(Ink,1.7),new Point(x,75),5.3,4.2);
                        Draw(d,"M41,85 Q64,81 88,86 T130,85",null,Blue);
                        break;
                    default:
                        Draw(d,"M37,60 Q40,34 68,39 C95,45 96,67 115,52 Q107,25 119,32 L126,41 Q137,25 141,37 Q139,52 124,56 C116,92 39,94 37,60 Z",Blue,Ink);
                        Draw(d,"M38,63 Q63,83 101,73 Q66,94 38,63 Z",Cream);
                        Draw(d,"M67,62 Q82,59 85,76 Q68,76 67,62",Blue,Ink,1.7);
                        d.DrawEllipse(Ink,null,new Point(50,54),2.7,3.5);
                        Draw(d,"M63,31 Q51,18 45,26 M66,30 Q61,14 69,13 M71,33 Q76,20 84,22",null,Blue,3.2);
                        Draw(d,"M31,86 Q52,82 67,86 T101,86 T135,85",null,Leaf,2);
                        break;
                }
                if (joined)
                {
                    Draw(d,"M118,30 Q108,31 103,36 M132,10 L134,6 M146,17 L151,15",null,Coral,2.1);
                    Star(d,133,23,1.18,Gold);
                    d.DrawEllipse(Cream,null,new Point(130,22),2,2);
                }
                else
                {
                    d.DrawEllipse(Gold,null,new Point(137,22),2.2,2.2);
                    d.DrawEllipse(Coral,null,new Point(129,16),1.8,1.8);
                }
            }
            g.Freeze();
            var image=new DrawingImage(g);
            image.Freeze();
            pictures[i,j]=image;
            return image;
        }
    }
}
