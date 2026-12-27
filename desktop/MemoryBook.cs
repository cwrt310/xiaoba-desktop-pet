using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace XiaobaDesktop
{
    internal sealed class MemoryItem
    {
        internal readonly string Id, Text;
        internal readonly DateTime CreatedUtc;

        internal MemoryItem(string id, string text, DateTime utc)
        {
            Id = id;
            Text = text;
            CreatedUtc = DateTime.SpecifyKind(utc, DateTimeKind.Utc);
        }
    }

    // Only explicit edits by the desktop user change this file. Recall has no side effects.
    internal sealed class MemoryBook
    {
        private static readonly string FileName = Path.Combine(Profile.Home, "memory.json");
        private const int Limit = 64;
        private const int MaxBytes = 65536;
        private const string ReadError = "记忆文件暂时无法读取，请检查文件后重新打开。";
        private List<MemoryItem> items = new List<MemoryItem>();
        private string snapshot;
        internal bool Unavailable { get; private set; }
        internal IEnumerable<MemoryItem> Items { get { return items.OrderByDescending(i => i.CreatedUtc); } }

        private static bool Valid(string text)
        {
            if (String.IsNullOrWhiteSpace(text) || text.Length > 120 || text.Any(Char.IsControl) ||
                text.Contains('\u2028') || text.Contains('\u2029')) return false;
            // Normalize rejects isolated surrogates and other invalid code points.
            // Check on both input paths so a bad record cannot break future searches.
            try { text.Normalize(NormalizationForm.FormKC); }
            catch (ArgumentException) { return false; }
            return true;
        }

        private static string ReadFile()
        {
            try
            {
                using (var file = new FileStream(FileName, FileMode.Open, FileAccess.Read, FileShare.Read))
                using (var reader = new StreamReader(file, new UTF8Encoding(false, true), false))
                {
                    if (file.Length > MaxBytes) throw new IOException("Memory file too large.");
                    return reader.ReadToEnd();
                }
            }
            catch (FileNotFoundException) { return null; }
            catch (DirectoryNotFoundException) { return null; }
            catch (DecoderFallbackException e) { throw new IOException("Invalid memory encoding.", e); }
        }

        internal MemoryBook()
        {
            try
            {
                snapshot = ReadFile();
                if (snapshot == null) return;
                var json = new JavaScriptSerializer { RecursionLimit = 6, MaxJsonLength = MaxBytes };
                var data = json.DeserializeObject(snapshot.TrimStart('\uFEFF')) as object[];
                if (data == null || data.Length > Limit) throw new FormatException();
                var loaded = new List<MemoryItem>();
                var ids = new HashSet<Guid>();
                foreach (var value in data)
                {
                    var row = value as Dictionary<string, object>;
                    object key, text, ticks;
                    Guid id;
                    if (row == null || row.Count != 3 || !row.TryGetValue("Id", out key) ||
                        !Guid.TryParseExact(key as string, "N", out id) || id == Guid.Empty || !ids.Add(id) ||
                        !row.TryGetValue("Text", out text) || !Valid(text as string) ||
                        !row.TryGetValue("CreatedUtcTicks", out ticks) || !(ticks is long || ticks is int))
                        throw new FormatException();
                    loaded.Add(new MemoryItem((string)key, (string)text, new DateTime(Convert.ToInt64(ticks), DateTimeKind.Utc)));
                }
                items = loaded;
            }
            catch (Exception e)
            {
                if (!(e is IOException || e is UnauthorizedAccessException || e is FormatException ||
                    e is ArgumentException || e is InvalidOperationException || e is OverflowException ||
                    e is InvalidCastException || e is MissingMethodException)) throw;
                Unavailable = true;
            }
        }

        private void Commit(List<MemoryItem> next)
        {
            // The GUI is the sole writer. Refuse to replace a changed or damaged file even
            // if the user edited it outside the app after opening this view.
            if (Unavailable || ReadFile() != snapshot)
            {
                Unavailable = true;
                throw new IOException(ReadError);
            }
            var rows = next.Select(i => new { i.Id, i.Text, CreatedUtcTicks = i.CreatedUtc.Ticks });
            string value = new JavaScriptSerializer().Serialize(rows);
            Messages.WriteSetting(FileName, value);
            snapshot = value;
            items = next;
        }

        internal string Save(string text, DateTime utc)
        {
            return Store(null, text, utc);
        }

        internal string Update(string id, string text, DateTime utc)
        {
            if (String.IsNullOrEmpty(id)) return "找不到这条记忆。";
            return Store(id, text, utc);
        }

        private string Store(string id, string text, DateTime utc)
        {
            if (Unavailable) return ReadError;
            if (!Valid(text)) return "请用一行写下 1 到 120 个字符。";
            text = text.Trim();
            if (id != null && !items.Any(i => i.Id == id)) return "找不到这条记忆。";
            if (items.Any(i => i.Text == text)) return "这条内容已经记住了。";
            if (id == null && items.Count >= Limit) return "记忆已满 64 条，请先移除一条。";
            var next = items.Where(i => i.Id != id).ToList();
            // Stable ordering also resolves identical timestamps after a restart.
            next.Insert(0, new MemoryItem(id ?? Guid.NewGuid().ToString("N"), text, utc));
            try { Commit(next); }
            catch (IOException) { return Unavailable ? ReadError : "没能保存记忆，请稍后重试。"; }
            catch (UnauthorizedAccessException) { return "没有写入记忆文件的权限。"; }
            return null;
        }

        internal void Remove(string id)
        {
            if (Unavailable) throw new IOException(ReadError);
            if (items.Any(i => i.Id == id)) Commit(items.Where(i => i.Id != id).ToList());
        }

        internal void Clear()
        {
            if (Unavailable) throw new IOException(ReadError);
            if (items.Count > 0) Commit(new List<MemoryItem>());
        }

        // Keep each subject distinct: “我叫什么” must not retrieve a project's name.
        private const string Name = @"名叫|名字|名称|叫(?:什么|啥)?(?:名字|做)?|(?<=项目)名(?=是|为|\s|[?:。]|$)";
        private static readonly Regex Filler = new Regex(
            @"请问|请?告诉我|你?还?记得|记不记得|关于|有没有|有什么|什么时候|什么|哪[个些天里]|" +
            @"几月几[日号]|几[点号]|几分钟|多长时间|多久|多少|何时|(?<=专注|休息)(?:时长|时间)|[我的是吗呢啥呀啊]");
        private static readonly Regex Words = new Regex(@"[\u3400-\u9fff]+|[^\W_\u3400-\u9fff]+(?:\+\+|#)?|[\ud800-\udbff][\udc00-\udfff]");

        private static string[] Terms(string text)
        {
            text = text.Normalize(NormalizationForm.FormKC).ToLowerInvariant();
            text = Regex.Replace(text, "我(?:的)?(?:" + Name + ")", " 姓名 ");
            text = Regex.Replace(text, Name, " 名称 ");
            text = Regex.Replace(text, "最喜欢|喜爱|偏爱|最爱", "喜欢");
            text = Regex.Replace(text, "不(?:太|怎么|再)?喜欢", "讨厌");
            return Words.Matches(Filler.Replace(text, " ")).Cast<Match>().Select(m => m.Value).Distinct().ToArray();
        }

        private static int Score(string[] query, string text)
        {
            string[] words = Terms(text);
            int score = 0;
            foreach (string term in query)
            {
                if (words.Contains(term)) { score += 3; continue; }
                // Keep identifiers whole (AI must not match mail). For Chinese, allow
                // separated words only when matching pairs cover all characters
                // and at least 2/3 of adjacent pairs agree.
                if (term[0] < '\u3400' || term[0] > '\u9fff') return 0;
                if (words.Any(w => w.Contains(term))) { score += 2; continue; }
                if (term.Length < 4) return 0;
                int pairs = 0, covered = 0;
                for (int n = 0; n < term.Length - 1; n++)
                {
                    string pair = term.Substring(n, 2);
                    if (words.Any(w => w.Contains(pair))) { covered = n + 2; pairs++; }
                    if (covered <= n) return 0;
                }
                if (covered < term.Length || 3 * pairs < 2 * (term.Length - 1)) return 0;
                score++;
            }
            return score;
        }

        internal List<MemoryItem> Recall(string question, DateTime utc)
        {
            if (Unavailable || String.IsNullOrWhiteSpace(question)) return new List<MemoryItem>();
            string[] query;
            try { query = Terms(question); }
            catch (ArgumentException) { return new List<MemoryItem>(); }
            if (query.Length == 0) return new List<MemoryItem>();
            return items.Select(i => new { Item = i, Score = Score(query, i.Text) })
                .Where(hit => hit.Score > 0).OrderByDescending(hit => hit.Score)
                .ThenBy(hit => Math.Max(0L, utc.Ticks - hit.Item.CreatedUtc.Ticks))
                .Select(hit => hit.Item).ToList();
        }
    }
}
