using System;
using System.Collections.Generic;
using XiaobaDesktop;

internal static class RoomRoutineChecks
{
    private static void Check(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException("Room routine: " + label);
    }

    internal static void Run()
    {
        var room = new RoomRoutine(71);
        for (int i = 0; i < 8; i++)
        {
            room.Mode(true, false); // A normal refresh must not restart the sequence.
            room.Remember("pat");
            Check(room.Next(3) == (i % 4 == 3 ? "tea" : "study"), "focus cycle");
            double rest = room.RestSeconds();
            Check(rest >= 18 && rest <= 28, "focus pause");
        }
        room.Mode(false, true);
        Check(room.Next(1) == "tea", "break starts with tea even after a focus drink");
        double pause = room.RestSeconds();
        Check(pause >= 12 && pause <= 19, "break pause");
        room.Mode(false, true);
        Check(room.Next(0) == "nap", "break continues with a nap");
        room.Mode(true, false);
        Check(room.Next(3) == "study", "new focus session");
        room.Mode(false, false);
        foreach (var key in new[] { "tea", "study", "nap", "waving", "invite", "pat" })
        {
            room.Remember(key);
            Check(room.RestSeconds() >= 10 && room.Next(0) != key, "space after " + key);
        }
        for (int i = 0; i < 32; i++)
        {
            room.Remember("waving");
            for (int j = 0; j < 2; j++)
            {
                string next = room.Next(1);
                Check(next != "waving" && next != "invite", "quiet after a manual wave");
            }
        }

        var morning = Sample(0);
        var day = Sample(1);
        var dusk = Sample(2);
        var night = Sample(3);
        Check(morning["tea"] > day["tea"] && day["study"] > dusk["study"] &&
            morning["nap"] < dusk["nap"] && dusk["nap"] < night["nap"], "time of day");
        Check(day["invite"] > 0 && day["waving"] > 0 && day["invite"] + day["waving"] < 256,
            "occasional greetings");
        Check(night["invite"] == 0 && night["waving"] == 0, "quiet nights");
        CheckPreferences();
    }

    private static Dictionary<string, int> Sample(int period)
    {
        var room = new RoomRoutine(123);
        var counts = new Dictionary<string, int>();
        foreach (var key in new[] { "study", "tea", "nap", "waving", "invite" }) counts[key] = 0;
        string last = null;
        int greeting = -3;
        for (int i = 0; i < 1024; i++)
        {
            string next = room.Next(period);
            Check(next != last && counts.ContainsKey(next), "varied automatic choices");
            if (next == "waving" || next == "invite")
            {
                Check(i - greeting >= 3, "space between greetings");
                greeting = i;
            }
            counts[next]++;
            last = next;
        }
        return counts;
    }

    private static void CheckPreferences()
    {
        var history = new List<RoomDay>();
        for (int i = 0; i < 20; i++)
            history.Add(new RoomDay(new DateTime(2026, 1, 1).AddDays(i), i + 1, 0, 0, RoomDay.TeaBit | RoomDay.PatBit));
        int teas = 0, waves = 0, afterTea = 0;
        for (int seed = 0; seed < 512; seed++)
        {
            var learned = new RoomRoutine(seed);
            learned.Learn(history);
            string next = learned.Next(1);
            string plain = new RoomRoutine(seed).Next(1);
            teas += (next == "tea" ? 1 : 0) - (plain == "tea" ? 1 : 0);
            waves += (next == "waving" ? 1 : 0) - (plain == "waving" ? 1 : 0);
            var reset = new RoomRoutine(seed);
            reset.Learn(history);
            reset.Learn(new RoomDay[0]);
            Check(reset.Next(1) == plain, "empty journal clears preferences");
            var manual = new RoomRoutine(seed);
            manual.Remember("tea");
            if (manual.Next(3) == "nap") afterTea++;
        }
        Check(teas > 0 && teas < 80 && waves > 0 && waves < 50, "small preference for tea and greetings");
        Check(afterTea > 384 && afterTea < 512, "usually settles down after evening tea");
    }
}
