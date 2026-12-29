using System;
using System.IO;
using System.Linq;
using XiaobaDesktop;

internal static class RoomStarScoreChecks
{
    private static readonly string FileName = Path.Combine(Profile.Home, "room-star-best.txt");

    private static void Check(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException("Room star score: " + label);
    }

    internal static void Run()
    {
        Check(Profile.Home == Environment.GetEnvironmentVariable("XIAOBA_TEST_PROFILE") &&
            !Directory.EnumerateFileSystemEntries(Profile.Home).Any(), "requires an empty test profile");
        var score = new RoomStarScore();
        Check(score.Saved && score.Best == 0 && score.Reset() && !score.Record(-1) &&
            !score.Record(0) && !score.Record(1000) && score.Best == 0 && score.Saved &&
            !File.Exists(FileName), "no implicit save or out-of-range scores");
        Check(score.Record(1) && score.Record(10) && score.Record(999) &&
            File.ReadAllBytes(FileName).SequenceEqual(new byte[] { 57, 57, 57 }) &&
            Directory.GetFiles(Profile.Home).Length == 1, "only the decimal high score");
        score = new RoomStarScore();
        using (File.Open(FileName, FileMode.Open, FileAccess.Read, FileShare.None))
            Check(score.Best == 999 && score.Record(999) && score.Record(1) && score.Saved,
                "restore and skip I/O on ties and shorter streaks");
        string neighbour = Path.Combine(Profile.Home, "room.json");
        File.WriteAllText(neighbour, "keep");
        Check(score.Reset() && score.Saved && score.Best == 0 && !File.Exists(FileName) &&
            File.ReadAllText(neighbour) == "keep" && score.Reset(), "reset only this score");
        File.Delete(neighbour);
        CheckRecovery();
        CheckDamage();
    }

    private static void CheckRecovery()
    {
        Directory.CreateDirectory(FileName);
        var score = new RoomStarScore();
        Check(!score.Saved && !score.Record(7) && !score.Reset() && score.Best == 7 &&
            Directory.Exists(FileName), "play with an unavailable path");
        Directory.Delete(FileName);
        Check(score.Record(1) && score.Saved && new RoomStarScore().Best == 7, "retry the in-memory best");
        using (File.Open(FileName, FileMode.Open, FileAccess.Read, FileShare.Read))
            Check(!score.Record(8) && !score.Reset() && !score.Saved && score.Best == 8,
                "failed replace and reset keep the in-memory best");
        Check(File.ReadAllText(FileName) == "7" && Directory.GetFiles(Profile.Home).Length == 1 &&
            score.Record(8) && score.Saved && new RoomStarScore().Best == 8, "clean retry after unlock");
        RoomStarScore locked;
        using (File.Open(FileName, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            locked = new RoomStarScore();
            Check(!locked.Saved && !locked.Record(2) && locked.Best == 2, "read denied");
        }
        Check(locked.Record(1) && locked.Best == 8 && locked.Record(12), "recover a higher score after unlock");
        Check(!score.Reset() && score.Record(9) && score.Best == 12 && File.ReadAllText(FileName) == "12",
            "stale readers preserve a newer high score on reset and save");
        Check(locked.Reset() && !score.Record(13) && !File.Exists(FileName) && score.Reset(),
            "a stale reader cannot undo a reset");
    }

    private static void CheckDamage()
    {
        var score = new RoomStarScore();
        Check(score.Record(4), "seed a valid score");
        foreach (string bad in new[] { "", "0", "+1", "-2", "01", "1 ", "1\r\n", "1\0", "1a", "1000", new string('9', 4096) })
        {
            File.WriteAllText(FileName, bad);
            var damaged = new RoomStarScore();
            Check(!damaged.Saved && damaged.Best == 0 && !damaged.Record(5) && !damaged.Reset() &&
                damaged.Best == 5 && !score.Record(6) && !score.Reset() && File.ReadAllText(FileName) == bad,
                "new and stale readers preserve damaged data");
        }
        byte[] bytes = { 255, 0, 49 };
        File.WriteAllBytes(FileName, bytes);
        Check(!score.Record(7) && !score.Reset() && File.ReadAllBytes(FileName).SequenceEqual(bytes),
            "preserve invalid bytes");
        File.WriteAllText(FileName, "4");
        Check(score.Record(1) && score.Saved && new RoomStarScore().Best == 7 && score.Reset(),
            "retry after repair");
    }
}
