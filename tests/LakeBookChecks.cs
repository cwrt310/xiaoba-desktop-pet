using System;
using System.IO;
using System.Linq;
using XiaobaDesktop;

internal static class LakeBookChecks
{
    private static readonly string FileName = Path.Combine(Profile.Home, "fishing.json");

    private static void Check(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException("Lake book: " + label);
    }

    internal static void Run()
    {
        Check(Profile.Home == Environment.GetEnvironmentVariable("XIAOBA_TEST_PROFILE") &&
            !Directory.EnumerateFileSystemEntries(Profile.Home).Any(), "requires an empty test profile");
        var book = new LakeBook();
        var random = new Random(12);
        Check(LakeBook.Names.Length == LakeBook.Species && LakeBook.Names.Distinct().Count() == LakeBook.Species,
            "each species has a distinct name");
        Check(!book.Unavailable && book.Total == 0 && book.Discovered == 0 && book.Pick(random) == 0 &&
            !book.Record(-1, 10) && !book.Record(LakeBook.Species, 10) && !book.Record(0, 0) &&
            !book.Record(0, -1) && !File.Exists(FileName), "no writes on startup, selection or invalid input");

        for (int i = 0; i < 9 && book.Discovered < LakeBook.Species; i++)
        {
            int fish = book.Pick(random);
            Check(fish >= 0 && fish < LakeBook.Species && (i >= 3 || book.Count(fish) == 0), "early discoveries");
            Check(book.Record(fish, 10 + fish), "record catch");
            book = new LakeBook();
            Check(book.Total == i + 1 && book.Best(fish) == 10 + fish, "restore after each catch");
        }
        Check(book.Discovered == LakeBook.Species && book.Count(0) > 0, "complete within nine catches");
        Check(Enumerable.Range(0, 200).Select(i => book.Pick(random)).Distinct().OrderBy(i => i)
            .SequenceEqual(Enumerable.Range(0, LakeBook.Species)), "all species remain available");
        int total = book.Total, count = book.Count(0);
        Check(book.Record(0, 30) && book.Record(0, 14), "repeat catches");
        book = new LakeBook();
        Check(book.Total == total + 2 && book.Count(0) == count + 2 && book.Best(0) == 30 &&
            book.Best(1) == 11 && book.Discovered == LakeBook.Species, "only the longest catch replaces a record");
        CheckLocks(book);
        CheckDamage();
    }

    private static void CheckLocks(LakeBook book)
    {
        string original = File.ReadAllText(FileName);
        int total = book.Total;
        using (File.Open(FileName, FileMode.Open, FileAccess.Read, FileShare.Read))
            Check(!book.Record(0, 40), "locked replacement fails");
        using (File.Open(FileName, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            var locked = new LakeBook();
            Check(locked.Unavailable && !locked.Record(0, 40) && !book.Record(0, 40), "read lock");
        }
        Check(File.ReadAllText(FileName) == original && book.Total == total && book.Best(0) == 30 &&
            Directory.GetFiles(Profile.Home).Length == 1, "failed writes preserve file and counters, no temp files");
        var stale = new LakeBook();
        Check(book.Record(0, 40), "retry after unlock");
        Check(!stale.Record(1, 50) && stale.Unavailable && new LakeBook().Best(0) == 40,
            "do not overwrite a newer file");
        File.Delete(FileName);
        Check(!book.Record(0, 50) && !File.Exists(FileName), "do not undo an external deletion");
    }

    private static void CheckDamage()
    {
        const string valid = "{\"Counts\":[1,0,0,0,0,0],\"BestCm\":[20,0,0,0,0,0]}";
        foreach (string bad in new[] { "", "{", "null", "[]", "{}", "{\"__type\":{\"A\":1}}", new string('x', 4097),
            valid.Replace("[1,", "[-1,"), valid.Replace("[1,", "[0,"), valid.Replace("[1,", "[1.5,"),
            valid.Replace("[1,", "[\"1\","), valid.Replace("[20,", "[0,"), valid.Replace("[20,", "[20,0,"),
            valid.Replace("[1,0,", "[2147483647,1,").Replace("[20,0,", "[20,1,"), valid.Replace("20,0,", "20,") })
        {
            File.WriteAllText(FileName, bad);
            var book = new LakeBook();
            Check(book.Unavailable && book.Total == 0 && book.Discovered == 0 &&
                !book.Record(0, 12) && File.ReadAllText(FileName) == bad, "preserve malformed files");
        }
        var invalid = new byte[] { 123, 255, 125 };
        File.WriteAllBytes(FileName, invalid);
        var damaged = new LakeBook();
        Check(damaged.Unavailable && !damaged.Record(0, 12) &&
            File.ReadAllBytes(FileName).SequenceEqual(invalid), "preserve invalid UTF-8");
    }
}
