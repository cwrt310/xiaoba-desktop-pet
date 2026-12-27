using System;
using XiaobaDesktop;

internal static class CommandChecks
{
    private static readonly DateTime Now = new DateTime(2024, 12, 31, 12, 0, 15, DateTimeKind.Local);

    private static void Check(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException("Companion command: " + label);
    }

    private static void Expect(string input, string kind, string text = "", int minutes = 0, string target = "")
    {
        var result = CompanionCommand.Parse(input, Now);
        Check(result.Kind == kind && result.Target == target && result.Text == text && result.Minutes == minutes &&
            result.DueUtc == DateTime.MinValue && result.Error == "", input);
    }

    private static void Reminder(string input, string text, DateTime expectedUtc)
    {
        var result = CompanionCommand.Parse(input, Now);
        Check(result.Kind == "remind" && result.Target == "" && result.Text == text && result.Error == "" &&
            result.DueUtc.Kind == DateTimeKind.Utc && result.DueUtc == expectedUtc &&
            result.Minutes == (int)Math.Ceiling((expectedUtc - Now.ToUniversalTime()).TotalMinutes), input);
    }

    private static void Reject(string input, string kind = "invalid")
    {
        var result = CompanionCommand.Parse(input, Now);
        Check(result.Kind == kind && result.Target == "" && !String.IsNullOrWhiteSpace(result.Error) && result.Text == "" &&
            result.Minutes == 0 && result.DueUtc == DateTime.MinValue, "unexpected action for " + input);
    }

