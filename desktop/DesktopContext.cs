using System;
using System.Text.RegularExpressions;

namespace XiaobaDesktop
{
    // Raw activity signals and transition times live only for this process.
    internal sealed class DesktopContext
    {
        private readonly Func<DesktopSignals> sample;
        internal readonly PetOptions Options;
        internal bool Suppress { get; private set; }
        internal bool Away { get; private set; }
        internal string Description { get; private set; }
        internal string Reason { get; private set; }
        private bool skipReport;
        private DateTime began;
        private long clearSince = -1;
        private DateTime? reportStart;
        private int generation;
        internal int Generation { get { return generation; } }
        internal bool HasReturn { get { return reportStart.HasValue; } }

        internal DesktopContext(PetOptions options, Func<DesktopSignals> sample)
        {
            Options = options;
            this.sample = sample;
            Reset();
        }

        private void Reset()
        {
            generation++;
            Suppress = Away = false;
            skipReport = false;
            clearSince = -1;
            reportStart = null;
            began = DateTime.MinValue;
            Description = Options.Aware ? "等待 Windows 状态" : "环境感知已关闭";
            Reason = Options.Aware ? "正在检查" : "仅按专注和免打扰设置提醒";
        }

        internal void Configure(bool enabled, int minutes, bool report)
        {
            if (Array.IndexOf(PetOptions.Thresholds, minutes) < 0) throw new ArgumentOutOfRangeException("minutes");
            var next = new PetOptions { Percent = Options.Percent, Automatic = Options.Automatic,
                Prioritize = Options.Prioritize, Aware = enabled, AwayMinutes = minutes, ReturnBrief = report };
            next.Save();
            bool toggle = Options.Aware != enabled;
            Options.Aware = enabled;
            Options.AwayMinutes = minutes;
            Options.ReturnBrief = report;
            if (toggle) Reset();
            if (!report) { reportStart = null; skipReport = true; }
        }

        // Hysteresis uses monotonic milliseconds, not the wall clock used to date notices.
        internal void Observe(DateTime utc, long milliseconds, bool manualQuiet)
        {
            if (!Options.Aware) return;
            var signal = sample();
            Description = signal.Description;
            bool busy = signal.NotificationKnown && !signal.CanNotify;
            bool idle = signal.IdleKnown && signal.IdleSeconds >= 60 * Options.AwayMinutes;
            bool uncertain = !signal.NotificationKnown || (Away && !signal.IdleKnown);
            if (busy || idle || uncertain)
            {
                if (!Suppress)
                {
                    generation++;
                    began = utc;
                    skipReport = false;
                    reportStart = null;
                }
                Suppress = true;
                if (signal.IdleKnown) Away = idle;
                clearSince = -1;
                Reason = busy ? "静默收件，等系统允许后再提醒" :
                    idle ? "已空闲 " + Options.AwayMinutes + " 分钟以上，静默收件" :
                    "等待系统确认恢复，继续静默";
            }
            if (manualQuiet || !Options.ReturnBrief)
            {
                skipReport = true;
                reportStart = null;
            }
            if (!Suppress) { Reason = "按平常设置提醒"; return; }
            if (busy || idle || uncertain) return;
            if (clearSince < 0) clearSince = milliseconds;
            long remaining = 4000 - (milliseconds - clearSince);
            if (remaining > 0)
            {
                Reason = "桌面已恢复，再等 " + (remaining + 999) / 1000 + " 秒确认";
                return;
            }
            Suppress = Away = false;
            clearSince = -1;
            Reason = "桌面可用，按平常设置提醒";
            if (!skipReport && began <= utc) reportStart = began;
        }

        internal DateTime? TakeReturn()
        {
            DateTime? start = reportStart;
            reportStart = null;
            return start;
        }
    }

    // Only explicit, whole-line declarations can change a timer preset.
    internal sealed class MemoryPreferences
    {
        internal int Focus = 25, Break = 5;
        internal bool HasFocus, HasBreak;
        private static readonly Regex Preset = new Regex(
            @"\A默认(?<kind>专注|休息)\s*(?<minutes>[1-9][0-9]{0,2})\s*分钟[。]?\z");

        internal static MemoryPreferences From(MemoryBook book)
        {
            var p = new MemoryPreferences();
            foreach (var item in book.Items)
            {
                var match = Preset.Match(item.Text);
                if (!match.Success) continue;
                int minutes = Int32.Parse(match.Groups["minutes"].Value);
                if (minutes > 120) continue;
                if (match.Groups["kind"].Value == "专注")
                {
                    if (!p.HasFocus) { p.Focus = minutes; p.HasFocus = true; }
                }
                else if (!p.HasBreak) { p.Break = minutes; p.HasBreak = true; }
            }
            return p;
        }

        internal static string Check(string text)
        {
            text = text.Trim();
            if (!text.StartsWith("默认专注", StringComparison.Ordinal) && !text.StartsWith("默认休息", StringComparison.Ordinal))
                return null;
            var match = Preset.Match(text);
            return match.Success && Int32.Parse(match.Groups["minutes"].Value) <= 120
                ? null : "请用 1 到 120 分钟，例如「默认专注40分钟」。";
        }

        internal string Expand(string text)
        {
            string phrase = text.Trim().TrimEnd('。', '！', '!');
            if (HasFocus && (phrase == "专注" || phrase == "开始专注" || phrase == "陪我专注"))
                return "专注" + Focus + "分钟";
            if (HasBreak && (phrase == "休息" || phrase == "开始休息" || phrase == "陪我休息"))
                return "休息" + Break + "分钟";
            return text;
        }
    }
}
