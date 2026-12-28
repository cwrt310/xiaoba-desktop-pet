using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using XiaobaDesktop;

internal static class ChatChecks
{
    private const string Phone = "Microsoft.YourPhone_8wekyb3d8bbwe!App";

    private static void Check(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException("Chat notifications: " + label);
    }

    private static ChatToast Toast(string source, uint id, int seconds = 0)
    {
        return new ChatToast { Source = source, Id = id,
            CreatedUtc = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(seconds) };
    }

    private static void CheckSources()
    {
        foreach (string name in new[] { "QQ", "微信", "WeChat", "Weixin" })
        {
            string source = name == "QQ" ? "QQ" : "微信";
            Check(WindowsToasts.Identify("", name, null) == source, "desktop " + name);
            Check(WindowsToasts.Identify(Phone, "手机连接", name) == source, "phone " + name);
        }
        Check(WindowsToasts.Identify("Tencent.QQ", "", null) == "QQ" &&
              WindowsToasts.Identify("Tencent.WeChat", "", null) == "微信" &&
              WindowsToasts.Identify("Tencent.Weixin", "", null) == "微信", "desktop app IDs");
        foreach (string name in new[] { "企业微信", "QQ音乐", "WeChat Work", "PRIVATE: QQ", "微信\nPRIVATE", "" })
        {
            Check(String.IsNullOrEmpty(WindowsToasts.Identify("", name, null)), "ignore desktop " + name);
            Check(String.IsNullOrEmpty(WindowsToasts.Identify(Phone, "手机连接", name)), "ignore phone " + name);
        }
        Check(String.IsNullOrEmpty(WindowsToasts.Identify(Phone, "QQ", null)) &&
              String.IsNullOrEmpty(WindowsToasts.Identify("Other", "手机连接", "微信")) &&
              String.IsNullOrEmpty(WindowsToasts.Identify("Tencent.QQMusic", "Music", null)) &&
              String.IsNullOrEmpty(WindowsToasts.Identify("Other", "Mail", "QQ")),
              "a display name or message mentioning QQ cannot impersonate Phone Link");
    }

