using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using XiaobaDesktop;

internal static class RoomBondChecks
{
    private static void Check(bool ok,string name)
    {
        if (!ok) throw new InvalidOperationException("Bond: "+name);
        Console.WriteLine("PASS "+name);
    }

    private static bool Matches(string action,Trait trait)
    {
        if (trait==Trait.Study) return action=="write" || action=="study";
        if (trait==Trait.Close) return action=="tea" || action=="invite" || action=="rugrest";
        return action=="watchfish" || action=="fishing" || action=="tend" || action=="light";
    }

    private static void CompareChoices(DateTime date)
    {
        var choices=new int[3,3];
        for (int i=0;i<3;i++)
        {
            var bond=new RoomBond(new Random(3271));
            Check(bond.Clear(),"new training profile");
            for (int j=1;j<=14;j++) bond.Nature.Observe((Trait)i,date.AddDays(j-15));
            Check(bond.Nature.Strongest==(Trait)i,"habit "+i);
            var resumed=new RoomBond(new Random(7100));
            resumed.Personality.FinishMemory("study",date);
            var consequence=resumed.Personality.Next(date,"study",false,1);
            Check(consequence!=null && consequence.Action==new[]{"write","tea","watchfish"}[i] &&
                !consequence.FreeChoice,"same recollection leads to a different plan, "+i);
            int altered=0;
            int butterflies=0,silent=0;
            string previous=null;
            for (int j=0;j<1500;j++)
            {
                var next=resumed.Personality.Next(date,previous,false,2);
                if (resumed.DesktopChoice("groom",14)!="groom") altered++;
                if (next==null) { previous="groom"; continue; }
                if (next.Butterfly) butterflies++;
                if (next.Line==null) silent++;
                previous=next.Action;
                for (int k=0;k<3;k++) if (Matches(next.Action,(Trait)k)) choices[i,k]++;
            }
            Console.WriteLine("Profile "+(Trait)i+": "+choices[i,0]+"/"+choices[i,1]+"/"+choices[i,2]);
            Check(altered>200 && altered<950 && butterflies==1 && silent>300,"subtle desktop and room changes");
            Check(!resumed.DesktopButterfly(date) && !new RoomHabits().CanSurprise(date),"shared daily surprise");
            for (int j=0;j<200;j++)
            {
                var next=resumed.Personality.Next(date.AddHours(8),previous,false,1);
                if (next==null) continue;
                previous=next.Action;
                CheckQuiet(next);
            }
        }
        for (int i=0;i<3;i++) Check(choices[i,i]>1.20*Math.Max(choices[(i+1)%3,i],choices[(i+2)%3,i]),
            "same seed, different " + (Trait)i + " choices");
    }
    private static void CheckQuiet(RoomMoment m)
    {
        if (m.Butterfly || new[]{"waving","invite","fishing","tend","watchfish"}.Contains(m.Action))
            throw new InvalidOperationException("Night "+m.Action);
    }

