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
        // Most sessions use only a few actions. Decode the larger native
        // sheets on first use, and retain one frozen tile per distinct pose.
        private string[] spec;
        private BitmapSource[] frames, turns;
        internal BitmapSource[] Frames
        {
            get { if (frames == null) ReadSheet(); return frames; }
            set { frames = value; }
        }
        internal Animation Directions;
        internal PetWardrobe Outfit;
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
        internal Matrix Placement(int frame)
        {
            if (frames == null) ReadSheet();
            return jump == null ? Rest : jump[frame];
        }

        internal BitmapSource Look(int direction, int depth = 4, bool inTurn = false)
        {
            var full = Frames[direction & 15];
            if (turns == null || (!inTurn && depth >= 4)) return full;
            return turns[(inTurn ? 3 : depth - 1) * 16 + (direction & 15)];
        }

        // Smooth the scale measurements (the boots move in whole pixel rows).
        // Leave the centre of mass on its continuous trajectory.
        private static double Smooth(double[] samples, int i)
        {
            int radius = Math.Min(3, Math.Min(i, samples.Length - 1 - i));
            double sum = 0;
            for (int offset = -radius; offset <= radius; ++offset)
                sum += samples[i + offset] * (radius + 1 - Math.Abs(offset));
            return sum / ((radius + 1) * (radius + 1));
        }

        private static double Ease(double t) { return t * t * (3 - 2 * t); }

        // The illustrated strip has 114 intervals. Match the velocity at both
        // ends of free flight, with a longer wind-up than the landing squash.
        // Offsets are in stage DIPs, positive down. The rebound stays grounded.
        private static double JumpOffset(double beat, out double flight)
        {
            const double rise = 9.2, contact = 2.2, crouch = 3.8, landing = 3.6;
            const double speed = 2 * (rise + contact) / 29;
            double t = (beat - 57) / 29;
            flight = Math.Max(0, 1 - t * t);
            if (beat < 20) return crouch * Ease(beat / 20);
            if (beat < 28)
                return crouch - (crouch - contact) * Math.Pow((beat - 20) / 8, 8 * speed / (crouch - contact));
            if (beat <= 86) return contact - (rise + contact) * flight;
            if (beat < 91)
                return landing - (landing - contact) * Math.Pow((91 - beat) / 5, 5 * speed / (landing - contact));
            if (beat < 106) return landing - (landing + .36) * Ease((beat - 91) / 15);
            return -.36 * (1 - Ease((beat - 106) / 8));
        }

        private void RegisterJump()
        {
            int count = Frames.Length, height = Frames[0].PixelHeight, stride = Frames[0].PixelWidth * 4;
            var pixels = new byte[stride * height];
            var centers = new double[count];
            var targets = new double[count];
            var widths = new double[count];
            var heights = new double[count];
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
                centers[i] = moment / Math.Max(1, area);
                double flight;
                double drop = JumpOffset(i * 114.0 / (count - 1), out flight);
                targets[i] = centers[0] + drop * height / (PetLayout.Height * Rest.M22);
                // Compensate for the smaller airborne drawings. On the ground
                // keep the soles planted as the knees bend and coat spreads.
                double scale = 1 + flight * (Math.Sqrt(restingArea / Math.Max(1, area)) - 1);
                widths[i] = scale + .005 * Math.Max(0, drop);
                heights[i] = flight > 0 ? scale : (ground - targets[i]) / Math.Max(1, bottom - centers[i]);
            }

            jump = new Matrix[count];
            for (int i = 0; i < count; ++i)
            {
                double scaleY = Smooth(heights, i);
                double dy = (targets[i] - centers[i] * scaleY) * PetLayout.Height / height;
                var m = Matrix.Identity;
                m.ScaleAt(Smooth(widths, i), scaleY, 50, 0);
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

        private static BitmapSource Crop(BitmapSource sheet, int index, int columns, int width, int height)
        {
            var tile = new CroppedBitmap(sheet, new Int32Rect(index % columns * width,
                index / columns * height, width, height));
            tile.Freeze();
            return tile;
        }

        private void ReadSheet()
        {
            string name = spec[0];
            int width = int.Parse(spec[2]), height = int.Parse(spec[3]), columns = int.Parse(spec[4]);
            var samples = new BitmapSource[int.Parse(spec[1])];
            var indices = spec[6].Split(',');
            var tiles = new Dictionary<int, BitmapSource>();
            using (var input = Assembly.GetExecutingAssembly().GetManifestResourceStream(name + ".png"))
            {
                BitmapSource sheet = BitmapFrame.Create(input, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
                if (name != "idle" && sheet.Format != PixelFormats.Pbgra32)
                    sheet = new FormatConvertedBitmap(sheet, PixelFormats.Pbgra32, null, 0);
                sheet.Freeze();
                for (int i = 0; i < samples.Length; i++)
                {
                    int index = int.Parse(indices[i]);
                    BitmapSource tile;
                    if (!tiles.TryGetValue(index, out tile))
                    {
                        tile = Crop(sheet, index, columns, width, height);
                        tiles.Add(index, tile);
                    }
                    samples[i] = tile;
                }
                if (name == "gaze" && columns == 16 && sheet.PixelHeight == height * 5)
                {
                    turns = new BitmapSource[64];
                    for (int i = 0; i < turns.Length; ++i)
                        turns[i] = Crop(sheet, 16 + i, columns, width, height);
                }
            }
            frames = samples;
            if (name == "jumping") RegisterJump();
            // Old preview strips lack the native exporter's in-between poses.
            if (width < 192 && (name == "waving" || name == "running-left" || name == "running-right"))
                SoftenSteps(name == "waving");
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
                    motions.Add(v[0], new Animation { spec = v, Interval = int.Parse(v[5]) });
                }
            }
            Animation directions;
            if (motions.TryGetValue("gaze", out directions)) motions["idle"].Directions = directions;
            return motions;
        }
    }

    // The pointer is sampled by the existing idle scheduler. Keep no global
    // hook and no timer. Sixteen directions run clockwise from twelve o'clock.
    internal sealed class PetGaze
    {
        private int bearing, depth;
        internal bool Turning { get { return depth>0; } }
        private long movedAt, nextTurn;
        private Point previous;
        private bool active;

        internal void Reset()
        {
            active = false;
            depth = 0;
            nextTurn = 0;
        }

        internal static int Direction(Vector delta)
        {
            return (int)Math.Round(Math.Atan2(delta.X, -delta.Y) * 8 / Math.PI) & 15;
        }

        internal BitmapSource Follow(Dictionary<string, Animation> motions, BitmapSource idle, Point pointer, long now)
        {
            Animation views;
            if (!motions.TryGetValue("gaze", out views)) return idle;
            Vector delta = pointer - new Point(50, 40);
            if (!active || (pointer - previous).LengthSquared > 4)
            {
                active = true;
                movedAt = now;
                previous = pointer;
            }
            bool look = now - movedAt < 1750 && delta.LengthSquared > 12 * 12 && delta.LengthSquared < 260 * 260;
            if (now >= nextTurn)
            {
                // A half-sector is a baked in-between. Take the short way
                // round at north, with hysteresis near each sector boundary.
                double raw = Math.Atan2(delta.X, -delta.Y) * 16 / Math.PI;
                int target = 2 * Direction(delta);
                double distance = Math.IEEERemainder(raw - bearing, 32);
                if (!look || (depth > 0 && Math.Abs(distance) > 9))
                    depth = Math.Max(0, depth - 1);
                else
                {
                    if (depth == 0) bearing = target;
                    else if ((bearing & 1) != 0 || Math.Abs(distance) > 1.28)
                        bearing = (bearing + Math.Sign(Math.IEEERemainder(target - bearing, 32))) & 31;
                    depth = Math.Min(4, depth + 1);
                }
                nextTurn = now + 43;
            }
            return depth == 0 ? idle : views.Look(bearing / 2, depth, depth == 4 && (bearing & 1) != 0);
        }
    }
}
