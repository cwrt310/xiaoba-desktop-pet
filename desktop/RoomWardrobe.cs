using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace XiaobaDesktop
{
    internal sealed partial class RoomScene
    {
        private PetWardrobe wardrobe;

        internal void SetOutfit(int id)
        {
            if (id<1 || id>3) id=0;
            if ((wardrobe==null ? 0 : wardrobe.Id)==id) return;
            var current=Undressed(sprite.Source as BitmapSource);
            wardrobe=id==0 ? null : new PetWardrobe(id,motions);
            if (Game!=null) sprite.Source=Dressed(current);
            else DrawPet();
        }

        private BitmapSource Dressed(BitmapSource frame)
        {
            return wardrobe==null ? frame : wardrobe.Dressed(frame);
        }

        private BitmapSource Undressed(BitmapSource frame)
        {
            return wardrobe==null ? frame : wardrobe.Undressed(frame);
        }

        private Animation DressedIdle()
        {
            return wardrobe==null ? motions["idle"] : wardrobe.DressedIdle();
        }
    }

    // Register the fabric to the ball in the original artwork. Compositing before
    // the pose is drawn keeps the book, fingers, teacup and quilt in front.
    internal sealed class PetWardrobe
    {
        internal readonly int Id;
        private readonly Animation idle;
        private Animation dressedIdle;
        private readonly Dictionary<BitmapSource,BitmapSource> frames=new Dictionary<BitmapSource,BitmapSource>();
        private readonly Queue<BitmapSource> recent=new Queue<BitmapSource>();
        private readonly byte[] fabric;
        private byte[] pixels;
        private BitmapSource last,original;

        internal PetWardrobe(int id,Dictionary<string,Animation> motions)
        {
            Id=id;
            idle=motions["idle"];
            fabric=Pattern();
        }

        internal Animation DressedIdle()
        {
            if (dressedIdle!=null) return dressedIdle;
            var samples=new BitmapSource[idle.Frames.Length];
            for (int i=0;i<samples.Length;i++) samples[i]=Dressed(idle.Frames[i]);
            dressedIdle=new Animation { Interval=idle.Interval,Frames=samples,Directions=idle.Directions,Outfit=this };
            return dressedIdle;
        }

        internal BitmapSource Undressed(BitmapSource frame)
        {
            if (frame==null) return null;
            if (frame==last) return original;
            foreach (var pair in frames)
                if (pair.Value==frame) return pair.Key;
            return frame;
        }

        internal BitmapSource Dressed(BitmapSource frame)
        {
            if (frame==null) return null;
            if (original==frame) return last;
            original=frame;
            if (!frames.TryGetValue(frame,out last))
            {
                last=Compose(frame);
                // One outfit at a time. Cap transient poses, including the custom
                // six-frame blends generated whenever a wave interrupts a blink.
                if (recent.Count>=96) frames.Remove(recent.Dequeue());
                frames.Add(frame,last);
                recent.Enqueue(frame);
            }
            return last;
        }

        private BitmapSource Compose(BitmapSource frame)
        {
            int w=frame.PixelWidth,h=frame.PixelHeight;
            if (pixels==null || pixels.Length!=w*h*4) pixels=new byte[w*h*4];
            var source=frame.Format==PixelFormats.Pbgra32 ? frame :
                new FormatConvertedBitmap(frame,PixelFormats.Pbgra32,null,0);
            source.CopyPixels(pixels,w*4,0);
            double unit=w/132.0;
            double weight=0,cx=0,cy=0;
            // The light at the centre of the core is always cyan. Keep eyes,
            // ribbons and the outer rim of the coat out of the measurement.
            for (int y=h*40/100;y<h*61/100;y++)
            for (int x=w*23/100;x<w*77/100;x++)
            {
                int i=4*(y*w+x);
                int cyan=Math.Min(pixels[i]-175,Math.Min(pixels[i+1]-120,pixels[i+1]-pixels[i+2]-45));
                if (cyan<=0) continue;
                cx+=cyan*(x+.5); cy+=cyan*(y+.5); weight+=cyan;
            }
            if (weight==0) return frame;
            cx/=weight; cy/=weight;
            int side=cx<w*.39 ? 1 : cx>w*.61 ? -1 : 0;
            // A jumping pose contracts towards the top of the sheet. Measure its
            // boot line so the hem shortens with it, before jump registration.
            int foot=0;
            if (side==0)
                for (int y=h-1;y>h*.6 && foot==0;y--)
                {
                    int opaque=0;
                    for (int x=w*38/100;x<w*62/100;x++)
                        if (pixels[4*(y*w+x)+3]>=140) ++opaque;
                    if (opaque>=w/20) foot=y;
                }
            double scale=side!=0 ? unit : Math.Min(unit,Math.Max(unit*.87,(foot-cy+3)/67));
            for (int y=0;y<h;y++)
            for (int x=0;x<w;x++)
            {
                int i=4*(y*w+x);
                double u=(x+.5-cx)/scale,v=(y+.5-cy)/scale;
                if (pixels[i+3]>0)
                {
                    // Side-looking eyes can move well beyond the cheeks of
                    // the neutral pose. Follow the bows above the eye line.
                    bool bow=side==0 ? Math.Abs(u)>17 : u*side>15 || u*side < -9;
                    if ((bow && v < -30 && v > -54) || (v > -13 && (v>7 || Math.Abs(u)>9)))
                        Tint(i);
                }
                if (side!=0)
                {
                    // In profile the flared train follows behind the hips.
                    if (v<13) continue;
                    u=(u*side-11-.47*(v-13))/.82;
                    v=(v-13)/.80+10;
                }
                if (u<=-32 || u>=32 || v<=-16 || v>=48) continue;
                int j=4*((int)((v+16)*Density)*64*Density+(int)((u+32)*Density));
                int keep=255-fabric[j+3];
                if (keep==255) continue;
                for (int c=0;c<4;c++) pixels[i+c]=(byte)(fabric[j+c]+(pixels[i+c]*keep+127)/255);
            }
            var result=BitmapSource.Create(w,h,96,96,PixelFormats.Pbgra32,null,pixels,w*4);
            result.Freeze();
            return result;
        }

        // Remap the cool-dyed highlights in the hair bows, coat and boots.
        // Preserve the original folds, neutral hair, skin and premultiplied edges.
        private void Tint(int i)
        {
            int b=pixels[i],g=pixels[i+1],r=pixels[i+2];
            int dye=Math.Min(b-r,b-g);
            if (dye<=24) return;
            dye=Math.Min(dye,(dye-24)*2);
            if (Id==1) { r+=dye; b-=dye*9/20; g+=dye/8; }
            if (Id==2) { g+=dye*9/10; b-=dye/3; }
            if (Id==3) { r+=dye*2/3; g-=g/6; }
            pixels[i]=(byte)b; pixels[i+1]=(byte)g; pixels[i+2]=(byte)r;
        }

        private const int Density=3;
        private byte[] Pattern()
        {
            var visual=new DrawingVisual();
            using (var d=visual.RenderOpen())
            {
                d.PushTransform(new TranslateTransform(32,16));
                if (Id==1) Petals(d);
                if (Id==2) Sailor(d);
                if (Id==3) Night(d);
                d.Pop();
            }
            int size=64*Density;
            var bitmap=new RenderTargetBitmap(size,size,96*Density,96*Density,PixelFormats.Pbgra32);
            bitmap.Render(visual);
            // Prefilter once over a source pixel so thin piping stays smooth
            // as the waist moves by fractions of a pixel on each breath.
            var raw=new byte[size*size*4];
            var data=new byte[raw.Length];
            bitmap.CopyPixels(raw,size*4,0);
            int row=size*4;
            for (int j=row+4;j<raw.Length-row-4;j++)
            {
                int sum=0;
                for (int i=j-row;i<=j+row;i+=row)
                    sum+=raw[i-4]+raw[i]+raw[i+4];
                data[j]=(byte)((sum+4)/9);
            }
            return data;
        }

        private static void Sew(DrawingContext d,string fill,string outline,double width,string path)
        {
            var pen=outline==null ? null : new Pen(PanelTheme.Paint(outline),width) {
                LineJoin=PenLineJoin.Round,StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round };
            Brush cloth=null;
            if (fill!=null)
            {
                var tones=fill.Split('/');
                cloth=tones.Length==1 ? PanelTheme.Paint(fill) :
                    new LinearGradientBrush((Color)ColorConverter.ConvertFromString(tones[0]),
                        (Color)ColorConverter.ConvertFromString(tones[1]),85);
            }
            d.DrawGeometry(cloth,pen,Geometry.Parse(path));
        }

        private static void Petals(DrawingContext d)
        {
            const string seam="#813459";
            Sew(d,"#FFF4E9/#FFB4BF",seam,1.1,
                "M-11,-11 Q-8,-15 0,-9 Q8,-15 11,-11 Q11,-6 6,-5 L0,-8 -6,-5 Q-11,-6 -11,-11Z");
            Sew(d,"#C94471/#F68099",seam,1.2,
                "M-9,11 Q-13,20 -26,30 Q-25,36 -18,35 Q-15,40 -8,38 Q0,43 8,38 Q15,40 18,35 Q25,36 26,30 Q13,20 9,11Z");
            Sew(d,null,"#FFF9EE",2,
                "M-23,31 Q-21,34 -17,32 Q-15,37 -8,35 Q0,40 8,35 Q15,37 17,32 Q21,34 23,31");
            Sew(d,"#FFF1DA/#FF8BA9",seam,1,
                "M-8,10 Q-16,19 -26,26 Q-23,32 -16,29 Q-10,36 -4,31 Q0,36 5,31 Q12,35 16,29 Q23,32 26,26 Q16,19 8,10Z");
            Sew(d,"#E45683",null,0,"M-7,12 Q-12,23 -20,29 L-15,29Z M7,12 Q12,23 20,29 L15,29Z M0,13 L-7,32 -3,30Z");
            Sew(d,"#A33361",seam,.9,"M-8,8 Q0,10 8,8 L10,14 Q0,17 -10,14Z");
            Sew(d,null,"#FFDB99",1.4,"M-8,12 Q0,14 8,12");
            for (int k=0;k<3;k++)
            {
                d.PushTransform(new TranslateTransform(k==0 ? 8 : k==1 ? -13 : 12,k==0 ? 14 : k==1 ? 24 : 26));
                double radius=k==0 ? 2.3 : 1.45;
                for (int j=0;j<5;j++)
                {
                    d.PushTransform(new RotateTransform(j*72));
                    d.DrawEllipse(Brushes.FloralWhite,null,new Point(0,-radius),radius*.75,radius);
                    d.Pop();
                }
                d.DrawEllipse(Brushes.Orange,null,new Point(),radius*.72,radius*.72);
                d.Pop();
            }
        }

        private static void Sailor(DrawingContext d)
        {
            const string seam="#153658";
            Sew(d,"#F9FFFD/#62E8CF",seam,1,
                "M-11,-12 L-7,-14 0,-9 7,-14 11,-12 7,-5 0,-8 -7,-5Z");
            Sew(d,"#177880/#63E8C3",seam,1.2,
                "M-9,12 Q-14,20 -23,28 Q0,36 23,28 Q14,20 9,12Z");
            Sew(d,"#177485",null,0,
                "M-7,14 L-18,29 -13,31Z M-2,14 L-7,31 -3,32Z M2,14 L3,32 7,31Z M7,14 L13,31 18,29Z");
            Sew(d,null,seam,3.2,"M-20,26 Q0,33 20,26");
            Sew(d,null,"#FAFFFF",1.3,"M-20,26 Q0,33 20,26");
            Sew(d,"#F7FFFB/#A8FADF",seam,1,"M-8,9 Q0,11 8,9 L11,15 Q0,19 -11,15Z");
            Sew(d,"#FFD06C/#FE7142","#942E49",.8,"M0,9 L6,18 1,16 -1,21 -4,11Z");
            d.DrawEllipse(Brushes.Gold,new Pen(Brushes.DarkSlateBlue,.9),new Point(0,11),2.4,2.4);
        }

        private static void Night(DrawingContext d)
        {
            const string seam="#36225C";
            const string gold="#FFE18A";
            Sew(d,"#985CC3/#482761",gold,1.1,
                "M-10,-12 Q-6,-13 0,-9 Q6,-13 10,-12 L7,-6 0,-8 -7,-6Z");
            Sew(d,"#312253/#A470E0",seam,1.4,
                "M-9,10 Q-14,23 -28,34 Q-27,43 -11,44 Q-7,34 0,31 Q7,34 11,44 Q27,43 28,34 Q14,23 9,10Z");
            Sew(d,"#291E47/#6547BF",seam,1.1,
                "M-8,9 Q-15,23 -21,29 Q0,39 21,29 Q15,23 8,9Z");
            Sew(d,null,gold,1.2,"M-24,36 Q-8,34 0,13 Q8,34 24,36 M-8,11 Q0,15 8,11");
            Sew(d,null,"#CCB4FF",1.3,"M-12,30 Q0,34 12,30 M-24,39 Q-20,41 -14,41 M14,41 Q20,41 24,39");
            Sew(d,gold,seam,.7,"M0,8 L2,12 7,12 3,15 4,20 0,17 -4,20 -3,15 -7,12 -2,12Z");
            Sew(d,"#FFFBD9",null,0,"M-13,19 L-12,23 -9,24 -12,25 -13,29 -14,25 -17,24 -14,23Z " +
                "M13,19 L14,22 17,23 14,24 13,27 12,24 9,23 12,22Z M0,22 L1,25 4,26 1,27 0,30 -1,27 -4,26 -1,25Z");
        }
    }
}
