using System;
using System.IO;
using System.Linq;
using System.Windows;
using XiaobaDesktop;

internal static class RoomHabitsChecks
{
    private static readonly string FileName = Path.Combine(Profile.Home, "room-habits.txt");
    private static readonly DateTime First = new DateTime(2028, 2, 28, 13, 47, 59, DateTimeKind.Local);

    private static void Check(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException("Room habits: " + label);
    }

    internal static void Run()
    {
        Check(Profile.Home == Environment.GetEnvironmentVariable("XIAOBA_TEST_PROFILE") &&
            !Directory.EnumerateFileSystemEntries(Profile.Home).Any(), "requires an empty test profile");
        string journal = Path.Combine(Profile.Home, "room.json");
        string style = Path.Combine(Profile.Home, "room-style.txt");
        File.WriteAllText(journal, "private nickname");
        File.WriteAllText(style, "foreign version");
        CheckChanges();
        CheckPreferences();
        CheckClaims();
        CheckRecovery();
        CheckDamage();
        Check(File.ReadAllText(journal) == "private nickname" && File.ReadAllText(style) == "foreign version" &&
            Directory.GetFiles(Profile.Home).Length == 2, "leaves original saves intact and no temporary files");
        File.Delete(journal);
        File.Delete(style);
    }

    private static void CheckChanges()
    {
        var habits = new RoomHabits();
        var original = new RoomDesign();
        var dressed = new RoomDesign { Outfit = 3 };
        Check(habits.Enabled && !habits.Unavailable && !habits.HasData && habits.Latest == null &&
            habits.Yesterday(First) == null && habits.Favorite(First) == null && habits.Clear(), "fresh profile");
        Check(!habits.Remember(original, original, First) && !habits.Remember(original, dressed, First) &&
            !habits.Remember(original, new RoomDesign { Rug = 3 }, First) && !File.Exists(FileName),
            "no record for unchanged furniture, outfit, or invalid design");
        var moved = dressed;
        moved.Offsets[Furnishing.Bed] = new Vector(-12, 1);
        Check(habits.Remember(dressed, moved, First) && habits.Latest.Items.Single() == Furnishing.Bed &&
            habits.Latest.Moved(Furnishing.Bed) && !habits.Latest.Restyled(Furnishing.Bed) &&
            !habits.Latest.WeatherChanged, "single move");
        var all = new RoomDesign { Desk = 1, Light = 2, Tank = 1, Rug = 2, Rain = true };
        for (int i = 0; i < RoomBounds.Count; i++)
            all.Offsets[(Furnishing)i] = i == (int)Furnishing.Bed ? moved.Offsets[Furnishing.Bed] : new Vector(0, -1);
        Check(habits.Remember(moved, all, First.AddHours(1)) && habits.HasData, "merge saves on same day");
        habits = new RoomHabits();
        var tomorrow = First.Date.AddDays(1);
        var yesterday = habits.Yesterday(tomorrow);
        Check(yesterday.Date == First.Date && yesterday.WeatherChanged && yesterday.Rain &&
            yesterday.Items.Length == 7 && yesterday.Items.All(yesterday.Moved) &&
            yesterday.Items.Where(yesterday.Restyled).SequenceEqual(new[] { Furnishing.Desk, Furnishing.Tank,
                Furnishing.Lamp, Furnishing.Rug }), "restore every movement and all four style changes");
        Check(File.ReadAllText(FileName) == "2|1|||20280228,127,57,2|", "only date, masks and weather are saved");
        var sunny = all;
        sunny.Rain = false;
        Check(habits.Remember(all, sunny, tomorrow) && habits.Latest.Items.Length == 0 &&
            habits.Latest.WeatherChanged && !habits.Latest.Rain, "weather-only change is distinct from furniture");
        var rug = sunny;
        rug.Rug = 1;
        Check(habits.Remember(sunny, rug, tomorrow.AddHours(1)), "a later rug change preserves weather");
        habits = new RoomHabits();
        Check(habits.Yesterday(tomorrow) == habits.Previous && habits.Previous.Items.Length == 7 &&
            habits.Latest.Items.Single() == Furnishing.Rug &&
            habits.Latest.Restyled(Furnishing.Rug) && !habits.Latest.Moved(Furnishing.Rug) &&
            habits.Latest.WeatherChanged && !habits.Latest.Rain && habits.Yesterday(tomorrow.AddDays(2)) == null,
            "today's edits do not hide yesterday, no invented memories on skipped days");
        Check(habits.Remember(rug, sunny, tomorrow.AddDays(1)) && new RoomHabits().Yesterday(tomorrow) == null &&
            !File.ReadAllText(FileName).Contains("20280228") && habits.Clear(), "keep two save dates");
    }

