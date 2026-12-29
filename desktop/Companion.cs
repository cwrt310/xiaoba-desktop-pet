using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace XiaobaDesktop
{
    internal sealed class Briefing
    {
        internal int Unread, Failed, Waiting;
        internal bool Incomplete;
        internal HistoryEntry First;
        internal int Attention { get { return Waiting + Failed; } }

        // The sender supplies the source string. Only fixed labels may appear on the desktop.
        private static readonly Dictionary<string, string> KnownSources =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) {
                { "QQ", "QQ" }, { "微信", "微信" }, { "WeChat", "微信" }, { "Weixin", "微信" },
                { "Codex", "Codex" }, { "GitHub", "GitHub" }, { "小巴", "小巴" }
            };
        private sealed class SourceCount { internal int Total, Priority; }
        private readonly Dictionary<string, SourceCount> bySource = new Dictionary<string, SourceCount>();

        internal void Include(HistoryEntry entry)
        {
            if (!entry.Unread) return;
            Unread++;
            if (entry.Failed) Failed++;
            if (entry.Notice.state == "waiting") Waiting++;
            int priority = Rank(entry);
            if (First == null || priority > Rank(First) ||
                (priority == Rank(First) && entry.ReceivedUtc > First.ReceivedUtc)) First = entry;
            string label;
            if (!KnownSources.TryGetValue(entry.Source ?? "", out label)) label = "其他";
            SourceCount group;
            if (!bySource.TryGetValue(label, out group)) bySource.Add(label, group = new SourceCount());
            group.Total++;
            group.Priority = Math.Max(group.Priority, priority);
        }

        private static int Rank(HistoryEntry e)
        {
            return e.Failed ? 2 : e.Notice.NeedsAttention ? 1 : 0;
        }

        internal string Summary()
        {
            if (Unread == 0) return Incomplete ? "有消息暂时无法读取，请稍后查看" : "没有新未读";
            string text = Unread + " 条未读";
            if (Failed > 0) text += " · " + Failed + " 条失败";
            if (Waiting > 0) text += " · " + Waiting + " 条待处理";
            return text + (Incomplete ? " · 部分消息暂时无法读取" : "");
        }

        internal string ReturnSummary()
        {
            string summary = Summary();
            if (bySource.Count == 0 || (bySource.Count == 1 && bySource.ContainsKey("其他"))) return summary;
            var groups = bySource.OrderByDescending(p => p.Value.Priority)
                .ThenByDescending(p => p.Value.Total).ThenBy(p => p.Key, StringComparer.Ordinal)
                .Select(p => p.Key + " " + p.Value.Total + " 条");
            return summary + "\n" + String.Join(" · ", groups);
        }
    }

    internal sealed class Memo
    {
        public string Id { get; set; }
        public string Text { get; set; }
        public long DueTicks { get; set; }
        public long CreatedUtcTicks { get; set; } // Zero means unknown for older lists.
        public int FocusMinutes { get; set; }
        internal bool Timed { get { return DueTicks != 0; } }
        internal string When
        {
            get { return Timed ? new DateTime(DueTicks, DateTimeKind.Utc).ToLocalTime().ToString("MM/dd HH:mm") : "待办"; }
        }
    }

    // One writer (the desktop GUI). No polling of other apps, keystrokes or clipboard.
    internal sealed class TimerResult
    {
        internal readonly bool WasBreak;
        internal readonly int Minutes;
        internal readonly DateTime DueUtc;
        internal TimerResult(bool rest,int minutes,DateTime due)
        {
            WasBreak=rest; Minutes=minutes; DueUtc=due;
        }

        internal bool Fresh(DateTime utc)
        {
            return utc>=DueUtc && (utc-DueUtc).TotalMinutes<2;
        }
    }

    internal sealed class Companion
    {
        private static readonly string PathName = Path.Combine(Profile.Home, "companion.json");
        private const int Limit = 32;
        private const int LongFocusMinutes = 50;
        private List<Memo> items = new List<Memo>();
        private string focusMemoId;
        private bool progressPending;
        private TimerResult longFocus;
        internal readonly FocusClock Clock = new FocusClock();
        internal AssistantOptions Assistant=AssistantOptions.Load();
        internal bool HabitSaveFailed;
        internal TimerResult RoomResult { get; private set; }
        internal void DismissResult() { RoomResult=null; }
        internal bool Unavailable { get; private set; }
        private bool listBusy;
        internal bool Finishing { get; private set; }
        internal bool Muted { get { return Focusing(Clock); } }
        internal bool SilentAt(DateTime utc) { return Clock.Unavailable || (Muted && utc < Clock.DueUtc); }
        internal IEnumerable<Memo> Items { get { return items.OrderBy(i => i.Timed ? i.DueTicks : long.MaxValue); } }
        internal static bool Focusing(FocusClock c) { return c.Active && !c.IsBreak && !c.Paused; }

        internal Companion()
        {
            LoadList();
            focusMemoId = FindFocusMemo();
        }

        private static long OptionalNumber(Dictionary<string, object> row, string key, long max)
        {
            object value;
            if (!row.TryGetValue(key, out value)) return 0;
            if (!(value is int || value is long)) throw new FormatException();
            long number = Convert.ToInt64(value);
            if (number < 0 || number > max) throw new FormatException();
            return number;
        }

        private void LoadList()
        {
            listBusy = false;
            Unavailable = false;
            try
            {
                using (var stream = new FileStream(PathName, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (var reader = new StreamReader(stream, new UTF8Encoding(false, true)))
                {
                    if (stream.Length > 65536) throw new FormatException();
                    var json = new JavaScriptSerializer { RecursionLimit = 6, MaxJsonLength = 65536 };
                    var data = json.DeserializeObject(reader.ReadToEnd()) as object[];
                    if (data == null || data.Length > Limit) throw new FormatException();
                    var loaded = new List<Memo>();
                    var ids = new HashSet<Guid>();
                    foreach (var value in data)
                    {
                        var row = value as Dictionary<string, object>;
                        object idText, body, due;
                        if (row == null || !row.TryGetValue("Id", out idText) || !row.TryGetValue("Text", out body)
                            || !row.TryGetValue("DueTicks", out due) || !(due is int || due is long)) throw new FormatException();
                        var i = new Memo {
                            Id = idText as string, Text = body as string, DueTicks = Convert.ToInt64(due),
                            CreatedUtcTicks = OptionalNumber(row, "CreatedUtcTicks", DateTime.MaxValue.Ticks),
                            FocusMinutes = (int)OptionalNumber(row, "FocusMinutes", LongFocusMinutes)
                        };
                        Guid id;
                        if (!Guid.TryParseExact(i.Id, "N", out id) || !ids.Add(id) ||
                            String.IsNullOrWhiteSpace(i.Text) || i.Text.Length > 80 || i.Text.Any(Char.IsControl) ||
                            i.DueTicks < 0 || i.DueTicks > DateTime.MaxValue.Ticks) throw new FormatException();
                        loaded.Add(i);
                    }
                    items = loaded;
                    Unavailable = false;
                }
            }
            catch (FileNotFoundException) { }
            catch (DirectoryNotFoundException) { }
            catch (Exception e)
            {
                if (!(e is IOException || e is UnauthorizedAccessException || e is FormatException ||
                    e is ArgumentException || e is InvalidOperationException || e is OverflowException ||
                    e is InvalidCastException || e is MissingMethodException)) throw;
                Unavailable = true; // Never overwrite an unreadable list during normal use.
                listBusy = e is IOException || e is UnauthorizedAccessException;
            }
        }

        private void Commit(List<Memo> next)
        {
            Messages.WriteSetting(PathName, new JavaScriptSerializer().Serialize(next));
            items = next;
            progressPending = false;
            Unavailable = false;
        }

        internal string Add(CompanionCommand command, DateTime? utc = null)
        {
            if (command.Kind != "note" && command.Kind != "remind") throw new ArgumentException();
            if (Unavailable) return "清单暂时无法读取，原文件已保留。";
            if (items.Count >= Limit) return "清单已满，请先完成或移除一项。";
            long due = command.DueUtc.Ticks;
            if (items.Any(i => i.Text == command.Text && i.DueTicks == due)) return "这件事已经在清单里了。";
            var next = new List<Memo>(items) {
                new Memo { Id = Guid.NewGuid().ToString("N"), Text = command.Text, DueTicks = due,
                    CreatedUtcTicks = due == 0 ? (utc ?? DateTime.UtcNow).Ticks : 0 }
            };
            Commit(next);
            return null;
        }

        // A completion is signalled only after the row is durably gone.
        internal bool Remove(string id, DateTime? utc = null)
        {
            if (Unavailable) throw new IOException("List unavailable");
            var item = items.FirstOrDefault(i => i.Id == id);
            if (item == null) return false;
            long now = (utc ?? DateTime.UtcNow).Ticks;
            Commit(items.Where(i => i != item).ToList());
            return !item.Timed && (item.FocusMinutes >= LongFocusMinutes ||
                (item.CreatedUtcTicks > 0 && now - item.CreatedUtcTicks >= TimeSpan.TicksPerDay));
        }

        // The task button uses the exact task text. Null denotes a standalone
        // timer. An empty ID suppresses both signals for ambiguous/legacy rows.
        private string FindFocusMemo()
        {
            if (!Clock.Active || Clock.IsBreak || String.IsNullOrEmpty(Clock.Label)) return null;
            var matches = items.Where(i => !i.Timed && i.Text == Clock.Label).Take(2).ToList();
            if (matches.Count == 0) return null;
            if (matches.Count != 1 || matches[0].CreatedUtcTicks == 0 ||
                matches[0].CreatedUtcTicks > Clock.StartedUtc.Ticks) return "";
            return matches[0].Id;
        }

        internal bool TakeLongFocus(DateTime utc)
        {
            var result = longFocus;
            longFocus = null;
            return result != null && result.Fresh(utc);
        }

        // Only the clock commits a round. Retrying a locked checklist must
        // neither finish the timer twice nor publish another summary.
        private void SaveProgress()
        {
            try { Commit(items); }
            catch (IOException) { progressPending = true; }
            catch (UnauthorizedAccessException) { progressPending = true; }
        }

        private void RecordFocus(string memoId, TimerResult result)
        {
            if (memoId == null)
            {
                if (!Unavailable && result.Minutes >= LongFocusMinutes) longFocus = result;
                return;
            }
            var item = items.FirstOrDefault(i => i.Id == memoId);
            if (item == null || item.FocusMinutes >= LongFocusMinutes) return;
            item.FocusMinutes = Math.Min(LongFocusMinutes, item.FocusMinutes + result.Minutes);
            SaveProgress();
        }

        internal bool RestoreList()
        {
            if (progressPending) SaveProgress();
            if (!Unavailable) return false;
            LoadList();
            return !Unavailable;
        }

        internal bool Deliver(DateTime utc)
        {
            if (!Clock.TryRestore()) return false;
            var due = items.Where(i => i.Timed && i.DueTicks <= utc.Ticks).OrderBy(i => i.DueTicks).ToList();
            if (due.Count == 0) return false;
            foreach (var i in due)
            {
                var n = new Notice { source = "小巴", title = "提醒 · " + i.When, text = i.Text, state = "waiting" };
                bool quiet = Muted && i.DueTicks >= Clock.StartedUtc.Ticks && i.DueTicks < Clock.DueUtc.Ticks;
                Messages.SaveNotice(n, new DateTime(i.DueTicks, DateTimeKind.Utc), Guid.ParseExact(i.Id, "N"), quiet);
            }
            Commit(items.Except(due).ToList());
            return true;
        }

        // Commands and timer mutations run on the GUI dispatcher. Only disk scans leave it.
        internal string Control(CompanionCommand command, DateTime utc)
        {
            if (!Clock.TryRestore()) return "计时文件暂时被占用，小巴稍后会重试。";
            if (Finishing) return "正在整理这轮的消息，请稍候。";
            if (Clock.Active && !Clock.Paused && utc >= Clock.DueUtc) return "这轮已经到点，正在保存结果。";
            if (Clock.Active && !String.IsNullOrEmpty(command.Target) && command.Target != (Clock.IsBreak ? "break" : "focus"))
                return Clock.IsBreak ? "这轮是休息计时，专注指令未生效。" : "这轮是专注计时，休息指令未生效。";
            switch (command.Kind)
            {
                case "break": case "focus":
                    if (Clock.Active) return "已有计时，结束这一轮后就能重新开始。";
                    Clock.Start(command.Minutes, command.Text, command.Kind == "break", utc);
                    focusMemoId = FindFocusMemo();
                    longFocus = null;
                    DismissResult();
                    break;
                case "pause":
                    if (!Clock.Active || Clock.Paused) return "当前没有运行中的计时。";
                    Clock.Pause(utc);
                    break;
                case "resume":
                    if (!Clock.Paused) return "当前没有暂停的计时。";
                    Clock.Resume(utc);
                    break;
                case "cancel":
                    if (!Clock.Active) return "当前没有计时。";
                    Clock.Cancel();
                    focusMemoId = null;
                    break;
                default: throw new ArgumentException();
            }
            return null;
        }

        internal async Task<bool> FinishAsync(DateTime utc, Func<TimerResult,bool> canShowInRoom=null)
        {
            if (Finishing || !Clock.Active || Clock.Paused || Clock.RemainingSeconds(utc) > 0) return false;
            if (listBusy && !Clock.IsBreak) return false;
            // Keep the focus boundary until its reminders have reached durable storage.
            // A locked list may prevent cleanup after a successful delivery; that need not delay the report.
            if (!Clock.IsBreak && items.Any(i => i.Timed && i.DueTicks >= Clock.StartedUtc.Ticks &&
                i.DueTicks < Clock.DueUtc.Ticks && !Messages.Published(Messages.NoticeKey(i.DueTicks, Guid.ParseExact(i.Id, "N")))))
                return false;
            Finishing = true;
            try
            {
                var start = Clock.StartedUtc;
                var due = Clock.DueUtc;
                bool rest = Clock.IsBreak;
                string memoId = focusMemoId ?? FindFocusMemo();
                string detail = "休息结束了，准备好再开始下一轮。";
                if (!rest)
                {
                    var report = await Task.Run(delegate { return Messages.Brief(start, due); });
                    detail = "这轮期间" + (report.Unread == 0 ? "" : "有 ") + report.Summary() + "。";
                }
                string title = rest ? "休息结束" : "已专注 " + Clock.Minutes + " 分钟";
                var n = new Notice { source = "小巴", title = title, text = detail, state = "review" };
                var token = new Guid(BitConverter.GetBytes(start.Ticks).Concat(BitConverter.GetBytes(due.Ticks)).ToArray());
                // Decide on the dispatcher after the asynchronous scan. Keep the
                // report in history either way, with only one visible reminder.
                var result = new TimerResult(rest,Clock.Minutes,due);
                bool inline=canShowInRoom!=null && canShowInRoom(result);
                Messages.SaveNotice(n, due, token, inline);
                if (!Clock.FinishIfDue(utc)) return false;
                // Only after clock commit, so a retry can never add a second round.
                focusMemoId = null;
                if (!rest) RecordFocus(memoId, result);
                if (!rest && Assistant.Habits) HabitSaveFailed=!new WorkHabits().Add(result.Minutes,start);
                RoomResult=inline ? result : null;
                return true;
            }
            finally { Finishing = false; }
        }
    }
}
