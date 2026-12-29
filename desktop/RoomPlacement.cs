using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;

namespace XiaobaDesktop
{
    // The panel's bounds and whether it floats are deliberately session-only.
    internal sealed class RoomPlacement
    {
        private static readonly string FileName = Path.Combine(Profile.Home, "room-placement.txt");
        private static readonly int[] Widths = { 288, 364, 456 };
        private int size = 1;
        private bool right = true, bottom;
        private double insetX = 20, insetY = 28;
        private string snapshot;
        private readonly bool writable;
        internal string Display { get; private set; }
        internal bool Saved { get; private set; }

        internal RoomPlacement()
        {
            Display = "";
            Saved = writable = Access(delegate {
                snapshot = Read();
                if (snapshot != null) Restore(snapshot);
            });
        }

        internal Rect Bounds(Rect area)
        {
            // Keep at least the smallest toolbar width when only height is tight.
            double fitHeight = Math.Max(Widths[0], (area.Height - 36) * 2);
            double width = Math.Min(area.Width, Math.Min(Widths[size], fitHeight));
            double height = Math.Min(area.Height, 36 + width * .5);
            var origin = PetLayout.Fit(area, width, height,
                right ? area.Right - width - insetX : area.Left + insetX,
                bottom ? area.Bottom - height - insetY : area.Top + insetY);
            return new Rect(origin, new Size(width, height));
        }

        internal bool NextSize()
        {
            size = (size + 1) % Widths.Length;
            return Saved = Save();
        }

        // Measure from the nearer edges in WPF units, so resizing, a new DPI
        // or a moved taskbar leaves the room in the user's chosen corner.
        internal bool Move(string display, Rect area, Point at)
        {
            if (!ValidDisplay(display) || Double.IsNaN(at.X) || Double.IsNaN(at.Y) ||
                Double.IsInfinity(at.X) || Double.IsInfinity(at.Y)) return false;
            var bounds = Bounds(area);
            var origin = PetLayout.Fit(area, bounds.Width, bounds.Height, at.X, at.Y);
            double left = origin.X - area.Left, top = origin.Y - area.Top;
            double fromRight = area.Right - bounds.Width - origin.X;
            double fromBottom = area.Bottom - bounds.Height - origin.Y;
            right = fromRight < left;
            bottom = fromBottom < top;
            insetX = Math.Round(Math.Min(left, fromRight), 3);
            insetY = Math.Round(Math.Min(top, fromBottom), 3);
            Display = display;
            return Saved = Save();
        }

        private bool Save()
        {
            if (!writable) return false;
            string value = String.Format(CultureInfo.InvariantCulture, "1|{0}|{1}{2}|{3:0.###}|{4:0.###}|{5}",
                Widths[size], right ? "R" : "L", bottom ? "B" : "T", insetX, insetY, Display);
            if (value == snapshot) return true;
            return Access(delegate {
                if (Read() != snapshot) throw new FormatException();
                Messages.WriteSetting(FileName, value);
                snapshot = value;
            });
        }

        private static bool ValidDisplay(string value)
        {
            return value != null && value.Length <= 64 && !value.Contains('|') && !value.Any(Char.IsControl);
        }

        private static bool Inset(string value, out double distance)
        {
            return Double.TryParse(value, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out distance)
                && distance >= 0 && distance <= 100000;
        }

        private void Restore(string text)
        {
            var fields = text.Split('|');
            int width;
            double x, y;
            if (text.Any(Char.IsControl) || fields.Length != 6 || fields[0] != "1" ||
                !Int32.TryParse(fields[1], NumberStyles.None, CultureInfo.InvariantCulture, out width) ||
                !Widths.Contains(width) || fields[2].Length != 2 ||
                !"LR".Contains(fields[2][0]) || !"TB".Contains(fields[2][1]) ||
                !Inset(fields[3], out x) || !Inset(fields[4], out y) || !ValidDisplay(fields[5]))
                throw new FormatException();
            size = Array.IndexOf(Widths, width);
            right = fields[2][0] == 'R';
            bottom = fields[2][1] == 'B';
            insetX = x;
            insetY = y;
            Display = fields[5];
        }

        private static string Read()
        {
            try
            {
                using (var file = File.OpenRead(FileName))
                using (var reader = new StreamReader(file, new UTF8Encoding(false, true), false))
                {
                    if (file.Length > 1024) throw new FormatException();
                    return reader.ReadToEnd();
                }
            }
            catch (FileNotFoundException) { return null; }
            catch (DirectoryNotFoundException) { return null; }
        }

        private static bool Access(Action action)
        {
            try { action(); return true; }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (System.Security.SecurityException) { }
            catch (FormatException) { }
            catch (DecoderFallbackException) { }
            return false;
        }
    }
}
