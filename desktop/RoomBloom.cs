using System;
using System.Windows;
using System.Windows.Media;

namespace XiaobaDesktop
{
    // The pot and large leaves are already in RoomArt. Only the flowers
    // and the short watering sequence need a separate drawing layer.
    internal sealed class RoomBloom : FrameworkElement
    {
        private int lighting = -1, stage;
        private double elapsed;
        private Drawing stems, bud, rose, peach, drop, glint;
        internal bool Active { get; private set; }

        internal RoomBloom()
        {
            Width = 600;
            Height = 300;
            IsHitTestVisible = false;
        }

        internal void Configure(int period, int growth)
        {
            if (lighting == period && stage == growth) return;
            if (lighting != period)
            {
                lighting = period;
                MakeDrawings();
            }
            stage = growth;
            InvalidateVisual();
        }

        internal void Water()
        {
            elapsed = 0;
            Active = true;
            InvalidateVisual();
        }

        internal void Advance(double dt)
        {
            if (!Active || !(dt > 0) || double.IsInfinity(dt)) return;
            elapsed += dt;
            Active = elapsed < 2;
            InvalidateVisual();
        }

        // Match the ambient tints on the leaves, with a little reflected
        // window light on the pale petal edges at night.
        private Color Tint(string hex)
        {
            var c = (Color)ColorConverter.ConvertFromString("#" + hex);
            if (lighting == 0) return Color.FromRgb((byte)(c.R*.93+17), (byte)(c.G*.92+14), (byte)(c.B*.84+38));
            if (lighting == 2) return Color.FromRgb((byte)(c.R*.94+15), (byte)(c.G*.76+12), (byte)(c.B*.72+28));
            if (lighting == 3) return Color.FromRgb((byte)(c.R*.56+7), (byte)(c.G*.54+9), (byte)(c.B*.69+33));
            return c;
        }

        private Brush Ink(string hex) { return new SolidColorBrush(Tint(hex)); }
        private Brush Fade(string top, string bottom)
        {
            return new LinearGradientBrush(Tint(top), Tint(bottom), 90);
        }

        private static Drawing Draw(Action<DrawingContext> paint)
        {
            var group = new DrawingGroup();
            using (var d = group.Open()) paint(d);
            group.Freeze();
            return group;
        }

        private Drawing Flower(bool pink)
        {
            return Draw(delegate(DrawingContext d) {
                var petals = Geometry.Parse("M-4.9,-6.8 C-6.4,-11.3 -3,-14.6 0,-11.6 C3.6,-14.2 6.1,-11.3 4.9,-6.8 " +
                    "C8.8,-9.6 12.9,-7.3 11,-3.6 C14.6,-1 12.7,2.3 8,2.6 C11.8,5.4 10.9,10 6.8,9.3 " +
                    "C5.4,13.6 1.7,12.8 0,8.4 C-1.5,12.9 -6.2,13.5 -6.8,9.3 C-11.3,9.4 -11.6,5.6 -8,2.6 " +
                    "C-12.7,2.6 -14.7,-1.7 -11,-3.6 C-12.4,-7.8 -8.9,-9.3 -4.9,-6.8Z");
                var edge = new Pen(Ink(pink ? "A54665" : "B4574C"), 1.35) { LineJoin = PenLineJoin.Round };
                d.DrawGeometry(pink ? Fade("FFF2E6","FF7196") : Fade("FFFFE7","FFAD72"), edge, petals);
                d.DrawGeometry(Ink(pink ? "F46A88" : "F18A54"), null, Geometry.Parse(
                    "M-5,-7 Q-4,-4 -1,-3 L2,-3 Q3,-6 5,-7 Q4,-5 3,-2 L3,1 Q6,1 8,2.6 Q5,2 3,3 " +
                    "L1,4 Q1,7 0,8.5 Q0,6 -2,4 L-4,2 Q-7,3 -8,2.6 Q-5,2 -4,0 L-3,-2Z"));
                d.DrawGeometry(null, new Pen(Ink("FFFCEE"),1.3), Geometry.Parse(
                    "M-3.7,-8 Q-4,-12 -1,-11 M-9.7,-4 Q-10,-7 -6.8,-6.3 M6,-5.8 Q9,-7.4 9.6,-5"));
                d.DrawEllipse(Fade("FFEB79","FFA42D"), new Pen(Ink("C36B3B"),1.05), new Point(0,0), 4, 3.8);
                d.DrawEllipse(Ink("FFF9D0"), null, new Point(-1,-1.4), 1.5, .9);
                d.DrawEllipse(Ink("FFF9D0"), null, new Point(1.7,-.3), .6, .6);
            });
        }

