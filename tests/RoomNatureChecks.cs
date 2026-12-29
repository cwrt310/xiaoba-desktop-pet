using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;
using XiaobaDesktop;

internal static class RoomNatureChecks
{
    private static readonly string PathName = Path.Combine(Profile.Home, "room-nature.json");
    private static readonly DateTime First = new DateTime(2028, 2, 28, 12, 0, 0, DateTimeKind.Local);

    private static void Check(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException("Room nature: " + label);
    }

    internal static void Run()
    {
        Check(Profile.Home == Environment.GetEnvironmentVariable("XIAOBA_TEST_PROFILE") &&
            !File.Exists(PathName), "requires a separate fresh profile");
        var nature = new RoomNature();
        Check(!nature.Unavailable && !nature.HasData && nature.Strongest == null &&
            nature.Bias(Trait.Study) == 1 && !nature.Observe((Trait)3, First) && !File.Exists(PathName),
            "neutral start without historical reconstruction");
        Check(nature.Observe(Trait.Study, First.ToUniversalTime()), "first deliberate experience");
        using (File.Open(PathName, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            for (int n = 0; n < 100; n++)
                Check(!nature.Observe(Trait.Study, First.AddMinutes(n)), "ignore repeated clicks");
        }
        nature = new RoomNature();
        Check(nature.HasData && nature.Days(Trait.Study) == 1 && !nature.Observe(Trait.Study, First) &&
            nature.Bias(Trait.Study) == 1 && nature.Strongest == null, "one day cannot establish a personality");
        Check(nature.Observe(Trait.Study, First.AddDays(1)) && nature.Strongest == Trait.Study &&
            nature.Bias(Trait.Study) > 1 && nature.Bias(Trait.Study) < 1.5, "gradual emergence after two dates");
        Check(nature.Observe(Trait.Close, First) && !nature.Observe(Trait.Close, First) &&
            nature.Observe(Trait.Close, First.AddDays(1)) && nature.Strongest == null &&
            !nature.Observe(Trait.Explore, First.AddDays(-1)), "revisit missing bits without inventing older dates");
        Check(nature.Observe(Trait.Explore, First) && nature.Observe(Trait.Explore, First.AddDays(1)) &&
            nature.Bias(Trait.Study) == 1 && nature.Bias(Trait.Explore) == 1 && nature.Strongest == null,
            "balanced days have no arbitrary winner");
        Check(nature.Clear() && !nature.HasData && !File.Exists(PathName), "clear");
        CheckGrowth(nature);
        CheckRecovery();
        CheckDamage();
    }

    private static void CheckGrowth(RoomNature nature)
    {
        for (int i = 0; i < 40; ++i)
            Check(nature.Observe(Trait.Study, First.AddDays(i * 30)), "active dates separated by long absences");
        double old = nature.Bias(Trait.Study);
        nature = new RoomNature();
        Check(old > 2.2 && old <= 2.3 && nature.Bias(Trait.Study) == old && nature.Bias(Trait.Close) >= .85 &&
            nature.Days(Trait.Study) == 40 && !nature.Observe(Trait.Study, First) &&
            !nature.Observe(Trait.Close, First), "bounded weights and no duplicate evicted days after reopening");
        Check(nature.Observe(Trait.Explore, First.AddYears(10)) && nature.Strongest == Trait.Study &&
            nature.Bias(Trait.Study) > 2, "one day after years away cannot erase past habits");
        for (int i = 1; i < 14; ++i)
            Check(nature.Observe(Trait.Explore, First.AddYears(10).AddDays(i)), "sustained new interest");
        nature = new RoomNature();
        Check(nature.Strongest == Trait.Explore && nature.Days(Trait.Study) == 40 && nature.Days(Trait.Explore) == 14 &&
            nature.Bias(Trait.Explore) > nature.Bias(Trait.Study) && nature.Bias(Trait.Explore) < old,
            "recent activities reshape preferences without forgetting lifetime history");
        var raw = File.ReadAllText(PathName);
        var data = (Dictionary<string, object>)new JavaScriptSerializer().DeserializeObject(raw);
        Check(raw.Length < 1024 && data.Count == 4 && (int)data["ActiveDays"] == 54 &&
            ((object[])data["Recent"]).Length == 14 && ((object[])data["Totals"]).Length == 3,
            "store only bounded day masks, counts and format version");
    }

    private static void CheckRecovery()
    {
        var date = First.AddYears(12);
        var nature = new RoomNature();
        string saved = File.ReadAllText(PathName);
        using (File.Open(PathName, FileMode.Open, FileAccess.Read, FileShare.Read))
            Check(!nature.Observe(Trait.Close, date) && !nature.Clear() && nature.Days(Trait.Close) == 0,
                "failure to commit cannot affect in-memory progress");
        Check(saved == File.ReadAllText(PathName), "failed changes preserve the original file");
        RoomNature locked;
        using (File.Open(PathName, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            locked = new RoomNature();
            Check(locked.Unavailable && !locked.Clear() && !locked.Observe(Trait.Close, date),
                "locked load is not an empty profile");
        }
        Check(locked.Observe(Trait.Close, date) && !locked.Unavailable && locked.Days(Trait.Study) == 40,
            "retry a transient lock");
        Check(!nature.Clear() && nature.Unavailable && new RoomNature().Days(Trait.Close) == 1,
            "stale snapshot cannot overwrite another writer");
        var sibling = Path.Combine(Profile.Home, "untouched.txt");
        File.WriteAllText(sibling, "keep");
        Check(locked.Clear() && locked.Clear() && !File.Exists(PathName) && !new RoomNature().HasData &&
            File.ReadAllText(sibling) == "keep", "reset only the personality file");
    }

    private static void CheckDamage()
    {
        const string sample = "{\"Version\":1,\"ActiveDays\":2,\"Totals\":[2,0,1],\"Recent\":[[10,1],[11,5]]}";
        foreach (var raw in new[] { "null", "[", new string('0', 1025), sample.Replace("[11,5]", "[10,5]"),
            sample.Replace("[11,5]", "[11,8]"), sample.Replace("[2,0,1]", "[2,0,0]"),
            sample.Replace("[2,0,1]", "[2,0,\"1\"]"), sample.Replace("[2,0,1]", "[3,0,1]") })
        {
            File.WriteAllText(PathName, raw);
            var broken = new RoomNature();
            Check(broken.Unavailable && !broken.HasData && broken.Strongest == null && broken.Bias(Trait.Close) == 1 &&
                !broken.Observe(Trait.Close, First) && !broken.Clear() && File.ReadAllText(PathName) == raw,
                "invalid profile is neutral and read-only");
        }
    }
}
