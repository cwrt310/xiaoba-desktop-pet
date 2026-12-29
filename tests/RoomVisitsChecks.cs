using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using XiaobaDesktop;

internal static class RoomVisitsChecks
{
    private static readonly string[] Visits = { "watchfish", "tend", "light", "rugrest" };
    private const double Tick = 1.0 / 30;

    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException("Room visits: " + message);
    }

    private static RoomScene NewRoom(Dictionary<string, Animation> motions)
    {
        var room = new RoomScene(motions, delegate(string name) {
            throw new InvalidOperationException("Unexpected interaction " + name);
        });
        room.SetFish(new[] { 0 });
        room.SetGrowth(1);
        room.Configure(12, 0, 0, false, false);
        return room;
    }

    internal static void Run(string output)
    {
        var motions = Animation.Load();
        CheckWatering(NewRoom(motions),output);
        var room = NewRoom(motions);
        var design = new RoomDesign();
        design.Offsets[Furnishing.Tank] = new Vector(-150, 10);
        design.Offsets[Furnishing.Plant] = new Vector(-205, -20);
        design.Offsets[Furnishing.Lamp] = new Vector(-120, 25);
        design.Offsets[Furnishing.Rug] = new Vector(-42, -22);
        room.SetFurniture(design);
        room.Configure(12, 0, 0, false, false);
        var view = new Viewbox { Child = room };
        for (int i = 0; i < Visits.Length; ++i)
        {
            string action = Visits[i];
            room.SetOutfit(i);
            room.Act(action);
            Check(room.Walking && room.Activity == action, "no approach to " + action);
            int moving = 0, acting = 0;
            double duration = PetActivity.Duration(action);
            while (!room.Resting && moving + acting < 15 * 30)
            {
                double x = room.Position, y = room.FootY;
                if (room.Walking) ++moving;
                else
                {
                    Check(Math.Abs(x - room.SeatX(action)) < .01 && Math.Abs(y - room.SeatY(action)) < .01,
                        "missed destination " + action);
                    if (++acting == 76) RuntimeChecks.Render(view, 1200, 600, output, "visit-" + action);
                }
                room.Advance(Tick);
                Check(Math.Abs(room.Position - x) < 6.3 && Math.Abs(room.FootY - y) < 6.3, "jump during " + action);
                Check(!room.Watering && room.FlowerStage == 1 && room.Pats == 0, "interaction credit " + action);
            }
            Check(room.JustFinished == action && Math.Abs(acting * Tick - duration) < Tick + .001, "timing " + action);
            room.Advance(90);
            Check(room.Resting && !room.Walking, "automatic follow-up in silent mode");
            Poses(action, i == 0 ? motions["idle"] : new PetWardrobe(i, motions).DressedIdle());
        }
        room.Act("tend");
        room.Advance(.2);
        double before = room.Position;
        room.Act("pat");
        Check(room.Activity == "pat" && room.Position == before, "walk interruption");
        room.Advance(3);
        room.Act("tend");
        for (int i = 0; i < 180 && room.Walking; ++i) room.Advance(Tick);
        room.Advance(2);
        room.Act("study");
        room.Advance(.2);
        Check(room.Activity == "tend", "put the can away first");
        room.Act("pat");
        room.Advance(.5);
        Check(room.Activity == "pat" && !room.Walking && !room.Watering, "latest request wins");
        Automatic(NewRoom(motions), 12, false, false, 4);
        Automatic(NewRoom(motions), 22, false, false, 2);
        Automatic(NewRoom(motions), 12, true, false, 0);
        Automatic(NewRoom(motions), 12, false, true, 0);
    }

    private static void CheckWatering(RoomScene room,string output)
    {
        for(int stage=0;stage<=3;stage++)
        {
            room.SetGrowth(stage);
            var design=new RoomDesign();
            design.Offsets[Furnishing.Plant]=new Vector(stage%2==0 ? -350 : 155,stage<2 ? -39 : 34);
            room.SetFurniture(design);
            room.Water();
            room.Water();
            while (room.Walking) room.Advance(.02);
            Check(Math.Abs(Math.Abs(room.Position-(397+design.Offsets[Furnishing.Plant].X))-104)<.01,
                "stand beside the plant at either edge");
            room.Advance(2.04);
            Check(room.WaterPending && room.PreviewSeconds==0 && room.FlowerStage==stage,
                "no speculative bloom during the approach or lift");
            room.Advance(.08);
            Check(!room.WaterPending && room.PreviewSeconds==(stage<3 ? 15 : 0) &&
                room.FlowerStage==Math.Min(3,stage+1) && room.Watering,"impact at the pot");
            room.Advance(1.6);
            room.SetGrowth(stage);
            RuntimeChecks.Render(room,600,300,output,"watering-"+stage);
            if(stage<3)
            {
                room.Water();
                Check(room.PreviewSeconds==14 && room.ActualStage==stage && !room.WaterPending,
                    "repeat click cannot extend or stack a preview");
                double x=room.Position;
                room.AdvanceEffects(15);
                Check(!room.Watering && room.FlowerStage==stage && room.Position==x && room.Activity=="tend",
                    "inactive window keeps wall-clock duration without moving the pet");
            }
            room.Advance(9);
        }
        room.SetGrowth(0);
        room.SetFurniture(new RoomDesign());
        room.Water();
        room.Advance(.1);
        room.Act("tea");
        room.Advance(5);
        Check(!room.WaterPending && room.FlowerStage==0 && room.Activity=="tea","tea interrupts the walk");
        room.Water();
        room.Advance(.2);
        Check(room.Activity=="tea" && room.WaterPending && room.PreviewSeconds==0,"finish putting the cup down");
        room.Act("pat");
        room.Advance(1);
        Check(!room.WaterPending && room.FlowerStage==0 && room.Activity=="pat","clear queued watering");
        room.Advance(6);
        room.Water();
        while(room.Walking) room.Advance(.02);
        room.Advance(2);
        room.Act("study");
        room.Advance(.4);
        room.Advance(.5);
        Check(room.Activity=="study" && room.FlowerStage==0 && !room.WaterPending,"no bloom during interrupted outro");
        room.Advance(15);
        room.Water();
        while(room.Walking) room.Advance(.02);
        room.Advance(2.4);
        room.SetGrowth(1);
        room.AdvanceEffects(30);
        Check(room.ActualStage==1 && room.FlowerStage==1 && room.PreviewSeconds==0,
            "a real focus day supersedes the preview");
    }

    private static void Automatic(RoomScene room, int hour, bool focus, bool onBreak, int expected)
    {
        var seen = new HashSet<string>();
        int last = -1000, count = 0;
        for (int i = 0; i < 12 * 60 * 4; ++i)
        {
            if (i % 4 == 0) room.Configure(hour, 0, 0, true, focus, onBreak);
            bool idle = room.Resting;
            room.Advance(.25);
            if (!idle || !RoomVisits.IsVisit(room.Activity)) continue;
            Check(!room.Touring && room.Chapter == null && !focus && !onBreak, "unexpected visit");
            Check(hour != 22 || room.Activity == "light" || room.Activity == "rugrest", "noisy night");
            Check(i - last >= 4 * (hour == 22 ? 50 : 30), "visits too close together");
            last = i;
            seen.Add(room.Activity);
            ++count;
        }
        Check(seen.Count == expected, "missing visits at hour " + hour);
        Console.WriteLine("Room visits in 12 min at {0}:00, focus {1}, break {2}: {3}", hour, focus, onBreak, count);
    }

    private static void Poses(string action, Animation idle)
    {
        var pet = new PetActivity();
        RenderOptions.SetBitmapScalingMode(pet, BitmapScalingMode.HighQuality);
        int peak = 0, travel = 0;
        byte[] baseline = null, previous = null;
        int frames = (int)Math.Round(PetActivity.Duration(action) * 30);
        for (int f = 0; f <= frames; ++f)
        {
            pet.SetFrame(action, f / 30.0, idle);
            Check(!pet.TryCatch(3.2), "catch outside fishing");
            var image = RuntimeChecks.Render(pet, 100, 108, null, null);
            var pixels = new byte[100 * 108 * 4];
            image.CopyPixels(pixels, 400, 0);
            if (f == 0) baseline = previous = pixels;
            int step = 0, offset = 0;
            for (int j = 0; j < pixels.Length; ++j)
            {
                step += Math.Abs(pixels[j] - previous[j]);
                offset += Math.Abs(pixels[j] - baseline[j]);
            }
            if (f == frames) Check(offset == 0, "did not return to idle " + action);
            travel = Math.Max(travel, offset);
            peak = Math.Max(peak, step);
            previous = pixels;
        }
        Check(travel > 50000 && peak < baseline.Length * 8, "missing or abrupt gesture " + action);
    }
}
