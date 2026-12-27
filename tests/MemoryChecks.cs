using System;
using System.IO;
using System.Linq;
using XiaobaDesktop;

internal static class MemoryChecks
{
    private static readonly string MemoryFile = Path.Combine(Profile.Home, "memory.json");
    private static readonly DateTime Now = new DateTime(2025, 2, 18, 12, 0, 0, DateTimeKind.Utc).AddTicks(37);

    private static void Check(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException("Memory: " + label);
    }

    private static void ExpectBlocked(Action action)
    {
        try { action(); }
        catch (IOException) { return; }
        catch (UnauthorizedAccessException) { return; }
        throw new InvalidOperationException("Memory: expected write failure");
    }

    internal static void Run()
    {
        Check(Profile.Home == Environment.GetEnvironmentVariable("XIAOBA_TEST_PROFILE") &&
            !Directory.EnumerateFileSystemEntries(Profile.Home).Any(), "requires an empty test profile");
        var book = new MemoryBook();
        Check(!book.Unavailable && !book.Items.Any() && !book.Recall("项目", Now).Any(), "initially empty");
        foreach (string bad in new[] { null, "", " ", "分\n行", "\u2028", "bad\ud800", "bad\uffff", new string('甲', 121) })
            Check(book.Save(bad, Now) != null, "reject invalid input");
        Check(!File.Exists(MemoryFile), "no writes on read, invalid input or empty startup");
        CheckSearch(book);
        CheckEdits();
        CheckBounds();
        CheckFailures();
    }

    private static void CheckSearch(MemoryBook book)
    {
        const string project = "项目名称是小巴";
        const string exact = "小巴项目的截止时间是周五";
        Check(book.Save(project, Now.AddYears(-2)) == null &&
            book.Save(exact, Now.AddYears(-1)) == null &&
            book.Save("小巴的试验项目明天开会", Now) == null &&
            book.Save("我的猫叫团子", Now) == null && book.Save("我叫小林", Now) == null &&
            book.Save("我喜欢喝乌龙茶", Now) == null && book.Save("我不喜欢喝汽水", Now) == null &&
            book.Save("默认专注40分钟", Now) == null && book.Save("我不太喜欢喝薄荷茶", Now) == null &&
            book.Save("邮箱 Mail", Now) == null && book.Save("项目的代码在 GitHub", Now) == null,
            "insert test items");
        string before = File.ReadAllText(MemoryFile);
        book = new MemoryBook();
        Check(book.Items.Count() == 11 && book.Items.First().CreatedUtc == Now &&
            book.Items.First().CreatedUtc.Kind == DateTimeKind.Utc, "restore UTC with tick precision");
        Check(book.Recall("我的项目叫什么", Now).Single().Text == project &&
            book.Recall("我的项目名是什么", Now).Single().Text == project &&
            book.Recall("你还记得我的项目叫什么名字吗？", Now).Single().Text == project &&
            book.Recall("我叫什么？", Now).Single().Text == "我叫小林" &&
            book.Recall("我的猫的名字是什么？", Now).Single().Text == "我的猫叫团子", "distinguish name subjects");
        Check(book.Recall("我最喜欢喝什么？", Now).Single().Text == "我喜欢喝乌龙茶", "avoid negated preference");
        Check(book.Recall("默认专注多久", Now).Single().Text == "默认专注40分钟" &&
            book.Recall("我的专注时长是多少", Now).Single().Text == "默认专注40分钟" &&
            book.Recall("小巴项目什么时候截止？", Now).Single().Text == exact, "duration and date questions");
        Check(book.Recall("ＧｉｔＨｕｂ 项目", Now).Single().Text.Contains("GitHub"), "full-width identifiers and Chinese");
        var hits = book.Recall("小巴项目", Now);
        Check(hits.Count >= 2 && hits.First().Text == exact && hits.Any(i => i.Text.Contains("试验")),
            "contiguous phrase outranks newer separated character pairs");
        foreach (string question in new[] { null, "", "？", "bad\uffff", "你还记得什么吗", "项目 预算",
            "我的狗叫什么", "AI", "明天天气预报", "小巴项目的截止地点" })
            Check(!book.Recall(question, Now).Any(), "abstain on insufficient evidence");
        Check(File.ReadAllText(MemoryFile) == before && Directory.GetFiles(Profile.Home).Length == 1,
            "queries are never recorded");
    }

