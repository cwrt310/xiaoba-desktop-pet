using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;

namespace XiaobaDesktop
{
    internal static class ReplyChecks
    {
        private static void Check(bool ok, string label)
        {
            if (!ok) throw new InvalidOperationException(label);
            Console.WriteLine("PASS " + label);
        }

        private static Notice Reply(string session)
        {
            using (var input = new MemoryStream(Encoding.UTF8.GetBytes("{\"session_id\":\"" + session + "\"}")))
                return Messages.FromInput(input, true);
        }

        private static string Write(Notice n, DateTime when, bool legacy, bool silent)
        {
            var token = Guid.NewGuid();
            Messages.SaveNotice(n, when, token, silent);
            var key = Messages.NoticeKey(when.Ticks, token);
            if (!Messages.IsCodexReply(n)) return key;
            if (!legacy) return key + ".reply";
            string folder = silent ? Messages.History : Messages.Inbox;
            File.Move(Path.Combine(folder, key + ".reply.json"), Path.Combine(folder, key + ".json"));
            return key;
        }

        internal static void CheckBacklog()
        {
            // Reproduce a large pre-upgrade inbox using synthetic threads and no conversation data.
            var threads = Enumerable.Range(0, 32).Select(i => Guid.NewGuid().ToString("D")).ToArray();
            var start = DateTime.UtcNow.AddDays(-10);
            var last = new Dictionary<string, string>();
            var records = new Dictionary<string, HistoryEntry>();
            for (int i = 0; i < 680; i++)
            {
                string thread = threads[i % threads.Length];
                var n = i < 675 ? Reply(thread) : i == 675 ? Reply("") :
                    new Notice { source = "Test", title = "Test", text = "", state = "review" };
                string key = Write(n, start.AddMinutes(i), true, i % 3 != 0);
                if (i < 69 || i >= 675) Messages.MarkAsRead(key);
                if (i < 675) last[thread] = key;
            }
            var before = Messages.LoadHistory(records);
            Check(before.Count == 680 && before.Count(e => e.Unread) == 606, "fixture matches legacy counts");
            Check(Messages.CompactReplies() == 643, "retire only the 643 redundant receipts");
            var after = Messages.LoadHistory(records);
            var ids = after.Where(e => e.Unread).Select(e => e.Id).ToArray();
            Check(after.Count == 37 && ids.Length == 32 && new HashSet<string>(ids).SetEquals(last.Values),
                "keep the newest reply in each of 32 threads and all five unrelated records");
            Check(MessageCenter.MarkSnapshot(ids).Count == 32 && !Messages.HasUnread() &&
                Messages.CompactReplies() == 0, "mark the consolidated inbox read without reviving old duplicates");
        }

        internal static void Run()
        {
            var thread = Guid.NewGuid().ToString("D");
            var now = DateTime.UtcNow.AddHours(-1);
            var backup = Path.Combine(Profile.Home, "superseded");
            string queued = Write(Reply(thread.ToUpperInvariant()), now, true, false);
            string muted = Write(Reply(thread), now.AddSeconds(1), true, true);
            string read = Write(Reply(thread), now.AddSeconds(2), true, true);
            Messages.MarkAsRead(read);
            var keep = new List<string> { read, Write(Reply(Guid.NewGuid().ToString("D")), now, false, true),
                Write(Reply(""), now, true, true), Write(Reply(""), now, true, true) };
            foreach (var state in new[] { "failed", "waiting", "running", "review" })
            {
                var n = Reply(thread);
                n.state = state;
                if (state == "review") n.text = "Keep this body";
                keep.Add(Write(n, now, true, true));
            }
            Check(Messages.CompactReplies() == 2 && Messages.CompactReplies() == 0, "compact once across all folders");
            Check(File.Exists(Path.Combine(backup, "inbox", queued + ".json.bak")) &&
                  File.Exists(Path.Combine(backup, "history", muted + ".json.bak")), "preserve older files with read state");
            var data = Messages.LoadHistory(new Dictionary<string, HistoryEntry>());
            Check(data.Count == keep.Count && data.All(e => keep.Contains(e.Id)) &&
                !data.Single(e => e.Id == read).Unread, "newer read wins, distinct notices remain");
            Notice bubble;
            Check(Messages.Next(out bubble) == null, "superseded bubble is not replayed");
            string newest = null;
            for (int i = 0; i < 4; i++)
            {
                newest = Write(Reply(thread), now.AddMinutes(i+1), false, i % 2 == 0);
                Check(Messages.CompactReplies() == 1, "replace one placeholder");
            }
            Check(Directory.GetFiles(backup, "*.bak", SearchOption.AllDirectories).Length == 4 &&
                Directory.GetFiles(Path.Combine(backup, "previous")).Length == 1, "one rolling backup per thread");
            Check(Path.GetFileNameWithoutExtension(Messages.Next(out bubble)) == newest &&
                  Messages.IsCodexReply(bubble), "latest fresh reply stays unread");
            File.WriteAllText(Path.Combine(Messages.History, "not-a-notice.json"), "{");
            var after = Write(Reply(thread), now.AddMinutes(5), false, true);
            using (File.Open(Path.Combine(Messages.History, after + ".json"), FileMode.Open, FileAccess.Read, FileShare.None))
                Check(Messages.CompactReplies() == 0 && Messages.Published(newest), "locked winner never hides older mail");
            Check(Messages.CompactReplies() == 1 && Messages.Published(after) &&
                  File.Exists(Path.Combine(Messages.History, "not-a-notice.json")), "retry without mutating unrelated files");
        }
    }
}
