using System;
using System.Windows;
using System.Windows.Media;

namespace XiaobaDesktop
{
    // Enamel and brass recur in the window ornaments and the hairpiece.
    internal static class SouvenirArt
    {
        private const string Brass="#884559", Marine="#394472", Ivory="#FFFCE4";
        private const string Star="M0,-8 Q1,-2 6,0 Q1,1 0,8 Q-1,1 -6,0 Q-1,-2 0,-8Z";

        private static DrawingImage Draw(Action<DrawingContext> paint)
        {
            var group=new DrawingGroup();
            using (var d=group.Open()) paint(d);
            var image=new DrawingImage(group);
            image.Freeze();
            return image;
        }

        private static void Path(DrawingContext d,string path,string fill,string edge=null,double width=1)
        {
            var pen=edge==null ? null : new Pen(PanelTheme.Paint(edge),width) {
                LineJoin=PenLineJoin.Round, StartLineCap=PenLineCap.Round, EndLineCap=PenLineCap.Round };
            Brush brush=null;
            if (fill!=null)
            {
                var stops=fill.Split('/');
                brush=stops.Length==1 ? PanelTheme.Paint(fill) :
                    new LinearGradientBrush((Color)ColorConverter.ConvertFromString(stops[0]),
                        (Color)ColorConverter.ConvertFromString(stops[1]),75);
            }
            d.DrawGeometry(brush,pen,Geometry.Parse(path));
        }

        private static void Bead(DrawingContext d,double x,double y,double r,string fill)
        {
            d.DrawEllipse(PanelTheme.Paint(fill),new Pen(PanelTheme.Paint(Brass),.9),new Point(x,y),r,r);
            d.DrawEllipse(Brushes.White,null,new Point(x-.28*r,y-.34*r),r*.33,r*.29);
        }

        internal static DrawingImage WindChime()
        {
            return Draw(d=>{
                Path(d,"M19,0 V60",null,Brass,2);
                Path(d,"M19,1 V61",null,"#FFDF92",.85);
                Bead(d,19,4,2.8,"#FFA45D");
                Bead(d,19,16,3.8,"#FF83A2");
                Path(d,"M1,43 C6,39 1,23 18,21 C35,20 32,39 37,43 Q20,50 1,43Z",
                    "#EDFFFE/#27CFCF",Marine,1.5);
                Path(d,"M6,41 Q7,30 12,27 M24,26 Q30,28 31,37",null,Ivory,1.8);
                Path(d,"M1,43 Q19,37 37,43 Q20,51 1,43Z","#338EA9",Marine);
                Path(d,"M2,43 Q19,38 36,43",null,"#FFE898",2);
                d.PushTransform(new TranslateTransform(19,32));
                Path(d,Star,"#FFFEAB/#FFAF45",Brass,1.2);
                d.Pop();
                Bead(d,19,48,4.5,"#FFBF4D");
                Path(d,"M13,57 L26,55 Q22,72 34,80 L22,84 Q10,75 13,57Z","#FFF8D7/#FF849C",Brass,1.3);
                Path(d,"M15,61 L24,59 M18,72 Q22,68 24,72 Q21,77 18,72",null,"#B73F64",1.5);
            });
        }

        internal static DrawingImage MoonBoat()
        {
            return Draw(d=>{
                Path(d,"M27,3 C1,11 17,45 44,27 C33,54 -4,37 6,14 Q12,2 27,3Z",
                    "#FFFCD7/#FFB143",Brass,1.6);
                Path(d,"M9,15 Q5,24 11,30",null,Ivory,2.1);
                Path(d,"M28,9 V22",null,Brass,1.2);
                d.PushTransform(new TranslateTransform(28,11));
                Path(d,Star,"#FFF9AB/#FF9D46",Brass,1.2);
                d.Pop();
                Path(d,"M13,29 L31,16 44,32Z","#FFFEEF/#FFC9BD",Brass);
                Path(d,"M31,16 L29,36 44,32Z","#FFA8A3",Brass);
                Path(d,"M2,24 L28,33 54,21 43,39 16,40Z","#EFFAFF/#4EDBD6",Marine,1.5);
                Path(d,"M16,40 L28,33 43,39Z","#4884CE",Marine);
                Path(d,"M9,29 L25,34 M44,29 L48,27",null,Ivory,1.5);
                Bead(d,28,33,3.5,"#FFAA4D");
                Path(d,"M11,40 Q28,37 46,40 L48,44 L9,44Z","#FFDF94/#DD7F59",Brass,1.3);
            });
        }

        internal static DrawingImage Tiara()
        {
            return Draw(d=>{
                Path(d,"M0,5 L8,10 14,1 20,10 28,5 24,15 Q14,19 4,15Z","#FFFFBA/#F19A35",Brass,1.2);
                Path(d,"M4,12 Q14,16 24,12 L24,15 Q14,19 4,15Z","#36DAD2",Marine,.9);
                Bead(d,1,5,1.6,"#FF8F80");
                Bead(d,27,5,1.6,"#FF8F80");
                d.PushTransform(new TranslateTransform(14,8));
                Path(d,Star,"#FFFFEF/#FFDB38",Brass,1);
                d.Pop();
                Bead(d,14,10,2.4,"#23D4E8");
            });
        }
    }
}
