using System;
using System.IO;
using System.Linq;
using XiaobaDesktop;

internal static class RoomPatternChecks
{
    private static readonly string FileName=Path.Combine(Profile.Home,"room-patterns.txt");

    private static void Check(bool ok,string label)
    {
        if (!ok) throw new InvalidOperationException("Daily routine: "+label);
        Console.WriteLine("PASS "+label);
    }

    internal static void Run(DateTime now)
    {
        var start=now.Date.AddDays(-12);
        var owner=new RoomBond();
        owner.Mind.Event("study",start);
        owner.Mind.Event("pat",start);
        owner.Mind.Event("catch",start);
        owner=new RoomBond();
        Check(owner.Nature.HasData && !owner.Patterns.Enabled && !File.Exists(FileName),
            "old profiles stay opted out with no routine file");
        Check(owner.Patterns.SetEnabled(true) && !owner.Patterns.HasData,"no backfill on opt-in");
        string empty=File.ReadAllText(FileName);
        foreach (string action in new[]{"study","tea","write","star","catch","watchfish","tend","pat"})
            owner.Mind.Finished(action,start);
        owner.Mind.WorkNotice("Build","failed",start.ToUniversalTime(),start.ToUniversalTime());
        owner.Mind.Event("miss",start);
        owner.Mind.Event("preview",start);
        owner.Mind.Event("cancel",start);
        owner.Feelings.Finish(new RoomSketch(Motif.Moon,start,true,"test"),start);
        Check(empty=="1|1|000000000" && File.ReadAllText(FileName)==empty,
            "scripted activity, previews, work, misses and unshared sketches cannot train a routine");
        Check(RoomPatterns.Period(5)==2 && RoomPatterns.Period(6)==0 && RoomPatterns.Period(11)==0 &&
            RoomPatterns.Period(12)==1 && RoomPatterns.Period(18)==1 && RoomPatterns.Period(19)==2,
            "routine boundaries agree with quiet nights");
        for (int i=1;i<=3;i++)
        {
            DateTime day=start.AddDays(i);
            owner.Mind.Event("focus",day.AddHours(6).ToUniversalTime());
            owner.Mind.Event("tea",day.AddHours(12));
            owner.Mind.Event("star",day.AddHours(19));
            owner=new RoomBond();
            owner.Mind.Event("study",day.AddHours(22));
            owner.Mind.Event("pat",day.AddHours(22));
            owner.Mind.Event("catch",day.AddHours(22));
            if (i==1) Check(!owner.Patterns.Preference(7).HasValue,"one day cannot establish a routine");
        }
        const string image="1|1|300030003";
        Check(File.ReadAllText(FileName)==image && owner.Nature.Strongest==null &&
            owner.Patterns.Preference(9)==Trait.Study && owner.Patterns.Preference(14)==Trait.Close &&
            owner.Patterns.Preference(0)==Trait.Explore,
            "one digit per score, first trait of each day only, no dates, precise times or activity log");
        var morning=now.Date.AddHours(9);
        Check(owner.Habits.TrySurprise(now),"hold the same butterfly allowance in both samples");
        int[] on=Draw(morning);
        Check(owner.Habits.SetEnabled(false),"pause all learning");
        owner=new RoomBond();
        owner.Mind.Event("focus",start.AddDays(4).AddHours(6));
        Check(!owner.Patterns.Active && !owner.Patterns.Preference(9).HasValue &&
            owner.Mind.At(morning).Bias(Trait.Study)==1 && File.ReadAllText(FileName)==image,
            "master pause blocks routine use and collection after restart");
        Check(owner.Habits.SetEnabled(true) && owner.Patterns.Active && owner.Patterns.SetEnabled(false),
            "local pause leaves personality running");
        int[] off=Draw(morning);
        for (int i=0;i<on.Length;i++)
        {
            Console.WriteLine("Routine "+i+" on/off "+on[i]+"/"+off[i]);
            Check(on[i]>off[i]*1.14 && on[i]<1200,"routine changes choices without taking over "+i);
        }
        owner=new RoomBond();
        owner.Mind.Event("focus",start.AddDays(4).AddHours(6));
        Check(!owner.Patterns.Active && owner.Patterns.HasData && File.ReadAllText(FileName)=="1|0|300030003" &&
            owner.Nature.Days(Trait.Study)==5,"pause persists but ordinary learning still works");
        Check(owner.Patterns.SetEnabled(true),"resume routine");
        for (int i=5;i<=7;i++) owner.Mind.Event("tea",start.AddDays(i).AddHours(9));
        Check(!owner.Patterns.Preference(9).HasValue,"ties give no extra weight");
        for (int i=8;i<=11;i++) owner.Mind.Event("pat",start.AddDays(i).AddHours(9));
        Check(owner.Patterns.Preference(9)==Trait.Close && File.ReadAllText(FileName)=="1|1|140030003",
            "an established habit can change without disturbing other periods");
        var stale=new RoomBond();
        using (File.Open(FileName,FileMode.Open,FileAccess.ReadWrite,FileShare.None))
            Check(!owner.Patterns.Clear() && owner.Patterns.SaveFailed && owner.Patterns.HasData,
                "failed deletion preserves the previous state");
        Check(owner.Patterns.Clear() && !owner.Patterns.Enabled && !owner.Patterns.SaveFailed &&
            !File.Exists(FileName) && owner.Nature.HasData && owner.Pages.Count==1,
            "clear just the routine and turn it off");
        Check(!stale.Patterns.SetEnabled(true) && stale.Patterns.Unavailable && !File.Exists(FileName),
            "a stale session cannot restore a cleared routine");
        Check(owner.Patterns.SetEnabled(true) && owner.Clear() && !File.Exists(FileName) &&
            !new RoomBond().Patterns.Enabled,"master clear removes consent even before any samples");
        foreach (var raw in new[]{"","1|9|000000000","1|1|999000000","1|1|00000000X","1|0|0000000000"})
        {
            File.WriteAllText(FileName,raw);
            var broken=new RoomBond();
            Check(broken.Patterns.Unavailable && !broken.Patterns.Active && !broken.Patterns.Clear() &&
                !broken.Patterns.SetEnabled(true) && File.ReadAllText(FileName)==raw,"preserve invalid routine file");
        }
        File.Delete(FileName);
    }

    // Compare the very same profile and seeds with only the routine toggled.
    private static int[] Draw(DateTime now)
    {
        var bond=new RoomBond(new Random(7755));
        var stories=new DesktopStories(bond,new Random(1732));
        string previous=null;
        var matches=new int[3];
        for (int i=0;i<1200;i++)
        {
            if (stories.Choose(now,false).Trait==Trait.Study) matches[0]++;
            string action=bond.Mind.DesktopAction(now,"groom",null);
            if (action=="study" || action=="write") matches[1]++;
            var visit=bond.Personality.Next(now,previous,false,1);
            previous=visit==null ? "idle" : visit.Action;
            if (previous=="study" || previous=="write") matches[2]++;
        }
        var night=now.Date.AddHours(23);
        for (int i=0;i<100;i++)
        {
            var visit=bond.Personality.Next(night,previous,false,1);
            previous=visit==null ? "idle" : visit.Action;
            if (MindFrame.DayOnly(previous) || MindFrame.DayOnly(bond.Mind.DesktopAction(night,"fishing",null)) ||
                stories.Choose(night,false).DayOnly) throw new InvalidOperationException("Night exploration");
        }
        return matches;
    }
}
