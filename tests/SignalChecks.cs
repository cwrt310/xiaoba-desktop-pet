using System;
using XiaobaDesktop;

internal static class SignalChecks
{
    private static void Check(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException("Desktop signals: " + label);
    }

    private enum Mode { AlarmsOnly = 2 }
    private sealed class Policy
    {
        public static bool IsSupported { get; set; }
        public static int Calls;
        public static Policy GetDefault() { Calls++; return new Policy(); }
        public bool IsFocusActive { get { return true; } }
        public Mode NotificationMode { get { return Mode.AlarmsOnly; } }
        public int Unavailable { get { throw new UnauthorizedAccessException(); } }
    }

    internal static void Run()
    {
        CheckSyntheticReadings();
        // Exercise native marshalling without assuming an interactive test session.
        var live = DesktopSignals.Sample();
        Check(live.IdleSeconds >= 0 && !String.IsNullOrEmpty(live.Description), "native sample");
    }

    internal static void CheckSyntheticReadings()
    {
        var ready = DesktopSignals.FromReadings(5000, 50999, 5);
        Check(ready.IdleKnown && ready.IdleSeconds == 45 && ready.CanNotify &&
            ready.Description.Contains("空闲 45 秒"), "whole seconds, available desktop");
        Check(DesktopSignals.FromReadings(0x7ffffc18u, 0x80000000u, 5).IdleSeconds == 1,
            "signed tick transition");
        Check(DesktopSignals.FromReadings(UInt32.MaxValue - 1499, 500, 5).IdleSeconds == 2,
            "32-bit uptime wrap");
        var recent = DesktopSignals.FromReadings(0, 999, 5);
        Check(recent.IdleKnown && recent.IdleSeconds == 0, "zero timestamp is valid");
        var future = DesktopSignals.FromReadings(101, 100, 5);
        Check(!future.IdleKnown && future.IdleSeconds == 0, "future input is not a long absence");
        Check(!DesktopSignals.FromReadings(0, 0x80000000u, 5).IdleKnown, "ambiguous half cycle");

        for (int state = 1; state <= 7; state++)
        {
            var sample = DesktopSignals.FromReadings(null, 10000, state);
            Check(!sample.IdleKnown && sample.IdleSeconds == 0 && sample.Description.Contains("空闲时长未知"),
                "missing input timestamp");
            Check(sample.NotificationKnown && sample.CanNotify == (state == 5) &&
                sample.Locked == (state == 1) && sample.Fullscreen == (state == 3) &&
                sample.Presenting == (state == 4) && sample.Busy == (state == 2 || state == 6 || state == 7),
                "shell state " + state);
        }

        foreach (int state in new[] { -1, 0, 8 })
        {
            var sample = DesktopSignals.FromReadings(1000, 31000, state);
            Check(!sample.NotificationKnown && !sample.CanNotify && !sample.Locked &&
                sample.IdleKnown && sample.IdleSeconds == 30, "unavailable shell or unknown state");
        }

        var type = new Lazy<Type>(() => typeof(Policy));
        Policy.IsSupported = false;
        Policy.Calls = 0;
        Check(DesktopSignals.ReadPolicy(new Lazy<Type>(() => null), "IsFocusActive") == null &&
            DesktopSignals.ReadPolicy(type, "MissingProperty") == null &&
            DesktopSignals.ReadPolicy(type, "IsFocusActive") == null && Policy.Calls == 0,
            "missing and unsupported APIs never open a manager");
        Policy.IsSupported = true;
        Check(DesktopSignals.ReadPolicy(type, "IsFocusActive") == 1 &&
            DesktopSignals.ReadPolicy(type, "Unavailable") == null &&
            DesktopSignals.ReadPolicy(type, "NotificationMode") == 2, "independent WinRT readings");
        var focus = DesktopSignals.FromReadings(0, 1000, 5, true, 0);
        Check(!focus.CanNotify && focus.Description.Contains("Windows 专注"), "focus with unrestricted toasts");
        foreach (int mode in new[] { 1, 2, 3 })
        {
            var restricted = DesktopSignals.FromReadings(null, 0, 5, false, mode);
            Check(!restricted.CanNotify && !restricted.WindowsFocus &&
                restricted.Description.Contains(mode == 1 ? "优先" : mode == 2 ? "闹钟" : "限制"),
                "toast mode independent of focus " + mode);
        }
        Check(DesktopSignals.FromReadings(0, 1, 5, false, 0).CanNotify &&
            !DesktopSignals.FromReadings(0, 1, 0, false, 0).CanNotify &&
            !DesktopSignals.FromReadings(0, 1, 4, false, 0).CanNotify,
            "unrestricted toast mode never overrides the shell");
    }
}
