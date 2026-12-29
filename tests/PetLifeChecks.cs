using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using XiaobaDesktop;

internal static class PetLifeChecks
{
    internal static void Run(string output)
    {
        Animation idle = Animation.Load()["idle"];
        string[] scenes = { "stretch", "groom", "rain", "catch", "write", "study", "tea", "invite", "pat" };
        var pet = new PetActivity();
        RenderOptions.SetBitmapScalingMode(pet, BitmapScalingMode.HighQuality);
        var rest = new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(rest, BitmapScalingMode.HighQuality);
        using (var dc = rest.RenderOpen()) dc.DrawImage(idle.Frames[0], new Rect(0, 0, 100, 108));
        byte[] expected = Pixels(rest);
        if (PetActivity.Duration("study") != 6.8) throw new Exception("Study duration changed");
        CheckBlink(pet, idle, "study", 2.8, 3.48, 4.32);
        CheckBlink(pet, idle, "write", 2.1, 2.65, 3.54);
        CheckBlink(pet, idle, "tea", 1.68, 2.83, 4.15);
        CheckBlink(pet, idle, "invite", .47, .72, 1.08);
        CheckBlink(pet, idle, "pat", .08, 1.15, 2.08);
        CheckWriting(pet, idle, "study", 1.05, 2.03, 3.1);
        CheckWriting(pet, idle, "write", .9, 1.6, 2.35);
        foreach (string name in scenes)
        {
            double duration = PetActivity.Duration(name);
            if (duration <= 0) throw new Exception("Missing scene " + name);
            int frames = (int)Math.Ceiling(duration * 60);
            int maxStep = 0, travel = 0;
            byte[] previous = expected;
            Point pin = new Point(34, 13);
            Point lastPin = pin;
            for (int frame = 0; frame <= frames; ++frame)
            {
                double t = frame == frames ? duration : frame / 60.0;
                Point current = PetActivity.GestureHead(name, t).Transform(pin);
                if ((current - lastPin).Length > .65 || ((frame == 0 || frame == frames) && current != pin))
                    throw new Exception(name + " discontinuous ribbon at " + t);
                lastPin = current;
                Pose(pet, name, t, idle);
                if (pet.TryCatch(3.2)) throw new Exception("Catch registered during " + name);
                byte[] pixels = Pixels(pet);
                int step = 0, changed = 0;
                for (int i = 0; i < pixels.Length; i += 4)
                {
                    int x = (i / 4) % 100, y = i / 400;
                    if ((x == 0 || x == 99 || y == 0 || y == 107) && pixels[i + 3] >= 128)
                        throw new Exception(name + " clipped at " + t);
                    for (int j = i; j < i + 4; ++j)
                    {
                        if ((frame == 0 || frame == frames) && pixels[j] != expected[j])
                            throw new Exception(name + " does not meet idle at " + t);
                        step += Math.Abs(pixels[j] - previous[j]);
                        if (name == "pat" ? y >= 24 && y < 45 : y >= 45 && y < 78)
                            changed += Math.Abs(pixels[j] - expected[j]);
                    }
                }
                travel = Math.Max(changed, travel);
                maxStep = Math.Max(step, maxStep);
                previous = pixels;
            }
            Console.WriteLine("{0} {1} frames, peak step {2:F2}, gesture region change {3}",
                name, frames + 1, (double)maxStep / expected.Length, travel);
            if (maxStep > 5 * expected.Length || travel < 50000)
                throw new Exception(name + " abrupt or missing gesture");
        }
        if (!String.IsNullOrEmpty(output)) SaveSheet(output, scenes, idle, pet);
    }

