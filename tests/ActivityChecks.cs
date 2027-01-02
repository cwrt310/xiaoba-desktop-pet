using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using XiaobaDesktop;

internal static class ActivityChecks
{
    internal static void Run(Dictionary<string, Animation> motions)
    {
        CheckFishing(motions["idle"]);
        if (motions["idle"].Directions != null) CheckPropGaze(motions);
        foreach (var name in new[] { "study", "tea" })
        {
            var idle = motions["idle"];
            var pet = new PetActivity();
            RenderOptions.SetBitmapScalingMode(pet, BitmapScalingMode.HighQuality);
            var expected = Render(MotionChecks.RestPose(idle));
            double duration = PetActivity.Duration(name);
            if (duration <= 0) throw new InvalidOperationException("Missing activity " + name);

            var previous = expected;
            int maxStep = 0;
            double low = 108, high = 0;
            int frames = (int)Math.Ceiling(duration * 60);
            for (int frame = 0; frame <= frames; ++frame)
            {
                double t = frame == frames ? duration : frame / 60.0;
                var pixels = Frame(pet, name, t, idle);
                int delta = 0, sum = 0, count = 0;
                for (int i = 0; i < pixels.Length; i += 4)
                {
                    int x = i / 4 % 100, y = i / 400;
                    if ((x == 0 || x == 99 || y == 0 || y == 107) && pixels[i + 3] >= 128)
                        throw new InvalidOperationException(name + " clipped at " + t);
                    for (int j = i; j < i + 4; ++j)
                    {
                        if ((frame == 0 || frame == frames) && pixels[j] != expected[j])
                            throw new InvalidOperationException(name + " failed to meet idle at " + t);
                        delta += Math.Abs(pixels[j] - previous[j]);
                    }
                    // Follow the orange pencil horizontally or the golden rim vertically.
                    if (pixels[i + 2] > 185 && pixels[i + 1] > 100 && pixels[i] < 90)
                    {
                        sum += name == "study" ? x : y;
                        ++count;
                    }
                }
                if (t >= .8 && t <= duration - .8)
                {
                    if (count < 4) throw new InvalidOperationException(name + " missing prop at " + t);
                    double center = (double)sum / count;
                    low = Math.Min(low, center);
                    high = Math.Max(high, center);
                }
                maxStep = Math.Max(maxStep, delta);
                previous = pixels;
            }
            Console.WriteLine("{0}: {1} frames, prop travel {2:F2}, peak step {3:F2}",
                name, frames + 1, high - low, (double)maxStep / expected.Length);
            if (high - low < 7 || maxStep > 5 * expected.Length)
                throw new InvalidOperationException(name + " lacks movement or changes abruptly");
        }
    }

    private static void CheckPropGaze(Dictionary<string, Animation> motions)
    {
        var idle = new PetWardrobe(2, motions).DressedIdle();
        var desk = new PetActivity { DesktopView = true };
        var room = new PetActivity();
        bool reduced = DesktopPreferences.ReduceMotion;
        try
        {
            foreach (string name in new[] { "write", "study", "tea" })
            {
                double blink = name == "study" ? 3.46 : name == "tea" ? 2.91 : 2.65;
                foreach (double t in new[] { 0, 1.04, blink, PetActivity.Duration(name) })
                {
                    DesktopPreferences.ReduceMotion = false;
                    var original = Frame(room, name, t, idle);
                    var glance = Frame(desk, name, t, idle);
                    DesktopPreferences.ReduceMotion = true;
                    var quiet = Frame(desk, name, t, idle);
                    long changed = 0;
                    for (int i = 0; i < original.Length; ++i)
                    {
                        if (original[i] != quiet[i]) throw new InvalidOperationException(name + " reduced gaze");
                        if (i / 400 >= 51 && original[i] != glance[i])
                            throw new InvalidOperationException(name + " moved a wrist or prop while looking down");
                        changed += Math.Abs(original[i] - glance[i]);
                    }
                    if (t == 1.04 ? changed < 1000 : changed != 0)
                        throw new InvalidOperationException(name + " gaze or blink out of step at " + t);
                }
            }
        }
        finally { DesktopPreferences.ReduceMotion = reduced; }
    }

    private static void CheckFishing(Animation idle)
    {
        var pet = new PetActivity();
        if (PetActivity.Duration("fishing") != 8.1 || PetActivity.CanCatch(2.799) ||
            !PetActivity.CanCatch(2.8) || !PetActivity.CanCatch(4.35) || PetActivity.CanCatch(4.351))
            throw new InvalidOperationException("Wrong bite window or fishing duration");
        pet.SetFrame("tea", 3.2, idle);
        if (pet.TryCatch(3.2)) throw new InvalidOperationException("Caught fish outside fishing");

        var before = Frame(pet, "fishing", 2.7, idle);
        if (pet.TryCatch(2.7)) throw new InvalidOperationException("Early catch");
        var hint = Frame(pet, "fishing", 3.2, idle);
        var after = Frame(pet, "fishing", 4.42, idle);
        if (pet.TryCatch(4.42) || GoldPixels(before, 62, 80) != 0 ||
            GoldPixels(hint, 62, 80) < 6 || GoldPixels(after, 62, 80) != 0)
            throw new InvalidOperationException("Bite hint does not match click window");
        var missed = Frame(pet, "fishing", 5.35, idle);
        if (GoldPixels(missed, 60, 76) > 2)
            throw new InvalidOperationException("Golden fish without a catch");

        foreach (double tap in new[] { 2.8, 3.2, 4.35 })
        {
            pet.SetFrame("fishing", 0, idle);
            var atTap = Frame(pet, "fishing", tap, idle);
            if (!pet.TryCatch(tap) || pet.TryCatch(tap))
                throw new InvalidOperationException("Expected one catch per round");
            var start = Frame(pet, "fishing", tap, idle);
            for (int j = 0; j < start.Length; ++j)
                if (start[j] != atTap[j]) throw new InvalidOperationException("Flash at click");
            var caught = Frame(pet, "fishing", 5.35, idle);
            // Above the float there should be stars. Below it the fish itself must be gold.
            if (GoldPixels(caught, 44, 53) < 4 || GoldPixels(caught, 60, 76) < 20)
                throw new InvalidOperationException("Missing stars or gold fish at tap " + tap);
        }
        pet.SetFrame("fishing", 0, idle);
        var reset = Frame(pet, "fishing", 5.35, idle);
        for (int j = 0; j < reset.Length; ++j)
            if (reset[j] != missed[j]) throw new InvalidOperationException("Catch leaked to next round");
    }

    private static int GoldPixels(byte[] pixels, int top, int bottom)
    {
        int count = 0;
        for (int y = top; y < bottom; ++y)
            for (int i = y * 400; i < y * 400 + 28 * 4; i += 4)
                if (pixels[i + 2] > 195 && pixels[i + 1] > 145 && pixels[i] < 145) ++count;
        return count;
    }

    private static byte[] Frame(PetActivity pet, string name, double time, Animation idle)
    {
        pet.SetFrame(name, time, idle);
        pet.Measure(new Size(100, 108));
        pet.Arrange(new Rect(0, 0, 100, 108));
        pet.UpdateLayout();
        return Render(pet);
    }

    private static byte[] Render(Visual visual)
    {
        var image = new RenderTargetBitmap(100, 108, 96, 96, PixelFormats.Pbgra32);
        image.Render(visual);
        var pixels = new byte[100 * 108 * 4];
        image.CopyPixels(pixels, 400, 0);
        return pixels;
    }
}
