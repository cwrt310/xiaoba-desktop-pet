using System;
using System.IO;
using System.Globalization;
using System.Windows;

namespace XiaobaDesktop
{
    internal sealed class PetOptions
    {
        internal static readonly int[] Sizes = { 100, 125, 150, 175, 200 };
        internal int Percent = 125;
        internal bool Automatic = true;
        internal bool Prioritize = true;
        private static readonly string SettingsFile = Path.Combine(Profile.Home, "preferences.txt");

        internal static PetOptions Load()
        {
            var options = new PetOptions();
            try
            {
                if (!File.Exists(SettingsFile) || new FileInfo(SettingsFile).Length > 1024) return options;
                foreach (string line in File.ReadAllLines(SettingsFile))
                {
                    int value;
                    if (line.StartsWith("size=", StringComparison.Ordinal) &&
                        Int32.TryParse(line.Substring(5), NumberStyles.None, CultureInfo.InvariantCulture, out value) &&
                        Array.IndexOf(Sizes, value) >= 0) options.Percent = value;
                    if (line == "automatic=off") options.Automatic = false;
                    if (line == "priority=off") options.Prioritize = false;
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return options;
        }

        internal void Save()
        {
            var text = "size=" + Percent.ToString(CultureInfo.InvariantCulture) +
                "\nautomatic=" + (Automatic ? "on" : "off") + "\npriority=" + (Prioritize ? "on" : "off");
            Messages.WriteSetting(SettingsFile, text);
        }
    }

    // Retain the furthest point of a stroke, so fractional DIP moves add up
    // while hand tremor at a change of direction does not flip the pose.
    internal sealed class DragMotion
    {
        private double anchor;
        internal int Direction { get; private set; }
        internal bool Moving { get; private set; }

        internal void Reset()
        {
            Moving = false;
            Direction = 0;
            anchor = 0;
        }

        internal bool Track(Vector offset)
        {
            if (!Moving && offset.LengthSquared < 16) return false;
            Moving = true;
            double dx = offset.X - anchor;
            if (Math.Abs(dx) >= 3) Direction = Math.Sign(dx);
            if (Direction * dx > 0) anchor = offset.X;
            return true;
        }
    }

    internal static class PetLayout
    {
        internal const double Width = 100, Height = 108;

        internal static Rect Resize(Rect area, Rect pet, int percent)
        {
            double width = Width * percent / 100, height = Height * percent / 100;
            // Keep the feet on the same baseline while growing around the center.
            var origin = Fit(area, width, height, pet.Left + (pet.Width - width) / 2, pet.Bottom - height);
            return new Rect(origin, new Size(width, height));
        }

        internal static Point Fit(Rect area, double width, double height, double x, double y)
        {
            return new Point(Math.Max(area.Left, Math.Min(area.Right - width, x)),
                             Math.Max(area.Top, Math.Min(area.Bottom - height, y)));
        }

        internal static Point Bubble(Rect area, Rect pet, double width, double height)
        {
            double y = pet.Top - height - 5;
            if (y < area.Top) y = pet.Bottom + 5;
            return Fit(area, width, height, pet.Left + (pet.Width - width) / 2, y);
        }
    }

    internal static class IdlePlayback
    {
        // Use the original timeline as the clock. After a late timer tick, skip
        // expired samples, preserving the duration of the blink and the loop.
        internal static int Delay(Animation idle, long elapsed)
        {
            int count = idle.Frames.Length;
            int frame = (int)(elapsed / idle.Interval % count);
            int run = 1;
            while (run < count && idle.Frames[(frame + run) % count] == idle.Frames[frame]) run++;
            return run * idle.Interval - (int)(elapsed % idle.Interval);
        }
    }
}