    private static void CheckPreferences()
    {
        var habits = new RoomHabits();
        const Furnishing tea = Furnishing.Tea, desk = Furnishing.Desk;
        Check(!habits.Use((Furnishing)(-1), First) && !habits.Use((Furnishing)7, First) &&
            !habits.AddVisit((Furnishing)7, First) && habits.Visits((Furnishing)7, First) == 0 &&
            habits.Count((Furnishing)7, First) == 0 && !File.Exists(FileName), "reject invalid items");
        Check(habits.Use(tea, First) && !habits.Use(tea, First.AddMilliseconds(9999)) &&
            habits.Favorite(First) == null && habits.Count(tea, First) == 1, "one click is not a preference");
        Check(habits.Use(tea, First.AddSeconds(10)) && habits.Favorite(First) == null &&
            habits.Use(tea, First.AddSeconds(20)) && !habits.Use(tea, First.AddHours(2)) &&
            File.ReadAllText(FileName) == "2|1|||||20280228,00000030000000", "10 second cooldown, daily cap, no timestamp");
        habits = new RoomHabits();
        Check(!habits.Use(tea, First.AddHours(3)) && habits.Favorite(First) == null &&
            habits.Count(tea, First.AddDays(-1)) == 0, "persistent cap, ignore future clicks");
        Check(habits.AddVisit(desk, First) && habits.Favorite(First) == null && habits.Visits(desk, First) == 1 &&
            habits.Count(desk, First) == 0 && habits.Use(desk, First) && habits.Favorite(First) == desk,
            "one completed activity needs a second experience on that item");
        Check(habits.AddVisit(tea, First) && habits.Favorite(First) == tea && habits.AddVisit(desk, First) &&
            habits.Favorite(First) == desk, "a second self-chosen visit outweighs three manual uses");
        Check(habits.AddVisit(tea, First) && habits.AddVisit(tea, First) && !habits.AddVisit(tea, First) &&
            habits.Visits(tea, First) == 3 && habits.Count(tea, First) == 3, "independent daily limits");
        habits = new RoomHabits();
        var later = First.AddDays(6);
        Check(!habits.AddVisit(tea, First) && habits.Favorite(later) == tea && habits.AddVisit(desk, later) &&
            habits.Count(tea, later) == 3 && habits.Visits(desk, later) == 3 && habits.Favorite(later) == desk,
            "a recent self-chosen activity outweighs a larger but older count");
        Check(habits.Count(tea, First.AddDays(7)) == 0 && habits.Visits(tea, First.AddDays(7)) == 0 &&
            habits.Favorite(First.AddDays(7)) == null && habits.Favorite(later.AddDays(7)) == null &&
            habits.Use(desk, later.AddDays(1)) && !File.ReadAllText(FileName).Contains("20280228") &&
            habits.Clear(), "expire by local date and prune on write");
        string legacy = "1|1|||||20280228,3333333|20280229,3333333|20280301,3333333|20280302,3333333" +
            "|20280303,3333333|20280304,3333333|20280305,3333333";
        File.WriteAllText(FileName, legacy);
        habits = new RoomHabits();
        Check(habits.Favorite(later) == null && File.ReadAllText(FileName) == legacy &&
            Enumerable.Range(0, 7).All(i => habits.Count((Furnishing)i, later) == 21 &&
                habits.Visits((Furnishing)i, later) == 0), "a whole week of clicks cannot create a favorite");
        later = later.AddDays(1);
        for (int i = RoomBounds.Count - 1; i >= 0; i--)
            Check(habits.AddVisit((Furnishing)i, later) && habits.Use((Furnishing)i, later), "independent item limits");
        habits = new RoomHabits();
        Check(habits.Favorite(later) == desk && Enumerable.Range(0, 7).All(i => habits.Count((Furnishing)i, later) == 19 &&
            habits.Visits((Furnishing)i, later) == 1) && File.ReadAllText(FileName).StartsWith("2|") &&
            File.ReadAllText(FileName).Split('|').Length == 13 && habits.Clear() && habits.Use(tea, later) &&
            habits.Clear() && habits.Use(tea, later) && habits.Clear(), "bounded week, stable ties, reset cooldown");
        Check(habits.AddVisit(tea, First) && habits.AddVisit(tea, First) && habits.Favorite(First) == tea &&
            habits.Clear() && habits.Visits(tea, First) == 0, "self-chosen visits alone can form a preference");
    }

