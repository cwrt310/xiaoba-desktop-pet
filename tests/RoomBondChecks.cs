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

    private static void ThirtyDays(DateTime now)
    {
        var keys=new[]{"focus","pat","catch"};
        var matrix=new int[3,3];
        for (int i=0;i<3;i++)
        {
            var bond=new RoomBond(new Random(727));
            Check(bond.Clear(),"simulated month "+i);
            double early=0;
            for (int day=0;day<30;day++)
            {
                var date=now.AddDays(day-30);
                for (int click=0;click<4;click++) bond.Mind.Event(keys[i],date.AddSeconds(click));
                if (day==1) early=bond.Nature.Bias((Trait)i);
                if (day%5==4) bond.Mind.Event(keys[(i+1)%3],date.AddMinutes(2));
                bond=new RoomBond(new Random(727));
            }
            Check(early>1 && early<1.5 && bond.Nature.Bias((Trait)i)>early &&
                bond.Nature.Strongest==(Trait)i && bond.Nature.Days((Trait)i)==30 &&
                bond.Nature.Days((Trait)((i+1)%3))==6,"steady growth without click farming "+i);
            var stories=new DesktopStories(bond,new Random(810));
            for (int j=0;j<1500;j++)
                matrix[i,(int)stories.Choose(now,false).Trait]++;
            Console.WriteLine("Month "+(Trait)i+" desktop "+matrix[i,0]+"/"+matrix[i,1]+"/"+matrix[i,2]);
        }
        for (int i=0;i<3;i++)
            Check(matrix[i,i]>1.2*Math.Max(matrix[(i+1)%3,i],matrix[(i+2)%3,i]),
                "same desktop seed distinguishes "+(Trait)i);

        var mixed=new RoomBond(new Random(707));
        Check(mixed.Clear(),"mixed interests");
        for (int day=0;day<30;day++)
        {
            var date=now.AddDays(day-30);
            mixed.Mind.Event("focus",date.ToUniversalTime());
            mixed.Mind.Event("pat",date.AddMinutes(2));
            if (day%3==0) mixed.Mind.Event("star",date.AddMinutes(3));
        }
        var draws=new int[3];
        for (int i=0;i<1200;i++) draws[(int)mixed.Mind.Preference(now).Value]++;
        Check(mixed.Nature.Strongest==null && draws.Min()>0 && draws[0]>draws[2]*2 && draws[1]>draws[2]*2,
            "a tie keeps all learned interests, no false diary leader or silent plans");
        Console.WriteLine("Mixed month choices "+String.Join("/",draws));
        Check(mixed.Habits.SetEnabled(false) && !mixed.Mind.Preference(now).HasValue &&
            mixed.Mind.At(now).Bias(Trait.Study)==1 && mixed.Mind.Mood(now)==null,"paused decisions are neutral");
        Check(mixed.Habits.SetEnabled(true) && mixed.Clear(),"clear simulation month");
    }

    private static void Events(DateTime now)
    {
        var bond=new RoomBond(new Random(701));
        var mind=bond.Mind;
        foreach (string action in new[]{"catch","tea","study","write","star","pat"}) mind.Finished(action,now);
        Check(!bond.Nature.HasData && mind.Pending(now)==null,"animation alone cannot train or invent an event");
        mind.Event("pat",now);
        Check(mind.At(now).Mood==Feeling.Bashful && mind.At(now).Weight("tea")>mind.At(now).Weight("invite") &&
            mind.Pending(now.AddMinutes(10))==null && mind.Pending(now.AddSeconds(-1))==null,
            "real interaction affects the shared mood for a bounded time");
        mind.Event("star",now.AddSeconds(2));
        var reply=bond.Personality.Next(now.AddSeconds(3),"idle",false,1);
        Check(reply!=null && reply.Line.Contains("星星") && !reply.FreeChoice &&
            mind.Pending(now.AddSeconds(4))==null && !mind.Answer("star",now.AddSeconds(5)),
            "a room reply consumes the desktop cue without training a favorite");
        mind.Event("catch",now.AddMinutes(1));
        var stories=new DesktopStories(bond,new Random(71));
        var next=Enumerable.Range(0,200).Select(i=>stories.Choose(now.AddMinutes(2),true)).First(s=>s.Cue=="catch");
        Check(mind.Pending(now.AddMinutes(2))=="catch" && stories.MarkSpoken(next,now.AddMinutes(2)) &&
            !stories.MarkSpoken(next,now.AddMinutes(2)) && mind.Pending(now.AddMinutes(2))==null,
            "desktop consumes the same event only at delivery");
        Check(bond.Clear(),"reset before workflow cues");
        var utc=now.ToUniversalTime().AddMinutes(3);
        var midnight=now.Date.ToUniversalTime();
        mind.WorkNotice("日历","failed",utc,utc);
        mind.WorkNotice("Build","waiting",utc,utc);
        mind.WorkNotice("构建","failed",utc.AddMinutes(-10),utc);
        mind.WorkNotice("Build","failed",utc.AddSeconds(1),utc);
        mind.WorkNotice("Codex","review",midnight.AddSeconds(-1),midnight);
        Check(mind.Pending(now.AddMinutes(3))==null && mind.Pending(now.AddMinutes(3).AddSeconds(1))==null &&
            mind.Pending(midnight.ToLocalTime())==null && mind.At(now.AddMinutes(3)).Mood==Feeling.Calm,
            "unrelated, old, next-day, future or pending notices do not create work reactions");
        mind.WorkNotice("构建","failed",utc,utc);
        mind.WorkNotice("Build","review",utc.AddSeconds(-2),utc.AddSeconds(2));
        Check(!bond.Nature.HasData && bond.Feelings.At(now.AddMinutes(3))==Feeling.Calm &&
            mind.Pending(now.AddMinutes(3))=="build_fail","build failure sets a supportive cue without polluting traits");
        var failReply=Enumerable.Range(0,200).Select(i=>stories.Choose(now.AddMinutes(4),true)).First(s=>s.Cue=="build_fail");
        Check(stories.MarkSpoken(failReply,now.AddMinutes(4)) && mind.Pending(now.AddMinutes(4))==null,
            "desktop delivers supportive build_fail reply once");
        Check(new SpeechRhythm().Heard(6) && !new SpeechRhythm().Heard(41),
            "work result only leaves a generic tea break cooldown");
        mind.WorkNotice("Claude Code","review",utc.AddMinutes(2),utc.AddMinutes(2));
        Check(!bond.Nature.HasData && bond.Feelings.At(now.AddMinutes(5))==Feeling.Thrilled &&
            mind.Pending(now.AddMinutes(5))=="work_done","work_done cue lifts mood without polluting traits");
        var done=bond.Personality.Next(now.AddMinutes(5),"idle",false,1);
        Check(done!=null && done.Action=="write" && !done.FreeChoice && mind.Pending(now.AddMinutes(5))==null &&
            !bond.Nature.HasData,"room consumes a real completion once without training");
        mind.Event("pat",now.AddMinutes(6));
        mind.WorkNotice("Codex","review",utc.AddMinutes(2).AddSeconds(30),utc.AddMinutes(3));
        Check(mind.Pending(now.AddMinutes(6))=="pat","late mail cannot erase a fresh pat");
        Check(bond.Habits.SetEnabled(false),"pause work cues");
        mind.WorkNotice("Build","failed",utc.AddMinutes(4),utc.AddMinutes(4));
        Check(bond.Habits.SetEnabled(true) && mind.Pending(now.AddMinutes(7))!="build_fail" &&
            bond.Clear(),"muted work events do not surface later");
        int dayNaps=0, nightNaps=0;
        var napBond=new RoomBond(new Random(919));
        for (int i=0;i<600;i++)
        {
            if (napBond.Mind.DesktopAction(now,"study","nap")=="nap") dayNaps++;
            if (napBond.Mind.DesktopAction(now.Date.AddHours(23),"study","nap")=="nap") nightNaps++;
        }
        Check(dayNaps<220 && nightNaps>dayNaps*2,"daytime nap suggestion stays gentle while night naps remain natural");
        Check(bond.Clear(),"reset before real catches");

        var scene=new RoomScene(Animation.Load(),a=>{});
        int scored=0,missed=0;
        scene.VolleyResult=key=>{
            if (key=="star") scored++;
            if (key=="miss") missed++;
            mind.Event(key,now);
        };
        scene.Configure(14,0,0,false,false);
        scene.Act("play");
        scene.Advance(4);
        Check(missed==1 && scored==0 && !bond.Nature.HasData && mind.Pending(now)=="miss",
            "a miss is real, without invented success or lost progress");
        scene.TapStar();
        scene.Advance(2.8);
        Check(scored==0 && missed==1 && scene.Game.Catchable,"ground pickup gives no exploration credit");
        scene.TapStar(); scene.ReturnStar();
        Check(scored==1 && bond.Nature.Days(Trait.Explore)==1 && bond.Feelings.At(now)==Feeling.Thrilled,
            "one airborne return reaches the mind immediately, even without a HUD refresh");
        scene.Advance(2.8);
        Check(scene.PickStar(scene.Game.Star),"catch before losing capture");
        scene.Game.Drop();
        scene.TapStar();
        Check(scored==1 && missed==1 && scene.Game.Streak==1 && !scene.Game.Scored,
            "losing capture is neither a second catch nor a miss");
        scene.Advance(8);
        Check(missed==2 && mind.Pending(now)=="miss" && bond.Feelings.At(now)==Feeling.Calm &&
            bond.Nature.Days(Trait.Explore)==1,"a later miss settles the mood and preserves growth");
        scene.EndGame();
        Check(scene.Score.Reset() && bond.Clear(),"reset the private event fixture");
    }

    internal static void Run(string output)
    {
        Check(Profile.Home==Environment.GetEnvironmentVariable("XIAOBA_TEST_PROFILE") &&
            !Directory.EnumerateFileSystemEntries(Profile.Home).Any(),"isolated profile");
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        var now=DateTime.Today.AddHours(14);
        ThirtyDays(now);
        Events(now);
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
