using System;
using System.IO;
using System.Linq;
using XiaobaDesktop;

internal static class TodayBriefChecks
{
    private static void Check(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException("Today brief: " + label);
    }

    private static string Add(DateTime utc, string state, string title, bool muted = true)
    {
        var token = Guid.NewGuid();
        Messages.SaveNotice(new Notice { source = "Builder", title = title, state = state, text = "PRIVATE" },
            utc, token, muted);
        return Messages.NoticeKey(utc.Ticks, token);
    }

    private static string[] Snapshot()
    {
        return Directory.GetFiles(Profile.Home, "*", SearchOption.AllDirectories)
            .OrderBy(p => p, StringComparer.Ordinal).Select(p => p + "|" + File.ReadAllText(p)).ToArray();
    }

    internal static void Run()
    {
        Check(Profile.Home == Environment.GetEnvironmentVariable("XIAOBA_TEST_PROFILE") &&
            !Directory.EnumerateFileSystemEntries(Profile.Home).Any(), "requires an empty isolated test profile");
        var local = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Local);
        var now = local.ToUniversalTime();
        var start = local.Date.ToUniversalTime();
        var empty = TodayBrief.Read(now);
        Check(empty.Unread == 0 && empty.Items.Count == 0 && !empty.Incomplete &&
            !Directory.EnumerateFileSystemEntries(Profile.Home).Any(), "empty read creates no files or folders");

        Add(start.AddTicks(-1), "waiting", "yesterday");
        Add(start.AddDays(-20), "failed", "previous month");
        Add(start.AddDays(-2), "review", "older ordinary");
        Add(now.AddTicks(1), "failed", "later today");
        Add(local.Date.AddDays(1).ToUniversalTime(), "waiting", "tomorrow");
        Messages.MarkAsRead(Add(start, "failed", "already read"));
        var older = TodayBrief.Read(now);
        Check(older.Unread == 0 && older.Items.Count == 0 && older.OlderAttention == 2 &&
            older.Summary.Contains("更早") && older.Summary.Contains("2"), "exclude future and read mail, flag old work");

        var first = Add(start, "failed", "build", false);
        using (File.Open(Path.Combine(Messages.Inbox, first + ".json"), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            var unknown = TodayBrief.Read(now);
            Check(unknown.Incomplete && unknown.OlderAttention == 2 && !unknown.Summary.Contains("暂无"),
                "an unreadable file must not imply today's inbox is empty");
        }
        File.Copy(Path.Combine(Messages.Inbox, first + ".json"), Path.Combine(Messages.History, first + ".json"));
        var second = Add(start.AddMinutes(10), "failed", "build");
        Add(start.AddMinutes(20), "waiting", "earlier request");
        var latest = Add(now, "waiting", "approve");
        Add(now, "running", "working");
        var legacy = Path.Combine(Messages.History, "legacy.json");
        File.WriteAllText(legacy, @"{""source"":""Chat"",""title"":""new notification""}");
        File.SetLastWriteTimeUtc(legacy, start);
        var before = Snapshot();
        var brief = TodayBrief.Read(now);
        Check(brief.Unread == 6 && brief.Normal == 2 && brief.Attention == 4 &&
            brief.Failed == 2 && brief.Waiting == 2 && brief.OlderAttention == 2 && !brief.Incomplete,
            "count both endpoints, legacy dates and distinct IDs even with identical titles");
        Check(brief.Items.Select(i => i.Id).SequenceEqual(new[] { second, first, latest }) &&
            brief.Items[0].Failed && brief.Items[0].Source == "Builder" && brief.Items[0].Title == "build" &&
            brief.Items[2].State == "waiting" && brief.Items[2].Status == "待处理" && brief.Items[2].ReceivedUtc == now,
            "failures before requests, newest within a priority, three local links");
        Check(!brief.Summary.Contains("PRIVATE") && !brief.Summary.Contains("Builder") &&
            !brief.Summary.Contains("build") && before.SequenceEqual(Snapshot()), "counts only, no writes or read changes");

        using (File.Open(Path.Combine(Messages.History, second + ".json"), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            var partial = TodayBrief.Read(now);
            Check(partial.Incomplete && partial.Summary.Contains("暂时") && partial.Failed == 1 &&
                partial.Items[0].Id == first, "locked mail leaves other links available");
        }
        Check(Messages.MarkAsRead(second) && TodayBrief.Read(now).Failed == 1, "refresh sees an explicit read");

        var thread = Guid.NewGuid().ToString("D");
        var reply = new Notice { source = "Codex", title = "Codex 已回答", state = "review",
            threadId = thread, text = "点击下方按钮继续这段对话。" };
        Messages.SaveNotice(reply, start, Guid.NewGuid(), false);
        Messages.SaveNotice(reply, now, Guid.NewGuid(), true);
        File.WriteAllText(Path.Combine(Messages.History, "broken.json"), "[");
        before = Snapshot();
        var damaged = TodayBrief.Read(now);
        Check(damaged.Normal == 3 && damaged.Incomplete && before.SequenceEqual(Snapshot()),
            "count generated receipts once, never compact or quarantine files");
    }
}
