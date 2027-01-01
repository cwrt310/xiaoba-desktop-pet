using System;
using System.IO;
using XiaobaDesktop;

internal static class FocusChecks
{
    private static void Check(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException("Focus clock: " + label);
    }

    private static void Reject(Action action)
    {
        try { action(); }
        catch (ArgumentException) { return; }
        throw new InvalidOperationException("Focus clock accepted invalid input.");
    }

    internal static void Run()
    {
        var path = Path.Combine(Profile.Home, "focus.json");
        Check(Profile.Home == Environment.GetEnvironmentVariable("XIAOBA_TEST_PROFILE") &&
            !File.Exists(path), "requires an empty test profile");
        var midnight = new DateTime(2024, 1, 8, 0, 0, 0, DateTimeKind.Local).ToUniversalTime();
        var start = midnight.AddMinutes(-30);
        var clock = new FocusClock();
        Check(!clock.Active && clock.DueUtc == DateTime.MinValue &&
            clock.RemainingSeconds(start) == 0 && clock.TodayRounds(start) == 0,
            "missing file starts idle");
        clock.Start(1, "专注 · private", false, start);
        Reject(() => clock.Start(0, "", false, start));
        Reject(() => clock.Start(121, "", false, start));
        Reject(() => clock.Start(1, new string('x', 81), false, start));
        clock = new FocusClock();
        Check(clock.Active && !clock.Paused && !clock.IsBreak && clock.Minutes == 1 &&
            clock.Label == "专注 · private" && clock.StartedUtc == start && clock.StartedUtc.Kind == DateTimeKind.Utc &&
            clock.DueUtc == start.AddMinutes(1) && clock.DueUtc.Kind == DateTimeKind.Utc,
            "restore the original session and reject bad replacements");
        Check(clock.RemainingSeconds(start.AddSeconds(-1)) == 60 &&
            clock.RemainingSeconds(start.AddMilliseconds(10250)) == 50, "bounded, rounded display");

        clock.Pause(start.AddMilliseconds(10250));
        clock = new FocusClock();
        var resume = start.AddMinutes(2);
        clock.Pause(resume);
        Check(clock.Active && clock.Paused && clock.DueUtc == DateTime.MinValue && clock.RemainingSeconds(resume) == 50 &&
            !clock.FinishIfDue(resume), "persisted pause does not consume time");
        clock.Resume(resume);
        clock.Resume(resume.AddSeconds(2));
        clock = new FocusClock();
        var due = resume.AddMilliseconds(49750);
        Check(clock.StartedUtc == start && clock.DueUtc == due && clock.RemainingSeconds(due.AddTicks(-1)) == 1 &&
            !clock.FinishIfDue(due.AddTicks(-1)), "resume keeps subsecond precision");
        clock.Pause(due);
        Check(!clock.Paused && clock.RemainingSeconds(due) == 0, "pause cannot strand an expired round");
        using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            bool failed = false;
            try { clock.FinishIfDue(due); }
            catch (IOException) { failed = true; }
            catch (UnauthorizedAccessException) { failed = true; }
            Check(failed && clock.Active && clock.DueUtc == due && clock.TotalRounds == 0 && clock.Label.Contains("private"),
                "failed replacement leaves the round available for retry");
        }
        Check(clock.FinishIfDue(due) && !clock.FinishIfDue(due) && !clock.Active &&
            clock.DueUtc == DateTime.MinValue && clock.Label == "" &&
            !File.ReadAllText(path).Contains("private"), "finish once and erase the label");
        clock = new FocusClock();
        Check(!clock.FinishIfDue(due) && clock.TotalRounds == 1 && clock.TodayMinutes(due) == 1,
            "relaunch cannot double count");

        clock.Start(2, null, false, midnight.AddMinutes(-3));
        clock = new FocusClock();
        Check(clock.FinishIfDue(midnight) && clock.TodayRounds(midnight.AddTicks(-1)) == 2 &&
            clock.TodayMinutes(midnight.AddTicks(-1)) == 3 && clock.TodayMinutes(midnight) == 0,
            "late wake counts the scheduled local day");
        clock.Start(3, "", false, midnight);
        clock.Pause(midnight.AddSeconds(15));
        clock.Cancel();
        clock = new FocusClock();
        Check(!clock.Active && !clock.Paused && clock.DueUtc == DateTime.MinValue &&
            clock.TotalRounds == 2, "cancel preserves counters");
        var nextMidnight = midnight.AddDays(1);
        clock.Start(5, "", false, nextMidnight.AddMinutes(-5));
        Check(clock.FinishIfDue(nextMidnight) && clock.TodayRounds(nextMidnight) == 1 &&
            clock.TodayMinutes(nextMidnight) == 5 && clock.TotalRounds == 3, "finish exactly at local midnight");
        clock.Start(1, "休息", true, nextMidnight);
        clock = new FocusClock();
        Check(clock.IsBreak && clock.FinishIfDue(nextMidnight.AddMinutes(1)) && !clock.IsBreak &&
            clock.TodayMinutes(nextMidnight) == 5 && clock.TotalRounds == 3, "breaks have no credit");

        clock.Start(120, new string('测', 80), false, nextMidnight.AddMinutes(1));
        using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            clock = new FocusClock();
            Check(clock.Unavailable && !clock.TryRestore(), "distinguish unreadable state from an empty clock");
        }
        bool blocked = false;
        try { clock.Start(1, "", true, nextMidnight); }
        catch (IOException) { blocked = true; }
        Check(blocked && clock.TryRestore() && clock.TotalRounds == 3 && clock.Minutes == 120,
            "retain an existing session and its counters after a temporary lock");
        clock.Pause(nextMidnight.AddMinutes(2));
        clock.ClearStats();
        clock = new FocusClock();
        Check(clock.Active && clock.Paused && clock.Label.Length == 80 &&
            clock.RemainingSeconds(nextMidnight.AddMinutes(12)) == 119 * 60 &&
            clock.TotalRounds == 0 && clock.TodayMinutes(nextMidnight) == 0, "clear statistics independently");
        string valid = File.ReadAllText(path);
        foreach (string invalid in new[] { "{", "null", "[]", "{\"__type\":{\"A\":1}}", new string('x', 4097),
            valid.Replace("\"Minutes\":120", "\"Minutes\":\"invalid\""),
            valid.Replace("\"Minutes\":120", "\"Minutes\":121"),
            valid.Replace("\"SegmentUtcTicks\":-1", "\"SegmentUtcTicks\":9223372036854775807") })
        {
            File.WriteAllText(path, invalid);
            clock = new FocusClock();
            Check(!clock.Active && clock.TotalRounds == 0 && File.ReadAllText(path) == invalid,
                "bad state loads safely without rewriting on read");
        }
        string damaged=File.ReadAllText(path);
        clock.Start(1, "", false, start);
        clock.Cancel();
        Check(!new FocusClock().Active, "can save a new session after damaged state");
        Check(Array.Exists(Directory.GetFiles(Profile.Home,"focus.json.damaged-*.bak"),f=>File.ReadAllText(f)==damaged),
            "damaged original backed up before overwrite");
    }
}
