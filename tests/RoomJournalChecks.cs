using System;
using System.IO;
using System.Linq;
using XiaobaDesktop;

internal static class RoomJournalChecks
{
    private static readonly string FileName = Path.Combine(Profile.Home, "room.json");
    private static readonly DateTime First = new DateTime(2028, 2, 28);

    private static void Check(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException("Room journal: " + label);
    }

    internal static void Run()
    {
        Check(Profile.Home == Environment.GetEnvironmentVariable("XIAOBA_TEST_PROFILE") &&
            !Directory.EnumerateFileSystemEntries(Profile.Home).Any(), "requires an empty test profile");
        var room = new RoomJournal();
        Check(room.Saved && !room.Unavailable && room.Nickname == "小巴" && room.Rug == 0 &&
            !room.StartDate.HasValue && room.TotalDays == 0 && room.Stars == 0 && !room.Days.Any() &&
            room.Level == 0 && room.NextLevelAt == 3, "empty room");
        foreach (string name in new[] { null, "", "  ", "a\r", "\u0000", "x\u2028y", "\u2029",
            "\u202ey", "\ud800", new string('x', 13) })
            Check(!RoomJournal.ValidName(name) && !room.Customize(name, 1), "reject invalid nickname");
        Check(!room.Customize("豆子", -1) && !room.Customize("豆子", 3) &&
            !room.Visit(First, -1, 0, false) && !room.Visit(First, 0, LakeBook.Species + 1, false) &&
            !room.Visit(First, 0, 0, false, "other") && !File.Exists(FileName), "invalid input never writes");
        Check(room.Customize(" 小豆子🐟 ", 2), "save preferences without visiting");
        room = new RoomJournal();
        Check(room.Nickname == "小豆子🐟" && room.Rug == 2 && room.TotalDays == 0, "restore preferences");
        CheckVisits(room);
        CheckRecovery();
        CheckDamage();
    }

