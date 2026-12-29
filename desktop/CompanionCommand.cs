using System;
using System.Text.RegularExpressions;

namespace XiaobaDesktop
{
    // Only parse complete commands. The caller decides whether to change any state.
    internal sealed class CompanionCommand
    {
        internal string Kind { get; private set; }
        internal string Target { get; private set; }
        internal string Text { get; private set; }
        internal int Minutes { get; private set; }
        internal DateTime DueUtc { get; private set; }
        internal string Error { get; private set; }

        private const int Week = 7 * 24 * 60;
        private const string Digit = "[一二三四五六七八九]";
        private const string Number = @"(?:[0-9０-９]{1,5}|[一二三四五六七八九两]百(?:零" +
            Digit + "|" + Digit + "十" + Digit + "?)?|" + Digit + "?十" + Digit + "?|[零一二三四五六七八九两])";
        private const string Duration = @"(?:(?<half>半)\s*(?:个\s*)?小时|(?<count>" + Number +
            @")\s*(?<unit>分钟|(?:个\s*)?小时|天))";
        private static readonly Regex Timer = new Regex(
            @"\A(?:陪我|开始)?(?<action>专注|休息)\s*" + Duration + @"(?:(?:\s+|[：:，,])(?<text>.*))?\z");
        private static readonly Regex Content = new Regex(
            @"\A(?<action>记住|记下|记一下|待办|搜索|搜一搜|搜)(?:\s+|[：:])(?<text>.*)\z");
        private const string ClockDigits = @"(?:[0-9０-９]{2}|零[零一二三四五六七八九]|" + Digit + "?十" + Digit + "?)";
        private const string ClockNumber = "(?:" + ClockDigits + "|[0-9０-９零一二三四五六七八九两])";
        // Without 分, accept 十五 or 05 but require a separator before a body such as 一起出门.
        private const string ClockTail = @"(?:钟|整|(?<halfHour>半)|(?<quarter>[一二三123１２３])刻钟?|" +
            @"(?<minute>" + ClockNumber + @")\s*分|(?<minute>" + ClockDigits + "))";
        // Do not let a malformed suffix fall through to the reminder text as an on-the-hour alarm.
        private const string Clock = @"(?<day>今天|明天|后天)?\s*(?<period>凌晨|早上|上午|中午|下午|晚上)?\s*" +
            @"(?<hour>" + ClockNumber + @")\s*(?>[：:]\s*(?<minute>[0-9０-９]{2})|[点时](?:\s*" + ClockTail + @")?)" +
            @"(?!\s*(?:[0-9０-９零〇一二三四五六七八九十百两半刻钟分秒]|小时|左右|[差过点时：:]\s*" + ClockNumber + "))";
        private const string When = "(?:" + Duration + @"\s*(?:以|之)?后|" + Clock + ")";
        private static readonly Regex Reminder = new Regex(
            @"\A(?:提醒我?\s*" + When + "|" + When + @"\s*[,，]?\s*提醒我?)\s*[:：,，]?\s*(?<text>.*)\z");

        private CompanionCommand(string kind, string text = "", int minutes = 0, string error = "", string target = "")
        {
            Kind = kind;
            Target = target;
            Text = text;
            Minutes = minutes;
            Error = error;
        }

        private static CompanionCommand Invalid(string message)
        {
            return new CompanionCommand("invalid", error: message);
        }

