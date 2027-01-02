using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using XiaobaDesktop;

internal static class MotionChecks
{
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    internal static void Run(Dictionary<string, Animation> motions, string output = null)
    {
        foreach (var pair in motions)
        {
            foreach (var frame in pair.Value.Frames)
                Check(frame.IsFrozen, pair.Key + " has a mutable frame");
            int end = pair.Value.DurationMs(pair.Key);
            Check(pair.Value.FrameAt(pair.Key, end - 1) == pair.Value.Frames.Length - 1 &&
                pair.Value.FrameAt(pair.Key, end) == pair.Value.Frames.Length, pair.Key + " duration and playback disagree");
        }
        var idle = motions["idle"];
        Check(idle.Frames[0] == idle.Frames[1], "repeated idle samples allocated twice");
        Check(idle.FrameAt("idle", 4335) == idle.Frames.Length, "idle cycle drift");
        CheckWave(motions["waving"], idle);
        Check(motions["jumping"].FrameAt("jumping", 1932) == 115, "jump duration changed");
        foreach (double scale in new[] { 1.0, 1.25, 1.5, 1.75, 2.0 }) CheckJump(motions["jumping"], scale);
        CheckGait(motions["running-left"]);
        CheckGait(motions["running-right"]);
        if (idle.Frames[0].PixelWidth == 192) CheckGaze(motions);
        StrideChecks.Run(motions, output);
    }

    // At native resolution WPF uses a different downsampling path for a
    // FrameworkElement than for a bare DrawingVisual. Match the real stage.
    internal static Image RestPose(Animation idle)
    {
        var rest = new Image { Source = idle.Frames[0], Stretch = Stretch.Fill };
        RenderOptions.SetBitmapScalingMode(rest, BitmapScalingMode.HighQuality);
        rest.Measure(new Size(100, 108));
        rest.Arrange(new Rect(0, 0, 100, 108));
        rest.UpdateLayout();
        return rest;
    }

    private static void CheckGaze(Dictionary<string, Animation> motions)
    {
        foreach (var pair in motions)
            foreach (var frame in pair.Value.Frames)
                Check(frame.PixelWidth == 192 && frame.PixelHeight == 208, pair.Key + " native resolution");
        var looks = motions["gaze"];
        Check(looks.Frames.Length == 16 && new HashSet<BitmapSource>(looks.Frames).Count == 16, "direction cells");
        var idle = motions["idle"].Frames[0];
        var gaze = new PetGaze();
        var center = new Point(50, 40);
        Check(gaze.Follow(motions, idle, center, 0) == idle, "pointer at eyes");
        Check(gaze.Follow(motions, idle, new Point(50, 540), 50) == idle, "far pointer");
        for (int i = 0; i < 16; ++i)
        {
            double a = i * Math.PI / 8;
            var p = center + new Vector(90 * Math.Sin(a), -90 * Math.Cos(a));
            gaze.Reset();
            for (int n = 1; n <= 4; n++)
                Check(gaze.Follow(motions, idle, p, n * 60) == looks.Look(i, n), "radial turn " + i);
            Check(gaze.Follow(motions, idle, p, 300) == looks.Frames[i], "clockwise gaze " + i);
        }
        Point north = new Point(50, -50);
        Check(gaze.Follow(motions, idle, north, 360) == looks.Look(15, 4, true), "north wrap");
        Check(gaze.Follow(motions, idle, north, 420) == looks.Frames[0], "north arrival");
        Check(gaze.Follow(motions, idle, new Point(69, -49), 480) == looks.Frames[0], "sector jitter");
        BitmapSource settled = null;
        for (int n = 0; n < 4; n++) settled = gaze.Follow(motions, idle, new Point(69, -49), 2600 + 60 * n);
        Check(settled == idle, "gaze releases a stationary pointer");
    }

    private static double FrameChange(BitmapSource frame, int stride, ref byte[] previous, ref byte[] current)
    {
        frame.CopyPixels(current, stride, 0);
        int delta = 0;
        for (int j = 0; j < current.Length; ++j) delta += Math.Abs(current[j] - previous[j]);
        var swap = previous;
        previous = current;
        current = swap;
        return (double)delta / current.Length;
    }

