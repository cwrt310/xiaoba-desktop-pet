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
        internal int Speech = 1;
        internal DateTime SpeechMutedOn = DateTime.MinValue;
        internal bool AutoUpdate = true;
        internal bool Prioritize = true;
        internal bool Aware = true;
        internal bool WatchIdle = true, WatchSystem = true;
        internal bool Pin = true, HideWhenFloating = true, RainAudio, FocusRain, Chime, Reduced;
        internal PetOptions Copy() { return (PetOptions)MemberwiseClone(); }
        internal bool ReturnBrief = true;
        internal int AwayMinutes = 5;
        internal static readonly int[] Thresholds = { 3, 5, 10, 15, 30 };
        private static readonly string SettingsFile = Path.Combine(Profile.Home, "preferences.txt");
        private const string MuteDate = "yyyy-MM-dd";

        internal bool CanSpeak(DateTime local)
        {
            return Automatic && Speech > 0 && (SpeechMutedOn==DateTime.MinValue || local.Date > SpeechMutedOn.Date);
        }

        private static PetOptions Unreadable()
        {
            return new PetOptions { Aware = false, AutoUpdate = false, Speech = 0 };
        }

        internal static PetOptions Load()
        {
            var options = new PetOptions();
            try
            {
                if (new FileInfo(SettingsFile).Length > 1024) return Unreadable();
                foreach (string line in File.ReadAllLines(SettingsFile))
                {
                    int value;
                    if (line.StartsWith("size=", StringComparison.Ordinal) &&
                        Int32.TryParse(line.Substring(5), NumberStyles.None, CultureInfo.InvariantCulture, out value) &&
                        Array.IndexOf(Sizes, value) >= 0) options.Percent = value;
                    if (line == "automatic=off") options.Automatic = false;
                    if (line.StartsWith("speech=", StringComparison.Ordinal))
                        options.Speech = line == "speech=2" ? 2 : line == "speech=1" ? 1 : 0;
                    if (line.StartsWith("speechMutedOn=", StringComparison.Ordinal) &&
                        !DateTime.TryParseExact(line.Substring(14), MuteDate, CultureInfo.InvariantCulture,
                            DateTimeStyles.None, out options.SpeechMutedOn))
                        options.SpeechMutedOn = DateTime.Today;
                    if (line == "autoUpdate=off") options.AutoUpdate = false;
                    if (line == "priority=off") options.Prioritize = false;
                    if (line == "system=off") options.WatchSystem=false;
                    if (line == "idle=off") options.WatchIdle=false;
                    if (line == "pinned=off") options.Pin=false;
                    if (line == "singlePet=off") options.HideWhenFloating=false;
                    if (line == "rain=on") options.RainAudio=true;
                    if (line == "focusRain=on") options.FocusRain=true;
                    if (line == "chime=on") options.Chime=true;
                    if (line == "reduced=on") options.Reduced=true;
                    if (line == "aware=off") options.Aware = false;
                    if (line == "returnBrief=off") options.ReturnBrief = false;
                    if (line.StartsWith("awayMinutes=", StringComparison.Ordinal) &&
                        Int32.TryParse(line.Substring(12), NumberStyles.None, CultureInfo.InvariantCulture, out value) &&
                        Array.IndexOf(Thresholds, value) >= 0) options.AwayMinutes = value;
                }
            }
            catch (FileNotFoundException) { return options; }
            catch (DirectoryNotFoundException) { return options; }
            catch (IOException) { return Unreadable(); }
            catch (UnauthorizedAccessException) { return Unreadable(); }
            if (!options.WatchSystem && !options.WatchIdle) options.Aware=false;
            return options;
        }

        internal void Save()
        {
            var text = "size=" + Percent.ToString(CultureInfo.InvariantCulture) +
                "\nautomatic=" + (Automatic ? "on" : "off") + "\npriority=" + (Prioritize ? "on" : "off") +
                "\nspeech=" + Speech.ToString(CultureInfo.InvariantCulture) +
                (SpeechMutedOn == DateTime.MinValue ? "" : "\nspeechMutedOn=" + SpeechMutedOn.ToString(MuteDate, CultureInfo.InvariantCulture)) +
                "\nautoUpdate=" + (AutoUpdate ? "on" : "off") +
                "\naware=" + (Aware ? "on" : "off") + "\nreturnBrief=" + (ReturnBrief ? "on" : "off") +
                "\nsystem=" + (WatchSystem ? "on" : "off") + "\nidle=" + (WatchIdle ? "on" : "off") +
                "\npinned=" + (Pin ? "on" : "off") + "\nsinglePet=" + (HideWhenFloating ? "on" : "off") +
                "\nrain=" + (RainAudio ? "on" : "off") + "\nfocusRain=" + (FocusRain ? "on" : "off") +
                "\nchime=" + (Chime ? "on" : "off") +
                "\nreduced=" + (Reduced ? "on" : "off") +
                "\nawayMinutes=" + AwayMinutes.ToString(CultureInfo.InvariantCulture);
            Messages.WriteSetting(SettingsFile, text);
        }
    }

    // Retain the furthest point of a stroke, so fractional DIP moves add up
    // while hand tremor at a change of direction does not flip the pose.
    internal sealed class DragMotion
    {
        private Vector previous;
        private double x, anchor, turnFrom, phase, side, down;
        private long sampled, turned, lastStep;
        internal int Direction { get; private set; }
        internal bool Moving { get; private set; }

        internal void Reset()
        {
            Moving = false;
            Direction = 0;
            previous = new Vector();
            x = anchor = turnFrom = phase = side = down = 0;
            sampled = turned = lastStep = 0;
        }

        internal bool Rested(long now) { return Direction == 0 || now - lastStep >= 280; }

        private double Facing(long now)
        {
            if (Rested(now)) return 0;
            double turn = StridePose.Ease((now - turned) / (85 + 70 * Math.Abs(Direction - turnFrom)));
            return (turnFrom + (Direction - turnFrom) * turn) * StridePose.Ease((lastStep + 280 - now) / 180.0);
        }

        // The pointer supplies distance. Integrate its exponentially decaying
        // velocity analytically so drawing more frames cannot advance a foot.
        internal StridePose Sample(long now)
        {
            double decay = Math.Exp(-Math.Max(0, now - sampled) / StridePose.CoastMs);
            return new StridePose {
                Turn = Facing(now), Side = side * decay, Down = down * decay,
                Phase = .25 + (phase + Math.Abs(side) * StridePose.CoastCycles * (1 - decay)) % 1
            };
        }

        internal bool Track(Vector offset, long now = 0, double unitsPerPixel = 1)
        {
            if (!Moving && offset.LengthSquared < 16) return false;
            Moving = true;
            // Scale only the new displacement when crossing a DPI boundary.
            Vector step = (offset - previous) * unitsPerPixel;
            previous = offset;
            var pose = Sample(now);
            sampled = now;
            phase = pose.Phase - .25;
            side = pose.Side;
            down = Math.Max(-1, Math.Min(1, pose.Down + step.Y / StridePose.CoastDistance));
            x += step.X;
            double dx = x - anchor;
            if (Direction * dx <= 0 && Math.Abs(dx) < 3) return true;
            if (Direction != Math.Sign(dx) || now - lastStep > 100)
            {
                turnFrom = pose.Turn;
                turned = now;
            }
            Direction = Math.Sign(dx);
            // Brake through zero before accelerating into a reversal. The
            // release also inherits this signed speed rather than the last dx.
            side = Math.Max(-1, Math.Min(1, side + dx / StridePose.CoastDistance));
            lastStep = now;
            anchor = x;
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
            if (y + height > area.Bottom) return Beside(area, pet, width, height);
            return Fit(area, width, height, pet.Left + (pet.Width - width) / 2, y);
        }

        internal static Point Beside(Rect area, Rect anchor, double width, double height)
        {
            double left = anchor.Left - area.Left, right = area.Right - anchor.Right;
            if (Math.Max(left,right) < width)
            {
                double above = anchor.Top - area.Top, below = area.Bottom - anchor.Bottom;
                if (Math.Max(above,below) >= height)
                    return Fit(area,width,height,anchor.Left + (anchor.Width-width)/2,
                        above > below ? anchor.Top - height : anchor.Bottom);
            }
            return Fit(area, width, height, right>=left ? anchor.Right : anchor.Left-width,
                anchor.Top + (anchor.Height-height)/2);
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
