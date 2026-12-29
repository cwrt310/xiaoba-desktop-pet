using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Controls;
using XiaobaDesktop;

internal static class RoomLifeChecks
{
    private const double Tick = 1.0 / 30;
    private static readonly string[][] Actions = {
        new[] { "stretch", "groom" },
        new[] { "study", "stretch", "tea" },
        new[] { "rain", "tea" },
        new[] { "fishing", "catch" },
        new[] { "write", "nap" }
    };

    private static void Check(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException("Room life: " + label);
    }

    internal static void Run(string output)
    {
        var motions = Animation.Load();
        Check(Actions.Length == DayRoutine.Names.Length, "missing sequence coverage");
        for (int i = 0; i < Actions.Length; i++) Sequence(NewRoom(motions), i);
        Automatic(motions);
        RainToFocus(NewRoom(motions));
        Interrupt(NewRoom(motions));
        Focus(NewRoom(motions));

        // Ordinary test runs and still-image exports never produce a movie.
        string frames = Environment.GetEnvironmentVariable("XIAOBA_ROUTINE_FRAMES");
        if (Directory.Exists(frames)) Record(NewRoom(motions), frames);
    }

    private static RoomScene NewRoom(Dictionary<string, Animation> motions)
    {
        var room = new RoomScene(motions, delegate(string action) {
            throw new InvalidOperationException("Unrequested room interaction " + action);
        });
        room.Configure(12, 0, 0, false, false);
        return room;
    }

    private static void Step(RoomScene room)
    {
        double before = room.Position;
        room.Advance(Tick);
        Check(Math.Abs(room.Position - before) < 6.2, "jump in position during " + room.Activity);
    }

    private static void Sequence(RoomScene room, int index)
    {
        room.Perform(index);
        var actions = Actions[index];
        for (int step = 0; step < actions.Length; step++)
        {
            string name = actions[step];
            string caption = DayRoutine.Names[index] + "  " + (step + 1) + "/" + actions.Length;
            Check(room.Touring && room.Chapter == caption && room.Activity == name, caption);
            Check(room.ListeningToRain == (index == 2), "weather during " + caption);
            double start = room.Position;
            double target = name == "study" || name == "write" ? room.StudyX : name == "nap" ? 475 :
                name == "tea" ? 235 : name == "fishing" ? 345 : name == "rain" ? 281 : start;
            int walk = 0, gesture = 0;
            while (!room.Resting && walk + gesture < 15 * 30)
            {
                Check(room.Activity == name && room.Chapter == caption, "lost step " + caption);
                if (room.Walking) ++walk;
                else
                {
                    Check(Math.Abs(room.Position - target) < .01, "wrong location for " + name);
                    ++gesture;
                }
                Step(room);
            }
            Check(room.Resting && room.JustFinished == name, "never finished " + name);
            Check((walk > 0) == (start != target), "unexpected walk for " + name);
            Check(Math.Abs(gesture * Tick - PetActivity.Duration(name)) <= Tick + .001, "duration of " + name);
            if (step + 1 == actions.Length) break;

            int pause = 0;
            while (room.Resting && pause < 60)
            {
                Check(room.Touring && room.Chapter == caption, "dropped chapter in pause");
                Step(room);
                ++pause;
            }
            Check(pause >= 12 && pause < 60, "missing or excessive pause after " + name);
        }
        Check(!room.Touring && room.Chapter == null && !room.ListeningToRain, "chapter cleanup");
        room.Advance(60);
        Check(room.Resting && !room.Playing && room.Pats == 0, "unexpected follow-up");
    }

    private static void Automatic(Dictionary<string, Animation> motions)
    {
        foreach (int hour in new[] { 8, 12, 18, 21 })
        {
            var room = NewRoom(motions);
            int index = hour == 8 ? 0 : hour == 21 ? 4 : 1;
            room.Configure(hour, 0, 0, true, false);
            room.Advance(5.9);
            Check(room.Resting, "opened without a rest");
            room.Advance(.2);
            Check(!room.Touring && room.Chapter != null && room.Activity == Actions[index][0],
                "automatic opening at " + hour);
            for (int i = 0; i < 12 * 30 && !room.Resting; ++i) Step(room);
            Check(room.Resting && room.Chapter != null, "automatic pause");
            if (hour < 17)
            {
                room.Advance(1.2);
                Check(room.Activity == Actions[index][1], "automatic continuation");
            }
            // Disable either in the pause or with a gesture in progress.
            room.Configure(hour, 0, 0, false, false);
            Check(room.Chapter == null, "switch left an automatic chapter active");
            for (int i = 0; i < 120; i++)
            {
                room.Advance(.5);
                if (i >= 24) Check(room.Resting && !room.Walking, "automatic activity after disable");
            }
            room.Configure(hour, 0, 0, true, false);
            room.Advance(1);
            Check(!room.Resting, "automatic mode did not resume");
        }
    }

