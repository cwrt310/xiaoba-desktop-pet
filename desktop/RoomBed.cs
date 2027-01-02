using System;
using System.Windows;
using System.Windows.Media;

namespace XiaobaDesktop
{
    // Shares the room's coordinates. The hips land on the mattress before the
    // head meets the pillow. Only then does the turned-down quilt rise.
    internal sealed class RoomBed : FrameworkElement
    {
        private const string TopEdge = "M431,179 C448,161 470,149 492,153 C524,157 543,182 544,217";
        private static readonly Geometry Blanket = Path(TopEdge+" Q536,227 524,224 Q502,223 490,226 " +
            "Q477,229 458,224 Q448,227 431,225 L430,199 Q437,192 439,184 Q436,182 431,182Z");
        private static readonly Geometry Edge = Path(TopEdge);
        private static readonly Geometry Fold = Path("M486,152 Q501,150 516,160 C538,174 546,197 544,222 " +
            "Q536,227 525,226 Q530,195 514,178 Q504,166 484,161 Q480,156 486,152Z");
        private static readonly Geometry Hem = Path("M490,154 C522,156 541,183 538,220");
        private static readonly Geometry Seam = Path("M440,182 Q454,168 480,164 M430,221 Q449,223 458,219 Q482,225 505,219 Q515,220 525,219");
        private static readonly Geometry Pleat = Path("M428,225 Q426,211 438,194 Q431,212 436,226Z " +
            "M454,196 Q457,186 469,182 Q461,188 459,197Z " +
            "M492,205 Q492,189 501,185 Q495,192 500,204Z");
        private static readonly Geometry Star = Path("M0,-6 L2,-2 6,-1 3,2 4,6 0,4 -4,6 -3,2 -6,-1 -2,-2Z");
        private static readonly Geometry Sleep = Path("M-4,-4 L3,-4 -4,4 4,4");
        private static readonly Pen SleepLine = Stroke(Brushes.Ivory,2.1);
        private static readonly Pen SleepEdge = Stroke(Brushes.DarkSlateBlue,4);
        private static readonly Brush Shadow = Freeze(new SolidColorBrush(Color.FromArgb(72,52,34,87)));
        private static readonly Brush Contact = Freeze(new RadialGradientBrush(Color.FromArgb(175,60,34,74),Colors.Transparent));
        private DrawingImage quilt;
        private int lighting = -1;
        private ImageSource frame;
        private Matrix body;
        private double time, slide, tuck, breath, sleep;
        internal Rect TouchArea { get; private set; }

        internal RoomBed()
        {
            Width=600;
            Height=300;
            IsHitTestVisible=false;
            RenderOptions.SetBitmapScalingMode(this,BitmapScalingMode.HighQuality);
        }

        private static T Freeze<T>(T value) where T : Freezable { value.Freeze(); return value; }
        private static Geometry Path(string path)
        {
            var geometry=Geometry.Parse(path);
            geometry.Freeze();
            return geometry;
        }

        private static Pen Stroke(Brush ink,double width)
        {
            var pen=new Pen(ink,width) { StartLineCap=PenLineCap.Round,
                EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round };
            pen.Freeze();
            return pen;
        }

        private static double Ease(double t)
        {
            t=Math.Max(0,Math.Min(1,t));
            return t*t*(3-2*t);
        }