    private static void CheckWave(Animation wave, Animation idle)
    {
        int duration = wave.DurationMs("waving");
        Check(duration == 3100, "wave duration changed");
        var rest = new FormatConvertedBitmap(idle.Frames[0], PixelFormats.Pbgra32, null, 0);
        int stride = rest.PixelWidth * 4;
        var previous = new byte[stride * rest.PixelHeight];
        var current = new byte[previous.Length];
        rest.CopyPixels(previous, stride, 0);
        double peak = 0;
        for (int tick = 0; tick < wave.Frames.Length; ++tick)
        {
            long frame = wave.FrameAt("waving", tick * 1000 / 60);
            Check(frame == tick, "wave repeated or skipped a pose at 60 Hz");
            double delta = FrameChange(wave.Frames[frame], stride, ref previous, ref current);
            Check(tick == 0 ? delta == 0 : delta > 0, "wave entry or repeated frame " + tick);
            peak = Math.Max(peak, delta);
        }
        Console.WriteLine("Wave: {0} ms, {1} poses, peak channel change {2:F3}", duration, wave.Frames.Length, peak);
        Check(peak < 1.6, "abrupt wave transition");
        Check(wave.Frames[0] == wave.Frames[wave.Frames.Length - 1], "wave does not return to rest");

        // Starting in the middle of either the breath or the blink must not
        // snap to the neutral pose. Include the join to the shared timeline.
        double entryPeak = 0;
        foreach (var pose in new HashSet<BitmapSource>(idle.Frames))
        {
            var entry = wave.WaveEntry(pose);
            Check(entry[0] == pose && entry.Length == wave.FrameAt("waving", 100), "wave interrupts idle");
            new FormatConvertedBitmap(pose, PixelFormats.Pbgra32, null, 0).CopyPixels(previous, stride, 0);
            for (int i = 1; i <= entry.Length; ++i)
            {
                var frame = i < entry.Length ? entry[i] : wave.Frames[i];
                Check(frame.IsFrozen, "mutable wave transition");
                entryPeak = Math.Max(entryPeak, FrameChange(frame, stride, ref previous, ref current));
            }
        }
        Console.WriteLine("Idle to wave: peak channel change {0:F3}", entryPeak);
        Check(entryPeak < 1.4, "abrupt idle-to-wave transition");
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
        int ground = 0;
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
            int sole = 0;
            for (int y = 0; y < height; ++y)
            {
                int row = 0;
                for (int j = y * stride + 3; j < (y + 1) * stride; j += 4)
                {
                    row += pixels[j];
                    if (pixels[j] >= 128) sole = y;
                }
                area += row;
                moment += row * (y + .5);
            }
            Check(area > 0, "blank jump frame " + i);
            double center = moment / (area * scale);
            if (i == 0) { start = previous = center; coverage = area; ground = sole; }
            if (i <= 28 || i >= 86)
                Check(Math.Abs(sole - ground) <= Math.Ceiling(scale), "feet moved during ground contact " + i);
            if (i == 20 || i == 91) Check(center - start > 3.35, "missing knee bend " + i);
            if (i == 106) Check(start - center > .2 && start - center < .5, "landing recovery");
            if (i >= 28 && i <= 86)
            {
                double t = (i - 57) / 29.0;
                Check(Math.Abs(center - start + 9.2 - 11.4 * t * t) < .16, "uneven flight " + i);
            }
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
        Check(gait.LoopLength == 112 && gait.Frames[gait.LoopLength] == first, "gait must skip the duplicated closing pose");
        int stride = first.PixelWidth * 4;
        var previous = new byte[stride * first.PixelHeight];
        var current = new byte[previous.Length];
        first.CopyPixels(previous, stride, 0);
        for (int i = 1; i < gait.Frames.Length; ++i)
        {
            var frame = gait.Frames[i];
            Check(frame.Format == PixelFormats.Pbgra32, "gait requires premultiplied pixels");
            double delta = FrameChange(frame, stride, ref previous, ref current);
            Check(delta > 0 && delta < 8, "repeated or abrupt gait frame " + i);
            if (frame.PixelWidth == 192)
                for (int j = previous.Length - stride + 3; j < previous.Length; j += 4)
                    Check(previous[j] == 0, "boot clipped at floor " + i);
        }
    }
}