        internal static CompanionCommand Parse(string input, DateTime localNow)
        {
            if (String.IsNullOrWhiteSpace(input)) return Invalid("请输入指令，输入「帮助」可查看例子。");
            if (input.Length > 256) return Invalid("指令最多 256 个字符。");
            for (int i = 0; i < input.Length; i++)
            {
                if (Char.IsSurrogatePair(input, i)) { i++; continue; }
                if (Char.IsControl(input[i]) || Char.IsSurrogate(input[i]) || input[i] == '\u2028' || input[i] == '\u2029')
                    return Invalid("请一次输入一行完整的指令。");
            }

            string command = input.Trim();
            if (command.StartsWith("请", StringComparison.Ordinal)) command = command.Substring(1).TrimStart();
            if (command.StartsWith("帮我", StringComparison.Ordinal)) command = command.Substring(2).TrimStart();
            string phrase = command.TrimEnd('。', '！', '!', '？', '?').TrimEnd();
            string target = phrase.EndsWith("专注", StringComparison.Ordinal) ? "focus" :
                phrase.EndsWith("休息", StringComparison.Ordinal) ? "break" : "";
            switch (phrase)
            {
                case "一起玩": case "鱼群派对": case "消除":
                    return new CompanionCommand("party");
                case "小屋": case "回家": case "我的小屋":
                    return new CompanionCommand("room");
                case "水族箱": case "看鱼":
                    return new CompanionCommand("garden");
                case "一起钓鱼": case "陪我钓鱼": case "星湖夜钓":
                    return new CompanionCommand("lake");
                case "我的记忆": case "长期记忆": case "环境感知": case "感知与记忆": case "你记得什么":
                    return new CompanionCommand("mind");
                case "环境状态": case "为什么不提醒": case "为什么没提醒":
                    return new CompanionCommand("context");
                case "接下来做什么": case "接下来做什么好": case "我接下来做什么": case "下一步": case "现在做什么":
                    return new CompanionCommand("next");
                case "暂停": case "暂停专注": case "暂停休息": case "暂停计时":
                    return new CompanionCommand("pause", target: target);
                case "继续": case "继续专注": case "继续休息": case "继续计时": case "恢复计时":
                case "恢复专注": case "恢复休息":
                    return new CompanionCommand("resume", target: target);
                case "结束专注": case "结束休息": case "结束计时": case "取消专注": case "取消休息":
                case "取消计时": case "停止计时": case "停止专注": case "停止休息":
                    return new CompanionCommand("cancel", target: target);
                case "我错过了什么": case "有什么新消息": case "消息摘要": case "未读摘要": case "简报":
                    return new CompanionCommand("brief");
                case "帮助": case "你会什么": case "你能做什么": case "help":
                    return new CompanionCommand("help");
            }

            // Keep note and search text literal, even when it contains another command.
            Match memory = Regex.Match(command, @"\A(?<kind>长期记住|长期记忆|回忆|查记忆)(?:\s+|[：:])(?<body>.*)\z");
            if (memory.Success)
            {
                string body = memory.Groups["body"].Value.Trim();
                if (body.Length < 1 || body.Length > 120) return Invalid("请写 1 到 120 个字符。");
                return new CompanionCommand(memory.Groups["kind"].Value.StartsWith("长期", StringComparison.Ordinal)
                    ? "remember" : "recall", body);
            }
            if (command.StartsWith("长期记住", StringComparison.Ordinal)) return Invalid("可以输入「长期记住 默认专注40分钟」。");
            Match match = Content.Match(command);
            if (match.Success)
            {
                bool search = match.Groups["action"].Value.StartsWith("搜", StringComparison.Ordinal);
                string text = match.Groups["text"].Value.Trim();
                if (text.Length == 0) return Invalid(search ? "请输入搜索条件。" : "请输入待办内容。");
                if (!search && text.Length > 80) return Invalid("待办最多 80 个字符。");
                return new CompanionCommand(search ? "search" : "note", text);
            }

            match = Timer.Match(command);
            if (match.Success)
            {
                int minutes = DurationMinutes(match);
                if (minutes < 1 || minutes > 120) return Invalid("专注或休息时间请设为 1 到 120 分钟。");
                string title = match.Groups["text"].Value.Trim();
                if (title.Length > 80) return Invalid("计时标题最多 80 个字符。");
                return new CompanionCommand(match.Groups["action"].Value == "专注" ? "focus" : "break", title, minutes);
            }

            match = Reminder.Match(command);
            if (match.Success) return ParseReminder(match, localNow);
            if (command.Contains("提醒")) return Invalid("请写清时间和内容，例如「10分钟后提醒我喝水」或「提醒我明天9点，一起出门」。");
            if (Regex.IsMatch(command, @"\A(?:陪我|开始)?(?:专注|休息)"))
                return Invalid("请写明时长，例如「专注25分钟 写报告」或「休息5分钟」。");
            if (Regex.IsMatch(command, @"\A(?:记住|记下|记一下|待办|搜)"))
                return Invalid("请用空格分开指令和内容，例如「待办 修复构建」或「搜 昨天未读的」。");
            return new CompanionCommand("unknown", error: "没认出这条指令，输入「帮助」可查看例子。");
        }

