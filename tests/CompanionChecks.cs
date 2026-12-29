using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using XiaobaDesktop;

internal static class CompanionChecks
{
    private static readonly string ListFile = Path.Combine(Profile.Home, "companion.json");
    private static readonly string ClockFile = Path.Combine(Profile.Home, "focus.json");

    private static void Check(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException("Companion: " + label);
    }

    private static CompanionCommand Command(string text, DateTime utc)
    {
        return CompanionCommand.Parse(text, utc.ToLocalTime());
    }

    private static Notice Message(string title, string state = "review")
    {
        return new Notice { source = "Test", title = title, text = "", state = state };
    }

    private static List<HistoryEntry> History()
    {
        return Messages.LoadHistory(new Dictionary<string, HistoryEntry>());
    }

    private static bool InInbox(HistoryEntry entry)
    {
        return File.Exists(Path.Combine(Messages.Inbox, entry.Id + ".json"));
    }

    // Deny replacement after the notice was published, without delays or a second process.
    private static void BlockSave(string path, Action action)
    {
        using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            try { action(); }
            catch (IOException) { return; }
            catch (UnauthorizedAccessException) { return; }
        }
        throw new InvalidOperationException("Expected a locked file to prevent replacement.");
    }

    internal static void Run()
    {
        Check(Profile.Home == Environment.GetEnvironmentVariable("XIAOBA_TEST_PROFILE") &&
            !File.Exists(ListFile) && !File.Exists(ClockFile) && !Directory.Exists(Messages.Inbox),
            "requires a separate empty test profile");
        var start = new DateTime(2024, 1, 10, 8, 30, 0, DateTimeKind.Utc);
        CheckSummary(start);
        CheckReminders(start.AddHours(1));
        CheckDelayedWake(start.AddHours(2));
        CheckInterruptedWake(start.AddHours(3));
        CheckMute();
        CheckLongTasks(start.AddDays(1));
        CheckTaskFocus(start.AddDays(2));
        CheckLongFocus(start.AddDays(3));
        CheckDamagedList(start);
    }

    private static void CheckSummary(DateTime start)
    {
        var c = new Companion();
        Check(c.Control(Command("专注1分钟 private", start), start) == null && c.Muted &&
            c.Control(Command("休息5分钟", start), start) != null, "active focus cannot be replaced");
        var due = start.AddMinutes(1);
        Check(c.Control(Command("取消休息", start), start) != null && c.Clock.Active,
            "do not cancel the other kind of timer");
        Messages.SaveNotice(Message("old"), start.AddTicks(-1), Guid.NewGuid(), true);
        Messages.SaveNotice(Message("at start"), start, Guid.NewGuid(), true);
        Messages.SaveNotice(Message("failed", "failed"), start.AddSeconds(2), Guid.NewGuid(), true);
        Messages.SaveNotice(Message("read", "failed"), start.AddSeconds(3), Guid.NewGuid(), true);
        Messages.SaveNotice(Message("waiting", "waiting"), due.AddTicks(-1), Guid.NewGuid(), true);
        Messages.SaveNotice(Message("at deadline"), due, Guid.NewGuid(), true);
        Messages.SaveNotice(Message("late"), due.AddTicks(1), Guid.NewGuid(), true);
        Messages.MarkAsRead(History().Single(i => i.Title == "read").Id);
        var brief = Messages.Brief(start, due);
        using (File.Open(Path.Combine(Messages.History, brief.First.Id + ".json"), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            var partial = Messages.Brief(start, due);
            Check(partial.Incomplete && partial.Unread == 2 && partial.Summary().Contains("暂时"), "never claim a locked message is absent");
        }
        Check(brief.Unread == 3 && brief.Failed == 1 && brief.Waiting == 1 &&
            brief.Attention == 2 && brief.First.Title == "failed", "unread only in [start, deadline), failures first");
        Check(!c.FinishAsync(due.AddTicks(-1)).GetAwaiter().GetResult(), "do not publish early");
        var wake = due.AddMinutes(5);
        BlockSave(ClockFile, () => c.FinishAsync(wake).GetAwaiter().GetResult());
        Check(!c.SilentAt(wake) && c.Control(Command("结束专注", wake), wake) != null && c.Clock.Active,
            "expired timer cannot mute or discard pending completion");
        Check(!c.Finishing && c.Clock.Active && c.Clock.TotalRounds == 0, "retry after clock save failure");
        var summary = History().Single(InInbox);
        Check(summary.ReceivedUtc == due && summary.Body.Contains(brief.Summary()) &&
            !summary.Title.Contains("private") && !summary.Body.Contains("private"), "dated summary omits private label");
        Messages.MarkAsRead(summary.Id);
        c = new Companion();
        Check(c.FinishAsync(wake).GetAwaiter().GetResult() && !c.FinishAsync(wake).GetAwaiter().GetResult() &&
            c.Clock.TotalRounds == 1 && !History().Any(InInbox) && History().Count == 8,
            "recover once after reading the published summary");
    }

    private static void CheckReminders(DateTime start)
    {
        var c = new Companion();
        var note = Command("待办 整理笔记", start);
        var alarm = Command("1分钟后提醒我喝水", start);
        Check(c.Add(note) == null && c.Add(note) != null && c.Add(alarm) == null && c.Add(alarm) != null,
            "reject duplicate tasks and reminders");
        Check(c.Add(Command("1分钟后提醒我已取消", start)) == null, "add removable reminder");
        c.Remove(c.Items.Single(i => i.Text == "已取消").Id);
        c = new Companion();
        Check(c.Items.Count() == 2 && !c.Deliver(alarm.DueUtc.AddTicks(-1)), "restore timers without early delivery");
        BlockSave(ListFile, () => c.Deliver(alarm.DueUtc));
        Check(c.Items.Count() == 2, "list commit failure keeps the reminder");
        var entry = History().Single(i => i.Body == "喝水");
        Check(entry.ReceivedUtc == alarm.DueUtc && InInbox(entry) && entry.Notice.state == "waiting",
            "reminder stamped at its deadline");
        Messages.Archive(Path.Combine(Messages.Inbox, entry.Id + ".json"));
        c = new Companion();
        Check(c.Deliver(alarm.DueUtc.AddMinutes(1)) && !c.Deliver(alarm.DueUtc.AddMinutes(2)) &&
            !History().Any(InInbox) && History().Count(i => i.Body == "喝水") == 1 &&
            !History().Any(i => i.Body == "已取消"), "restart does not repeat archived or removed reminders");
        c = new Companion();
        Check(c.Items.Single().Text == "整理笔记", "untimed task survives alarm delivery");
        c.Remove(c.Items.Single().Id);
        Check(!new Companion().Items.Any(), "removed task stays removed");
    }

    private static void CheckDelayedWake(DateTime start)
    {
        var c = new Companion();
        Check(c.Control(Command("专注2分钟", start), start) == null &&
            c.Add(Command("1分钟后提醒我伸展", start)) == null &&
            c.Add(Command("2分钟后提醒我看远处", start)) == null &&
            c.Add(Command("3分钟后提醒我站起来", start)) == null, "set reminders around a focus deadline");
        c = new Companion();
        var wake = start.AddMinutes(4);
        Check(c.Deliver(wake), "restore overdue reminders before finishing focus");
        var entries = History();
        var early = entries.Single(i => i.Body == "伸展");
        Check(early.Unread && !InInbox(early) && InInbox(entries.Single(i => i.Body == "看远处")) &&
            InInbox(entries.Single(i => i.Body == "站起来")),
            "mute only the reminder due during focus");
        var deadline = start.AddMinutes(2);
        Check(c.FinishAsync(wake).GetAwaiter().GetResult() && Messages.Brief(start, deadline).Unread == 1 &&
            History().Count(i => i.ReceivedUtc == deadline && InInbox(i)) == 2,
            "late summary excludes itself and post-focus reminders");
    }

    private static void CheckInterruptedWake(DateTime start)
    {
        var c = new Companion();
        c.Control(Command("专注2分钟", start), start);
        c.Add(Command("1分钟后提醒我收文件", start));
        var alarm = c.Items.Single(i => i.Timed);
        var wake = start.AddMinutes(4);
        using (File.Open(ListFile, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            c = new Companion();
            Check(c.Unavailable && !c.FinishAsync(wake).GetAwaiter().GetResult() && !c.SilentAt(wake),
                "temporarily unreadable list delays report but not normal delivery");
        }
        Check(c.RestoreList() && !c.Unavailable && c.Items.Single().Id == alarm.Id, "restore pending alarms after unlock");
        string temp = Path.Combine(Messages.History, Messages.NoticeKey(alarm.DueTicks, Guid.Parse(alarm.Id)) + ".tmp");
        using (File.Open(temp, FileMode.Create, FileAccess.ReadWrite, FileShare.None))
        {
            bool blocked = false;
            try { c.Deliver(wake); }
            catch (IOException) { blocked = true; }
            Check(blocked && !c.SilentAt(wake) && !c.FinishAsync(wake).GetAwaiter().GetResult(),
                "failed alarm delivery preserves focus boundaries but no longer mutes new mail");
        }
        BlockSave(ListFile, () => c.Deliver(wake));
        Check(c.FinishAsync(wake).GetAwaiter().GetResult(), "list cleanup cannot block a published alarm");
        c = new Companion();
        Check(c.Deliver(wake) && !InInbox(History().Single(i => i.Body == "收文件")) &&
            History().Single(i => i.ReceivedUtc == start.AddMinutes(2)).Body.Contains("1 条待处理"), "recover silent reminder once");
    }

    private static void CheckMute()
    {
        // Messages.Send evaluates the system clock. Use its current time only to anchor the synthetic session.
        var start = DateTime.UtcNow;
        var c = new Companion();
        Check(c.Control(Command("专注25分钟", start), start) == null &&
            !Messages.Send(Message("focused")), "external notifications respect persisted focus");
        Check(c.Control(Command("暂停", start), start) == null && !c.Muted &&
            Messages.Send(Message("paused")), "pause lets external notifications through");
        c = new Companion();
        Check(c.Clock.Paused && !c.FinishAsync(start.AddHours(1)).GetAwaiter().GetResult(),
            "paused timer remains paused after relaunch");
        Messages.SetQuiet(DateTime.MaxValue);
        try
        {
            Check(!Messages.Send(Message("quiet")), "do not disturb still applies during pause");
            var resume = start.AddHours(1);
            Check(c.Control(Command("继续", resume), resume) == null && c.Muted &&
                c.FinishAsync(resume.AddMinutes(25)).GetAwaiter().GetResult(), "complete during do not disturb");
            var summary = History().Single(i => i.ReceivedUtc == resume.AddMinutes(25));
            Check(summary.Unread && !InInbox(summary), "quiet completion remains unread without a popup");
        }
        finally { Messages.SetQuiet(DateTime.MinValue); }
        Check(Messages.Send(Message("normal")) && !new Companion().Muted, "notification delivery resumes");
    }

    private static void CheckLongTasks(DateTime start)
    {
        string old = Guid.NewGuid().ToString("N");
        File.WriteAllText(ListFile, "[{\"Id\":\"" + old + "\",\"Text\":\"legacy\",\"DueTicks\":0}]");
        var c = new Companion();
        c.Add(Command("待办 过夜", start), start);
        c.Add(Command("待办 跨天", start), start);
        c.Add(Command("待办 时钟回拨", start), start);
        c.Add(Command("1分钟后提醒我喝水", start), start);
        var next = start.AddDays(1);
        c = new Companion();
        Check(!c.Remove(old, next.AddYears(1)) && !c.Remove(c.Items.Single(i => i.Timed).Id, next) &&
            !c.Remove(c.Items.Single(i => i.Text == "过夜").Id, next.AddTicks(-1)) &&
            !c.Remove(c.Items.Single(i => i.Text == "时钟回拨").Id, start.AddDays(-1)),
            "no guessed legacy age, cancelled reminder, partial day or backwards clock milestone");
        string id = c.Items.Single().Id;
        BlockSave(ListFile, () => c.Remove(id, next));
        Check(c.Items.Single().Id == id && new Companion().Items.Single().Id == id, "failed completion remains pending");
        Check(c.Remove(id, next) && !c.Remove(id, next) && !new Companion().Remove(id, next) &&
            File.ReadAllText(ListFile) == "[]", "one durable 24-hour milestone, no completed text or archive");
    }

    private static void CheckTaskFocus(DateTime start)
    {
        var c = new Companion();
        c.Add(Command("待办 private-task", start), start);
        var id = c.Items.Single().Id;
        c.Control(Command("专注25分钟 private-task", start), start);
        var due = start.AddMinutes(25);
        BlockSave(ClockFile, () => c.FinishAsync(due).GetAwaiter().GetResult());
        Check(c.Items.Single().FocusMinutes == 0 && !c.TakeLongFocus(due), "no credit before clock commit");
        c = new Companion();
        Check(c.FinishAsync(due).GetAwaiter().GetResult() && !c.FinishAsync(due).GetAwaiter().GetResult() &&
            c.Items.Single().FocusMinutes == 25 && History().Count(i => i.ReceivedUtc == due) == 1,
            "recover a published round once");
        c.Control(Command("专注50分钟 private-task", due), due);
        c.Control(Command("取消专注", due), due);
        c.Control(Command("休息50分钟 private-task", due), due);
        due = due.AddMinutes(50);
        Check(c.FinishAsync(due).GetAwaiter().GetResult() && !c.TakeLongFocus(due) &&
            c.Items.Single().FocusMinutes == 25, "no cancelled focus or break credit");

        c.Control(Command("专注25分钟 private-task", due), due);
        due = due.AddMinutes(25);
        using (File.Open(ListFile, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Check(c.FinishAsync(due).GetAwaiter().GetResult() && !c.Clock.Active && !c.TakeLongFocus(due) &&
                History().Count(i => i.ReceivedUtc == due) == 1, "locked optional progress cannot block a summary");
        }
        c.RestoreList();
        c = new Companion();
        Check(!c.FinishAsync(due).GetAwaiter().GetResult() && c.Remove(id, due) && !c.Remove(id, due) &&
            History().Count(i => i.ReceivedUtc == due) == 1 && File.ReadAllText(ListFile) == "[]" &&
            !File.ReadAllText(ClockFile).Contains("private-task") &&
            !History().Any(i => (i.Title + i.Body).Contains("private-task")),
            "two completed rounds survive retry and restart without retaining the label");

        c.Add(Command("待办 同名", due), due);
        c.Control(Command("专注50分钟 同名", due), due);
        Check(!c.Remove(c.Items.Single().Id, due), "starting a long timer is insufficient");
        c.Add(Command("待办 同名", due), due.AddSeconds(1));
        c = new Companion();
        due = due.AddMinutes(50);
        Check(c.FinishAsync(due).GetAwaiter().GetResult() && !c.TakeLongFocus(due) &&
            !c.Remove(c.Items.Single().Id, due), "a replacement task cannot inherit an older timer");
        c.Add(Command("待办 当天", due), due);
        c.Control(Command("专注50分钟 当天", due), due);
        due = due.AddMinutes(50);
        Check(c.FinishAsync(due).GetAwaiter().GetResult() && !c.TakeLongFocus(due) &&
            c.Remove(c.Items.Single().Id, due), "celebrate a linked long round only at task completion");
    }

    private static void CheckLongFocus(DateTime start)
    {
        var c = new Companion();
        c.Control(Command("专注49分钟", start), start);
        var due = start.AddMinutes(49);
        Check(c.FinishAsync(due).GetAwaiter().GetResult() && !c.TakeLongFocus(due), "short standalone round");
        c.Control(Command("专注50分钟 独立主题", due), due);
        due = due.AddMinutes(50);
        BlockSave(ClockFile, () => c.FinishAsync(due).GetAwaiter().GetResult());
        Check(!c.TakeLongFocus(due), "no long signal on failed clock replacement");
        c = new Companion();
        Check(c.FinishAsync(due).GetAwaiter().GetResult() && c.TakeLongFocus(due) && !c.TakeLongFocus(due) &&
            !new Companion().TakeLongFocus(due) && History().Count(i => i.ReceivedUtc == due) == 1,
            "one fresh standalone long focus signal after recovery");
        c.Control(Command("专注60分钟", due), due);
        var wake = due.AddMinutes(62);
        Check(c.FinishAsync(wake).GetAwaiter().GetResult() && !c.TakeLongFocus(wake), "no overdue celebration");
    }

    private static void CheckDamagedList(DateTime start)
    {
        const string id = "{\"Id\":\"1a000000aaaa4444aaaa333333333333\",";
        const string row = id + "\"Text\":\"test\",\"DueTicks\":0}";
        foreach (var text in new[] { "[", "null", "[null]", "[" + row + "," + row + "]",
            "[" + id + "\"Text\":\"test\",\"DueTicks\":\"oops\"}]",
            "[" + id + "\"Text\":\"test\",\"DueTicks\":1.2}]",
            "[" + id + "\"Text\":\"test\",\"DueTicks\":0,\"CreatedUtcTicks\":-1}]",
            "[" + id + "\"Text\":\"test\",\"DueTicks\":0,\"FocusMinutes\":\"50\"}]",
            "[" + id + "\"Text\":{\"wrong\":1},\"DueTicks\":0}]", new string('x', 65537) })
        {
            File.WriteAllText(ListFile, text);
            var c = new Companion();
            Check(c.Unavailable && !c.Items.Any() && c.Add(Command("待办 不应写入", start)) != null &&
                File.ReadAllText(ListFile) == text, "invalid list survives loading and adding");
        }
    }
}
