using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using XiaobaDesktop;

internal static class RoomPlacementChecks
{
    private static readonly string FileName = Path.Combine(Profile.Home, "room-placement.txt");
    private static readonly Rect Area = new Rect(-1600, -300, 1600, 900);
    private const string OtherDisplay = @"\\.\DISPLAY99";

    private static void Check(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException("Room placement: " + label);
    }

    internal static void Run()
    {
        Check(Profile.Home == Environment.GetEnvironmentVariable("XIAOBA_TEST_PROFILE") &&
            !Directory.EnumerateFileSystemEntries(Profile.Home).Any(), "requires empty test profile");
        var placement = new RoomPlacement();
        Check(placement.Saved && placement.Bounds(Area) == new Rect(-384, -272, 364, 218) && !File.Exists(FileName),
            "medium by default, no implicit save");
        var origin = new Point(-381.25, 365.5);
        Check(placement.Move(OtherDisplay, Area, origin), "drop on a secondary display");
        placement = new RoomPlacement();
        Check(placement.Display == OtherDisplay && placement.Bounds(Area).TopLeft == origin,
            "fractional DIP margins survive reopening");
        using (File.Open(FileName, FileMode.Open, FileAccess.Read, FileShare.None))
            Check(placement.Move(OtherDisplay, Area, origin), "same position avoids I/O");
        Check(placement.NextSize() && new RoomPlacement().Bounds(Area) == new Rect(-473.25, 319.5, 456, 264),
            "grow away from bottom right");
        var smaller = new Rect(83, 48, 820, 530);
        Check(placement.Bounds(smaller) == new Rect(429.75, 297.5, 456, 264), "changed work area");
        Check(placement.NextSize() && new RoomPlacement().Bounds(Area) == new Rect(-305.25, 403.5, 288, 180),
            "small size remembered");
        Check(placement.Move(OtherDisplay, Area, new Point(-1900, -400)) && placement.NextSize() &&
            new RoomPlacement().Bounds(smaller) == new Rect(83, 48, 364, 218), "clamp drag to upper left");
        var tiny = new Rect(-25, 18, 240, 143);
        Check(tiny.Contains(placement.Bounds(tiny)) && placement.Bounds(Area).Width == 364,
            "temporary clipping never changes preferred size");
        CheckDamage(placement);
        CheckPanel();
    }

    private static void CheckDamage(RoomPlacement placement)
    {
        string valid = File.ReadAllText(FileName);
        using (File.Open(FileName, FileMode.Open, FileAccess.Read, FileShare.Read))
            Check(!placement.NextSize() && !placement.Saved && placement.Bounds(Area).Width == 456,
                "unwritable settings still work locally");
        Check(File.ReadAllText(FileName) == valid && Directory.GetFiles(Profile.Home).Length == 1,
            "failed save preserves original without temporary files");
        Check(placement.NextSize() && placement.Saved && new RoomPlacement().Bounds(Area).Width == 288,
            "next choice retries after unlock");
        foreach (var bad in new[] { "", "2|288|RT|7|9|", "1|123|RB|7|9|", "1|288|RT|NaN|0|",
            "1|288|RT|0|Infinity|", "1|288|LT|-1|4|", "1|456|RB|1|999999|", "1|288|LL|0|4|",
            "1|456|LB|7|8|bad\nname", new string('x', 1025) })
        {
            File.WriteAllText(FileName, bad);
            var damaged = new RoomPlacement();
            Check(!damaged.Saved && damaged.Bounds(Area) == new Rect(-384, -272, 364, 218) && !damaged.NextSize() &&
                File.ReadAllText(FileName) == bad, "ignore and preserve malformed settings");
        }
        File.WriteAllBytes(FileName, new byte[] { 255, 0, 11 });
        Check(!new RoomPlacement().NextSize() && !placement.NextSize() && File.ReadAllBytes(FileName)[0] == 255,
            "new and stale readers preserve invalid bytes");
        File.Delete(FileName);
    }

    private static void CheckPanel()
    {
        // Create two independent panels without showing a desktop window.
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        var sprites = Animation.Load();
        var setup = new RoomPlacement();
        Check(setup.Move(OtherDisplay, Area, new Point(-1580, -283)), "remember an unavailable screen");
        for (int i = 0; i < 2; i++)
        {
            var panel = new CompanionWindow(new Companion(), sprites["idle"].Frames[0], a=>{}, id=>{}, ids=>{},
                lakeMotions:sprites);
            var root = (Grid)panel.Content;
            Action<string> click = name => ((Button)root.FindName(name)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            panel.OpenRoom();
            double width = panel.Width, height = panel.Height;
            Check(!panel.Topmost && panel.WindowStyle == WindowStyle.SingleBorderWindow, "open normally");
            click("RoomFloat");
            var work = SystemParameters.WorkArea;
            Check(panel.Topmost && panel.Width == (i == 0 ? 364 : 456) &&
                work.Contains(new Rect(panel.Left, panel.Top, panel.Width, panel.Height)), "reopen on a visible screen");
            if (i == 0) click("FloatSize");
            click("FloatExpand");
            Check(!panel.Topmost && panel.Width == width && panel.Height == height, "preserve normal panel size");
            click("RoomFloat");
            click("FloatClose");
        }
        Check(new RoomPlacement().Display == OtherDisplay, "fallback never forgets the preferred screen");
    }
}
