using System;
using System.Globalization;
using System.IO;

namespace XiaobaDesktop
{
    internal sealed class RoomStarScore
    {
        private static readonly string FileName = Path.Combine(Profile.Home, "room-star-best.txt");
        private int snapshot;
        internal int Best { get; private set; }
        internal bool Saved { get; private set; }

        internal RoomStarScore()
        {
            Saved = Access(delegate { Best = snapshot = Read(); });
        }

        internal bool Record(int streak)
        {
            if (streak < 1 || streak > 999) return false;
            if (Saved && streak <= Best) return true;
            // Keep playing through a failed save. Even a shorter streak retries it.
            Best = Math.Max(Best, streak);
            return Saved = Access(delegate {
                int current = Read();
                // Merge higher scores, but don't undo another room's reset.
                if (current < snapshot) throw new FormatException();
                if (current < Best) Messages.WriteSetting(FileName, Best.ToString(CultureInfo.InvariantCulture));
                else Best = current;
                snapshot = Best;
            });
        }

        internal bool Reset()
        {
            return Saved = Access(delegate {
                int current = Read();
                if (current != 0)
                {
                    if (current != snapshot) throw new FormatException();
                    File.Delete(FileName);
                }
                Best = snapshot = 0;
            });
        }

        // Zero means absent. A saved score is exactly one to three ASCII digits.
        private static int Read()
        {
            try
            {
                using (var file = File.OpenRead(FileName))
                {
                    long length = file.Length;
                    if (length < 1 || length > 3) throw new FormatException();
                    int score = 0;
                    for (int i = 0; i < length; i++)
                    {
                        int digit = file.ReadByte() - '0';
                        if (digit < 0 || digit > 9 || (i == 0 && digit == 0)) throw new FormatException();
                        score = score * 10 + digit;
                    }
                    return score;
                }
            }
            catch (FileNotFoundException) { return 0; }
            catch (DirectoryNotFoundException) { return 0; }
        }

        private static bool Access(Action action)
        {
            try { action(); return true; }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (System.Security.SecurityException) { }
            catch (FormatException) { }
            return false;
        }
    }
}