    internal static void Run()
    {
        Expect("陪我专注25分钟 写报告", "focus", "写报告", 25);
        Expect("专注 25 分钟", "focus", minutes: 25);
        Expect("  请帮我开始专注二十五分钟：整理资料  ", "focus", "整理资料", 25);
        Expect("专注一分钟", "focus", minutes: 1);
        Expect("专注一百零五分钟", "focus", minutes: 105);
        Expect("专注一百二十分钟", "focus", minutes: 120);
        Expect("专注两个小时", "focus", minutes: 120);
        Expect("休息5分钟", "break", minutes: 5);
        Expect("休息半小时", "break", minutes: 30);
        Expect("休息１０分钟", "break", minutes: 10);
        Expect("记住 明天交图", "note", "明天交图");
        Expect("待办 修复构建", "note", "修复构建");
        Expect("记下：10分钟后提醒我喝水", "note", "10分钟后提醒我喝水");
        Expect("搜 昨天未读的", "search", "昨天未读的");
        Expect("搜索 来自 Codex 的未读消息 “暂停”", "search", "来自 Codex 的未读消息 “暂停”");
        Expect("我错过了什么", "brief");
        Expect("有什么新消息？", "brief");
        Expect("暂停", "pause");
        Expect("继续", "resume");
        Expect("暂停计时", "pause");
        Expect("恢复计时", "resume");
        Expect("结束计时", "cancel");
        Expect("请暂停专注", "pause", target: "focus");
        Expect("暂停休息", "pause", target: "break");
        Expect("继续专注", "resume", target: "focus");
        Expect("继续休息", "resume", target: "break");
        Expect("恢复休息", "resume", target: "break");
        Expect("结束专注", "cancel", target: "focus");
        Expect("结束休息。", "cancel", target: "break");
        Expect("停止休息", "cancel", target: "break");
        Expect("取消专注", "cancel", target: "focus");
        Expect("记住 结束专注", "note", "结束专注");
        Expect("帮助", "help");

        DateTime utc = Now.ToUniversalTime();
        Reminder("10分钟后提醒我喝水", "喝水", utc.AddMinutes(10));
        Reminder("提醒我10分钟后喝水", "喝水", utc.AddMinutes(10));
        Reminder("一分钟后，提醒我：关灯", "关灯", utc.AddMinutes(1));
        Reminder("半个小时之后提醒我喝水", "喝水", utc.AddMinutes(30));
        Reminder("提醒我 两小时后 取快递", "取快递", utc.AddHours(2));
        Reminder("七天后提醒我检查", "检查", utc.AddDays(7));
        Reminder("10080分钟后提醒我检查", "检查", utc.AddDays(7));
        Reminder("明天早上9点提醒我开会", "开会", Now.Date.AddDays(1).AddHours(9).ToUniversalTime());
        Reminder("提醒我明天上午九点零五分开会", "开会", Now.Date.AddDays(1).AddHours(9).AddMinutes(5).ToUniversalTime());
        DateTime nine = Now.Date.AddDays(1).AddHours(9).ToUniversalTime();
        Reminder("提醒我明天下午三点一刻开会", "开会", Now.Date.AddDays(1).AddHours(15).AddMinutes(15).ToUniversalTime());
        Reminder("提醒我明天九点十五开会", "开会", nine.AddMinutes(15));
        Reminder("明天九点三刻提醒我开会", "开会", nine.AddMinutes(45));
        Reminder("提醒我明天九点 零五 看报告", "看报告", nine.AddMinutes(5));
        Reminder("提醒我明天九点零零分看报告", "看报告", nine);
        Reminder("提醒我明天九点五分看报告", "看报告", nine.AddMinutes(5));
        Reminder("提醒我明天9点５９看报告", "看报告", nine.AddMinutes(59));
        Reminder("明天九点十五分提醒我一起出门", "一起出门", nine.AddMinutes(15));
        Reminder("提醒我明天九点，一起出门", "一起出门", nine);
        Reminder("后天晚上九点半提醒我关灯", "关灯", Now.Date.AddDays(2).AddHours(21).AddMinutes(30).ToUniversalTime());
        Reminder("今天下午三点提醒我出门", "出门", Now.Date.AddHours(15).ToUniversalTime());
        Reminder("提醒我 １４：３０ 看报告", "看报告", Now.Date.AddHours(14).AddMinutes(30).ToUniversalTime());
        Reminder("明天00:00提醒我跨年", "跨年", Now.Date.AddDays(1).ToUniversalTime());

        string limit = new string('字', 78) + "\U0001F408";
        Expect("待办 " + limit, "note", limit);
        Reminder("一天后提醒我" + limit, limit, utc.AddDays(1));
        foreach (string input in new[] {
            null, "", " ", "暂停\n继续", "记住 a\0b", "记住 \uD800", "搜 " + new string('a', 255),
            "记住", "待办：", "搜", "记住 " + limit + "字", "1分钟后提醒我" + limit + "字",
            "专注", "休息", "专注0分钟", "专注121分钟", "休息三小时", "专注一百二分钟",
            "专注1.5分钟", "专注-1分钟", "专注25分钟后提醒我休息", "专注10分钟取消",
            "提醒我喝水", "10分钟后提醒我", "提醒我明天开会", "明天早上提醒我开会",
            "0分钟后提醒我喝水", "10081分钟后提醒我喝水", "八天后提醒我喝水",
            "99999999999天后提醒我喝水", "今天10:00提醒我开会", "12:01提醒我喝水",
            "明天24:00提醒我出门", "明天9:60提醒我喝水", "明天上午13点提醒我开会",
            "提醒我明天早上9点75分喝水", "提醒我14:300喝水", "提醒我明天9点",
            "提醒我明天九点一刻", "提醒我明天九点十五", "提醒我明天九点零开会",
            "提醒我明天九点四刻开会", "提醒我明天九点 十五刻开会", "提醒我明天九点六十分喝水",
            "提醒我明天九点差一刻开会", "提醒我明天九点过五分开会", "提醒我明天九点左右开会",
            "提醒我明天九点半小时后喝水", "提醒我明天九点三十秒开会", "提醒我明天九点十五分钟后开会",
            "提醒我明天九点一百开会", "提醒我明天九点十五五喝水", "提醒我明天9点120喝水",
            "提醒我明天9:5喝水", "提醒我明天9:30:15喝水", "提醒我明天9点：30喝水"
        }) Reject(input);
        foreach (string input in new[] { "在吗", "不要暂停", "继续昨天的计划", "打开 https://example.org", "运行脚本" })
            Reject(input, "unknown");
        var max = DateTime.SpecifyKind(DateTime.MaxValue, DateTimeKind.Utc);
        Check(CompanionCommand.Parse("一分钟后提醒我关灯", max).Kind == "invalid", "date overflow");
    }
}
