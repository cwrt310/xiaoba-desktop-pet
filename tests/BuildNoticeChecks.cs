using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using XiaobaDesktop;

internal static class BuildNoticeChecks
{
    private const string Flag = "--build-result";

    private static void Check(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException("Build notifications: " + label);
    }

    internal static void Run()
    {
        var cache = new Dictionary<string, HistoryEntry>();
        var config = AssistantOptions.Load();
        Check(!config.Build && Program.Main(new[] { Flag, "0" }) == 0 &&
            Program.Main(new[] { Flag, "1", "demo" }) == 0 && Messages.LoadHistory(cache).Count == 0,
            "disabled by default, neither result leaves mail");
        Check(Program.Main(new[] { Flag, "bad" }) == 2, "disabled senders still validate input");

        config.Build = true;
        config.Save();
        Messages.SetQuiet(DateTime.UtcNow.AddHours(1));
        Check(Program.Main(new[] { Flag }) == 2 &&
            Program.Main(new[] { Flag, "1", "demo", "PRIVATE" }) == 2, "only exit code and optional project");
        foreach (string invalid in new[] { "", " 1", "1 ", "-0", "+1", "01", "1.0", "0x1", "1\n", "1\0",
            "１", "2147483648", "-2147483649" })
            Check(Program.Main(new[] { Flag, invalid }) == 2, "reject noncanonical or out-of-range code");
        foreach (string invalid in new[] { "", " ", " app", "app ", "--url", "../app", @"C:\src", "app\nlog",
            "app\tlog", "app\u202elog", "app|other", "app;other", "...", new string('a', 49) })
            Check(Program.Main(new[] { Flag, "0", invalid }) == 2, "reject invalid project");
        Check(Messages.LoadHistory(cache).Count == 0, "invalid calls leave no messages");

        Notice queued;
        Check(Program.Main(new[] { Flag, "0" }) == 0 && Messages.Next(out queued) == null, "quiet success");
        var success = Messages.LoadHistory(cache).Single();
        Check(success.Unread && success.Source == "构建" && success.Title == "构建成功" &&
            success.State == "review" && success.Body == "退出码 0" && success.Notice.SourceLink() == null,
            "unnamed success is unread in history only");

        Messages.SetQuiet(DateTime.MinValue);
        var focus = new FocusClock();
        focus.Start(5, "", false, DateTime.UtcNow);
        const string project = "小巴 C++_v2.0-beta";
        Check(Program.Main(new[] { Flag, "-2147483648", project }) == 0 &&
            Messages.Next(out queued) == null, "focus suppresses even a build failure");
        var failure = Messages.LoadHistory(cache).Single(e => e.Failed);
        Check(failure.Unread && failure.Source == "构建" && failure.Title == "构建失败 · " + project &&
            failure.Body == "退出码 -2147483648" && failure.Notice.SourceLink() == null, "named failure in history");
        focus.Cancel();

        // Hold the isolated GUI mutex on a different thread from the sender.
        using (var running = new Mutex(false, Profile.Channel))
        {
            Check(running.WaitOne(0), "test channel available");
            try
            {
                string name = new string('项', 48);
                Check(Task.Run(() => Program.Main(new[] { Flag, "2147483647", name })).Result == 0 &&
                    Messages.Next(out queued) != null && queued.NeedsAttention && queued.title == "构建失败 · " + name,
                    "normal delivery queues one failure for the running pet");
            }
            finally { running.ReleaseMutex(); }
        }

        config.Build = false;
        config.Save();
        Messages.SetQuiet(DateTime.UtcNow.AddHours(1));
        Check(Program.Main(new[] { Flag, "1" }) == 0 && Messages.LoadHistory(cache).Count == 3,
            "disabling again stops delivery and preserves history");
        Check(Program.Main(new[] { "--notify", "构建", "手动", "测试" }) == 0 &&
            Messages.LoadHistory(cache).Count == 4, "independent manual notifications still work");
    }
}
