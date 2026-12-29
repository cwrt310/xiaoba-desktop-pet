using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using XiaobaDesktop;

internal static class RoomWalkChecks
{
    private static void Check(bool ok,string label)
    {
        if (!ok) throw new InvalidOperationException("Room walk: "+label);
    }

    private static BitmapSource Frame(RoomScene room)
    {
        room.Measure(new Size(600,300));
        room.Arrange(new Rect(0,0,600,300));
        room.UpdateLayout();
        var surface=new RenderTargetBitmap(600,300,96,96,PixelFormats.Pbgra32);
        surface.Render(room);
        var crop=new Int32Rect((int)Math.Round(room.Position)-68,(int)Math.Round(room.FootY)-150,136,156);
        return new CroppedBitmap(surface,crop);
    }

    private static byte[] Pixels(BitmapSource image)
    {
        var data=new byte[image.PixelWidth*image.PixelHeight*4];
        image.CopyPixels(data,4*image.PixelWidth,0);
        return data;
    }

    private static int Delta(byte[] a,byte[] b)
    {
        int total=0;
        for (int i=0;i<a.Length;i++) total+=Math.Abs(a[i]-b[i]);
        return total;
    }

    private static void CheckTurn(Animation idle,Animation gait,int direction)
    {
        // Compare a rendered turn with the old cut straight from idle to
        // the wide stance. Use the real artwork and premultiplied edges.
        var model=new RoomStride();
        model.Measure(new Size(100,108));
        model.Arrange(new Rect(0,0,100,108));
        Func<double,int,byte[]> sample=(turn,index)=>{
            model.Step(idle.Frames[0],gait.Frames[index],direction,turn,.25);
            model.UpdateLayout();
            var image=new RenderTargetBitmap(100,108,96,96,PixelFormats.Pbgra32);
            image.Render(model);
            return Pixels(image);
        };
        int contact=gait.LoopLength/4;
        var previous=sample(0,contact);
        int cut=Delta(previous,sample(1,0)),peak=0;
        for (int i=1;i<=12;i++)
        {
            double t=i/12.0;
            var next=sample(t*t*(3-2*t),contact);
            peak=Math.Max(peak,Delta(previous,next));
            previous=next;
        }
        Check(peak>0 && peak<cut*.83,"rendered turn reduces peak displacement");
        Console.WriteLine("Turn {0}: peak pixel delta {1:P1} of the direct cut",direction,peak/(double)cut);
    }

    internal static void Run(string output)
    {
        var motions=Animation.Load();
        CheckTurn(motions["idle"],motions["running-left"],-1);
        CheckTurn(motions["idle"],motions["running-right"],1);
        var sheet=new DrawingVisual();
        using (var d=sheet.RenderOpen())
        for (int row=0;row<4;row++)
        {
            var room=new RoomScene(motions,delegate {});
            room.Configure(12,0,0,false,false);
            room.SetVisitDays(7);
            room.ShowRibbon(true);
            room.SetOutfit(row);
            var body=room.Children.OfType<Grid>().Single(g=>g.Children.OfType<RoomStride>().Any());
            var stride=body.Children.OfType<RoomStride>().Single();
            var ribbon=body.Children.OfType<Image>().Single(i=>i.Width==20);
            double start=room.Position;
            double dx=new double[]{-146,183,11,1}[row];
            if (row==3) room.Act("tend");
            else room.CallTo(start+dx);
            Check(room.Walking,"approach");
            const double dt=1.0/60;
            double last=0,cruise=0;
            var previous=new Point(34,13);
            int count=0;
            while (room.Walking && count<200)
            {
                var pin=ribbon.RenderTransform.Transform(new Point(10,6));
                Check((pin-stride.Pin).Length<.001 && (pin-previous).Length<4.5,"ribbon registration");
                if (row>=2) Check(Math.Abs(pin.X-34)<3,"short steps face forward");
                previous=pin;
                double x=room.Position;
                room.Advance(dt);
                double delta=(room.Position-x)*Math.Sign(dx);
                Check(delta>=-1e-8 && delta<2.2,"continuous forward travel");
                if (row<2)
                {
                    if (count==0) Check(delta<.01,"soft start");
                    if (count==24) cruise=delta;
                    if (count>=25 && count<=60) Check(Math.Abs(delta-cruise)<.001,"steady cruise");
                }
                last=delta;
                count++;
            }
            Check(!room.Walking && Math.Abs(room.Position-start-dx)<.001 && last<.02,"gentle stop");
            Check(stride.Visibility!=Visibility.Visible && (previous-new Point(34,13)).Length<.3,"planted pose");
            Check(row==3 ? room.FootY==245 && room.Activity=="tend" : room.Activity=="waving","arrival gesture");
            if (row>=2) Check(count<=36,"compact footwork");
            if (output!=null)
            {
                room.PoseForOutfit();
                if (row==3) room.Act("tend");
                else room.CallTo(start+dx);
                int[] samples=row<2 ? new[]{0,3,5,7,10,count/2,count-10,count-7,count-5,count-3,count}
                    : Enumerable.Range(0,11).Select(i=>i*count/10).ToArray();
                for (int i=0;i<samples.Length;i++)
                {
                    if (i>0) room.Advance((samples[i]-samples[i-1])*dt);
                    d.DrawImage(Frame(room),new Rect(i*136,row*156,136,156));
                }
            }
        }
        var a=new RoomScene(motions,delegate {});
        var b=new RoomScene(motions,delegate {});
        a.Act("study"); b.Act("study");
        a.Advance(.77);
        for (int i=0;i<11;i++) b.Advance(.07);
        Check(Math.Abs(a.Position-b.Position)<.001 && Math.Abs(a.FootY-b.FootY)<.001,"refresh independence");
        var plain=Pixels(Frame(a));
        a.SetOutfit(2);
        Check(!plain.SequenceEqual(Pixels(Frame(a))),"visible outfit during a stride");
        a.SetOutfit(0);
        Check(plain.SequenceEqual(Pixels(Frame(a))),"outfit change preserves phase");
        double stop=a.Position;
        a.Act("pat");
        a.Advance(.12);
        Check(!a.Walking && a.Position==stop && a.Activity=="pat","interrupt without overshoot");
        b.CallTo(396);
        b.Advance(3);
        Check(!b.Walking && b.Position==396 && b.Activity=="waving","reverse and arrive");
        if (output==null) return;
        var review=new RenderTargetBitmap(11*136,4*156,96,96,PixelFormats.Pbgra32);
        review.Render(sheet);
        var png=new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(review));
        using (var file=File.Create(Path.Combine(output,"room-walk.png"))) png.Save(file);
    }
}