        private void MakeDrawings()
        {
            rose = Flower(true);
            peach = Flower(false);
            stems = Draw(delegate(DrawingContext d) {
                // End each shoot at the contour of a foreground leaf.
                var stalks = Geometry.Parse("M401,185 Q404,176 401,168 M388,195 Q385,186 378,183 " +
                    "M411.4,199 Q412,193 416,189 M385,178.3 Q386,164 376,157");
                d.DrawGeometry(null, new Pen(Ink("31776B"),3), stalks);
                d.DrawGeometry(null, new Pen(Ink("94D481"),1), stalks);
                d.DrawGeometry(null, new Pen(Ink("327878"),1), Geometry.Parse(
                    "M399,182.6 Q401,184.5 402,187 M386,193.3 L389.8,196.5 M411,196 L411.4,201 M383,178.2 L387,178.5"));
            });
            bud = Draw(delegate(DrawingContext d) {
                d.DrawGeometry(Fade("FFDCC9","FA6280"), new Pen(Ink("A2465B"),1.2),
                    Geometry.Parse("M0,-7 C-8,-6 -7,4 0,6 C7,4 8,-6 0,-7Z"));
                d.DrawGeometry(null, new Pen(Ink("FFF9DD"),1.3), Geometry.Parse("M-3.7,-1 Q-4,-4 -1,-5"));
                d.DrawGeometry(null, new Pen(Ink("DC586E"),1), Geometry.Parse("M1,-6 Q-2,-2 1,4"));
                d.DrawGeometry(Fade("A6DA79","46AC7A"), new Pen(Ink("30716C"),1),
                    Geometry.Parse("M-6,0 Q-2,0 0,3 Q2,0 6,0 Q5,6 0,7 Q-5,6 -6,0Z"));
            });
            drop = Draw(delegate(DrawingContext d) {
                d.DrawGeometry(Fade("ECFFFF","5BD1FF"), new Pen(Ink("4183B3"),1),
                    Geometry.Parse("M0,-6 C-1,-4 -3.6,-1 -3.6,1 A3.6,3.6 0 0 0 3.6,1 Q3.6,-1 0,-6Z"));
                d.DrawEllipse(Brushes.White, null, new Point(-1.25,.55), .85, 1.4);
            });
            glint = Draw(delegate(DrawingContext d) {
                d.DrawGeometry(Brushes.LightYellow, null, Geometry.Parse(
                    "M0,-1 Q.12,-.12 .82,0 Q.12,.12 0,1 Q-.12,.12 -.82,0 Q-.12,-.12 0,-1Z"));
            });
        }

        private static void Place(DrawingContext d, Drawing art, double x, double y, double size, double tilt)
        {
            var m = Matrix.Identity;
            m.Scale(size,size);
            m.Rotate(tilt);
            m.Translate(x,y);
            d.PushTransform(new MatrixTransform(m));
            d.DrawDrawing(art);
            d.Pop();
        }

        private void Head(DrawingContext d, Drawing flower, double x, double y, double size, double tilt, double impact)
        {
            double t = elapsed - impact;
            double nod = Active && t > 0 ? Math.Sin(t*14)*Math.Exp(-t*3.6) : 0;
            Place(d,flower,x,y+nod*2.5,size,tilt+nod*8);
        }

        private void Sprinkle(DrawingContext d, double x, double y, double delay, double size)
        {
            double t = (elapsed-delay)/.5;
            if (t <= 0) return;
            if (t < 1)
            {
                double drift = x > 415 ? -6 : 8;
                Place(d,drop,x+drift*(1-t),y-43*(1-t*t),size*Math.Min(1,t*5),drift*1.25);
                return;
            }
            t -= 1;
            if (t < .6)
            {
                double r = t/.6;
                for (int side = -1; side <= 1; side += 2)
                    Place(d,drop,x+side*9*r,y-31*r*(1-r),(.54-.54*r)*size,side*55);
            }
            if (t < 1.5)
                Place(d,glint,x-2,y-10*t,6*size*Math.Sin(t*Math.PI/1.5),0);
        }

        protected override void OnRender(DrawingContext d)
        {
            if (lighting < 0) return;
            if (stage > 0)
            {
                d.DrawDrawing(stems);
                Head(d,bud,376,157,.76,-32,.72);
                Head(d,stage >= 2 ? rose : bud,401,168,1.05,9,.5);
                Head(d,stage >= 3 ? peach : bud,378,183,.85,-22,.61);
                Head(d,stage >= 3 ? peach : bud,416,189,.76,25,.82);
            }
            if (!Active) return;
            Sprinkle(d,401,165,0,1);
            Sprinkle(d,378,179,.11,.92);
            Sprinkle(d,stage == 0 ? 393 : 376,155,.22,.7);
            Sprinkle(d,416,186,.32,.95);
            Sprinkle(d,391,196,.46,.83);
            Sprinkle(d,421,164,.61,.87);
            Sprinkle(d,367,193,.74,.8);
        }
    }
}