    internal static void Run(string output)
    {
        Check(Profile.Home==Environment.GetEnvironmentVariable("XIAOBA_TEST_PROFILE") &&
            !Directory.EnumerateFileSystemEntries(Profile.Home).Any(),"isolated profile");
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        var now=DateTime.Today.AddHours(14);
        CompareChoices(now);
        var bond=new RoomBond(new Random(493));
        Check(bond.Clear(),"clear simulation");
        var h=bond.Habits;
        var p=bond.Personality;
        Check(bond.Nature.Observe(Trait.Study,now.AddDays(-2)) && h.Use(Furnishing.Tank,now.AddDays(-2)),"before lock");
        using (File.Open(Path.Combine(Profile.Home,"room-habits.txt"),FileMode.Open,FileAccess.ReadWrite,FileShare.None))
        using (File.Open(Path.Combine(Profile.Home,"room-nature.json"),FileMode.Open,FileAccess.ReadWrite,FileShare.None))
            Check(!bond.Nature.Observe(Trait.Study,now) && bond.Nature.SaveFailed &&
                !h.SetEnabled(false) && h.SaveFailed && h.Enabled,"surface temporary write failures");
        Check(bond.Clear() && !bond.Nature.SaveFailed && !h.SaveFailed,"retry after unlock");
        h.AddVisit(Furnishing.Desk,now.AddDays(-1));
        h.Use(Furnishing.Tea,now.AddDays(-1));
        RoomMoment remembered=null;
        for (int j=0;j<32 && remembered==null;j++)
        {
            var step=p.Next(now,"idle",false,1);
            if (step!=null && step.Remembering) remembered=step;
        }
        Check(remembered!=null && remembered.Action=="tea" && remembered.Line.Contains("昨天") &&
            !remembered.FreeChoice && !new RoomHabits().CanRecall(now),"shared episode uses real manual action once");
        Check(bond.Clear(),"reset shared episodes");
        var before=new RoomDesign();
        var after=new RoomDesign();
        after.Offsets[Furnishing.Desk]=new Vector(48,12);
        Check(h.Remember(before,after,now.AddDays(-1)),"yesterday's desk move");
        var art=Animation.Load();
        var room=new RoomScene(art,a=>{});
        room.SetFurniture(after);
        room.PickMoment=last=>p.Next(now,last,false,0);
        room.FinishedVisit=item=>h.AddVisit(item,now);
        room.Interrupted=m=>p.LeaveBookmark(m,now);
        room.Configure(14,0,0,true,true);
        for (int i=0;i<410;i++) room.Advance(.1);
        Check(h.CanRecall(now) && !room.SharingMoment,"focus leaves yesterday unclaimed");
        room.Configure(14,0,0,true,false);
        for (int i=0;i<600 && !room.SharingMoment;i++) room.Advance(.1);
        Check(room.Activity=="study" && room.Thought.Contains("昨天") && room.Thought.Contains("书桌"),"autonomous recollection");
        for (int i=0;i<300 && room.SharingMoment;i++) room.Advance(.1);
        Check(room.Position==room.StudyX && h.Visits(Furnishing.Desk,now)==0 && !new RoomHabits().CanRecall(now),
            "moves to actual seat, scripted visit earns no preference, no restart duplicate");
        var rain=p.Next(now,"nap",true,0);
        Check(rain.Action=="rain","first change to rain");
        room.PickMoment=last=>new RoomMoment("watchfish","看鱼","鱼来了");
        for (int i=0;i<400 && !room.SharingMoment;i++) room.Advance(.1);
        for (int i=0;i<80 && room.Walking;i++) room.Advance(.1);
        room.Advance(1.1);
        room.Act("pat");
        var continued=p.Next(now,"pat",true,0);
        Check(continued!=null && continued.Action=="watchfish" && continued.Line.Contains("刚才") &&
              h.Visits(Furnishing.Tank,now)==0,"interruption can be resumed, no partial credit");
        // Isolate the stale-bookmark check from a possible fourth-turn butterfly.
        p.Reset();
        p.LeaveBookmark(continued,now);
        var expired=p.Next(now.AddMinutes(3),"pat",false,0);
        Check(expired==null || expired.Line==null || !expired.Line.Contains("刚才数"),"old intentions expire");
        for (int i=0;i<700 && h.Visits(Furnishing.Tank,now)<2;i++) room.Advance(.1);
        Check(h.Favorite(now)==Furnishing.Tank,"actual spontaneous choices create a preference");
        room.CelebrateEffort();
        Check(room.DelightActive,"celebration begins");
        room.EndCelebration();
        Check(!room.DelightActive,"do not resume celebration after hiding");
        room.CelebrateEffort();
        room.Configure(14,0,0,true,true);
        Check(!room.DelightActive,"focus interrupts celebration");
        for (int i=6;i>0;i--) bond.Nature.Observe(Trait.Study,now.AddDays(-i));
        var log=new RoomJournal();
        for (int i=6;i>0;i--) log.Visit(now.AddDays(-i),25,0,false);
        var desktop=new DesktopContext(new PetOptions { Aware=false },()=>new DesktopSignals());
        var panel=new CompanionWindow(new Companion(),art["idle"].Frames[0],a=>{},id=>{},ids=>{},
            desktop:desktop,lakeMotions:art,bond:bond);
        var root=(Grid)panel.Content;
        Action<string> click=name=>((Button)root.FindName(name)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Func<string,string> label=name=>((TextBlock)root.FindName(name)).Text;
        Action<string> shot=name=>RuntimeChecks.Render(root,620,670,output,name);
        click("RoomTab");
        var scene=(RoomScene)((Viewbox)root.FindName("RoomFrame")).Child;
        click("RoomThoughts");
        Check(label("BondChange").Contains("昨天") && label("BondState")=="安静陪读" &&
              label("BondLike").Contains("鱼"),"personality in diary");
        shot("room-thoughts");
        ((ToggleButton)root.FindName("BondDetails")).IsChecked=true;
        shot("room-settings");
        click("BondVisit");
        Check(scene.Activity=="watchfish","visit favorite corner");
        for (int i=0;i<150 && !scene.Resting;i++) scene.Advance(.1);
        Check(h.Visits(Furnishing.Tank,now)==2,"preview does not train");
        Check(h.CanSurprise(now),"no earlier automatic butterfly in fixture");
        click("RoomLog"); click("BondFlutter");
        Check(scene.DelightActive,"manual butterfly starts "+scene.Activity+" "+scene.Thought);
        panel.RoomQuietChanged(DateTime.UtcNow.AddMinutes(2));
        scene.Advance(.1,300);
        scene.Advance(1.6);
        Check(scene.DelightActive,"preview after hidden time "+scene.Activity+" "+scene.Thought);
        panel.Refresh(DateTime.UtcNow);
        Check(scene.DelightActive && h.CanSurprise(now),"manual butterfly independent of daily one");
        shot("room-wing");
        panel.RoomQuietChanged(DateTime.MinValue);
        Check(h.TrySurprise(now),"claim the real surprise after preview");
        click("RoomLog"); click("BondFlutter");
        for (int i=0;i<120 && !scene.DelightActive;i++) scene.Advance(.1);
        Check(scene.DelightActive && !new RoomHabits().CanSurprise(now),"preview after daily surprise changes no claim");
        click("RoomLog"); click("BondToggle");
        bond.Interact("tea");
        Check(!new RoomHabits().Enabled && h.Count(Furnishing.Tea,now)==0 && bond.Nature.Days(Trait.Close)==0 &&
              p.Next(now,"pat",true,0)==null && !scene.DelightActive,"pause stops learning and expression");
        click("BondForget"); click("BondCancel");
        Check(h.HasData && bond.Nature.HasData,"cancel is safe");
        int stars=new RoomJournal().Stars;
        click("BondForget"); click("BondConfirm");
        var clean=new RoomBond();
        Check(!clean.Habits.HasData && !clean.Habits.Enabled && !clean.Nature.HasData &&
              new RoomJournal().Stars==stars,"clear retains stars and pause");
        click("BondToggle"); click("RoomLog");
        panel.OpenRoom();
        Check(bond.Nature.Strongest==null && !bond.Nature.HasData,"reopening does not relearn old diary");
        bond.Experience(Trait.Study,now.AddDays(-1).ToUniversalTime());
        Check(!bond.Nature.Observe(Trait.Study,now.AddDays(-1)) && bond.Nature.Days(Trait.Study)==1,"clock due date used");
        click("RoomPat"); click("RoomTea"); click("RoomBook");
        Check(new RoomNature().Days(Trait.Close)==1 && new RoomNature().Days(Trait.Study)==2,"two distinct study days");
        panel.Close();
    }
}
