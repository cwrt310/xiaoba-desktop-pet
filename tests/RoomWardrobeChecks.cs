using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using XiaobaDesktop;

internal static class RoomWardrobeChecks
{
    private static void Check(bool ok,string label)
    {
        if (!ok) throw new InvalidOperationException("Room wardrobe: "+label);
    }

    private static byte[] Pixels(BitmapSource image)
    {
        var bytes=new byte[image.PixelWidth*image.PixelHeight*4];
        new FormatConvertedBitmap(image,PixelFormats.Pbgra32,null,0).CopyPixels(bytes,image.PixelWidth*4,0);
        return bytes;
    }

    private static BitmapSource Portrait(RoomScene room)
    {
        room.Measure(new Size(600,300));
        room.Arrange(new Rect(0,0,600,300));
        room.UpdateLayout();
        var image=new RenderTargetBitmap(1200,600,192,192,PixelFormats.Pbgra32);
        image.Render(room);
        return new CroppedBitmap(image,new Int32Rect((int)(room.Position*2)-140,200,280,360));
    }

    internal static void Run(string output)
    {
        var motions=Animation.Load();
        var source=motions["idle"].Frames[0];
        var plain=Pixels(source);
        for (int id=1;id<=3;id++)
        {
            var clothes=new PetWardrobe(id,motions);
            var idle=clothes.DressedIdle();
            Check(idle.Interval==motions["idle"].Interval && idle.LoopLength==motions["idle"].LoopLength,"timing");
            var dressed=clothes.Dressed(source);
            Check(dressed.IsFrozen && dressed==idle.Frames[0] && clothes.Undressed(dressed)==source,"frame reuse");
            var pixels=Pixels(dressed);
            int changes=0;
            for (int y=0;y<source.PixelHeight;y++)
            for (int x=0;x<source.PixelWidth;x++)
            {
                int index=4*(y*source.PixelWidth+x);
                double u=(x+.5)/source.PixelWidth,v=(y+.5)/source.PixelHeight;
                if (pixels[index]==plain[index] && pixels[index+1]==plain[index+1] && pixels[index+2]==plain[index+2]) continue;
                Check(!(Math.Abs(u-.5)<.11 && v>.22 && v<.39),"eyes and face");
                Check(!(Math.Abs(u-.5)<.035 && Math.Abs(v-.5)<.024),"original ball");
                if (v>.6 && v<.8) changes++;
            }
            Check(changes>source.PixelWidth*source.PixelHeight*.025,"full skirt");
        }
        Check(plain.SequenceEqual(Pixels(source)),"unmodified artwork");
        var rows=new[]{"idle","waving","walk","study","tea","nap","play"};
        var sheet=new DrawingVisual();
        using (var d=sheet.RenderOpen())
        for (int r=0;r<rows.Length;r++)
        {
            var room=new RoomScene(motions,delegate {});
            room.Configure(12,0,0,false,false);
            if (r>0) room.Act(rows[r]=="walk" ? "study" : rows[r]);
            room.Advance(new double[]{.8,.9,.8,3.5,3.3,4.5,.3}[r]);
            Check(r==2 ? room.Walking : room.Activity==rows[r],"pose "+rows[r]);
            var neutral=Portrait(room);
            var initial=Pixels(neutral);
            byte[] previous=initial;
            d.DrawImage(neutral,new Rect(0,r*180,140,180));
            for (int id=1;id<=3;id++)
            {
                room.SetOutfit(id);
                var frame=Portrait(room);
                var next=Pixels(frame);
                Check(!next.SequenceEqual(previous),"distinct outfit "+id+" during "+rows[r]);
                previous=next;
                d.DrawImage(frame,new Rect(id*140,r*180,140,180));
            }
            room.SetOutfit(0);
            Check(initial.SequenceEqual(Pixels(Portrait(room))),"same pose restored during "+rows[r]);
        }
        if (output==null) return;
        var bitmap=new RenderTargetBitmap(1120,rows.Length*360,192,192,PixelFormats.Pbgra32);
        bitmap.Render(sheet);
        var encoder=new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using (var file=File.Create(Path.Combine(output,"room-wardrobe.png"))) encoder.Save(file);
    }
}
