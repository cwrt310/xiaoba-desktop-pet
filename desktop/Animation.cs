using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace XiaobaDesktop
{
    internal sealed class Animation
    {
        internal BitmapSource[] Frames;
        internal int Interval;
        private const int WaveRate = 60;

        // A duplicated closing pose is for one-shots. A loop immediately
        // displays its first pose again and should not hold it for two ticks.
        internal int LoopLength
        {
            get { return Frames.Length > 1 && Frames[0] == Frames[Frames.Length - 1] ? Frames.Length - 1 : Frames.Length; }
        }
        private Matrix[] jump;

        // Leave ten logical pixels above the hair without expanding the hit area.
        internal static readonly Matrix Rest = new Matrix(.91, 0, 0, .91, 4.5, 9.72);
        internal Matrix Placement(int frame) { return jump == null ? Rest : jump[frame]; }

        // Symmetric weights keep the timing of the apex. Shrink the window at the
        // ends so take-off and landing join the original rest pose exactly.
        private static double Smooth(double[] samples, int i)
        {
            int radius = Math.Min(6, Math.Min(i, samples.Length - 1 - i));
            double sum = 0;
            for (int offset = -radius; offset <= radius; ++offset)
                sum += samples[i + offset] * (radius + 1 - Math.Abs(offset));
            return sum / ((radius + 1) * (radius + 1));
        }

        private void RegisterJump()
        {
            int count = Frames.Length, height = Frames[0].PixelHeight, stride = Frames[0].PixelWidth * 4;
            var pixels = new byte[stride * height];
            var centers = new double[count];
            var targets = new double[count];
            var scales = new double[count];
            double ground = 0, restingArea = 0;
            for (int i = 0; i < count; ++i)
            {
                Frames[i].CopyPixels(pixels, stride, 0);
                int bottom = 0, area = 0;
                double moment = 0;
                for (int y = 0; y < height; ++y)
                {
                    int row = 0;
                    for (int j = y * stride + 3; j < (y + 1) * stride; j += 4)
                    {
                        row += pixels[j];
                        if (pixels[j] >= 128) bottom = y + 1;
                    }
                    area += row;
                    moment += (y + .5) * row;
                }
                if (i == 0) { restingArea = area; ground = bottom; }
                double t = Math.Max(0, Math.Min(1, (i / (count - 1.0) - .235) / .53));
                double lift = 4 * t * (1 - t);
                centers[i] = moment / Math.Max(1, area);
                scales[i] = 1 + lift * (Math.Sqrt(restingArea / Math.Max(1, area)) - 1);
                targets[i] = ground - lift * height * (10.0 / 95) - (bottom - centers[i]) * scales[i];
            }

            // Foot pixels change in whole rows and the silhouette changes with
            // the pose. Smooth the visible center along its arc, then register
            // each original frame against that path without blending its edges.
            jump = new Matrix[count];
            for (int i = 0; i < count; ++i)
            {
                double scale = Smooth(scales, i);
                double dy = (Smooth(targets, i) - centers[i] * scale) * 108 / height;
                var m = Matrix.Identity;
                m.ScaleAt(scale, scale, 50, 0);
                m.Translate(0, dy);
                m.Append(Rest);
                jump[i] = m;
            }
        }

        // Prepare short exposures once, in premultiplied color, to keep translucent
        // edges clean and avoid allocating or copying pixels on the render thread.
        private void SoftenSteps(bool wave)
        {
            int stride = Frames[0].PixelWidth * 4;
            var previous = new byte[stride * Frames[0].PixelHeight];
            var current = new byte[previous.Length];
            var blended = new byte[previous.Length];
            var sequence = wave ? new List<BitmapSource> { Frames[0] } : null;
            Frames[0].CopyPixels(previous, stride, 0);
            for (int i = 1; i < Frames.Length; ++i)
            {
                Frames[i].CopyPixels(current, stride, 0);
                int delta = 0;
                for (int j = 0; j < current.Length; ++j) delta += Math.Abs(current[j] - previous[j]);
                if (wave)
                {
                    // Keep every original pose. Give quick sweeps one extra sample
                    // and the four abrupt sleeve changes two. The slight movement
                    // at the top of the wave needs no extra hold.
                    int steps = delta > 2 * current.Length ? 3 : delta > .7 * current.Length ? 2 : 1;
                    for (int step = 1; step < steps; ++step)
                        sequence.Add(Exposure(Frames[i], previous, current, blended, step, steps));
                    sequence.Add(Frames[i]);
                }
                else if (delta > 5 * current.Length)
                {
                    Frames[i - 1] = Exposure(Frames[i - 1], previous, current, blended, 1, 4);
                    Frames[i] = Exposure(Frames[i], current, previous, blended, 1, 4);
                }
                var swap = previous;
                previous = current;
                current = swap;
            }
            if (wave) Frames = sequence.ToArray();
        }

        private static BitmapSource Exposure(BitmapSource frame, byte[] a, byte[] b, byte[] data, int step, int steps)
        {
            for (int i = 0; i < a.Length; ++i)
                data[i] = (byte)(((steps - step) * a[i] + step * b[i] + steps / 2) / steps);
            var result = BitmapSource.Create(frame.PixelWidth, frame.PixelHeight, 96, 96,
                PixelFormats.Pbgra32, null, data, frame.PixelWidth * 4);
            result.Freeze();
            return result;
        }

        // A click can arrive mid-breath or mid-blink. Ease into the first
        // 100 ms without rewinding idle or delaying the rest of the gesture.
        internal BitmapSource[] WaveEntry(BitmapSource pose)
        {
            if (pose == null || pose.PixelWidth != Frames[0].PixelWidth || pose.PixelHeight != Frames[0].PixelHeight)
                return null;
            int count = Math.Min(WaveRate / 10, Frames.Length);
            var entry = new BitmapSource[count];
            entry[0] = pose;
            int stride = pose.PixelWidth * 4;
            var from = new byte[stride * pose.PixelHeight];
            var to = new byte[from.Length];
            var blended = new byte[from.Length];
            new FormatConvertedBitmap(pose, PixelFormats.Pbgra32, null, 0).CopyPixels(from, stride, 0);
            for (int i = 1; i < count; ++i)
            {
                Frames[i].CopyPixels(to, stride, 0);
                entry[i] = Exposure(Frames[i], from, to, blended, i, count);
            }
            return entry;
        }

        private double FrameMs(string name)
        {
            double stretch = name == "jumping" ? 1.12 :
                name == "idle" || name == "running-left" || name == "running-right" ? 1.0 : 1.16;
            return Interval * stretch;
        }

        internal int DurationMs(string name)
        {
            if (name == "waving") return Frames.Length * 1000 / WaveRate;
            return (int)Math.Ceiling(Frames.Length * FrameMs(name));
        }

        // The render clock chooses the sample. A missed refresh never slows the rest of the action.
        internal long FrameAt(string name, long elapsed)
        {
            // The clock truncates to milliseconds. Start 60 Hz samples at 0, 16,
            // 33, 50... ms so a steady refresh neither repeats nor skips a pose.
            if (name == "waving") return ((elapsed + 1) * WaveRate - 1) / 1000;
            return (long)(elapsed / FrameMs(name));
        }

        internal static Dictionary<string, Animation> Load()
        {
            var motions = new Dictionary<string, Animation>();
            var resources = Assembly.GetExecutingAssembly();
            using (var catalog = new StreamReader(resources.GetManifestResourceStream("animations.txt")))
            {
                string line;
                while ((line = catalog.ReadLine()) != null)
                {
                    var v = line.Split(' ');
                    int width = int.Parse(v[2]), height = int.Parse(v[3]), columns = int.Parse(v[4]);
                    var frames = new BitmapSource[int.Parse(v[1])];
                    var indices = v[6].Split(',');
                    var tiles = new Dictionary<int, BitmapSource>();
                    bool gait = v[0] == "running-left" || v[0] == "running-right";
                    bool wave = v[0] == "waving";
                    using (var input = resources.GetManifestResourceStream(v[0] + ".png"))
                    {
                        BitmapSource bitmap = BitmapFrame.Create(input, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                        // Read alpha directly from BGRA for the jump. Exposure blending
                        // needs premultiplied colors, so share one converter per sheet.
                        if ((gait || wave || (v[0] == "jumping" && bitmap.Format != PixelFormats.Bgra32))
                            && bitmap.Format != PixelFormats.Pbgra32)
                            bitmap = new FormatConvertedBitmap(bitmap, PixelFormats.Pbgra32, null, 0);
                        bitmap.Freeze();
                        for (int i = 0; i < frames.Length; i++)
                        {
                            int index = int.Parse(indices[i]);
                            BitmapSource tile;
                            if (!tiles.TryGetValue(index, out tile))
                            {
                                tile = new CroppedBitmap(bitmap, new Int32Rect(index % columns * width,
                                    index / columns * height, width, height));
                                tile.Freeze();
                                tiles.Add(index, tile);
                            }
                            frames[i] = tile;
                        }
                    }
                    var animation = new Animation { Frames = frames, Interval = int.Parse(v[5]) };
                    if (v[0] == "jumping") animation.RegisterJump();
                    if (gait || wave) animation.SoftenSteps(wave);
                    motions.Add(v[0], animation);
                }
            }
            return motions;
        }
    }
}
