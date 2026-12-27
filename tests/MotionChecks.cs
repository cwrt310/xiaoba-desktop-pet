using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using XiaobaDesktop;

internal static class MotionChecks
{
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    internal static void Run(Dictionary<string, Animation> motions)
    {
        foreach (var pair in motions)
            foreach (var frame in pair.Value.Frames)
                Check(frame.IsFrozen, pair.Key + " has a mutable frame");
        var idle = motions["idle"];
        Check(idle.Frames[0] == idle.Frames[1], "repeated idle samples allocated twice");
        Check(idle.FrameAt("idle", 4335) == idle.Frames.Length, "idle cycle drift");
        Check(motions["waving"].FrameAt("waving", 2671) == 136, "wave ended early");
        Check(motions["jumping"].FrameAt("jumping", 1932) == 115, "jump duration changed");
        foreach (double scale in new[] { 1.0, 1.25, 1.5, 2.0 }) CheckJump(motions["jumping"], scale);
        CheckGait(motions["running-left"]);
        CheckGait(motions["running-right"]);
    }

    // Measure the rendered silhouette, including resampling and the placement matrix.
    private static void CheckJump(Animation jump, double scale)
    {
        int width = (int)(100 * scale), height = (int)(108 * scale), stride = width * 4;
        var pixels = new byte[stride * height];
        int last = jump.Frames.Length - 1;
        Check(jump.Placement(0) == Animation.Rest && jump.Placement(last) == Animation.Rest,
            "jump must join the rest pose at both ends");
        var visual = new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(visual, BitmapScalingMode.HighQuality);
        double start = 0, previous = 0, speed = 0, peak = 0, coverage = 0;
        double maxStep = 0, maxAcceleration = 0, maxReverse = 0, maxScaleStep = 0;
        for (int i = 0; i <= last; ++i)
        {
            var placement = jump.Placement(i);
            using (var dc = visual.RenderOpen())
            {
                dc.PushTransform(new MatrixTransform(placement));
                dc.DrawImage(jump.Frames[i], new Rect(0, 0, 100, 108));
                dc.Pop();
            }
            var image = new RenderTargetBitmap(width, height, 96 * scale, 96 * scale, PixelFormats.Pbgra32);
            image.Render(visual);
            image.CopyPixels(pixels, stride, 0);
            double area = 0, moment = 0;
            for (int y = 0; y < height; ++y)
            {
                int row = 0;
                for (int j = y * stride + 3; j < (y + 1) * stride; j += 4)
                    row += pixels[j];
                area += row;
                moment += row * (y + .5);
            }
            Check(area > 0, "blank jump frame " + i);
            double center = moment / (area * scale);
            if (i == 0) { start = previous = center; coverage = area; }
            if (i == last / 2)
            {
                peak = start - center;
                Check(Math.Abs(area / coverage - 1) < .04, "jump apex changed body size");
            }
            double delta = center - previous;
            maxStep = Math.Max(maxStep, Math.Abs(delta));
            if (i > 1) maxAcceleration = Math.Max(maxAcceleration, Math.Abs(delta - speed));
            if (i > 0) maxScaleStep = Math.Max(maxScaleStep, Math.Abs(placement.M11 - jump.Placement(i - 1).M11));
            double phase = (double)i / last;
            if (phase >= .25 && phase <= .75)
                maxReverse = Math.Max(maxReverse, phase < .5 ? delta : -delta);
            previous = center;
            speed = delta;
        }
        Console.WriteLine("Jump {0}x: height {1:F3}, step {2:F3}, speed change {3:F3}, reversal {4:F3}, scale step {5:F4}",
            scale, peak, maxStep, maxAcceleration, maxReverse, maxScaleStep);
        Check(peak > 7 && peak < 10 && Math.Abs(previous - start) < .05, "jump arc or landing changed");
        Check(maxStep < 1 && maxAcceleration < .55 && maxReverse < .25, "jump stutter at " + scale + "x");
        Check(maxScaleStep < .012, "abrupt jump resizing");
    }

    private static void CheckGait(Animation gait)
    {
        var first = gait.Frames[0];
        int stride = first.PixelWidth * 4;
        var previous = new byte[stride * first.PixelHeight];
        var current = new byte[previous.Length];
        first.CopyPixels(previous, stride, 0);
        for (int i = 1; i < gait.Frames.Length; ++i)
        {
            var frame = gait.Frames[i];
            Check(frame.Format == PixelFormats.Pbgra32, "gait requires premultiplied pixels");
            frame.CopyPixels(current, stride, 0);
            int delta = 0;
            for (int j = 0; j < current.Length; ++j) delta += Math.Abs(current[j] - previous[j]);
            Check(delta > 0 && delta < 8 * current.Length, "repeated or abrupt gait frame " + i);
            var swap = previous;
            previous = current;
            current = swap;
        }
    }
}
