using System;
using System.Collections.Generic;
using System.IO;

namespace XiaobaDesktop
{
    // The panel only needs a label and a local message ID. Do not retain the notice body or link.
    internal sealed class TodayBriefItem
    {
        internal readonly string Id, Source, Title, State, Status;
        internal readonly DateTime ReceivedUtc;
        internal bool Failed { get { return State == "failed"; } }

        internal TodayBriefItem(HistoryEntry entry)
        {
            Id = entry.Id;
            Source = entry.Source.Replace('\r', ' ').Replace('\n', ' ');
            Title = entry.Title.Replace('\r', ' ').Replace('\n', ' ');
            State = entry.State;
            Status = entry.Notice.Status;
            ReceivedUtc = entry.ReceivedUtc;
        }

        internal static int Compare(TodayBriefItem a, TodayBriefItem b)
        {
            int order = b.Failed.CompareTo(a.Failed);
            if (order == 0) order = b.ReceivedUtc.CompareTo(a.ReceivedUtc);
            return order != 0 ? order : String.CompareOrdinal(b.Id, a.Id);
        }
    }

    internal sealed class TodayBrief
    {
        private const int Limit = 3;
        internal readonly List<TodayBriefItem> Items = new List<TodayBriefItem>();
        internal int Failed, Waiting, Normal, OlderAttention;
        internal bool Incomplete;
        internal int Attention { get { return Failed + Waiting; } }
        internal int Unread { get { return Attention + Normal; } }

        internal string Summary
        {
            get
            {
                string text = Unread > 0
                    ? "今日未读 " + Unread + " 条 · 失败 " + Failed + " · 待处理 " + Waiting + " · 普通 " + Normal
                    : Incomplete ? "有消息暂时无法读取，请稍后重试" : "今天暂无未读消息";
                if (OlderAttention > 0) text += " · 更早还有 " + OlderAttention + " 条需关注";
                return text + (Unread > 0 && Incomplete ? " · 部分消息暂时无法读取" : "");
            }
        }

        internal static TodayBrief Read(DateTime utc)
        {
            if (utc.Kind == DateTimeKind.Local) utc = utc.ToUniversalTime();
            var brief = new TodayBrief();
            var today = utc.ToLocalTime().Date;
            var replies = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            // ScanUnread uses an exclusive upper bound. Include mail stamped exactly at the snapshot.
            DateTime? end = utc == DateTime.MaxValue ? (DateTime?)null : utc.AddTicks(1);
            try
            {
                brief.Incomplete = Messages.ScanUnread(DateTime.MinValue, end, false, entry => {
                    DateTime day = entry.ReceivedUtc.ToLocalTime().Date;
                    if (day != today)
                    {
                        if (day < today && entry.Notice.NeedsAttention) brief.OlderAttention++;
                        return;
                    }
                    // A new Codex receipt can arrive before the desktop's regular compaction pass.
                    // Collapse only generated receipts, never distinct notices with matching titles.
                    long ticks;
                    if (Messages.IsCodexReply(entry.Notice) && Messages.TryNoticeTicks(entry.Id, out ticks) &&
                        !replies.Add(entry.Notice.threadId)) return;
                    brief.Include(entry);
                });
            }
            catch (IOException) { brief.Incomplete = true; }
            catch (UnauthorizedAccessException) { brief.Incomplete = true; }
            return brief;
        }

        private void Include(HistoryEntry entry)
        {
            if (!entry.Notice.NeedsAttention) { Normal++; return; }
            if (entry.Failed) Failed++; else Waiting++;
            Items.Add(new TodayBriefItem(entry));
            Items.Sort(TodayBriefItem.Compare);
            if (Items.Count > Limit) Items.RemoveAt(Limit);
        }
    }
}
