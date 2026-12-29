using System;
using System.IO;
using System.Linq;
using XiaobaDesktop;

internal static class DesktopIntentChecks
{
    private static void Check(bool ok,string message)
    {
        if (!ok) throw new InvalidOperationException("Desktop intent: "+message);
    }

    private static DesktopIntent Trip(Trait? trait=Trait.Explore)
    {
        var plan=new DesktopIntent(new Random(500));
        for (int i=0;i<20 && !plan.Active;i++) plan.Fishing(0,trait,12);
        Check(plan.Take(0)=="fishing","start an unprompted trip");
        return plan;
    }

    private static void Memory()
    {
        Check(Profile.Home==Environment.GetEnvironmentVariable("XIAOBA_TEST_PROFILE") &&
            !Directory.EnumerateFileSystemEntries(Profile.Home).Any(),"isolated profile");
        var bond=new RoomBond(new Random(9));
        var today=DateTime.Today;
        bond.Experience(Trait.Explore,today.AddDays(-2));
        bond.Experience(Trait.Explore,today.AddDays(-1));
        var plan=Trip(bond.Nature.Strongest);
        plan.Finish(8100);
        Check(plan.Take(9500)=="catch","show the fish");
        plan.Finish(14100);
        Check(new RoomNature().Days(Trait.Explore)==2 && !bond.Habits.HasData,"no training from a plan");

        plan=Trip();
        Check(bond.Habits.SetEnabled(false),"pause memory");
        bond.ResetSession();
        Check(bond.Habits.SetEnabled(true),"resume memory");
        bond.ResetSession();
        Check(plan.Interrupt(3100,bond.Generation,bond.Habits.Enabled,12),"resume cannot restore a pending trip");
        for (int i=0;i<20 && !plan.Active;i++) plan.Respond(5000,bond.Nature.Strongest,12,true);
        Check(plan.Active && bond.Clear(),"clear during a delayed response");
        plan.Interrupt(6000,bond.Generation,bond.Habits.Enabled,12);
        Check(!plan.Active && bond.Nature.Strongest==null,"forget the queued response");
    }

    private static void Decisions(Trait trait,bool focus,int hour)
    {
        var plan=new DesktopIntent(new Random(325));
        int started=0,paired=0,preferred=0;
        bool night=hour<6 || hour>=19;
        for (int i=0;i<500;i++)
        {
            long now=i*90000L;
            plan.Respond(now,trait,hour,focus);
            if (!plan.Active) continue;
            started++;
            Check(plan.AfterFocus==focus && plan.Thought==null && plan.Take(now+(focus ? 9999 : 5999))==null,
                "no instant reply");
            now+=focus ? 16000 : 11000;
            string first=plan.Take(now);
            Check(first!=null && plan.Take(now)==null && Program.Actions.ContainsKey(first) &&
                PetActivity.Duration(first)>0 && plan.Thought!=null,"one registered action with a hover hint");
            if (first==(trait==Trait.Study ? (focus ? "write" : "study") :
                trait==Trait.Close ? "invite" : "fishing")) preferred++;
            if (focus) Check(first!="tea","no second tea after the focus summary");
            now+=(long)(1000*PetActivity.Duration(first));
            plan.Finish(now);
            Check(plan.Take(now+549)==null,"a breath between steps");
            string second=plan.Take(now+1301);
            if (second!=null)
            {
                paired++;
                Check(first!=second && Program.Actions.ContainsKey(second) && PetActivity.Duration(second)>0,
                    "distinct playable follow-up");
                plan.Finish(now+1301+(long)(1000*PetActivity.Duration(second)));
            }
            Check(!plan.Active && !plan.Playing && plan.Thought==null,"at most two steps");
            Check((first=="fishing")==(second=="catch"),"a souvenir only after fishing");
            if (night) Check(first!="invite" && first!="fishing" && second!="invite" && second!="fishing","quiet night");
        }
        Check(started>250 && started<480,"sometimes declines");
        if (!night) Check(preferred>120 && preferred<started && paired>50,
            "personality influences choices without a fixed script");
        Console.WriteLine("PASS desktop {0} {1} hour={2} responses={3} preferred={4} pairs={5}",
            trait,focus ? "focus" : "pat",hour,started,preferred,paired);
    }

    internal static void Run()
    {
        Memory();
        foreach (var trait in new[]{Trait.Study,Trait.Close,Trait.Explore})
            foreach (bool focus in new[]{true,false})
                foreach (int hour in new[]{6,19}) Decisions(trait,focus,hour);

        var plan=new DesktopIntent(new Random(800));
        plan.Respond(0,null,12,false);
        plan.Fishing(0,Trait.Study,12);
        plan.Fishing(0,Trait.Explore,5);
        Check(!plan.Active,"neutral temperament and no spontaneous trip at night");
        plan.Respond(0,Trait.Close,12,false);
        plan.Cancel();
        for (int j=1;j<45000;j+=100) plan.Respond(j,Trait.Close,12,false);
        Check(!plan.Active,"a flurry of pats cannot queue more replies");

        plan=Trip();
        plan.Finish(8100);
        Check(!plan.Interrupt(8200,1,true,12) && !plan.Active && plan.Take(9500)==null,
            "clear or rapid pause/resume drops the souvenir without interrupting another pose");
        plan=Trip();
        Check(plan.Interrupt(3000,0,false,12) && !plan.Active,"silence, clock or pause stops an active plan");
        plan=Trip();
        Check(plan.Interrupt(3000,1,true,12) && !plan.Playing,"generation change during a step");
        plan=Trip();
        plan.Finish(8100);
        plan.Interrupt(8200,0,true,19);
        Check(!plan.Active,"cancel at nightfall");
        plan=Trip();
        plan.Cancel();
        plan.Finish(8100);
        Check(!plan.Active,"drag, message or manual override cannot produce a souvenir");
        plan=Trip();
        plan.Finish(8100);
        plan.Interrupt(60000,0,true,12);
        Check(!plan.Active,"no stale display after sleep");
        Console.WriteLine("PASS desktop interruptions, cooldown and expiry");
    }
}