    private static void CheckEdits()
    {
        var book = new MemoryBook();
        string id = book.Items.Single(i => i.Text.Contains("乌龙茶")).Id;
        Check(book.Save(" 我叫小林 ", Now) != null && book.Update(id, "我叫小林", Now) != null &&
            book.Update(id, "我喜欢喝乌龙茶", Now) != null && book.Update(id, "", Now) != null &&
            book.Update(null, "未知", Now) != null && book.Update("missing", "未知", Now) != null,
            "reject duplicate, empty, unchanged or missing edit targets");
        Check(book.Update(id, "我喜欢喝雪梨汁", Now) == null && book.Save("我喜欢喝牛奶", Now) == null,
            "edit then save with identical timestamps");
        book = new MemoryBook();
        Check(book.Items.First().Text == "我喜欢喝牛奶" && book.Items.Skip(1).First().Id == id &&
            book.Recall("我喜欢喝什么", Now).First().Text == "我喜欢喝牛奶" &&
            !book.Recall("乌龙茶", Now).Any(), "preserve insertion order and replace old content");
        Check(book.Update(id, "我喜欢喝豆浆", Now.AddTicks(1)) == null &&
            book.Items.First().Id == id && book.Items.First().CreatedUtc == Now.AddTicks(1) &&
            book.Recall("我喜欢喝什么", Now.AddTicks(2)).First().Id == id, "edit freshness breaks ties");
        book.Remove(id);
        Check(!new MemoryBook().Recall("豆浆", Now).Any() && !File.ReadAllText(MemoryFile).Contains("豆浆"),
            "remove survives restart");
        book.Clear();
        Check(!new MemoryBook().Items.Any() && File.ReadAllText(MemoryFile) == "[]", "clear removes all text");
    }

    private static void CheckBounds()
    {
        var book = new MemoryBook();
        Check(book.Save("茶", Now) == null && book.Save(new string('<', 120), Now) == null &&
            book.Save("猫🐱", Now) == null, "accept limits, escaped text and surrogate pairs");
        for (int n = 0; n < 61; n++) Check(book.Save("记忆 " + n, Now) == null, "fill all slots");
        string id = book.Items.Last().Id;
        Check(book.Save("不能覆盖", Now) != null && book.Items.Last().Id == id &&
            book.Update(id, "可以编辑", Now) == null, "no eviction and edits still work at capacity");
        book = new MemoryBook();
        Check(book.Items.Count() == 64 && book.Items.First().Id == id && book.Items.Any(i => i.Text == "猫🐱"),
            "restore full file");
        book.Clear();
    }

    private static void CheckFailures()
    {
        var book = new MemoryBook();
        Check(book.Save("原内容", Now) == null, "seed disk-failure test");
        string original = File.ReadAllText(MemoryFile);
        string id = book.Items.Single().Id;
        using (File.Open(MemoryFile, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Check(book.Save("未保存", Now) != null && book.Update(id, "未更新", Now) != null, "replacement denied");
            ExpectBlocked(() => book.Remove(id));
            ExpectBlocked(() => book.Clear());
        }
        Check(book.Items.Single().Text == "原内容" && File.ReadAllText(MemoryFile) == original &&
            Directory.GetFiles(Profile.Home).Length == 1, "failed writes preserve file and memory without temp files");
        using (File.Open(MemoryFile, FileMode.Open, FileAccess.Read, FileShare.None))
            Check(new MemoryBook().Unavailable, "unreadable file is not empty");
        Check(book.Update(id, "重试成功", Now) == null, "retry after unlock");
        File.WriteAllText(MemoryFile, "[");
        Check(book.Save("不覆盖", Now) != null && File.ReadAllText(MemoryFile) == "[", "preserve edits outside the app");

        string row = original.Substring(1, original.Length - 2);
        foreach (string bad in new[] { "", "[", "null", "{}", "[null]", "[" + row + "," + row + "]",
            "[" + row + ",null]", "[" + String.Join(",", Enumerable.Repeat(row, 65)) + "]",
            original.Replace("原内容", ""), original.Replace(id, "invalid"), original.Replace(Now.Ticks.ToString(), "-1"),
            original.Replace(Now.Ticks.ToString(), "1.5"), new string('x', 65537) })
        {
            File.WriteAllText(MemoryFile, bad);
            book = new MemoryBook();
            Check(book.Unavailable && !book.Items.Any() && !book.Recall("内容", Now).Any() &&
                book.Save("不写入", Now) != null && book.Update(id, "不改动", Now) != null, "reject malformed data as a unit");
            ExpectBlocked(() => book.Remove(id));
            ExpectBlocked(() => book.Clear());
            Check(File.ReadAllText(MemoryFile) == bad, "preserve damaged file");
        }
        var invalidBytes = new byte[] { 91, 255, 93 };
        File.WriteAllBytes(MemoryFile, invalidBytes);
        book = new MemoryBook();
        Check(book.Unavailable && book.Save("不覆盖", Now) != null &&
            File.ReadAllBytes(MemoryFile).SequenceEqual(invalidBytes), "preserve invalid UTF-8");
    }
}
