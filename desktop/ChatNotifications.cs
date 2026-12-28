using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace XiaobaDesktop
{
    // No contact, toast title, message body or launch command crosses this boundary.
    internal sealed class ChatToast
    {
        internal string Source;
        internal uint Id;
        internal DateTime CreatedUtc;
    }

    internal static partial class Messages
    {
        private static Notice ChatReminder(string source)
        {
            return new Notice { source = source, title = source + " 有新通知", state = "review",
                text = "请在" + source + "中查看。这里仅提示有新通知，不保存发件人和聊天正文。" };
        }

        // Only rotate notifications produced by this adapter, never ordinary --notify messages.
        internal static bool UpdateChat(string source, bool publish, bool muted)
        {
            if (source != "QQ" && source != "微信") throw new ArgumentOutOfRangeException("source");
            string suffix = source == "QQ" ? ".imqq" : ".imwx";
            var template = ChatReminder(source);
            bool changed = false;
            lock (MailMove)
            {
                var old = new List<string>();
                foreach (var folder in new[] { Inbox, History, ReadHistory })
                {
                    if (!Directory.Exists(folder)) continue;
                    foreach (var path in Directory.GetFiles(folder, "*" + suffix + ".json"))
                    {
                        string key = Path.GetFileNameWithoutExtension(path);
                        long ticks;
                        if (key.Length != 52 + suffix.Length || !TryNoticeTicks(key.Substring(0, 52), out ticks)) continue;
                        var item = Read(path, false);
                        if (item != null && item.source == source && item.title == template.title &&
                            item.text == template.text && item.url == null && item.threadId == null && item.state == "review")
                            old.Add(path);
                    }
                }
                if (publish)
                {
                    SaveNotice(template, DateTime.UtcNow, Guid.NewGuid(), muted, suffix);
                    changed = true;
                }
                foreach (var path in old)
                {
                    if (publish)
                    {
                        // Generated placeholders contain no conversation data. Keep only the current one.
                        File.Delete(path);
                    }
                    else if (Path.GetDirectoryName(path) != ReadHistory)
                        changed |= MarkAsRead(Path.GetFileNameWithoutExtension(path));
                }
            }
            return changed;
        }
    }

    internal sealed class ChatTracker
    {
        private sealed class Feed
        {
            private readonly string name;
            private readonly HashSet<Tuple<uint, long>> seen = new HashSet<Tuple<uint, long>>();
            private readonly Queue<Tuple<uint, long>> order = new Queue<Tuple<uint, long>>();
            private readonly HashSet<Tuple<uint, long>> active = new HashSet<Tuple<uint, long>>();
            private bool started, delivered;
            private int missing;
            internal Feed(string source) { name = source; }

            internal bool Accept(IEnumerable<ChatToast> items, bool enabled, bool muted)
            {
                if (!enabled)
                {
                    delivered = started = false; missing = 0;
                    active.Clear(); order.Clear(); seen.Clear();
                    return false;
                }
                var now = new HashSet<Tuple<uint, long>>(items.Where(n => n.Source == name)
                    .Select(n => Tuple.Create(n.Id, n.CreatedUtc.Ticks)));
                // Seed existing Windows notifications without re-announcing a backlog.
                var arrivals = now.Where(key => !seen.Contains(key)).ToArray();
                bool changed = false;
                if (started && arrivals.Length > 0)
                {
                    changed = Messages.UpdateChat(name, true, muted);
                    if (!delivered) active.Clear();
                    delivered = true;
                    active.UnionWith(arrivals);
                }
                else if (!started) active.UnionWith(now);
                foreach (var key in arrivals) { seen.Add(key); order.Enqueue(key); }
                // Keep a bounded set of retired keys across intermittent Windows snapshots.
                while (order.Count > now.Count + 256)
                {
                    var key = order.Dequeue();
                    if (now.Contains(key)) order.Enqueue(key);
                    else seen.Remove(key);
                }
                if (active.Overlaps(now)) missing = 0;
                else if (missing < 2)
                {
                    if (missing == 1)
                    {
                        changed |= Messages.UpdateChat(name, false, true);
                        active.Clear();
                    }
                    missing++;
                }
                if (active.Count > now.Count + 256) active.IntersectWith(now);
                started = true;
                return changed;
            }
        }

        private readonly Feed qqFeed = new Feed("QQ"), wechatFeed = new Feed("微信");

        internal bool Accept(IEnumerable<ChatToast> items, bool qq, bool wechat, bool muted)
        {
            var list = items.ToList();
            bool changed = qqFeed.Accept(list, qq, muted);
            return wechatFeed.Accept(list, wechat, muted) || changed;
        }
    }

    internal sealed class ChatBridge
    {
        private static readonly string ConfigFile = Path.Combine(Profile.Home, "chat-sources.txt");
        private readonly WindowsToasts windows = new WindowsToasts();
        private ChatTracker tracker = new ChatTracker();
        private long due;
        private int generation;
        private bool polling, paused;
        internal bool QQ { get; private set; }
        internal bool WeChat { get; private set; }
        internal bool Phone { get; private set; }
        internal bool Enabled { get { return QQ || WeChat; } }
        internal bool Configuring { get; private set; }
        internal bool Failed { get; private set; }
        internal string Status { get; private set; }

        internal ChatBridge()
        {
            Status = "尚未接入 · 开启后只接收新的系统通知";
            try
            {
                if (!File.Exists(ConfigFile) || new FileInfo(ConfigFile).Length > 32) return;
                var flags = File.ReadAllText(ConfigFile);
                if (flags.Length != 3 || flags.Any(c => c != '0' && c != '1')) return;
                QQ = flags[0] == '1';
                WeChat = flags[1] == '1';
                Phone = Enabled && flags[2] == '1';
                if (Enabled) Status = "正在检查 Windows 通知权限…";
            }
            catch (IOException) { Problem("无法读取通知偏好，已停止接收。"); }
            catch (UnauthorizedAccessException) { Problem("无法读取通知偏好，已停止接收。"); }
        }

        private void Problem(string message)
        {
            paused = Failed = true;
            Status = message;
        }

        internal async Task ConfigureAsync(bool qq, bool wechat, bool phone)
        {
            if (Configuring) return;
            Configuring = true;
            generation++;
            phone &= qq || wechat;
            try
            {
                if (qq || wechat)
                {
                    Status = "请在 Windows 中允许通知访问…";
                    var error = await windows.RequestAsync();
                    if (error != null) { Problem(error); return; }
                }
                Messages.WriteSetting(ConfigFile, (qq ? "1" : "0") + (wechat ? "1" : "0") + (phone ? "1" : "0"));
                QQ = qq; WeChat = wechat; Phone = phone;
                paused = Failed = false;
                tracker = new ChatTracker();
                due = 0;
                Status = Enabled ? "正在连接 Windows 通知中心…" : "已断开 · 不再读取系统通知";
            }
            catch (IOException) { Problem("偏好未保存，请检查文件后重试。"); }
            catch (UnauthorizedAccessException) { Problem("偏好未保存，请检查目录权限。"); }
            catch (InvalidOperationException) { Problem("此系统暂时无法授权通知访问。"); }
            finally { Configuring = false; }
        }

        internal async void Poll(long now, Func<bool> muted, Action changed)
        {
            if (!Enabled || paused || polling || Configuring || now < due) return;
            polling = true;
            int version = generation;
            due = now + 3000;
            try
            {
                var items = await windows.SnapshotAsync(Phone);
                if (version != generation) return;
                var target = tracker;
                bool silent = muted(), qq = QQ, wechat = WeChat;
                bool updated = await Task.Run(() => target.Accept(items, qq, wechat, silent));
                if (version != generation) return;
                var counts = new List<string>();
                if (qq) counts.Add("QQ " + items.Count(n => n.Source == "QQ"));
                if (wechat) counts.Add("微信 " + items.Count(n => n.Source == "微信"));
                Status = "已连接 · 通知中心现有 " + String.Join(" 条、", counts) + " 条";
                if (updated) changed();
            }
            catch (InvalidOperationException e) { if (version == generation) Problem(e.Message); }
            catch (IOException) { if (version == generation) Problem("本地消息暂时无法保存，请重试。"); }
            catch (UnauthorizedAccessException) { if (version == generation) Problem("无法写入消息目录，请检查权限。"); }
            finally { polling = false; }
        }
    }
}