    private static void CheckClaims()
    {
        var habits = new RoomHabits();
        var tomorrow = First.Date.AddDays(1);
        Check(habits.CanRecall(First) && habits.TryRecall(First) && !habits.TryRecall(First.AddHours(2)) &&
            habits.CanSurprise(First) && habits.TrySurprise(First), "independent once per day flags");
        habits = new RoomHabits();
        Check(!habits.CanRecall(First) && !habits.CanSurprise(First) && !habits.TryRecall(First.AddDays(-1)) &&
            !habits.TrySurprise(First.AddDays(-1)) && habits.CanRecall(tomorrow) && habits.CanSurprise(tomorrow),
            "claimed dates survive restart, clock rollback and midnight");
        Check(habits.Use(Furnishing.Plant, First) && habits.AddVisit(Furnishing.Plant, First) &&
            habits.SetEnabled(false), "pause with existing data");
        habits = new RoomHabits();
        string paused = File.ReadAllText(FileName);
        Check(!habits.Enabled && !habits.Unavailable && habits.HasData && !habits.Use(Furnishing.Plant, tomorrow) &&
            !habits.AddVisit(Furnishing.Plant, tomorrow) &&
            !habits.Remember(new RoomDesign(), new RoomDesign { Rain = true }, tomorrow) &&
            !habits.TryRecall(tomorrow) && !habits.TrySurprise(tomorrow) && File.ReadAllText(FileName) == paused,
            "pause preserves old records and blocks every new event");
        Check(habits.SetEnabled(true) && habits.Count(Furnishing.Plant, tomorrow) == 1 &&
            habits.Visits(Furnishing.Plant, tomorrow) == 1 && !habits.TryRecall(First) &&
            habits.TrySurprise(tomorrow) && habits.TryRecall(tomorrow), "resume without duplicate claims");
        Check(habits.SetEnabled(false) && habits.Clear() && File.ReadAllText(FileName) == "2|0||||",
            "clear while paused retains just the switch");
        habits = new RoomHabits();
        Check(!habits.Enabled && !habits.HasData && habits.SetEnabled(true) && !File.Exists(FileName) &&
            habits.CanRecall(First) && habits.TrySurprise(First) && habits.Clear() && !File.Exists(FileName),
            "clear all records, enabled default needs no file");
    }

    private static void CheckRecovery()
    {
        Directory.CreateDirectory(FileName);
        var habits = new RoomHabits();
        Check(habits.Unavailable && !habits.Enabled && !habits.Clear() && !habits.SetEnabled(true) &&
            Directory.Exists(FileName), "inaccessible path");
        Directory.Delete(FileName);
        habits = new RoomHabits();
        var stale = new RoomHabits();
        Check(habits.TryRecall(First) && !stale.TryRecall(First) && stale.Unavailable && !stale.Clear(),
            "a stale instance cannot repeat or erase an event");
        string before = File.ReadAllText(FileName);
        using (File.Open(FileName, FileMode.Open, FileAccess.Read, FileShare.Read))
            Check(!habits.TrySurprise(First) && habits.CanSurprise(First) && !habits.Use(Furnishing.Tank, First) &&
                !habits.Clear() && !habits.SetEnabled(false) && habits.Enabled, "failed writes do not publish");
        Check(File.ReadAllText(FileName) == before && habits.TrySurprise(First) && habits.Use(Furnishing.Tank, First),
            "retry after release");
        using (File.Open(FileName, FileMode.Open, FileAccess.Read, FileShare.None))
            Check(new RoomHabits().Unavailable && !habits.Clear(), "read denied");
        File.Delete(FileName);
        Check(!habits.TryRecall(First.AddDays(1)) && habits.Unavailable && !File.Exists(FileName),
            "do not resurrect an external deletion");
    }

    private static void CheckDamage()
    {
        foreach (var bad in new[] { "", "3|1||||", "1|3||||", "1|1|20290229|||", "1|1|||20280228,128,0,0|",
            "1|1|||20280228,0,2,0|", "1|1|||20280228,0,0,3|", "1|1|||20280228,0,0,0|",
            "1|1|||20280228,999999999999999,0,0|", "1|1||||20280228,1,0,0", "1|1|||||20280228,4000000",
            "1|1|||||20280228,1000000|20280228,2000000", "1|1|||||20280228,1000000|20280306,1000000",
            "1|1|||||20280228,0000000", "1|1|||||20280228,00001", "2|1|||||20280228,00000030000004",
            "2|1|||||20280228,1000000", new string('x', 257) })
        {
            File.WriteAllText(FileName, bad);
            var habits = new RoomHabits();
            Check(habits.Unavailable && !habits.Enabled && !habits.HasData && !habits.Clear() &&
                !habits.SetEnabled(true) && !habits.TryRecall(First) && !habits.TrySurprise(First) &&
                !habits.Use(Furnishing.Rug, First) && File.ReadAllText(FileName) == bad, "preserve invalid records");
        }
        byte[] bytes = { 255, 0, 49 };
        File.WriteAllBytes(FileName, bytes);
        var damaged = new RoomHabits();
        Check(damaged.Unavailable && !damaged.Clear() && File.ReadAllBytes(FileName).SequenceEqual(bytes),
            "preserve invalid UTF-8");
        File.Delete(FileName);
    }
}
