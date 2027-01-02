using System;
using System.Windows;
using System.Windows.Media;

namespace XiaobaDesktop
{
    internal sealed partial class PetActivity
    {
        // The transparent desktop window is only 100 x 108. The room owns
        // full-size furniture outside that frame; its choreography is unchanged.
        internal bool DesktopView { get; set; }
        private static readonly Point PotSoil=new Point(94,95);
        private static readonly Geometry Clay=Geometry.Parse("M83,96 H100 L98,105 Q91,108 85,105 Z");
        private static readonly Geometry Stem=Geometry.Parse("M90,96 Q90,89 85,83");
        private static readonly Geometry Leaves=Geometry.Parse(
            "M89,93 Q80,94 79,87 Q86,86 89,93 M89,93 Q88,86 95,85 Q96,91 89,93");
        private static readonly Pen Vine=Freeze(new Pen(Brushes.SeaGreen,1.55));
        private static readonly Pen LeafEdge=Freeze(new Pen(Brushes.Teal,.8));

        private void DeskFlower(DrawingContext dc,double show)
        {
            double growth=Ease((time-RoomFurniture.WaterContact)/2.3);
            double bloom=Ease((time-3.57)/1.5);
            dc.PushOpacity(show);
            dc.PushTransform(new TranslateTransform(0,4*(1-show)));
            dc.DrawGeometry(Brushes.Coral,Outline,Clay);
            dc.DrawRoundedRectangle(Brushes.PeachPuff,Outline,new Rect(82,94,19,4),1.5,1.5);
            dc.DrawEllipse(Brushes.Sienna,null,new Point(91.5,95),8.6,1.35);
            dc.DrawEllipse(Brushes.LemonChiffon,null,new Point(91.5,102),2,2);
            dc.PushTransform(new ScaleTransform(.73+.27*growth,.48+.52*growth,90,96));
            dc.PushTransform(new RotateTransform(Math.Sin(3.6*time)*growth*4,90,96));
            dc.DrawGeometry(null,Vine,Stem);
            dc.DrawGeometry(Brushes.MediumAquamarine,LeafEdge,Leaves);
            dc.PushTransform(new TranslateTransform(85,82));
            dc.PushTransform(new ScaleTransform(.27+.73*bloom,.37+.63*bloom));
            for (int i=0;i<6;i++)
            {
                double a=i*Math.PI/3+.35*bloom;
                dc.DrawEllipse(Brushes.FloralWhite,Fold,new Point(4*Math.Sin(a),4*Math.Cos(a)),2.7,2.7);
            }
            dc.DrawEllipse(Brushes.Gold,Amber,new Point(),2.65,2.65);
            dc.Pop(); dc.Pop(); dc.Pop(); dc.Pop(); dc.Pop(); dc.Pop();
        }

        private void DeskRug(DrawingContext dc,double show)
        {
            dc.PushOpacity(show);
            dc.DrawEllipse(Brushes.SlateBlue,Seam,new Point(50,100),42,7.25);
            dc.DrawEllipse(Brushes.MediumSlateBlue,Gold,new Point(50,100),38,5.7);
            for (int i=-1;i<=1;i+=2)
            {
                dc.PushTransform(new TranslateTransform(50+30*i,100));
                dc.PushTransform(new ScaleTransform(3.4,2.8));
                dc.DrawGeometry(Brushes.LightGoldenrodYellow,StarEdge,Star);
                dc.Pop(); dc.Pop();
            }
            dc.Pop();
        }

        private void DeskFish(DrawingContext dc,double show)
        {
            // Rise on the outskirts of the hair, clear of the mail button.
            dc.PushOpacity(show);
            for(int side=-1;side<=1;side+=2)
            {
                double t=time*1.8+side;
                dc.PushTransform(new TranslateTransform(50+side*(36+3*Math.Cos(t)),46+10*Math.Sin(t*.8)));
                dc.PushTransform(new ScaleTransform(side*.81,.81));
                dc.PushTransform(new RotateTransform(9*Math.Sin(t*2)));
                dc.PushTransform(new RotateTransform(20*Math.Cos(4*t),5,0));
                dc.DrawGeometry(Brushes.Orange,Amber,Fin);
                dc.Pop();
                dc.DrawEllipse(Scales,Amber,new Point(),7,4.8);
                dc.DrawEllipse(Ink,null,new Point(-3,-.6),1.26,1.26);
                dc.DrawEllipse(Brushes.FloralWhite,null,new Point(-3.5,-1),.53,.53);
                dc.DrawEllipse(Brushes.LightCoral,null,new Point(-2.3,1.8),1.4,.7);
                dc.Pop(); dc.Pop(); dc.Pop();
            }
            dc.Pop();
        }
    }
}
