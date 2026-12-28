using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace XiaobaDesktop
{
    internal static partial class Messages
    {
        internal static bool TryNoticeTicks(string id, out long ticks)
        {
            ticks = 0;
            Guid token;
            return (id.Length == 52 || (id.Length == 58 && id.EndsWith(".reply", StringComparison.Ordinal))) &&
                id[19] == '-' && Guid.TryParseExact(id.Substring(20, 32), "N", out token) &&
                Int64.TryParse(id.Substring(0, 19), NumberStyles.None, CultureInfo.InvariantCulture, out ticks) &&
                ticks > 0 && ticks <= DateTime.MaxValue.Ticks;
        }

        // Only the single desktop mail worker owns this index. Notice IDs are immutable across moves.
        private static Dictionary<string, string> replyIndex = new Dictionary<string, string>();
        private static DateTime[] scanned;
        internal static int CompactReplies()
        {
            int moved = 0;
            try
            {
                var folders = new[] { Inbox, History, ReadHistory };
                var stamps = folders.Select(Directory.GetLastWriteTimeUtc).ToArray();
                if (scanned != null && scanned.SequenceEqual(stamps)) return 0;
                bool retry = false;
                var current = new Dictionary<string, string>();
                var latest = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                var paths = new Dictionary<string, string>();
                foreach (string folder in folders)
                {
                    if (!Directory.Exists(folder)) continue;
                    foreach (var path in Directory.EnumerateFiles(folder, "*.json"))
                    {
                        string id = Path.GetFileNameWithoutExtension(path);
                        long ticks;
                        if (!TryNoticeTicks(id, out ticks)) continue;
                        string thread, winner;
                        if (!replyIndex.TryGetValue(id, out thread))
                        {
                            Notice n;
                            try { n = Read(path, false); }
                            catch (IOException) { retry = true; continue; }
                            catch (UnauthorizedAccessException) { retry = true; continue; }
                            thread = IsCodexReply(n) ? n.threadId : null;
                        }
                        current[id] = thread;
                        if (thread == null) continue;
                        paths[id] = path;
                        if (!latest.TryGetValue(thread, out winner) || String.CompareOrdinal(id, winner) > 0)
                            latest[thread] = id;
                    }
                }
                replyIndex = current;
                foreach (var item in paths.OrderBy(p => p.Key, StringComparer.Ordinal))
                {
                    var thread = current[item.Key];
                    var winner = latest[thread];
                    if (item.Key == winner) continue;
                    try
                    {
                        lock (MailMove)
                        {
                            if (!Published(winner) || !File.Exists(item.Value)) { retry = true; continue; }
                            // Recheck the exact placeholder before retiring it, even on a cache hit.
                            var old = Read(item.Value, false);
                            if (!IsCodexReply(old) || old.threadId != thread) { retry = true; current.Remove(item.Key); continue; }
                            RetireReply(item.Key, item.Value, thread);
                            moved++;
                        }
                    }
                    catch (IOException) { retry = true; }
                    catch (UnauthorizedAccessException) { retry = true; }
                }
                // Capture the stamps from BEFORE the scan so an arrival during it always triggers another pass.
                scanned = retry ? null : stamps;
            }
            // Maintenance must never block ordinary delivery.
            catch (IOException) { scanned = null; }
            catch (UnauthorizedAccessException) { scanned = null; }
            return moved;
        }

        private static void RetireReply(string id, string file, string thread)
        {
            var root = Path.Combine(Home, "superseded");
            if (!id.EndsWith(".reply", StringComparison.Ordinal))
            {
                // Preserve pre-upgrade files once, including their original read state.
                var folder = Path.Combine(root, Path.GetFileName(Path.GetDirectoryName(file)));
                Directory.CreateDirectory(folder);
                File.Move(file, Path.Combine(folder, id + ".json.bak"));
                return;
            }
            // Future generated placeholders use one rolling backup per conversation.
            var previous = Path.Combine(root, "previous");
            Directory.CreateDirectory(previous);
            var backup = Path.Combine(previous, Guid.ParseExact(thread, "D").ToString("N") + ".bak");
            if (!File.Exists(backup)) File.Move(file, backup);
            else
            {
                var last = Read(backup, false);
                if (!IsCodexReply(last) || !String.Equals(last.threadId, thread, StringComparison.OrdinalIgnoreCase))
                    throw new IOException("Unexpected reply backup");
                File.Replace(file, backup, null);
            }
        }
    }
}