        // Only called on numeric tokens matched by Number or Clock. Preserve the original text elsewhere.
        private static int ReadNumber(string token)
        {
            int value = 0, digit = 0;
            foreach (char c in token)
            {
                if (c >= '0' && c <= '9') value = value * 10 + (c - '0');
                else if (c >= '０' && c <= '９') value = value * 10 + (c - '０');
                else if (c == '十' || c == '百')
                {
                    value += Math.Max(1, digit) * (c == '十' ? 10 : 100);
                    digit = 0;
                }
                else digit = c == '两' ? 2 : "零一二三四五六七八九".IndexOf(c);
            }
            return value + digit;
        }

        private static int DurationMinutes(Match match)
        {
            if (match.Groups["half"].Success) return 30;
            string unit = match.Groups["unit"].Value;
            return ReadNumber(match.Groups["count"].Value) * (unit == "天" ? 1440 : unit == "分钟" ? 1 : 60);
        }

        private static int ClockHour(int hour, string period)
        {
            switch (period)
            {
                case "凌晨": return hour <= 6 ? hour : -1;
                case "上午": case "早上": return hour >= 1 && hour < 12 ? hour : -1;
                case "中午": return hour == 11 || hour == 12 ? hour : hour == 1 ? 13 : -1;
                case "下午": case "晚上": return hour >= 1 && hour < 12 ? hour + 12 : -1;
                default: return hour <= 23 ? hour : -1;
            }
        }

        private static CompanionCommand ParseReminder(Match match, DateTime localNow)
        {
            string text = match.Groups["text"].Value.Trim();
            if (text.Length == 0 || text.Length > 80) return Invalid("请写下 1 到 80 个字符的提醒内容。");
            const string range = "提醒时间请设在 1 分钟到 7 天之后。";
            DateTime nowUtc = localNow.ToUniversalTime();
            DateTime due;
            int minutes;
            try
            {
                if (!match.Groups["hour"].Success)
                {
                    // Relative delays measure elapsed time, even across a daylight saving transition.
                    minutes = DurationMinutes(match);
                    if (minutes < 1 || minutes > Week) return Invalid(range);
                    due = nowUtc.AddMinutes(minutes);
                }
                else
                {
                    int hour = ClockHour(ReadNumber(match.Groups["hour"].Value), match.Groups["period"].Value);
                    int minute = match.Groups["halfHour"].Success ? 30 :
                        match.Groups["quarter"].Success ? 15 * ReadNumber(match.Groups["quarter"].Value) :
                        ReadNumber(match.Groups["minute"].Value);
                    if (hour < 0 || minute > 59) return Invalid("请检查时刻，可用 24 小时制，例如「明天14:30提醒我开会」。");
                    string day = match.Groups["day"].Value;
                    int offset = day == "后天" ? 2 : day == "明天" ? 1 : 0;
                    DateTime today = localNow.Kind == DateTimeKind.Utc ? localNow.ToLocalTime().Date : localNow.Date;
                    DateTime wall = DateTime.SpecifyKind(today, DateTimeKind.Unspecified)
                        .AddDays(offset).AddHours(hour).AddMinutes(minute);
                    if (TimeZoneInfo.Local.IsInvalidTime(wall) || TimeZoneInfo.Local.IsAmbiguousTime(wall))
                        return Invalid("本机时区在这个时刻有跳时或重叠，请换一个时间。");
                    due = wall.ToUniversalTime();
                    TimeSpan delay = due - nowUtc;
                    if (delay.TotalMinutes < 1 || delay.TotalMinutes > Week)
                        return Invalid("请指定至少 1 分钟后的时间。要约在明天，可以写「明天早上9点提醒我开会」。");
                    minutes = (int)Math.Ceiling(delay.TotalMinutes);
                }
            }
            catch (ArgumentOutOfRangeException) { return Invalid(range); }
            return new CompanionCommand("remind", text, minutes) { DueUtc = due };
        }
    }
}