    internal static void Run()
    {
        CheckSources();
        var tracker = new ChatTracker();
        var cache = new Dictionary<string, HistoryEntry>();
        var oldQQ = Toast("QQ", 1);
        var oldWeChat = Toast("微信", 2);
        var baseline = new[] { oldQQ, oldWeChat };
        var noise = new[] { oldQQ, oldWeChat, Toast("QQ音乐", 3), Toast("企业微信", 4),
                            Toast("qq", 5), Toast("WeChat", 6), Toast("PRIVATE", 7) };
        Notice bubble;
        Check(!tracker.Accept(new[] { oldQQ }, true, false, false), "skip existing QQ toasts");
        Check(!tracker.Accept(noise, true, false, false), "ignore disabled and unrelated sources");
        Check(!tracker.Accept(noise, true, true, false) && Messages.LoadHistory(cache).Count == 0 &&
              Messages.Next(out bubble) == null, "enabling WeChat seeds its own baseline");

        var first = Toast("QQ", UInt32.MaxValue, 1);
        var batch = new[] { oldQQ, oldWeChat, first, first, Toast("QQ", 8, 1), Toast("PRIVATE", 9) };
        Check(tracker.Accept(batch, true, true, false), "deliver new QQ batch");
        var initial = Messages.LoadHistory(cache).Single();
        string path = Messages.Next(out bubble);
        Check(path != null && Path.GetFileNameWithoutExtension(path) == initial.Id && initial.Unread &&
              bubble.source == "QQ" && bubble.state == "review", "one unread QQ bubble for the whole batch");
        string json = File.ReadAllText(path);
        Check(!json.Contains("PRIVATE") && !json.Contains("4294967295") &&
              bubble.url == null && bubble.threadId == null, "no unrelated content, Windows ID or deep link");
        Check(!tracker.Accept(batch.Reverse(), true, true, false) &&
              Messages.LoadHistory(cache).Single().Id == initial.Id, "reordering does not replay a batch");
        Messages.Archive(path);
        Check(Messages.MarkAsRead(initial.Id) && !tracker.Accept(batch, true, true, false) &&
              !Messages.HasUnread(), "reading locally survives unchanged Windows snapshots");

        var updated = Toast("QQ", first.Id, 2);
        var wechat = Toast(WindowsToasts.Identify(Phone, "手机连接", "WeChat"), first.Id, 2);
        var both = new[] { oldQQ, oldWeChat, updated, wechat };
        Check(tracker.Accept(both, true, true, true), "updated QQ ID and matching phone ID are independent");
        var muted = Messages.LoadHistory(cache);
        Check(muted.Count == 2 && !Messages.Published(initial.Id) &&
              muted.All(e => e.Unread && e.State == "review" && File.Exists(Path.Combine(Messages.History, e.Id + ".json"))) &&
              muted.Single(e => e.Source == "QQ").Title == initial.Title &&
              muted.Single(e => e.Source == "QQ").Body == initial.Body &&
              muted.Any(e => e.Source == "微信"), "replace read marker and retain only generic per-app reminders");
        Check(!tracker.Accept(both, true, true, false) && Messages.Next(out bubble) == null,
              "leaving quiet mode does not replay silent deliveries");

        // An ordinary sender can use the exact same source, title and text as the adapter.
        Check(Messages.Send(initial.Notice), "send manual copy");
        string manual = Messages.Next(out bubble);
        string manualId = Path.GetFileNameWithoutExtension(manual);
        Messages.Archive(manual);
        var latest = Toast("QQ", 10, 3);
        var current = new[] { oldQQ, oldWeChat, updated, latest, wechat };
        Check(tracker.Accept(current, true, true, false), "replace silent marker with a fresh bubble");
        string markerId = Path.GetFileNameWithoutExtension(Messages.Next(out bubble));
        var entries = Messages.LoadHistory(cache);
        Check(entries.Count == 3 && entries.All(e => e.Unread) &&
              entries.Any(e => e.Id == manualId) && entries.Any(e => e.Id == markerId && e.Source == "QQ"),
              "rotation preserves identical manually sent mail");
        Check(!tracker.Accept(both, true, true, false) && !tracker.Accept(both, true, true, false) &&
              Messages.LoadHistory(cache).Single(e => e.Id == markerId).Unread,
              "keep the reminder while one of the new QQ notifications is still present");

        var onlyWeChat = new[] { oldQQ, oldWeChat, wechat };
        Check(!tracker.Accept(onlyWeChat, true, true, false) && !tracker.Accept(current, true, true, false) &&
              !tracker.Accept(onlyWeChat, true, true, false) && Messages.LoadHistory(cache).All(e => e.Unread),
              "one missing poll is tolerated and reappearance resets the counter");
        Check(tracker.Accept(onlyWeChat, true, true, false) && Messages.Next(out bubble) == null,
              "two consecutive absences retire QQ even while its startup toast remains");
        entries = Messages.LoadHistory(cache);
        Check(entries.Count == 3 && entries.Single(e => !e.Unread).Id == markerId &&
              entries.Single(e => e.Id == manualId).Unread && entries.Single(e => e.Source == "微信").Unread,
              "only the adapter's QQ marker was read");
        Check(!tracker.Accept(baseline, true, true, false) && tracker.Accept(baseline, true, true, false) &&
              !tracker.Accept(baseline, true, true, false) &&
              Messages.LoadHistory(cache).Single(e => e.Unread).Id == manualId,
              "silent WeChat marker retires once without touching other mail");
        Check(!tracker.Accept(current, true, true, false) && Messages.Next(out bubble) == null,
              "a stale Windows snapshot cannot resurrect retired reminders");
    }
}
