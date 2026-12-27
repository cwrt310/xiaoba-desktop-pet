using System;
using XiaobaDesktop;

internal static class QueryChecks
{
    private static readonly DateTime Monday = new DateTime(2024, 1, 1, 12, 0, 0, DateTimeKind.Local);

    private static HistoryEntry Item(DateTime local, string state = "failed", bool unread = true,
        string source = "Codex", string title = "构建", string body = "Alpha Beta")
    {
        return new HistoryEntry {
            ReceivedUtc = local.ToUniversalTime(), Unread = unread,
            Notice = new Notice { source = source, title = title, text = body, state = state }
        };
    }

    private static void Check(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException("Message query: " + label);
    }

    internal static void Run()
    {
        var midnight = Monday.Date;
        var today = Item(midnight);
        var yesterday = Item(midnight.AddTicks(-1));
        var failed = MessageQuery.Parse("今天失败的", Monday);
        Check(failed.Matches(today) && !failed.Matches(yesterday) && !failed.Matches(Item(Monday, "review")),
            "local midnight and failure state");
        var unread = MessageQuery.Parse("昨天未读的 构建", Monday);
        Check(unread.UnreadOnly && unread.Matches(yesterday) && !unread.Matches(today)
            && !unread.Matches(Item(Monday.AddDays(-1), unread: false))
            && !unread.Matches(Item(Monday.AddDays(-1), title: "其他")), "yesterday across year boundary");
        var recent = MessageQuery.Parse("最近7天", Monday);
        Check(recent.Matches(today) && recent.Matches(Item(midnight.AddDays(-6)))
            && !recent.Matches(Item(midnight.AddDays(-6).AddTicks(-1)))
            && !recent.Matches(Item(midnight.AddDays(1))), "seven local calendar days");
        var week = MessageQuery.Parse("本周", Monday);
        var sunday = MessageQuery.Parse("本周", Monday.AddDays(6));
        Check(week.Matches(today) && !week.Matches(yesterday) && sunday.Matches(today)
            && !sunday.Matches(yesterday), "week starts on Monday");

        var from = MessageQuery.Parse("来自 Codex 的未读消息", Monday);
        Check(from.UnreadOnly && from.Description.Contains("Codex") && from.Description.Contains("未读")
            && from.Matches(Item(Monday, source: "CODEX")) && !from.Matches(Item(Monday, unread: false))
            && !from.Matches(Item(Monday, source: "Codex Bot", title: "Codex")), "exact source and unread");
        Check(MessageQuery.Parse("来自\"Build Bot\"的失败消息", Monday).Matches(Item(Monday, source: "Build Bot")),
            "quoted source");
        Check(MessageQuery.Parse("今天 构建 失败", Monday).Matches(today)
            && !MessageQuery.Parse("今天 构建 失败", Monday).Matches(Item(Monday, title: "其他")),
            "structured and free-text conditions intersect");
        Check(MessageQuery.Parse("已读 已完成", Monday).Matches(Item(Monday, "review", false))
            && !MessageQuery.Parse("已读 未读", Monday).Matches(today), "combine states with AND");

        var terms = MessageQuery.Parse("codex 构建 bETA", Monday);
        Check(terms.Description == "" && terms.Matches(today) && !terms.Matches(Item(Monday, body: "Alpha")),
            "plain terms across fields");
        var literal = MessageQuery.Parse("昨天的报告 \"未读\" “Alpha Beta”", Monday);
        Check(literal.Description == "" && !literal.UnreadOnly &&
            literal.Matches(Item(Monday, unread: false, title: "昨天的报告 未读")) &&
            !literal.Matches(Item(Monday, title: "昨天的报告 未读", body: "Alpha or Beta")),
            "ordinary title and literal phrases");
        Check(MessageQuery.Parse("  ", Monday).Matches(today) &&
            !MessageQuery.Parse("消息", Monday).Matches(today), "empty query and literal message noun");
    }
}
