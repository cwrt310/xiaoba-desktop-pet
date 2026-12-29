using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace XiaobaDesktop
{
    internal sealed partial class RoomScene
    {
        private int visitDays;
        private bool wearingRibbon;
        private readonly Image whale = new Image { Width=43, Height=40, Stretch=Stretch.Fill,
            IsHitTestVisible=false, Visibility=Visibility.Collapsed };
        private readonly Image ribbon = new Image { Width=20, Height=16, Stretch=Stretch.Fill,
            HorizontalAlignment=HorizontalAlignment.Left, VerticalAlignment=VerticalAlignment.Top,
            RenderTransform=new MatrixTransform(), Visibility=Visibility.Collapsed };
        private readonly HeartWave greeting = new HeartWave { Visibility=Visibility.Collapsed };

        internal void SetVisitDays(int days)
        {
            if (visitDays==days) return;
            visitDays=days;
            if (days>=14 && whale.Source==null) whale.Source=WhaleArt();
            whale.Visibility=days>=14 ? Visibility.Visible : Visibility.Collapsed;
            if (days<7) ShowRibbon(false);
            if (days<3)
            {
                // A reset can happen while the last action is still winding down.
                if (queued=="greet") queued=null;
                if (activity=="greet") activity="waving";
                greeting.Visibility=Visibility.Collapsed;
            }
        }

        internal void Greet() { Act("greet"); }

        internal void ShowRibbon(bool enabled)
        {
            bool wear=enabled && visitDays>=7;
            if (wearingRibbon==wear) return;
            wearingRibbon=wear;
            if (wear && ribbon.Source==null) ribbon.Source=RibbonArt();
            DrawKeepsakes();
        }

        // Both overlays share the pet's own viewport, clock and translation.
        // No timers continue ticking while the room is hidden.
        private void DrawKeepsakes()
        {
            if (activity=="greet") greeting.Frame(elapsed/Duration);
            else if (greeting.Visibility==Visibility.Visible) greeting.Visibility=Visibility.Collapsed;

            if (!wearingRibbon || Playing || (activity=="nap" && !Walking))
            {
                if (ribbon.Visibility==Visibility.Visible) ribbon.Visibility=Visibility.Collapsed;
                return;
            }
            double t=elapsed-walk;
            double x=34, y=13, tilt=-24;
            if (Walking)
            {
                double stride=new Vector(Position-origin,FootY-originY).Length*4*Math.PI/170;
                x=target>origin ? 49 : 23;
                y=18+1.5*Math.Sin(stride);
                tilt+=6*Math.Cos(stride);
            }
            else if (activity=="pat" || activity=="invite")
            {
                // Follow the lean about the ankles used by PetActivity.
                double amount=EaseRibbon(t/.46)*EaseRibbon((Duration-t)/.56);
                double angle=amount*(activity=="pat" ? -4 : 5*Math.Cos(1.7*t)-1.5);
                if (activity=="pat") y+=amount*(3+1.4*Math.Sin(6*t))*(108-y)/108;
                var m=Matrix.Identity;
                m.RotateAt(angle,50,103);
                var pin=m.Transform(new Point(x,y));
                x=pin.X; y=pin.Y; tilt+=angle;
            }
            else if (RoomVisits.IsVisit(activity))
            {
                double angle,drop,sink;
                PetActivity.VisitHead(activity,t,out angle,out drop,out sink);
                var head=Matrix.Identity;
                head.RotateAt(angle,50,46);
                head.Translate(0,drop+sink);
                if (activity=="tend") head.Append(PetActivity.TendingPose(t));
                var pin=head.Transform(new Point(x,y));
                x=pin.X; y=pin.Y; tilt+=Math.Atan2(head.M12,head.M11)*180/Math.PI;
                if (activity=="tend" && MirrorTending) { x=100-x; tilt=-tilt; }
            }
            else if (activity=="study" || activity=="tea")
            {
                double amount=EaseRibbon(t/.95)*EaseRibbon((Duration-t)/.95);
                x-=amount;
                y+=amount*(activity=="study" ? 2.8 : 1);
            }
            else if (Waving) x-=1.8*Math.Pow(Math.Sin(Math.PI*t/Duration),2);
            var transform=Matrix.Identity;
            transform.Rotate(tilt+2*Math.Sin(3*elapsed));
            transform.Translate(x,y);
            transform.TranslatePrepend(-10,-6);
            ((MatrixTransform)ribbon.RenderTransform).Matrix=transform;
            ribbon.Visibility=Visibility.Visible;
        }

        private static double EaseRibbon(double t)
        {
            t=Math.Max(0,Math.Min(1,t));
            return t*t*(3-2*t);
        }

        private static DrawingImage RibbonArt()
        {
            var group=new DrawingGroup();
            using (var d=group.Open())
            {
                var edge=new Pen(PanelTheme.Paint("#803B64"),.95) { LineJoin=PenLineJoin.Round };
                var satin=new LinearGradientBrush(Colors.MistyRose,Colors.DeepPink,90);
                d.DrawGeometry(PanelTheme.Paint("#EC6184"),edge,Geometry.Parse(
                    "M0,0 L-7,8 -4,7 -3,10 0,3 4,9 5,6 8,7 Z"));
                d.DrawGeometry(satin,edge,Geometry.Parse(
                    "M0,0 Q-12,-11 -9,3 Q-8,6 0,1 Q10,9 9,-3 Q9,-7 0,0 Z"));
                d.DrawGeometry(Brushes.LavenderBlush,null,Geometry.Parse(
                    "M-7,-2 L-1,0 -7,0 Z M7,-2 L1,0 7,0 Z"));
                d.DrawEllipse(Brushes.Gold,edge,new Point(0,0),2.5,2.5);
                d.DrawEllipse(Brushes.Ivory,null,new Point(-.7,-.8),1,1);
            }
            var image=new DrawingImage(group);
            image.Freeze();
            return image;
        }

        // A glazed whale hangs in the gap between the shelf and the monitor.
        private static DrawingImage WhaleArt()
        {
            var group=new DrawingGroup();
            using (var d=group.Open())
            {
                var cord=new Pen(PanelTheme.Paint("#975567"),1.3);
                d.DrawLine(cord,new Point(18,0),new Point(18,16));
                d.DrawEllipse(Brushes.Gold,cord,new Point(18,3),2.5,2.5);
                var edge=new Pen(PanelTheme.Paint("#395786"),1.4) { LineJoin=PenLineJoin.Round };
                d.DrawGeometry(new LinearGradientBrush(Colors.PaleTurquoise,Colors.CornflowerBlue,90),edge,
                    Geometry.Parse("M1,28 C1,10 23,9 28,22 Q32,28 35,22 Q28,20 30,13 " +
                        "Q36,13 37,18 Q40,13 44,15 Q44,21 39,22 C36,41 3,43 1,28 Z"));
                d.DrawGeometry(Brushes.LightCyan,null,Geometry.Parse("M3,30 Q12,35 32,31 C22,39 8,39 3,30 Z"));
                d.DrawEllipse(Brushes.MidnightBlue,null,new Point(9,24),1.8,2.2);
                d.DrawEllipse(Brushes.LightPink,null,new Point(12,28),2.8,1.5);
                d.DrawGeometry(Brushes.LemonChiffon,cord,Geometry.Parse(
                    "M18,8 L20,12 25,13 21,16 22,21 18,18 14,21 15,16 11,13 16,12 Z"));
            }
            var image=new DrawingImage(group);
            image.Freeze();
            return image;
        }
    }

    internal sealed class HeartWave : FrameworkElement
    {
        private static readonly DrawingImage Heart=MakeShape("#FF6891",
            "M0,7 C-20,-5 -6,-14 0,-7 C6,-14 20,-5 0,7 Z");
        private static readonly DrawingImage Spark=MakeShape("#FFCB43",
            "M0,-9 Q1,-1 7,0 Q1,1 0,9 Q-1,1 -7,0 Q-1,-1 0,-9 Z");
        private double progress;

        private static DrawingImage MakeShape(string color,string path)
        {
            var image=new DrawingImage(new GeometryDrawing(PanelTheme.Paint(color),
                new Pen(Brushes.White,1.5),Geometry.Parse(path)));
            image.Freeze();
            return image;
        }

        internal void Frame(double fraction)
        {
            progress=fraction;
            Visibility=Visibility.Visible;
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext d)
        {
            // Release the first heart at the raised hand, then fan out above her hair.
            for (int i=0;i<3;i++)
            {
                double t=(progress-.20-i*.12)/.54;
                if (t<=0 || t>=1) continue;
                double pulse=Math.Sin(t*Math.PI);
                double x=23+(i*35-20)*t;
                double y=37-63*t-12*pulse;
                double radius=(i==1 ? 12 : 9)*Math.Sqrt(pulse);
                d.PushOpacity(Math.Min(1,pulse*2.2));
                d.DrawImage(Heart,new Rect(x-radius,y-.85*radius,2*radius,1.7*radius));
                double star=radius*(.4+.16*Math.Sin(13*t));
                d.DrawImage(Spark,new Rect(x+radius-star,y-radius-star,2*star,2*star));
                d.DrawImage(Spark,new Rect(x-radius-star,y-star,star,1.4*star));
                d.Pop();
            }
        }
    }
}
