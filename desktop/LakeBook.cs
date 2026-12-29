using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace XiaobaDesktop
{
    internal sealed class LakeBook
    {
        // The position in these arrays is the permanent species ID in fishing.json.
        internal const int Species = 6;
        internal static readonly string[] Names = { "橘子金鱼", "薄荷鲈", "桃花锦鲤", "星点河豚", "月牙斗鱼", "极光鳐" };
        private static readonly string FileName = Path.Combine(Profile.Home, "fishing.json");
        private const int MaxBytes = 4096;
        private int[] counts = new int[Species], best = new int[Species];
        private string snapshot;

        internal int Count(int species) { return counts[species]; }
        internal int Best(int species) { return best[species]; }
        internal int Discovered { get { return counts.Count(n => n > 0); } }
        internal int Total { get { return counts.Sum(); } }
        internal bool Unavailable { get; private set; }

        private static string ReadFile()
        {
            try
            {
                using (var file = new FileStream(FileName, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (var reader = new StreamReader(file, new UTF8Encoding(false, true), false))
                {
                    if (file.Length > MaxBytes) throw new IOException("Fishing file too large.");
                    return reader.ReadToEnd();
                }
            }
            catch (FileNotFoundException) { return null; }
            catch (DirectoryNotFoundException) { return null; }
        }

        private static int[] ReadValues(object value)
        {
            var items = value as object[];
            if (items == null || items.Length != Species || items.Any(n => !(n is int) || (int)n < 0))
                throw new FormatException();
            return items.Cast<int>().ToArray();
        }

        internal LakeBook()
        {
            try
            {
                snapshot = ReadFile();
                if (snapshot == null) return;
                var json = new JavaScriptSerializer { RecursionLimit = 4, MaxJsonLength = MaxBytes };
                var data = json.DeserializeObject(snapshot.TrimStart('\uFEFF')) as Dictionary<string, object>;
                object numbers, lengths;
                if (data == null || data.Count != 2 || !data.TryGetValue("Counts", out numbers) ||
                    !data.TryGetValue("BestCm", out lengths)) throw new FormatException();
                int[] loadedCounts = ReadValues(numbers), loadedBest = ReadValues(lengths);
                if (loadedCounts.Sum(n => (long)n) > Int32.MaxValue) throw new FormatException();
                for (int i = 0; i < Species; i++)
                    if ((loadedCounts[i] == 0) != (loadedBest[i] == 0)) throw new FormatException();
                counts = loadedCounts;
                best = loadedBest;
            }
            catch (Exception e)
            {
                if (!(e is IOException || e is UnauthorizedAccessException || e is System.Security.SecurityException ||
                    e is FormatException || e is ArgumentException || e is InvalidOperationException ||
                    e is OverflowException || e is InvalidCastException || e is MissingMethodException)) throw;
                Unavailable = true;
            }
        }

        internal bool Record(int species, int cm)
        {
            if (Unavailable || species < 0 || species >= Species || cm <= 0 || Total == Int32.MaxValue) return false;
            try
            {
                // Only the UI writes. Do not replace a file edited or removed since this window opened.
                if (ReadFile() != snapshot)
                {
                    Unavailable = true;
                    return false;
                }
                var next = (int[])counts.Clone();
                var longest = (int[])best.Clone();
                next[species]++;
                longest[species] = Math.Max(longest[species], cm);
                string value = new JavaScriptSerializer().Serialize(new { Counts = next, BestCm = longest });
                Messages.WriteSetting(FileName, value);
                snapshot = value;
                counts = next;
                best = longest;
                return true;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
            catch (System.Security.SecurityException) { return false; }
            catch (DecoderFallbackException) { Unavailable = true; return false; }
        }

        internal int Pick(Random random)
        {
            if (Total == 0) return 0;
            // Guarantee discoveries for the first three catches, then at least every other catch.
            if (Discovered == Species || (Total >= 3 && Total % 2 == 1)) return random.Next(Species);
            var missing = Enumerable.Range(0, Species).Where(i => counts[i] == 0).ToArray();
            return missing[random.Next(missing.Length)];
        }
    }
}
