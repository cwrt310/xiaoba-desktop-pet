using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace XiaobaDesktop
{
    internal sealed class MessageQuery
    {
        private const string Status = "未读|已读|失败|进行中|待处理|已完成";
        private static readonly Regex Parts = new Regex(
            @"来自\s*(?:""(?<from>[^""]{1,64})""|“(?<from>[^”]{1,64})”|(?<from>[^\s""“”]{1,64}?))\s*的" +
            @"(?<status>" + Status + @")?消息(?=\s|\z)|""(?<literal>[^""]*)""|“(?<literal>[^”]*)”|\S+");

        // Recognize whole words only. A title such as 昨天的报告 must remain searchable as written.
        private static readonly Regex Conditions = new Regex(
            @"\A(?:(?<date>今天|昨天|本周|最近7天)的?)?(?:(?<status>" + Status + @")的?){0,2}(?:消息)?\z");

        private readonly List<Predicate<HistoryEntry>> filters = new List<Predicate<HistoryEntry>>();
        private string[] terms;
        internal string Description { get; private set; }
        internal bool HasTerms { get { return terms.Length > 0 || Description.Length > 0; } }
        internal bool UnreadOnly { get; private set; }

        internal static MessageQuery Parse(string text, DateTime nowLocal)
        {
            var query = new MessageQuery();
            var labels = new List<string>();
            var words = new List<string>();
            foreach (Match part in Parts.Matches(text ?? ""))
            {
                if (part.Groups["literal"].Success)
                {
                    string phrase = part.Groups["literal"].Value;
                    if (phrase.Length > 0) words.Add(phrase);
                    continue;
                }
                string source = part.Groups["from"].Value;
                Match condition = source.Length > 0 ? part : Conditions.Match(part.Value);
                if (source.Length > 0)
                {
                    labels.Add("来自 " + source);
                    query.filters.Add(e => String.Equals(e.Source, source, StringComparison.OrdinalIgnoreCase));
                }
                string date = condition.Groups["date"].Value;
                if (date.Length > 0)
                {
                    labels.Add(date);
                    DateTime today = nowLocal.Date;
                    int first = date == "昨天" ? 1 : 0;
                    int last = date == "本周" ? ((int)today.DayOfWeek + 6) % 7 : date == "最近7天" ? 6 : first;
                    query.filters.Add(e => {
                        int age = (today - e.ReceivedUtc.ToLocalTime().Date).Days;
                        return age >= first && age <= last;
                    });
                }
                foreach (Capture capture in condition.Groups["status"].Captures)
                {
                    string status = capture.Value;
                    labels.Add(status);
                    if (status == "未读") query.UnreadOnly = true;
                    if (status == "未读" || status == "已读") query.filters.Add(e => e.Unread == (status == "未读"));
                    else query.filters.Add(e => e.Notice.Status == status);
                }
                if (source.Length == 0 && date.Length == 0 && !condition.Groups["status"].Success)
                    words.Add(part.Value);
            }
            query.terms = words.ToArray();
            query.Description = String.Join(" · ", labels);
            return query;
        }

        internal bool Matches(HistoryEntry entry)
        {
            foreach (var filter in filters) if (!filter(entry)) return false;
            return terms.Length == 0 || entry.Matches(terms);
        }
    }
}