    private static void CheckVisits(RoomJournal room)
    {
        Check(room.Visit(First, 0, 1, false) && room.TotalDays == 1 && room.Stars == 1 &&
            room.StartDate == First, "first visit");
        Check(room.Visit(First, 0, 1, false, "pat") && room.Stars == 2 &&
            room.Visit(First, 0, 1, false, "tea") && room.Stars == 3 && room.Level == 1 && room.NextLevelAt == 8,
            "two manual interactions and first unlock");
        Check(room.Visit(First, 25, 1, false) && room.Stars == 4 &&
            room.Visit(First, 50, 3, true) && room.Stars == 5, "one focus credit regardless of minutes");
        room = new RoomJournal();
        using (File.Open(FileName, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            foreach (string action in new[] { null, "tea", "pat" })
                Check(room.Visit(First.AddDays(1).AddTicks(-1), 50, 3, true, action), "unchanged visit avoids I/O");
            Check(room.Customize(room.Nickname, room.Rug), "identical preferences avoid I/O");
        }
        var day = room.Days.Single();
        Check(day.Date == First && day.TotalDays == 1 && day.FocusMinutes == 50 && day.Species == 3 &&
            day.Pat && day.Tea && day.PuzzleStar && room.Stars == 5, "one daily summary");
        Check(room.Visit(First.AddDays(1), 0, 3, false) && room.Stars == 6 && room.TotalDays == 2 &&
            !room.Days.First().Pat && !room.Days.First().Tea && !room.Days.First().PuzzleStar, "leap day rollover");
        Check(room.Visit(First.AddDays(1), 5, 4, true) && room.Level == 2 && room.Stars == 8 &&
            room.NextLevelAt == 18, "second unlock");
        Check(room.Visit(First.AddDays(-8), 0, 4, false) && room.StartDate == First &&
            room.Visit(First.AddDays(1), 0, 4, false), "clock changes preserve the first visit date");
        room = new RoomJournal();
        day = room.Days.First();
        Check(day.FocusMinutes == 0 && day.Focused && day.PuzzleStar && room.Stars == 9 &&
            room.TotalDays == 3, "clearing focus stats keeps earned stars after reopening");
        for (int n = 1; n <= 30; n++)
        {
            Check(room.Visit(First.AddDays(10 * n), 0, 4, false), "skipped days");
            if (n == 9) Check(room.Level == 3 && room.NextLevelAt == 0 && room.Stars == 18, "final unlock");
        }
        room = new RoomJournal();
        Check(room.TotalDays == 33 && room.Stars == 39 && room.Days.Count() == 30 &&
            room.Days.First().TotalDays == 33 && room.Days.Last().Date == First.AddDays(10) &&
            !File.ReadAllText(FileName).Contains("\"FocusMinutes\":50"), "only thirty detailed rows survive");
        Check(room.Visit(First, 10, 5, true, "tea") && room.Stars == 39 && room.TotalDays == 33 &&
            room.Days.Count() == 30 && room.Days.Last().Pat && room.Days.Last().TotalDays == 1,
            "revisiting an expired day restores credits without duplicates");
        Check(room.Visit(First.AddDays(-8), 0, 5, false, "tea") && room.Stars == 40 &&
            new RoomJournal().Stars == 40, "a previously unclaimed credit is still available");
        string neighbour = Path.Combine(Profile.Home, "other.json");
        File.WriteAllText(neighbour, "keep");
        Check(room.Reset() && !File.Exists(FileName) && File.ReadAllText(neighbour) == "keep" &&
            !room.StartDate.HasValue && room.TotalDays == 0 && room.Stars == 0 && room.Nickname == "小巴" &&
            room.Rug == 0 && !room.Days.Any() && room.Reset(), "reset affects only this room");
        File.Delete(neighbour);
    }

    private static void CheckRecovery()
    {
        Directory.CreateDirectory(FileName);
        var room = new RoomJournal();
        Check(room.Unavailable && !room.Saved && !room.Visit(First, 0, 0, false) &&
            !room.Reset() && Directory.Exists(FileName), "never replace an inaccessible path");
        Directory.Delete(FileName);
        Check(room.Visit(First, 0, 0, false) && !room.Unavailable, "retry after path recovery");
        string before = File.ReadAllText(FileName);
        using (File.Open(FileName, FileMode.Open, FileAccess.Read, FileShare.Read))
            Check(!room.Visit(First, 0, 0, false, "pat") && !room.Customize("圆圆", 1) &&
                !room.Reset() && !room.Saved && !room.Unavailable, "replacement or deletion denied");
        Check(File.ReadAllText(FileName) == before && Directory.GetFiles(Profile.Home).Length == 1 &&
            room.Stars == 1 && room.Rug == 0 && room.Nickname == "小巴", "no partial state or temporary files");
        RoomJournal locked;
        using (File.Open(FileName, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            locked = new RoomJournal();
            Check(locked.Unavailable && !locked.Reset() && !room.Visit(First, 0, 0, false, "pat"), "read denied");
        }
        Check(locked.Visit(First, 0, 0, false, "pat") && locked.Saved && locked.Stars == 2, "reload after unlock");
        Check(!room.Reset() && room.Unavailable && !room.Customize("泡泡", 1) && new RoomJournal().Stars == 2,
            "a stale reset cannot erase a newer save");
        File.Delete(FileName);
        Check(!locked.Visit(First, 1, 1, true) && locked.Unavailable && !File.Exists(FileName),
            "preserve external deletion");
        var empty = new RoomJournal();
        File.WriteAllText(FileName, "another writer");
        Check(!empty.Visit(First, 0, 0, false) && empty.Unavailable && !empty.Reset() &&
            File.ReadAllText(FileName) == "another writer", "preserve a newly created foreign file");
        File.Delete(FileName);
    }

    private static void CheckDamage()
    {
        Check(new RoomJournal().Visit(First, 25, 1, false), "seed valid file");
        string valid = File.ReadAllText(FileName);
        foreach (string bad in new[] { "", "{", "null", "[]", "{}", "{\"__type\":{\"A\":1}}",
            valid.Replace("\"Version\":1", "\"Version\":2"), valid.Replace("\"Rug\":0", "\"Rug\":3"),
            valid.Replace("\"Events\":4", "\"Events\":16"), valid.Replace("\"Events\":4", "\"Events\":0"),
            valid.Replace("\"Species\":1", "\"Species\":\"1\""), valid.Replace("\"TotalDays\":1", "\"TotalDays\":0"),
            valid.Replace("\"FocusMinutes\":25", "\"FocusMinutes\":-1"), valid.Replace("小巴", " "),
            new string('x', 2 * 1024 * 1024 + 1) })
        {
            File.WriteAllText(FileName, bad);
            var room = new RoomJournal();
            Check(room.Unavailable && !room.Saved && room.Stars == 0 && !room.Reset() &&
                !room.Customize("球球", 0) && !room.Visit(First, 10, 2, true) &&
                File.ReadAllText(FileName) == bad, "preserve unrecognized or damaged data");
        }
        byte[] bytes = { 123, 255, 125 };
        File.WriteAllBytes(FileName, bytes);
        var damaged = new RoomJournal();
        Check(damaged.Unavailable && !damaged.Reset() && File.ReadAllBytes(FileName).SequenceEqual(bytes),
            "preserve invalid UTF-8");
    }
}