    private static void CheckWriting(PetActivity pet, Animation idle, string scene, double start, double pause, double end)
    {
        // Track the painted pencil, independently of the animation's pen clock.
        Func<double, double> pencil = t => {
            Pose(pet, scene, t, idle);
            byte[] p = Pixels(pet);
            int total = 0, count = 0;
            for (int y = 38; y < 62; ++y)
                for (int x = 12; x < 50; ++x)
                {
                    int i = (100 * y + x) * 4;
                    if (p[i + 2] > 185 && p[i + 1] > 100 && p[i] < 90)
                    {
                        total += x;
                        ++count;
                    }
                }
            if (count < 3) throw new Exception(scene + " lost pencil at " + t);
            return (double)total / count;
        };
        double first = pencil(pause - .05), second = pencil(pause + .05);
        if (Math.Abs(first - second) > .25 || first - pencil(start) < 3 || pencil(end) - second < 3)
            throw new Exception(scene + " missing pause between words");
    }

    private static void CheckBlink(PetActivity pet, Animation idle, string scene, double before, double closed, double after)
    {
        // Sample only the blue irises in head coordinates, excluding the bows and sleeves.
        Func<double, int> blue = t => {
            Pose(pet, scene, t, idle);
            byte[] p = Pixels(pet);
            var head = PetActivity.GestureHead(scene, t);
            int sum = 0;
            for (int y = 30; y <= 37; y++)
                for (int x = 38; x <= 60; x++)
                {
                    Point xy = head.Transform(new Point(x, y));
                    int i = 4 * ((int)xy.Y * 100 + (int)xy.X);
                    sum += Math.Max(0, p[i] - p[i + 2]);
                }
            return sum;
        };
        if (blue(closed) * 2 >= Math.Min(blue(before), blue(after)))
            throw new Exception(scene + " blink missed its cue");
    }

    private static void Pose(PetActivity pet, string scene, double t, Animation idle)
    {
        pet.SetFrame(scene, t, idle);
        pet.Measure(new Size(100, 108));
        pet.Arrange(new Rect(0, 0, 100, 108));
        pet.UpdateLayout();
    }

    private static byte[] Pixels(Visual visual)
    {
        var image = new RenderTargetBitmap(100, 108, 96, 96, PixelFormats.Pbgra32);
        image.Render(visual);
        var pixels = new byte[100 * 108 * 4];
        image.CopyPixels(pixels, 400, 0);
        return pixels;
    }

    private static void SaveSheet(string output, string[] scenes, Animation idle, PetActivity pet)
    {
        double[,] seconds = {
            { .68, 1.25, 2.18, 3.31, 4.51 },
            { .62, 1.15, 1.68, 2.32, 3.1 },
            { .73, 1.64, 2.14, 2.29, 3.07 },
            { .51, 1.12, 1.84, 2.64, 3.83 },
            { .8, 1.74, 2.65, 3.67, 5.1 },
            { 1.1, 3.48, 4.4, 6.15, 6.38 },
            { .65, 1.55, 2.4, 3.95, 4.9 },
            { .5, .72, 1.4, 1.87, 2.63 },
            { .08, .4, .94, 1.38, 1.94 }
        };
        var sheet = new DrawingVisual();
        using (var dc = sheet.RenderOpen())
        {
            dc.DrawRectangle(Brushes.AliceBlue, null, new Rect(0, 0, 500, 108 * scenes.Length));
            for (int row = 0; row < scenes.Length; ++row)
                for (int col = 0; col < seconds.GetLength(1); ++col)
                {
                    Pose(pet, scenes[row], seconds[row, col], idle);
                    var bitmap = new RenderTargetBitmap(200, 216, 192, 192, PixelFormats.Pbgra32);
                    bitmap.Render(pet);
                    dc.DrawImage(bitmap, new Rect(100 * col, 108 * row, 100, 108));
                }
        }
        var result = new RenderTargetBitmap(1000, 216 * scenes.Length, 192, 192, PixelFormats.Pbgra32);
        result.Render(sheet);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(result));
        Directory.CreateDirectory(output);
        using (var stream = File.Create(Path.Combine(output, "life-poses.png"))) encoder.Save(stream);
    }
}
