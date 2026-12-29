using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using XiaobaDesktop;

internal static class RoomDelightChecks
{
    private static void Check(bool ok, string why)
    {
        if (!ok) throw new InvalidOperationException(why);
    }

    internal static void Run(string output)
    {
        var effect = new RoomDelight();
        Check(!effect.Active && !effect.IsHitTestVisible && effect.Visibility != Visibility.Visible &&
            effect.Width == 200 && effect.Height == 190,"Initial passive overlay");
        var pet = output == null ? null : Animation.Load()["idle"].Frames[0];
        effect.Begin(true);
        effect.Advance(.3);
        effect.Stop();
        effect.Advance(.1);
        Check(!effect.Active && effect.Visibility != Visibility.Visible,"Immediate cancellation");
        foreach (bool celebrate in new[] { true,false })
        {
            effect.Begin(!celebrate);
            effect.Advance(2.3);
            effect.Begin(celebrate);
            foreach (double dt in new[] { -1, 0, double.NaN, double.PositiveInfinity }) effect.Advance(dt);
            Check(effect.Active && !effect.IsHitTestVisible && effect.Visibility == Visibility.Visible,
                "Restart and discard invalid time steps");

            var pixels = new byte[200*190*4];
            var sheet = new DrawingVisual();
            using (var d = sheet.RenderOpen())
            {
                int seen = 0, captures = 0;
                for (int i = 1; i <= 144 && effect.Active; i++)
                {
                    effect.Advance(1.0/24);
                    effect.Measure(new Size(200,190));
                    effect.Arrange(new Rect(0,0,200,190));
                    effect.UpdateLayout();
                    if (!effect.Active) break;
                    var bounds = VisualTreeHelper.GetContentBounds(effect);
                    Check(bounds.IsEmpty || new Rect(0,0,200,190).Contains(bounds),"Overflow at frame "+i+" "+bounds);
                    var frame = Raster(effect,200,190);
                    frame.CopyPixels(pixels,800,0);
                    int count = 0;
                    for (int j = 3; j < pixels.Length; j += 4)
                    {
                        if (pixels[j] == 0) continue;
                        int x = j/4%200, y = j/800;
                        if (x >= 64 && x < 136 && y >= 54 && y < 121)
                            throw new InvalidOperationException("Covered face at frame "+i+" ("+x+","+y+")");
                        if (pixels[j] > 80) count++;
                    }
                    if (count > 15) seen++;
                    int stride = celebrate ? 9 : 10;
                    if (pet == null || i%stride != 5 || captures >= 12) continue;
                    int left = 200*(captures%4), top = 190*(captures/4);
                    d.DrawRectangle(captures%2 == 0 ? Brushes.MidnightBlue : Brushes.Bisque,
                        null,new Rect(left,top,200,190));
                    d.DrawImage(pet,new Rect(left+38,top+46,124,134));
                    d.DrawImage(frame,new Rect(left,top,200,190));
                    captures++;
                }
                Check(seen >= 96,"At least four seconds of visible motion");
            }
            effect.Advance(.1);
            Check(!effect.Active && effect.Visibility != Visibility.Visible && !effect.IsHitTestVisible,
                "Overlay stops within six seconds");
            if (output == null) continue;
            Directory.CreateDirectory(output);
            var png = new PngBitmapEncoder();
            png.Frames.Add(BitmapFrame.Create(Raster(sheet,800,570)));
            using (var file = File.Create(Path.Combine(output,celebrate ? "room-stars.png" : "room-butterfly.png")))
                png.Save(file);
        }
        Console.WriteLine("PASS both overlays stay in bounds, clear the face, restart and finish");
    }

    private static BitmapSource Raster(Visual visual,int width,int height)
    {
        var bitmap = new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }
}