    private static void RainToFocus(RoomScene room)
    {
        room.SetFurniture(0, 0, 0, true);
        room.Configure(8, 0, 0, true, false);
        for (int i = 0; i < 200 && !room.ListeningToRain; ++i) room.Advance(.25);
        Check(room.ListeningToRain && room.Activity == "rain" && !room.Touring,
            "automatic rain when the window is wet");
        room.Advance(2);
        room.Configure(8, 0, 0, true, true);
        Check(room.Activity == "rain" && room.Chapter == null, "finish gesture on focus change");
        for (int i = 0; i < 40 && !room.Resting; ++i) room.Advance(.25);
        Check(room.Resting && room.Rainy && !room.ListeningToRain, "keep weather after chapter");
        for (int i = 0; i < 120 && room.Resting; ++i) room.Advance(.25);
        Check(room.Activity == "study", "focus suppresses pending rain follow-up");
    }

    private static void Interrupt(RoomScene room)
    {
        room.Perform(1);
        room.Advance(.35);
        Check(room.Walking, "approach to desk");
        double position = room.Position;
        room.Act("pat");
        Check(room.Activity == "pat" && room.Position == position && !room.Touring,
            "pat stops a walk without teleporting");
        room.Advance(3);
        room.Perform(3);
        room.Advance(3);
        Check(!room.Walking && room.Activity == "fishing", "cast");
        room.Act("tea");
        room.Advance(.2);
        Check(room.Activity == "fishing" && room.Chapter == null, "allow time to put the rod away");
        room.Act("pat");
        room.Advance(.5);
        Check(room.Activity == "pat" && !room.Walking, "last request wins during release");
        room.Advance(3);
        room.Advance(30);
        Check(room.Resting && room.JustFinished == "pat", "interrupted catch replayed");

        room.Perform(2);
        room.Advance(1);
        room.EndRoutine();
        room.Advance(.8);
        Check(room.Resting && !room.ListeningToRain && room.Chapter == null, "stop during rain");
        room.Perform(0);
        room.Advance(PetActivity.Duration("stretch") + .1);
        Check(room.Resting && room.Touring, "pause before grooming");
        room.EndRoutine();
        room.Advance(5);
        Check(room.Resting && !room.Touring, "stop in pause");

        room.Perform(0);
        room.Advance(PetActivity.Duration("stretch") - .3);
        room.Perform(0);
        room.Advance(1);
        Check(room.Touring && room.Activity=="stretch", "replaying the same chapter restarts its first gesture");
        room.EndRoutine();
        room.Advance(1);

        room.Configure(12, 0, 0, true, false);
        room.Perform(1);
        room.Configure(12, 0, 0, false, false);
        Check(room.Touring, "automatic switch cancelled manual playback");
        room.EndRoutine();
        room.Advance(2);
        Check(room.Resting && room.Chapter == null, "manual playback cleanup");
    }

    private static void Focus(RoomScene room)
    {
        var quiet = new HashSet<string>();
        int turns = 0;
        bool idle = true;
        // Refresh settings once per simulated second as the panel does.
        for (int tick = 0; tick < 30 * 60 * 4; tick++)
        {
            if (tick % 4 == 0) room.Configure(12, 0, 0, true, true);
            room.Advance(.25);
            Check(!room.Playing && room.Pats == 0 && room.Chapter == null, "focus interruption");
            if (!room.Resting)
            {
                string action = room.Activity;
                Check(action == "study" || action == "write" || action == "tea", "during focus " + action);
                quiet.Add(action);
                if (idle) ++turns;
            }
            idle = room.Resting;
        }
        Check(quiet.Count == 3 && turns >= 40 && turns <= 80, "focus pacing");
        room.Configure(12, 0, 0, true, false, true);
        for (int i = 0; i < 60 && !room.Resting; ++i) room.Advance(.25);
        for (int i = 0; i < 100 && room.Resting; ++i) room.Advance(.25);
        Check(room.Activity == "tea", "break after focus");
        Console.WriteLine("30 min focus, {0} quiet gestures", turns);
    }

    private static void Record(RoomScene room, string folder)
    {
        room.SetFurniture(2, 0, 0, false);
        room.SetOutfit(1);
        room.Configure(12, 0, 0, false, false);
        room.SetGrowth(0);
        room.SetFish(new[] { 0 });
        var view = new Viewbox { Child = room };
        room.Perform(1);
        int frame = 0;
        do
        {
            Check(frame < 30 * 40, "recording failed to finish");
            RuntimeChecks.Render(view, 1200, 600, folder, "routine-" + frame.ToString("D4"));
            ++frame;
            Step(room);
        }
        while (room.Touring);
        Check(room.Resting && room.JustFinished == "tea", "incomplete reading sequence");
        RuntimeChecks.Render(view, 1200, 600, folder, "routine-" + frame.ToString("D4"));
        Console.WriteLine("Reading sequence, {0} frames at 30 fps", frame + 1);
    }
}
