using System;
using System.Collections.Generic;
using System.Globalization;
using System.Diagnostics;
using System.ComponentModel;
using System.Windows;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace XiaobaDesktop
{
    internal sealed class Notice
    {
        public string source { get; set; }
        public string title { get; set; }
        public string text { get; set; }
        public string state { get; set; }
        public string url { get; set; }
        public string threadId { get; set; }
        internal bool NeedsAttention { get { return state == "failed" || state == "waiting"; } }

        internal string Status
        {
            get { return state == "failed" ? "失败" : state == "running" ? "进行中" : state == "waiting" ? "待处理" : "已完成"; }
        }

        internal string SourceCaption(Uri link)
        {
            return threadId != null ? "打开 Codex 对话" : "打开 " + link.IdnHost;
        }

        internal Uri SourceLink()
        {
            Guid id;
            if (source == "Codex" && url == null && Guid.TryParseExact(threadId, "D", out id) && id != Guid.Empty)
                return new Uri("codex://threads/" + id.ToString("D"));
            if (String.IsNullOrWhiteSpace(url) || url.Length > 2048 || url.Any(Char.IsControl)) return null;
            try
            {
                Uri link;
                if (!Uri.TryCreate(url, UriKind.Absolute, out link) ||
                    (link.Scheme != Uri.UriSchemeHttps && link.Scheme != Uri.UriSchemeHttp) ||
                    link.UserInfo.Length != 0) return null;
                // Framework Uri defers IDN conversion until the caption requests IdnHost.
                // TryCreate alone can accept a Unicode host that throws during rendering.
                return Uri.CheckHostName(link.IdnHost) == UriHostNameType.Unknown ? null : link;
            }
            catch (UriFormatException) { return null; }
            catch (ArgumentException) { return null; }
        }

        internal bool OpenSource()
        {
            var link = SourceLink();
            if (link == null) return false;
            try { Process.Start(new ProcessStartInfo(link.AbsoluteUri) { UseShellExecute = true }); return true; }
            catch (Win32Exception) { MessageBox.Show("Windows 未能打开这条消息的链接。", "小巴桌宠"); }
            return false;
        }

        public bool Valid()
        {
            return !String.IsNullOrWhiteSpace(source) && source.Length <= 64 &&
                !String.IsNullOrWhiteSpace(title) && title.Length <= 120 &&
                text != null && text.Length <= 1500 &&
                new[] { "running", "waiting", "review", "failed" }.Contains(state) &&
                (url == null || SourceLink() != null) &&
                (threadId == null || (url == null && SourceLink() != null));
        }
    }

    internal static partial class Messages
    {
        internal const int RecentDays = 7;
        internal static readonly string Home = Profile.Home;
        internal static readonly string Inbox = Path.Combine(Home, "inbox");
        internal static readonly string History = Path.Combine(Home, "history");
        internal static readonly string ReadHistory = Path.Combine(Home, "read");
        private static readonly string QuietFile = Path.Combine(Home, "quiet-until.txt");
        internal static DateTime QuietUntil()
        {
            try
            {
                if (!File.Exists(QuietFile)) return DateTime.MinValue;
                // A concurrent sender must not prevent the UI from replacing this file.
                using (var stream = new FileStream(QuietFile, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
                using (var reader = new StreamReader(stream))
                {
                    long ticks;
                    if (stream.Length <= 64 && long.TryParse(reader.ReadToEnd(), NumberStyles.Integer,
                        CultureInfo.InvariantCulture, out ticks) && ticks > 0 && ticks <= DateTime.MaxValue.Ticks)
                        return new DateTime(ticks, DateTimeKind.Utc);
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return DateTime.MinValue;
        }

        internal static void SetQuiet(DateTime until)
        {
            WriteSetting(QuietFile, until.Ticks.ToString(CultureInfo.InvariantCulture));
        }

        internal static void WriteSetting(string path, string value)
        {
            Directory.CreateDirectory(Home);
            string tmp = path + "." + Guid.NewGuid().ToString("N");
            try
            {
                File.WriteAllText(tmp, value);
                if (File.Exists(path)) File.Replace(tmp, path, null);
                else File.Move(tmp, path);
            }
            finally { if (File.Exists(tmp)) File.Delete(tmp); }
        }

        private static Notice Decode(Dictionary<string, object> fields, bool stored)
        {
            if (fields == null) return null;
            var keys = new[] { "source", "title", "text", "state", "url" };
            if (fields.Any(kv => (!keys.Contains(kv.Key) && !(stored && kv.Key == "threadId")) ||
                (!(kv.Value is string) && !(stored && kv.Value == null && (kv.Key == "url" || kv.Key == "threadId")))))
                return null;
            object value;
            var n = new Notice {
                source = fields.TryGetValue("source", out value) ? (string)value : null,
                title = fields.TryGetValue("title", out value) ? (string)value : null,
                text = fields.TryGetValue("text", out value) ? (string)value : "",
                state = fields.TryGetValue("state", out value) ? (string)value : "review",
                url = fields.TryGetValue("url", out value) ? (string)value : null,
                threadId = fields.TryGetValue("threadId", out value) ? (string)value : null
            };
            // Preserve the text of old external notices even if their URL can no longer be opened.
            if (stored && n.threadId == null && n.url != null && n.SourceLink() == null) n.url = null;
            return n.Valid() ? n : null;
        }

        internal static Notice FromInput(Stream input, bool codex)
        {
            bool oversized;
            var fields = ReadFields(input, codex ? 1024 * 1024 : 32768, out oversized);
            if (fields == null) return oversized && codex ? Completion(null) : null;
            if (!codex) return Decode(fields, false);
            object value;
            if (fields.TryGetValue("hook_event_name", out value) && value as string != "Stop") return null;
            return Completion(fields.TryGetValue("session_id", out value) ? value as string : null);
        }

        internal static Dictionary<string, object> ReadFields(Stream input, int limit, out bool oversized)
        {
            // Hook payloads may include long prompts or replies. Drain the pipe but never log it.
            byte[] data = new byte[limit + 1];
            int size = 0, n;
            while (size < data.Length && (n = input.Read(data, size, data.Length - size)) > 0) size += n;
            oversized = size > limit;
            if (oversized)
            {
                input.CopyTo(Stream.Null);
                return null;
            }
            try
            {
                var json = new UTF8Encoding(false, true).GetString(data, 0, size).TrimStart('\uFEFF');
                return new JavaScriptSerializer { RecursionLimit = 24 }.DeserializeObject(json)
                    as Dictionary<string, object>;
            }
            catch (ArgumentException) { return null; }
            catch (InvalidOperationException) { return null; }
            catch (FormatException) { return null; }
            catch (OverflowException) { return null; }
            catch (InvalidCastException) { return null; }
            catch (MissingMethodException) { return null; }
        }

        private static Notice Completion(string session)
        {
            Guid id;
            bool valid = Guid.TryParseExact(session, "D", out id) && id != Guid.Empty;
            return new Notice { source = "Codex", title = "Codex 已回答", state = "review",
                text = valid ? "点击下方按钮继续这段对话。" : "可以回到 Codex 查看这次回复。",
                threadId = valid ? id.ToString("D") : null };
        }

        internal static bool IsCodexReply(Notice n)
        {
            Guid id;
            return n != null && n.source == "Codex" && n.state == "review" && n.url == null &&
                n.title == "Codex 已回答" && n.text == "点击下方按钮继续这段对话。" &&
                Guid.TryParseExact(n.threadId, "D", out id) && id != Guid.Empty;
        }

        internal static string Next(out Notice notice, ISet<string> deferred = null, bool prioritize = false)
        {
            notice = null;
            Directory.CreateDirectory(Inbox);
            string first = null;
            int checkedCount = 0;
            foreach (var file in Directory.GetFiles(Inbox, "*.json").OrderBy(p => p, StringComparer.Ordinal))
            {
                if (deferred != null && deferred.Contains(file)) continue;
                try
                {
                    var candidate = Read(file);
                    if (candidate == null) continue;
                    if (!prioritize || candidate.NeedsAttention)
                    {
                        notice = candidate;
                        return file;
                    }
                    if (first == null) { notice = candidate; first = file; }
                    if (++checkedCount >= 12) break;
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            return first;
        }

        private static IEnumerable<string> UnreadFiles()
        {
            foreach (var folder in new[] { Inbox, History })
                if (Directory.Exists(folder))
                    foreach (var file in Directory.EnumerateFiles(folder, "*.json"))
                        yield return file;
        }

        internal static bool HasUnread()
        {
            foreach (string file in UnreadFiles())
                if (ReadEntry(file, Path.GetFileNameWithoutExtension(file)) != null) return true;
            return false;
        }

        // The UI, background archive and bulk reader share one GUI process.
        // Two concurrent renames can otherwise move an already-read file back to History.
        private static readonly object MailMove = new object();

        internal static bool MarkAsRead(string id)
        {
            string name = id + ".json";
            Directory.CreateDirectory(ReadHistory);
            var dest = Path.Combine(ReadHistory, name);
            var queued = Path.Combine(Inbox, name);
            lock (MailMove)
            {
                if (File.Exists(dest)) return false;
                try
                {
                    if (File.Exists(queued))
                    {
                        try { File.Move(queued, dest); return true; }
                        catch (FileNotFoundException) { } // Another session archived this message.
                    }
                    File.Move(Path.Combine(History, name), dest);
                    return true;
                }
                catch (IOException)
                {
                    if (!File.Exists(dest)) throw;
                    return false;
                }
            }
        }

        internal static bool RestoreUnread(string id)
        {
            string name = id + ".json";
            Directory.CreateDirectory(History);
            lock (MailMove)
            {
                var file = Path.Combine(ReadHistory, name);
                if (!File.Exists(file) || File.Exists(Path.Combine(Inbox, name))) return false;
                // Undo restores the unread badge without replaying hundreds of bubbles.
                File.Move(file, Path.Combine(History, name));
                return true;
            }
        }

        internal static void Archive(string file)
        {
            Directory.CreateDirectory(History);
            lock (MailMove) File.Move(file, Path.Combine(History, Path.GetFileName(file)));
        }

        internal static void SilencePending()
        {
            if (!Directory.Exists(Inbox)) return;
            foreach (string file in Directory.GetFiles(Inbox, "*.json"))
            {
                try { Archive(file); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        // Track only IDs actually held by the desktop. Entries may predate the first
        // sample (a sender just launched the GUI) or arrive during the final poll.
        internal sealed class HeldMail
        {
            private readonly HashSet<string> keys = new HashSet<string>(StringComparer.Ordinal);
            internal void Capture(ISet<string> retry, DateTime? until)
            {
                if (!Directory.Exists(Inbox)) return;
                foreach (var file in Directory.GetFiles(Inbox, "*.json"))
                {
                    string key = Path.GetFileNameWithoutExtension(file);
                    long stamp;
                    if (until.HasValue && key.Length > 19 && key[19] == '-' &&
                        long.TryParse(key.Substring(0,19),out stamp) && stamp >= until.Value.Ticks) continue;
                    keys.Add(key);
                    try { Archive(file); }
                    catch (FileNotFoundException) { }
                    catch (IOException) { retry.Add(file); }
                    catch (UnauthorizedAccessException) { retry.Add(file); }
                }
            }

            internal Briefing Unread()
            {
                var report = new Briefing();
                foreach (string key in keys)
                {
                    string name = key + ".json";
                    string queued = Path.Combine(Inbox, name);
                    string saved = Path.Combine(History, name);
                    var entry = File.Exists(queued) ? ReadEntry(queued, key) : null;
                    if (entry == null && File.Exists(saved)) entry = ReadEntry(saved, key);
                    if (File.Exists(Path.Combine(ReadHistory, name))) continue;
                    if (entry != null) report.Include(entry);
                    else if (File.Exists(queued) || File.Exists(saved)) report.Incomplete = true;
                }
                return report;
            }
        }

        internal static List<HistoryEntry> Recent(int count)
        {
            var found = new List<HistoryEntry>();
            int batch = count;
            string before = null;
            while (found.Count < count)
            {
                // Keep just the newest IDs instead of sorting the entire unread archive.
                var newest = new SortedSet<string>(StringComparer.Ordinal);
                foreach (string file in UnreadFiles())
                {
                    string key = Path.GetFileNameWithoutExtension(file);
                    if (before != null && String.CompareOrdinal(key, before) >= 0) continue;
                    if (newest.Count == batch && String.CompareOrdinal(key, newest.Min) <= 0) continue;
                    newest.Add(key);
                    if (newest.Count > batch) newest.Remove(newest.Min);
                }
                foreach (string key in newest.Reverse())
                {
                    string queued = Path.Combine(Inbox, key + ".json");
                    var entry = File.Exists(queued) ? ReadEntry(queued, key) : null;
                    if (entry == null) entry = ReadEntry(Path.Combine(History, key + ".json"), key);
                    if (entry != null) found.Add(entry);
                    if (found.Count == count) break;
                }
                if (newest.Count < batch) break;
                // If recent files were damaged or locked, backfill from older records.
                before = newest.Min;
                batch = (int)Math.Min(Int32.MaxValue, 2L * batch);
            }
            return found;
        }

        private static HistoryEntry ReadEntry(string file, string key, bool quarantine = true)
        {
            try
            {
                var notice = Read(file, quarantine);
                if (notice == null) return null;
                long ticks;
                int dash = key.IndexOf('-');
                var stamp = dash > 0 && long.TryParse(key.Substring(0, dash), out ticks) &&
                    ticks > 0 && ticks <= DateTime.MaxValue.Ticks
                    ? new DateTime(ticks, DateTimeKind.Utc) : File.GetLastWriteTimeUtc(file);
                return new HistoryEntry { Id = key, Notice = notice, ReceivedUtc = stamp };
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        // Scan in lifecycle order so an atomic move never makes an entry disappear from a search.
        internal static List<HistoryEntry> LoadHistory(Dictionary<string, HistoryEntry> cache)
        {
            bool ignored;
            return LoadHistory(cache, out ignored);
        }

        internal static List<HistoryEntry> LoadHistory(Dictionary<string, HistoryEntry> cache, out bool retry)
        {
            retry = false;
            var entries = new Dictionary<string, HistoryEntry>(StringComparer.Ordinal);
            foreach (var folder in new[] { Inbox, History, ReadHistory })
            {
                if (!Directory.Exists(folder)) continue;
                foreach (var file in Directory.EnumerateFiles(folder, "*.json"))
                {
                    string key = Path.GetFileNameWithoutExtension(file);
                    HistoryEntry entry;
                    bool unread = folder != ReadHistory;
                    if (!cache.TryGetValue(key, out entry) || entry.Unread != unread)
                    {
                        entry = ReadEntry(file, key);
                        if (entry == null)
                        {
                            if (File.Exists(file)) retry = true;
                            continue;
                        }
                        entry.Unread = unread;
                    }
                    entries[key] = entry;
                }
            }
            cache.Clear();
            foreach (var item in entries) cache[item.Key] = item.Value;
            return entries.Values.OrderByDescending(e => e.ReceivedUtc).ThenByDescending(e => e.Id, StringComparer.Ordinal).ToList();
        }

        internal static bool Send(Notice notice)
        {
            DateTime now = DateTime.UtcNow;
            var clock = new FocusClock();
            return SaveNotice(notice, now, Guid.NewGuid(), clock.Unavailable || Companion.Focusing(clock) && clock.RemainingSeconds(now) > 0);
        }

        // The alarm's identity survives a crash between publishing it and saving the updated clock/list.
        internal static bool SaveNotice(Notice notice, DateTime utc, Guid token, bool muted)
        {
            return SaveNotice(notice, utc, token, muted, IsCodexReply(notice) ? ".reply" : "");
        }

        private static bool SaveNotice(Notice notice, DateTime utc, Guid token, bool muted, string suffix)
        {
            if (!notice.Valid()) throw new ArgumentException("Invalid notification");
            bool silent = muted || QuietUntil() > DateTime.UtcNow;
            var folder = silent ? History : Inbox;
            Directory.CreateDirectory(folder);
            string key = NoticeKey(utc.Ticks, token) + suffix;
            if (Published(key)) return false;
            string file = Path.Combine(folder, key);
            try
            {
                File.WriteAllText(file + ".tmp", new JavaScriptSerializer().Serialize(notice), new UTF8Encoding(false));
                File.Move(file + ".tmp", file + ".json");
            }
            finally { if (File.Exists(file + ".tmp")) File.Delete(file + ".tmp"); }
            return !silent;
        }

        internal static string NoticeKey(long ticks, Guid token)
        {
            return ticks.ToString("D19", CultureInfo.InvariantCulture) + "-" + token.ToString("N");
        }

        internal static bool Published(string key)
        {
            foreach (var dir in new[] { Inbox, History, ReadHistory })
                if (File.Exists(Path.Combine(dir, key + ".json"))) return true;
            return false;
        }

        internal static Briefing Brief(DateTime sinceUtc, DateTime? untilUtc = null)
        {
            var brief = new Briefing();
            brief.Incomplete = ScanUnread(sinceUtc, untilUtc, true, brief.Include);
            return brief;
        }

        // Visit each unread ID once, including mail archived while the scan is in progress.
        // Return true if any files in the requested interval could not be read.
        internal static bool ScanUnread(DateTime sinceUtc, DateTime? untilUtc, bool quarantine, Action<HistoryEntry> include)
        {
            bool incomplete = false;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (string file in UnreadFiles())
            {
                string key = Path.GetFileNameWithoutExtension(file);
                if (seen.Contains(key)) continue;
                long stamp;
                if (key.Length > 19 && key[19] == '-' && long.TryParse(key.Substring(0, 19), out stamp)
                    && stamp > 0 && stamp <= DateTime.MaxValue.Ticks && (stamp < sinceUtc.Ticks ||
                    (untilUtc.HasValue && stamp >= untilUtc.Value.Ticks))) continue;
                var entry = ReadEntry(file, key, quarantine);
                if (entry == null)
                {
                    if (File.Exists(file)) incomplete = true;
                    continue;
                }
                if (entry.ReceivedUtc < sinceUtc || (untilUtc.HasValue && entry.ReceivedUtc >= untilUtc.Value)
                    || File.Exists(Path.Combine(ReadHistory, key + ".json"))) continue;
                seen.Add(key);
                include(entry);
            }
            return incomplete;
        }

        internal static Notice Read(string file, bool quarantine = true)
        {
            Notice n = null;
            try
            {
                using (var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
                using (var reader = new StreamReader(stream, new UTF8Encoding(false, true)))
                {
                    if (stream.Length <= 32768)
                        n = Decode(new JavaScriptSerializer { RecursionLimit = 24 }
                            .DeserializeObject(reader.ReadToEnd()) as Dictionary<string, object>, true);
                }
            }
            catch (ArgumentException) { }
            catch (InvalidOperationException) { }
            catch (FormatException) { }
            catch (OverflowException) { }
            catch (InvalidCastException) { }
            catch (MissingMethodException) { }
            if (n != null || !quarantine) return n;
            // Only a completed read with invalid data is quarantined. Transient IO errors propagate.
            try { File.Move(file, file + "." + Guid.NewGuid().ToString("N") + ".invalid"); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return null;
        }
    }

    internal sealed class HistoryEntry
    {
        internal string Id;
        internal Notice Notice;
        internal bool Unread = true;
        public string Badge { get { return (Unread ? PanelTheme.Text("● 未读 · ","● Unread · ") : "") + PanelTheme.Status(Notice); } }
        public string State { get { return Notice.state; } }
        public bool Failed { get { return Notice.state == "failed"; } }
        internal DateTime ReceivedUtc;
        public string Title { get { return Notice.title; } }
        public string Source { get { return Notice.source; } }
        public string Received { get { return ReceivedUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture); } }
        public string Body { get { return Notice.text; } }
        public override string ToString() { return Source + " · " + Title; }

        internal bool Matches(string[] terms)
        {
            return terms.All(t => Source.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0 ||
                Title.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0 ||
                Body.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0);
        }
    }
}
