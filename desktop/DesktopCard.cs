using System;
using System.Windows;
using System.Windows.Media;

namespace XiaobaDesktop
{
    internal sealed partial class PetActivity
    {
        internal ImageSource Keepsake { get; set; }

        // First check the drawing, then tip it towards the viewer. The hands
        // are attached to the two lower corners in the card's own coordinates.
        private void PresentCard(DrawingContext dc)
        {
            double left=Duration(scene)-time;
            double show=Ease(time/.55)*Ease(left/.62);
            double lift=Ease((time-.23)/1.24)*Ease((left-.41)/1.04);
            double check=Ease(time/.52)-Ease((time-1.05)/.83);
            double nod=Ease((time-2.6)/.41)-Ease((time-3.04)/.55);
            double breath=Math.Sin(time*2.56);
            LookDown(dc,show*(-3*check+4.1*lift+.65*breath),1.55*check+.96*nod);
            if (show<=0 || Keepsake==null) return;
            dc.PushOpacity(show);
            Dress(dc);
            var paper=Matrix.Identity;
            double scale=.67+.33*lift;
            paper.Scale(scale,scale);
            paper.Rotate((1-lift)*-7+lift*(1.7*Math.Sin(time*2.06)-2.4));
            paper.Translate(50+Math.Sin(time*1.9)*lift,69-10*lift+.6*breath+.93*nod);
            for (int side=-1;side<=1;side+=2)
            {
                var grip=paper.Transform(new Point(20*side,5));
                Arm(dc,side,grip,-149,false,true);
            }
            dc.PushTransform(new MatrixTransform(paper));
            dc.DrawRoundedRectangle(Brushes.LemonChiffon,Outline,new Rect(-21,-14,42,28),2.5,2.5);
            dc.DrawImage(Keepsake,new Rect(-20,-13,40,26));
            for (int side=-1;side<=1;side+=2)
                dc.DrawEllipse(Skin,HandEdge,new Point(19*side,5),2.45,3.05);
            dc.Pop();
            dc.Pop();
        }
    }
}
