using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using XiaobaDesktop;

internal static class StrideChecks
{
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException("Desktop gait: " + message);
    }

    // Track the same physical gesture on two monitors. Extra render samples
    // must not change the distance travelled, even across the DPI boundary.
    private static DragMotion Stroke(double speed, bool cross)
    {
        var drag = new DragMotion();
        double x = 8;
        drag.Track(new Vector(x, 0), 0);
        for (int i = 1; i <= 32; ++i)
        {
            double scale = cross && i > 16 ? 2 : 1;
            x += scale * speed;
            if (cross) drag.Sample(i * 16 - 7);
            drag.Track(new Vector(x, 0), i * 16, 1 / scale);
        }
        return drag;
    }

    private static void CheckTiming()
    {
        var walk = Stroke(1, false).Sample(512);
        var run = Stroke(4, false).Sample(512);
        var highDpi = Stroke(4, true).Sample(512);
        Check(walk.Turn == 1 && run.Turn == 1 && run.Side > 3 * walk.Side &&
            run.Phase - walk.Phase > .5, "cadence should follow travel speed");
        Check(highDpi.Side == run.Side && highDpi.Phase == run.Phase, "DPI and refresh independence");
        var fast = Stroke(80, false);
        Check(fast.Sample(512).Side == 1 && fast.Sample(512).Phase == Stroke(800, false).Sample(512).Phase,
            "rapid flick is bounded");
        Check(fast.Rested(792) && fast.Sample(792).Turn == 0 && fast.Sample(792).Side < .03,
            "stationary pointer stops the run");
        var vertical = new DragMotion();
        vertical.Track(new Vector(0, 48), 0);
        var fall = vertical.Sample(0);
        Check(fall.Turn == 0 && fall.Down == 1 && fall.Side == 0, "vertical drop remains forward-facing");
        var light = StridePose.Cushion(.09, 0, 0);
        var deep = StridePose.Cushion(.09, 0, fall.Down);
        Check(deep.M22 < light.M22 && deep.M21 == 0, "faster drop bends knees further");
        Check(StridePose.Cushion(0, 1, 1).IsIdentity &&
            StridePose.Cushion(PetActivity.Duration("settle"), 1, 1).IsIdentity, "exact release boundaries");
        bool reduced = DesktopPreferences.ReduceMotion;
        try
        {
            DesktopPreferences.ReduceMotion = true;
            Check(StridePose.Cushion(.09, 1, 1).IsIdentity, "still release under reduced motion");
        }
        finally { DesktopPreferences.ReduceMotion = reduced; }
    }

    private static BitmapSource Frame(FrameworkElement actor, Matrix placement)
    {
        actor.RenderTransform = new MatrixTransform(placement);
        RenderOptions.SetBitmapScalingMode(actor, BitmapScalingMode.HighQuality);
        actor.Measure(new Size(100, 108));
        actor.Arrange(new Rect(0, 0, 100, 108));
        actor.UpdateLayout();
        var bitmap = new RenderTargetBitmap(150, 162, 144, 144, PixelFormats.Pbgra32);
        bitmap.Render(actor);
        return bitmap;
    }

    private static byte[] Pixels(BitmapSource image)
    {
        int stride = image.PixelWidth * 4;
        var pixels = new byte[stride * image.PixelHeight];
        image.CopyPixels(pixels, stride, 0);
        for (int i = 3; i < pixels.Length; i += 4)
            if (i < stride || i >= pixels.Length - stride || i % stride == 3 || i % stride == stride - 1)
                Check(pixels[i] < 128, "clipped boot or ribbon");
        return pixels;
    }

    private static long Delta(byte[] a, byte[] b)
    {
        long sum = 0;
        for (int i = 0; i < a.Length; ++i) sum += Math.Abs(a[i] - b[i]);
        return sum;
    }

    internal static void Run(Dictionary<string, Animation> motions, string output)
    {
        CheckTiming();
        var wardrobe = new PetWardrobe(1, motions);
        var layer = new RoomStride();
        var drag = Stroke(4, false);
        var keys = new[] { 0, 2, 4, 6, 7, 8, 11, 14, 17 };
        var strip = new BitmapSource[keys.Length];
        byte[] first = null, previous = null;
        long peak = 0;
        long now = 0;
        for (int i = 0; i <= keys[keys.Length - 1]; ++i)
        {
            now = 528 + i * 16;
            double before = drag.Sample(now).Phase;
            drag.Track(new Vector(132 - 4 * i, 0), now);
            var pose = drag.Sample(now);
            Check(Math.Abs(pose.Phase - before) < 1e-8, "reversal reset stride");
            if (i == 0) Check(drag.Direction == -1 && pose.Turn == 1 && pose.Side > 0, "reversal lost momentum");
            if (i == 7) Check(Math.Abs(pose.Turn) < .05 && pose.Side < 0, "reversal missed front pose");
            if (i == 15) Check(pose.Turn == -1, "incomplete reversal");
            pose.Draw(layer, motions, wardrobe);
            var frame = Frame(layer, Animation.Rest);
            int key = Array.IndexOf(keys, i);
            if (key >= 0) strip[key] = frame;
            var pixels = Pixels(frame);
            if (first == null) first = pixels;
            else peak = Math.Max(peak, Delta(previous, pixels));
            previous = pixels;
        }
        long cut = Delta(first, previous);
        Console.WriteLine("Desktop reversal: peak change {0:P1} of a direct turn", peak / (double)cut);
        Check(peak > 0 && peak < .85 * cut, "abrupt reversal");
        var release = drag.Sample(now);
        for (int i = 0; i <= 46; ++i)
        {
            double t = Math.Min(PetActivity.Duration("settle"), i / 60.0);
            var matrix = StridePose.Cushion(t, release.Side, release.Down);
            Check(Math.Abs(matrix.Transform(new Point(50, 105)).Y - 105) < .001, "sliding sole");
            matrix.Append(Animation.Rest);
            release.Released(t).Draw(layer, motions, wardrobe);
            var frame = Frame(layer, matrix);
            var pixels = Pixels(frame);
            if (i == 0) Check(Delta(previous, pixels) == 0, "release cut to front");
            if (i == 46)
            {
                var rest = MotionChecks.RestPose(wardrobe.DressedIdle());
                Check(Delta(Pixels(Frame(rest, Animation.Rest)), pixels) < pixels.Length, "release missed rest");
            }
            previous = pixels;
        }
        if (output != null) SaveStrip(output, motions, strip, release);
    }

    private static void SaveStrip(string output, Dictionary<string, Animation> motions,
        BitmapSource[] strip, StridePose release)
    {
        var layer = new RoomStride();
        var activity = new PetActivity { DesktopView = true };
        var jump = motions["jumping"];
        var coat = new PetWardrobe(1, motions);
        var night = new PetWardrobe(3, motions);
        var sailor = new PetWardrobe(2, motions).DressedIdle();
        var sheet = new DrawingVisual();
        using (var d = sheet.RenderOpen())
        {
            for (int row = 0; row < 4; ++row)
                d.DrawRectangle(row % 2 == 0 ? Brushes.AliceBlue : Brushes.Lavender, null, new Rect(0, row * 116, 900, 116));
            for (int i = 0; i < strip.Length; ++i)
            {
                d.DrawImage(strip[i], new Rect(100 * i, 2, 100, 108));
                double t = new[] { 0, .04, .085, .125, .15, .21, .32, .48, .76 }[i];
                var matrix = StridePose.Cushion(t, release.Side, release.Down);
                matrix.Append(Animation.Rest);
                release.Released(t).Draw(layer, motions, coat);
                d.DrawImage(Frame(layer, matrix), new Rect(100 * i, 118, 100, 108));
                int pose = new[] { 0, 20, 28, 39, 57, 75, 86, 91, 114 }[i];
                var sprite = new Image { Source = night.Dressed(jump.Frames[pose]) };
                d.DrawImage(Frame(sprite, jump.Placement(pose)), new Rect(100 * i, 234, 100, 108));
                string scene = i < 3 ? "study" : i < 6 ? "write" : "tea";
                activity.SetFrame(scene, new[] { 1.1, 3.46, 5.27, .92, 2.65, 4.3, 1.04, 2.91, 4.89 }[i], sailor);
                d.DrawImage(Frame(activity, Animation.Rest), new Rect(100 * i, 350, 100, 108));
            }
        }
        var bitmap = new RenderTargetBitmap(1350, 696, 144, 144, PixelFormats.Pbgra32);
        bitmap.Render(sheet);
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(bitmap));
        using (var stream = File.Create(Path.Combine(output, "desktop-motion.png"))) png.Save(stream);
    }
}