        internal void SetFrame(double seconds,Animation idle,int period)
        {
            if (lighting!=period)
            {
                quilt=Quilt(period);
                lighting=period;
            }
            time=seconds;
            double left=PetActivity.Duration("nap")-seconds;
            double movement=Math.Min(time,left*1.1);
            slide=Ease((movement-.16)/.94);
            double sit=Ease(movement/.19)*(1-Ease((movement-.19)/.29));
            double roll=Ease((movement-.24)/.91);
            tuck=Ease((movement-.75)/.66);
            sleep=Ease((movement-1.17)/.55);
            breath=Math.Sin((time-1.4)*2.54)*sleep;

            // The same pivot and scale as the walking sprite at both ends.
            double scale=1.36-.15*slide;
            body=Matrix.Identity;
            body.Translate(-50,-65);
            body.Scale(scale,scale-.12*sit);
            body.Rotate(62*roll-4*sit+.65*breath);
            double settle=2.5*Math.Sin(Math.PI*Ease((movement-1.1)/.35));
            body.Translate(475+29*slide,210.52+5.16*sit-26*slide-20*Math.Sin(Math.PI*slide)+settle-.85*breath);
            TouchArea=Rect.Transform(new Rect(25+5*tuck,8,50-10*tuck,92-49*tuck),body);
            // Hold the original closed-eye sample until just before she sits up.
            double blink=Ease((Math.Min(time,left+.25)-.78)/.36);
            frame=idle.Frames[(int)((2200+320*blink)/idle.Interval)%idle.Frames.Length];
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext d)
        {
            if (frame==null) return;
            d.PushOpacity(1-slide);
            d.DrawEllipse(Shadow,null,new Point(475,265.5),43,6.5);
            d.Pop();
            d.PushOpacity(slide);
            d.DrawEllipse(Contact,null,new Point(536,182),49,23);
            d.Pop();
            d.PushTransform(new MatrixTransform(body));
            d.DrawImage(frame,new Rect(0,0,100,108));
            d.Pop();
            if (tuck<=0) return;
            d.PushOpacity(Ease(tuck*7));
            d.PushTransform(new ScaleTransform(1,.62+.38*tuck+.022*breath,492,224));
            d.DrawImage(quilt,quilt.Drawing.Bounds);
            d.Pop();
            d.Pop();
            if (sleep<=0) return;
            for (int i=0;i<3;++i)
            {
                double phase=((time-1.17)/2.65+i/3.0)%1;
                double size=.44+.6*phase;
                d.PushOpacity(sleep*Math.Sin(Math.PI*phase));
                d.PushTransform(new TranslateTransform(516-50*phase,148-11*phase-2*Math.Sin(phase*Math.PI)));
                d.PushTransform(new ScaleTransform(size,size));
                d.PushTransform(new RotateTransform(15*Math.Sin(phase*6)));
                d.DrawGeometry(null,SleepEdge,Sleep);
                d.DrawGeometry(null,SleepLine,Sleep);
                d.Pop(); d.Pop(); d.Pop(); d.Pop();
            }
        }

        // A folded cuff and a curving hem follow the existing star quilt.
        private static DrawingImage Quilt(int period)
        {
            bool night=period==3, sunset=period==2;
            var ink=night ? Brushes.DarkSlateBlue : Brushes.SlateBlue;
            var rim=night ? Brushes.LightSteelBlue : Brushes.AliceBlue;
            var face=new LinearGradientBrush(night ? Color.FromRgb(115,129,207) :
                sunset ? Color.FromRgb(211,175,215) : Color.FromRgb(196,219,255),
                night ? Color.FromRgb(57,64,145) : sunset ? Color.FromRgb(132,91,175) : Color.FromRgb(114,127,217),90);
            var cuff=new LinearGradientBrush(night ? Color.FromRgb(166,177,226) : Colors.White,
                night ? Color.FromRgb(78,77,148) : sunset ? Color.FromRgb(191,147,204) : Color.FromRgb(174,197,253),90);
            var group=new DrawingGroup();
            using (var d=group.Open())
            {
                d.DrawGeometry(face,null,Blanket);
                d.DrawGeometry(null,Stroke(ink,1.3),Edge);
                d.DrawGeometry(Shadow,null,Pleat);
                d.DrawGeometry(null,Stroke(rim,1.2),Seam);
                foreach (var star in new[] { new Point(448,201),new Point(478,179),new Point(476,211),new Point(511,201) })
                {
                    d.PushTransform(new TranslateTransform(star.X,star.Y));
                    d.PushTransform(new RotateTransform(star.X%31-15));
                    d.DrawGeometry(night ? Brushes.Wheat : Brushes.LemonChiffon,null,Star);
                    d.Pop(); d.Pop();
                }
                d.DrawEllipse(Brushes.Ivory,null,new Point(459,184),1.1,1.1);
                d.DrawEllipse(Brushes.Ivory,null,new Point(492,179),1.5,1.5);
                d.DrawGeometry(cuff,Stroke(ink,1.3),Fold);
                d.DrawGeometry(null,Stroke(rim,1.3),Hem);
            }
            var image=new DrawingImage(group);
            image.Freeze();
            return image;
        }
    }
}
