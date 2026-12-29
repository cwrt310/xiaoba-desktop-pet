using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using XiaobaDesktop;

internal static class RoomRoutineChecks
{
    private static void Check(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException("Room routine: " + label);
    }

    internal static void Run()
    {
        var room = new RoomRoutine(71);
        for (int i = 0; i < 8; i++)
        {
            room.Mode(true, false); // A normal refresh must not restart the sequence.
            room.Remember("pat");
            Check(room.Next(3) == (i % 4 == 3 ? "tea" : "study"), "focus cycle");
            double rest = room.RestSeconds();
            Check(rest >= 18 && rest <= 28, "focus pause");
        }
        room.Mode(false, true);
        Check(room.Next(1) == "tea", "break starts with tea even after a focus drink");
        double pause = room.RestSeconds();
        Check(pause >= 12 && pause <= 19, "break pause");
        room.Mode(false, true);
        Check(room.Next(0) == "nap", "break continues with a nap");
        room.Mode(true, false);
        Check(room.Next(3) == "study", "new focus session");
        room.Mode(false, false);
        foreach (var key in new[] { "tea", "study", "nap", "waving", "invite", "pat" })
        {
            room.Remember(key);
            Check(room.RestSeconds() >= 10 && room.Next(0) != key, "space after " + key);
        }
        for (int i = 0; i < 32; i++)
        {
            room.Remember(i%2==0 ? "waving" : "greet");
            for (int j = 0; j < 2; j++)
            {
                string next = room.Next(1);
                Check(next != "waving" && next != "invite", "quiet after a manual wave");
            }
        }

        var morning = Sample(0);
        var day = Sample(1);
        var dusk = Sample(2);
        var night = Sample(3);
        Check(morning["tea"] > day["tea"] && day["study"] > dusk["study"] &&
            morning["nap"] < dusk["nap"] && dusk["nap"] < night["nap"], "time of day");
        Check(day["invite"] > 0 && day["waving"] > 0 && day["invite"] + day["waving"] < 256,
            "occasional greetings");
        Check(night["invite"] == 0 && night["waving"] == 0, "quiet nights");
        CheckPreferences();
        CheckKeepsakes();
    }

    private static byte[] Snapshot(RoomScene room,Int32Rect region)
    {
        room.Measure(new Size(600,300));
        room.Arrange(new Rect(0,0,600,300));
        room.UpdateLayout();
        var image=new RenderTargetBitmap(600,300,96,96,PixelFormats.Pbgra32);
        image.Render(room);
        var pixels=new byte[region.Width*region.Height*4];
        image.CopyPixels(region,pixels,region.Width*4,0);
        return pixels;
    }

    private static void CheckKeepsakes()
    {
        var motions=Animation.Load();
        var room=new RoomScene(motions,delegate { });
        room.Configure(12,0,0,false,false);
        room.SetVisitDays(2);
        room.Greet();
        Check(room.Resting,"heart wave locked");
        room.SetVisitDays(3);
        room.Greet();
        Check(room.Activity=="greet" && !room.Walking,"manual heart wave in place");
        double duration=motions["waving"].DurationMs("waving")/1000.0;
        room.Advance(duration*.62);
        var overhead=new Int32Rect(216,70,146,52);
        var hearts=Snapshot(room,overhead);
        room.SetVisitDays(0);
        Check(!hearts.SequenceEqual(Snapshot(room,overhead)),"reset clears the heart burst");
        room.Advance(60);
        Check(room.Resting,"quiet room stays idle");

        var hair=new Int32Rect(245,119,48,46);
        var plain=Snapshot(room,hair);
        room.SetVisitDays(6);
        room.ShowRibbon(true);
        room.SetVisitDays(7);
        Check(plain.SequenceEqual(Snapshot(room,hair)),"ribbon starts off even after a locked request");
        room.ShowRibbon(true);
        Check(!plain.SequenceEqual(Snapshot(room,hair)),"ribbon visible on day seven");
        room.ShowRibbon(false);
        Check(plain.SequenceEqual(Snapshot(room,hair)),"removing the ribbon restores the pose");
        room.SetVisitDays(13);
        var shelf=new Int32Rect(64,68,43,40);
        var wall=Snapshot(room,shelf);
        room.SetVisitDays(14);
        Check(!wall.SequenceEqual(Snapshot(room,shelf)),"whale appears on day fourteen");
        room.ShowRibbon(true);
        room.SetVisitDays(0);
        Check(wall.SequenceEqual(Snapshot(room,shelf)) && plain.SequenceEqual(Snapshot(room,hair)),
            "reset clears both decorations");

        room.SetVisitDays(14);
        room.Act("nap");
        room.Advance(3);
        var bed=new Int32Rect(361,100,239,185);
        var asleep=Snapshot(room,bed);
        room.ShowRibbon(true);
        Check(asleep.SequenceEqual(Snapshot(room,bed)),"no floating ribbon beside the bed");
        room.Greet();
        Check(room.Activity=="nap","heart wave waits for wake-up");
        room.Advance(.8);
        Check(room.Activity=="greet" && room.Position==475,"heart wave after waking");
        room.Act("play");
        room.Greet();
        Check(room.Playing && room.Activity=="play","greeting never interrupts a game");
        var game=Snapshot(room,bed);
        room.ShowRibbon(false);
        Check(game.SequenceEqual(Snapshot(room,bed)),"ribbon stays out of the game");
        room.EndGame();
    }

    private static Dictionary<string, int> Sample(int period)
    {
        var room = new RoomRoutine(123);
        var counts = new Dictionary<string, int>();
        foreach (var key in new[] { "study", "tea", "nap", "waving", "invite" }) counts[key] = 0;
        string last = null;
        int greeting = -3;
        for (int i = 0; i < 1024; i++)
        {
            string next = room.Next(period);
            Check(next != last && counts.ContainsKey(next), "varied automatic choices");
            if (next == "waving" || next == "invite")
            {
                Check(i - greeting >= 3, "space between greetings");
                greeting = i;
            }
            counts[next]++;
            last = next;
        }
        return counts;
    }

    private static void CheckPreferences()
    {
        var history = new List<RoomDay>();
        for (int i = 0; i < 20; i++)
            history.Add(new RoomDay(new DateTime(2026, 1, 1).AddDays(i), i + 1, 0, 0, RoomDay.TeaBit | RoomDay.PatBit));
        int teas = 0, waves = 0, afterTea = 0;
        for (int seed = 0; seed < 512; seed++)
        {
            var learned = new RoomRoutine(seed);
            learned.Learn(history);
            string next = learned.Next(1);
            string plain = new RoomRoutine(seed).Next(1);
            teas += (next == "tea" ? 1 : 0) - (plain == "tea" ? 1 : 0);
            waves += (next == "waving" ? 1 : 0) - (plain == "waving" ? 1 : 0);
            var reset = new RoomRoutine(seed);
            reset.Learn(history);
            reset.Learn(new RoomDay[0]);
            Check(reset.Next(1) == plain, "empty journal clears preferences");
            var manual = new RoomRoutine(seed);
            manual.Remember("tea");
            if (manual.Next(3) == "nap") afterTea++;
        }
        Check(teas > 0 && teas < 80 && waves > 0 && waves < 50, "small preference for tea and greetings");
        Check(afterTea > 384 && afterTea < 512, "usually settles down after evening tea");
    }
}
