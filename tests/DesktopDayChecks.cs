using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using XiaobaDesktop;

internal static class DesktopDayChecks
{
    private static void Check(bool ok,string label)
    {
        if (!ok) throw new InvalidOperationException("Desktop day: "+label);
    }

    private static readonly DateTime Morning=new DateTime(2026,10,18,10,0,0);
    private const int StoryCount=36;

    private static void Choices(RoomBond bond)
    {
        // Exercise thousands of in-session draws without persisting a
        // thousand synthetic conversations. The real writer is tested below.
        Check(bond.Habits.SetEnabled(false),"plain repertoire");
        var stories=new DesktopStories(bond,new Random(737));
        var found=new HashSet<string>();
        var recent=new Queue<string>();
        var lines=new Queue<string>();
        for (int i=0;i<4000;i++)
        {
            var time=Morning.Date.AddHours(i%24);
            bool talk=i%4==0;
            var s=stories.Choose(time,talk);
            Check(!recent.Contains(s.Name),"recent repeat");
            recent.Enqueue(s.Name);
            if (recent.Count>4) recent.Dequeue();
            if (talk)
            {
                Check(!lines.Contains(s.Name),"spoken repeat");
                Check(stories.MarkSpoken(s,time),"first visible line");
                lines.Enqueue(s.Name);
                if (lines.Count>6) lines.Dequeue();
            }
            found.Add(s.Name);
            Check(s.Steps.Length>=2 && s.Steps.Length<=3 &&
                s.Steps.All(step=>PetActivity.Duration(step)>0), "complete path");
            Check(s.Opening.Length<=25 && s.Ending.Length<=25 &&
                s.Opening.Length>4 && s.Ending.Length>4,"short paired dialogue");
            Check(s.Picture.HasValue==s.Steps.Contains("postcard"),"art for each reveal");
            if (time.Hour>=19 || time.Hour<6)
                Check(!s.Steps.Intersect(new[]{"fishing","catch","tend","watchfish","invite"}).Any(),"late night");
            if (s.Id==19 || s.Id==43 || s.Id==44) Check(time.Hour>=6 && time.Hour<12,"morning scene");
            if (s.Id==45 || s.Id==46) Check(time.Hour>=12 && time.Hour<19,"afternoon scene");
            if (s.Id==47 || s.Id==48) Check(!MindFrame.Day(time.Hour),"bedtime scene");
        }
        Check(found.Count==StoryCount && !bond.Nature.HasData && bond.Pages.Count==0,"full repertoire without training");
        Check(bond.Habits.SetEnabled(true),"enable learned choices");
        bond.ResetSession();
        Check(stories.MarkSpoken(stories.Choose(Morning,true),Morning),"persist a single opening");
        var counts=new int[3];
        for(int d=8;d>=0;d--) Check(bond.Nature.Observe(Trait.Study,Morning.AddDays(-d)),"remember study day");
        for(int i=0;i<800;i++) counts[(int)stories.Choose(Morning,false).Trait]++;
        Check(counts[0]>counts[1] && counts[0]>counts[2],"learned study preference");
        Check(bond.Habits.Use(Furnishing.Tea,Morning.AddDays(-1)),"user invited for tea");
        var tea=Enumerable.Range(0,100).Select(i=>stories.Choose(Morning,true)).First(s=>s.RecallTea);
        using (File.Open(Path.Combine(Profile.Home,"room-rhythm.txt"),FileMode.Open,FileAccess.ReadWrite,FileShare.None))
            Check(!stories.MarkSpoken(tea,Morning) && bond.Mind.Rhythm.SaveFailed &&
                new RoomHabits().CanRecall(Morning),"failed delivery returns the shared allowance");
        Check(bond.Habits.CanRecall(Morning) && stories.MarkSpoken(tea,Morning),"only charge a delivered line");
        Check(!bond.Habits.CanRecall(Morning) && !stories.MarkSpoken(tea,Morning),"share the daily room allowance");
        bond.ResetSession();
        Check(bond.Pages.Add(new SketchPage(Morning,Motif.Moon,true)),"shared sketch");
        var kept=Enumerable.Range(0,100).Select(i=>stories.Choose(Morning,true)).First(s=>s.Shared);
        Check(stories.MarkSpoken(kept,Morning),"display the keepsake");
        Check(!Enumerable.Range(0,100).Any(i=>stories.Choose(Morning,true).Shared),"no repeated memory");
        Check(kept.Picture==Motif.Moon && kept.Opening.Contains(bond.Pages[0].Title) &&
              kept.Ending.Contains("你添"),"remembered title and participation");
        Check(bond.Habits.SetEnabled(false),"pause");
        bond.ResetSession();
        Check(!Enumerable.Range(0,100).Any(i=>stories.Choose(Morning,true).Shared),"no recall while paused");
        Check(bond.Habits.SetEnabled(true) && bond.Clear(),"clear");
    }

    private static void Behaviour(RoomBond bond,int frequency)
    {
        Check(bond.Clear(),"independent cadence");
        var options=new PetOptions { Speech=frequency };
        var d=new DesktopDay(bond,new Random(53));
        int count=0,said=0,step=0;
        long last=-1,finish=0,first=0;
        for (long t=0;t<3*3600000;t+=140)
        {
            DateTime date=Morning.AddMilliseconds(t);
            Check(d.Check(t,date,true),"available");
            if (d.Due(t))
            {
                Check(!d.Showing,"hidden between sequences");
                d.Begin(t,date,options);
                count++; step=0;
                if (count==1) Check(t<=31000,"fresh start");
            }
            if (!d.Active) continue;
            var next=d.Take(t);
            if (next!=null)
            {
                Check(next==d.Scene.Steps[step++] && d.Playing,"one step at a time");
                finish=t+(long)(PetActivity.Duration(next)*1000);
            }
            string line=d.Speak(t,date,options,true);
            if (line!=null)
            {
                Check(d.Showing && frequency!=0,"silent means silent");
                if (said%2==0)
                {
                    first=t;
                    Check(step==1 && line==d.Scene.Opening,"line one");
                    Check(last<0 || t-last>=(frequency==1 ? 2100000 : 720000),"minimum speech cooldown");
                    last=t;
                }
                else Check(t-first>=4400 && line==d.Scene.Ending && step==d.Scene.Steps.Length,"spaced line at outcome");
                said++;
            }
            if (d.Playing && t>=finish) d.Finish(t);
        }
        Check(count>35 && count<80,"quiet activities continue");
        Check(frequency==0 ? said==0 : frequency==1 ? said>=6 && said<=12 : said>=14 && said<=30,"rate");
        Console.WriteLine("Frequency "+frequency+" per 3 hours: "+count+" activities, "+said+" lines");
    }

    private static void Interrupted(RoomBond bond)
    {
        var options=new PetOptions();
        for(int reason=0;reason<9;reason++)
        {
            Check(bond.Clear(),"independent interruption");
            var d=new DesktopDay(bond,new Random(51));
            for (int t=0;t<=31000;t+=1000) d.Check(t,Morning,true);
            d.Begin(31000,Morning,options);
            Check(d.Take(31000)!=null && d.Speak(31500,Morning,options,false)==null,"wait for pending mail");
            if (reason==8)
            {
                Check(d.Speak(33500,Morning,options,true)==null && !d.Showing,"no late first line");
                d.Finish(35000);
                d.Take(36500);
                Check(d.Speak(37600,Morning,options,true)==null,"no orphaned second line");
                continue;
            }
            Check(d.Speak(32000,Morning,options,true)!=null,"first line");
            d.Check(33000,Morning,true);
            if (reason==0) bond.ResetSession();
            if (reason==1) d.Cancel(33300);
            if (reason==2) d.Hush();
            if (reason==3) options.SpeechMutedOn=Morning.Date;
            if (reason==4) d.Check(33050,Morning.AddDays(1),true);
            if (reason==5) d.Check(43000,Morning,true);
            if (reason==6) d.Check(33050,Morning,false);
            if (reason==7) d.FrequencyChanged(33050);
            if (reason!=5) d.Check(33100,Morning,true);
            d.Speak(33100,Morning,options,true);
            Check(!d.Showing,"dismiss on pause, click or time gap");
            d.Finish(36000);
            d.Take(37600);
            Check(d.Speak(38600,Morning,options,true)==null,"no second line after interruption");
            options.SpeechMutedOn=DateTime.MinValue;
        }
        bool dusk=false;
        for(int seed=0;seed<100 && !dusk;seed++)
        {
            var evening=new DesktopDay(bond,new Random(seed));
            DateTime before=Morning.Date.AddHours(19).AddSeconds(-1);
            for(int t=0;t<=31000;t+=1000) evening.Check(t,before,true);
            evening.Begin(31000,before,options);
            dusk=evening.Scene.DayOnly;
            if (dusk) Check(!evening.Check(32500,before.AddSeconds(1.5),true) && !evening.Active,"daylight ends");
        }
        Check(dusk,"exercised daytime activity");
        var reset=new DesktopDay(bond,new Random(47));
        for(int t=0;t<40000;t+=140) reset.Check(t,Morning,false);
        Check(!reset.Due(42000),"no immediate speech on return");
    }

    private static void Endings(RoomBond bond)
    {
        Check(bond.Clear() && bond.Habits.SetEnabled(false),"plain repertoire without persistent writes");
        var options=new PetOptions();
        var finished=new HashSet<int>();
        int held=0;
        for (int seed=0;seed<1600 && (finished.Count<StoryCount || held<6);seed++)
        {
            var day=new DesktopDay(bond,new Random(seed));
            DateTime start=Morning.Date.AddHours(seed%3==0 ? 9 : seed%3==1 ? 15 : 22);
            long poseEnd=0,hide=0;
            int lines=0;
            bool interrupted=false;
            for (long t=0;t<70000;t+=100)
            {
                var local=start.AddMilliseconds(t);
                Check(day.Check(t,local,true),"valid reading window");
                if (t==31000) day.Begin(t,local,options);
                if (t<31000) continue;
                if (hide!=0 && t>=hide)
                {
                    if (day.Active) day.Speak(t,local,options,true);
                    Check(!day.Showing && lines==2,"retire a complete ending once");
                    break;
                }
                Check(day.Active,"never end a scene before its last line is read");
                string action=day.Take(t);
                if (action!=null)
                {
                    Check(hide==0,"no replay while reading");
                    poseEnd=t+(long)(PetActivity.Duration(action)*1000);
                }
                string line=day.Speak(t,local,options,true);
                if (line!=null && ++lines==2)
                {
                    Check(line==day.Scene.Ending,"right outcome");
                    hide=t+Math.Min(5800,3000+line.Length*120);
                    finished.Add(day.Scene.Id);
                }
                if (day.Playing && t>=poseEnd)
                {
                    day.Finish(t);
                    if (hide>t)
                    {
                        Check(day.Active && !day.Playing && day.Showing && day.Take(t)==null,
                            "text outlives short pose without taking control of animation");
                        if (++held<=5)
                        {
                            if (held==1) day.Cancel(t);
                            if (held==2) day.Hush();
                            if (held==3) day.Check(t,local,false);
                            if (held==4) day.Check(t,local.AddDays(1),true);
                            if (held==5) { bond.ResetSession(); day.Check(t,local,true); }
                            Check(!day.Active && !day.Showing && day.Speak(t+100,local,options,true)==null,
                                "readable ending remains instantly interruptible");
                            interrupted=true;
                            break;
                        }
                    }
                }
                if (hide>t) Check(day.Showing && lines==2,"entire line duration");
            }
            Check(lines==2 && (interrupted || !day.Showing),"both lines delivered");
        }
        Check(finished.Count==StoryCount && held>=6 && !bond.Mind.Rhythm.HasData,"all endings and several short holds");
        Console.WriteLine("PASS "+finished.Count+" distinct full endings, "+held+" short poses");
        Check(bond.Habits.SetEnabled(true) && bond.Clear(),"restore memory");
    }

    private static void InputPause(RoomBond bond)
    {
        var options=new PetOptions();
        for (int pass=0;pass<2;pass++)
        {
            Check(bond.Clear(),"new input trial");
            var day=new DesktopDay(bond,new Random(411));
            for (long t=0;t<=400000;t+=100)
            {
                var local=Morning.AddMilliseconds(t);
                Check(day.Check(t,local,true),"input is a soft delay");
                if (t<31000) continue;
                bool busy=pass==1 || t<34000;
                if (day.Due(t)) day.Begin(t,local,options,busy);
                if (!day.Active) continue;
                Check(t>=(pass==1 ? 39000 : 34000),"pause before interrupting typing");
                day.Take(t);
                string line=day.Speak(t,local,options,true);
                if (pass==1 && t==40000)
                {
                    Check(line==null && !day.Showing,"first busy opportunity stays silent");
                    day.Cancel(t);
                }
                if (line==null) continue;
                Check(pass==0 ? t<36000 : t>150000,"open after a gap or one skipped turn");
                break;
            }
            Check(day.Showing,"constant input cannot block the whole session");
        }
    }

    private static void Restart()
    {
        var options=new PetOptions();
        var recent=new Queue<int>();
        var file=Path.Combine(Profile.Home,"room-rhythm.txt");
        Check(new RoomBond().Clear(),"fresh rhythm");
        for (int i=0;i<12;i++)
        {
            var hour=Morning.AddHours(i*2);
            var bond=new RoomBond();
            var day=new DesktopDay(bond,new Random(49));
            day.Begin(31000,hour,options);
            day.Take(31000);
            var line=day.Speak(31500,hour,options,true);
            Check(line!=null && !recent.Contains(day.Scene.Id),"no repeats through six recent launches");
            recent.Enqueue(day.Scene.Id);
            if (recent.Count>6) recent.Dequeue();
            var saved=File.ReadAllText(file);
            Check(saved.Length<64 && saved.All(c=>Char.IsDigit(c) || c==',' || c=='|'),"numeric slots only");
            foreach (var when in new[]{hour.AddMinutes(1),hour.AddMinutes(-15)})
            {
                var retry=new DesktopDay(new RoomBond(),new Random(49));
                retry.Begin(31000,when,options);
                Check(!recent.Contains(retry.Scene.Id),"a silent launch also avoids recent dialogue");
                retry.Take(31000);
                Check(retry.Speak(31500,when,options,true)==null && File.ReadAllText(file)==saved,
                    "same cooldown through restart and clock rollback");
            }
        }
        var owner=new RoomBond();
        var previous=File.ReadAllText(file);
        Check(owner.Habits.SetEnabled(false),"pause rhythm");
        var plain=new DesktopDay(new RoomBond(),new Random(49));
        plain.Begin(31000,Morning,options);
        plain.Take(31000);
        Check(plain.Speak(31500,Morning,options,true)!=null && File.ReadAllText(file)==previous,
            "plain dialogue while paused cannot read or write the old schedule");
        Check(owner.Clear() && !File.Exists(file) && !new RoomBond().Habits.Enabled,"clear retains pause");
        Check(owner.Habits.SetEnabled(true),"resume rhythm");
        var stale=new SpeechRhythm();
        Check(owner.Mind.Rhythm.Spoke(1,Morning,2200,null) && !stale.Clear() && stale.Unavailable,
            "stale instance cannot erase another session");
        using (File.Open(file,FileMode.Open,FileAccess.Read,FileShare.None))
            Check(!owner.Mind.Rhythm.Spoke(2,Morning,2500,null) && owner.Mind.Rhythm.SaveFailed &&
                !owner.Mind.Rhythm.Heard(2),"locked schedule cannot publish an undelivered line");
        Check(owner.Clear(),"retry clear after unlock");
        foreach (string raw in new[]{"2|","","1|202610180350||2,2","1||20261305|","1|||1","1|bad||1",new string('9',65)})
        {
            File.WriteAllText(file,raw);
            var damaged=new SpeechRhythm();
            Check(damaged.Unavailable && !damaged.Clear() && File.ReadAllText(file)==raw,"preserve damaged schedule");
        }
        File.Delete(file);
    }

    private static void PageHistory()
    {
        var yesterday=Morning.AddDays(-1);
        var tomorrow=Morning.AddDays(1);
        var bond=new RoomBond(new Random(172));
        Check(bond.Clear() && bond.Pages.Add(new SketchPage(Morning,Motif.Whale,true)),"shared picture");
        var stories=new DesktopStories(bond,new Random(187));
        var page=Enumerable.Range(0,200).Select(i=>stories.Choose(Morning,true)).First(s=>s.FromBook);
        Check(stories.MarkSpoken(page,Morning,720) && !stories.MarkSpoken(page,Morning,720),"one presentation per page");
        var reopened=new RoomBond();
        var reopenedStories=new DesktopStories(reopened,new Random(187));
        Check(!Enumerable.Range(0,200).Any(i=>reopenedStories.Choose(tomorrow,true).FromBook) &&
            !reopened.Feelings.Think(tomorrow,false,true,null).Opening.Contains(page.Page.Title),
            "no second mention after midnight, restart or changing surfaces");
        Check(reopened.Clear() && reopened.Pages.Add(new SketchPage(yesterday,Motif.Tea,true)),
            "old picture that was never mentioned");
        var old=new DesktopStories(reopened,new Random(64));
        Check(!Enumerable.Range(0,200).Any(i=>old.Choose(tomorrow,true).FromBook) &&
            !reopened.Feelings.Think(tomorrow,true,true,null).Opening.Contains(reopened.Pages[0].Title) &&
            !Enumerable.Range(0,200).Any(i=>old.Choose(yesterday.AddDays(-1),true).FromBook),
            "older and future-dated pages cannot prompt a recollection");
        Check(reopened.Clear() && reopened.Pages.Add(new SketchPage(yesterday,Motif.Book,true)),"room first");
        var idea=reopened.Personality.Next(Morning,"idle",false,0,reopened.Feelings);
        Check(idea!=null && idea.Sketch!=null && idea.Line.Contains(reopened.Pages[0].Title) &&
            !new RoomHabits().CanRecall(Morning) && !Enumerable.Range(0,200).Any(i=>old.Choose(Morning,true).FromBook),
            "a presented room sketch consumes the shared allowance across restarts");
        Check(reopened.Clear(),"clear referenced page and its slot");
    }

    private static void AcrossMidnight()
    {
        var bond=new RoomBond();
        var day=new DesktopDay(bond,new Random(523));
        var options=new PetOptions {Speech=2};
        var spoken=new Queue<int>();
        var night=new HashSet<int>();
        var start=Morning.Date.AddHours(18);
        long finish=0,last=-1;
        int starts=0;
        for (long t=0;t<86400000;t+=200)
        {
            var date=start.AddMilliseconds(t);
            bool occupied=(date.Hour==12 || date.Hour==15);
            if (!day.Check(t,date,!occupied)) continue;
            if (day.Due(t)) day.Begin(t,date,options);
            if (!day.Active) continue;
            var action=day.Take(t);
            if (action!=null) finish=t+(long)(PetActivity.Duration(action)*1000);
            var line=day.Speak(t,date,options,true);
            if (!MindFrame.Day(date.Hour))
            {
                Check(!day.Scene.DayOnly,"night time filtering including dusk");
                night.Add(day.Scene.Id);
            }
            if (line==day.Scene.Opening)
            {
                Check(!occupied && !spoken.Contains(day.Scene.Id) && (last<0 || t-last>=720000),
                    "respect quiet hours, six recent spoken episodes and pacing all day");
                if (spoken.Count==6) spoken.Dequeue();
                spoken.Enqueue(day.Scene.Id);
                starts++;
                last=t;
            }
            if (day.Playing && t>=finish) day.Finish(t);
        }
        Check(night.Count>=18 && starts>=48 && starts<=82 && !bond.Nature.HasData && bond.Clear(),
            "night variety and bounded chatter over a full day");
        Console.WriteLine("PASS 24 simulated hours, "+starts+" openings and "+night.Count+" night stories");
    }

    private static void Props(Animation idle)
    {
        var actor=new PetActivity { DesktopView=true,RenderTransform=new MatrixTransform(Animation.Rest) };
        var stage=new System.Windows.Controls.Grid { Width=100,Height=108 };
        stage.Children.Add(actor);
        stage.Measure(new Size(100,108));
        stage.Arrange(new Rect(0,0,100,108));
        foreach(var name in new[]{"tend","watchfish","rugrest","light"})
        {
            // Include the body transform and leave extra transparent padding to
            // spot room-size props that would run off the desktop viewport.
            actor.SetFrame(name,4.35,idle);
            stage.UpdateLayout();
            var snapshot=new RenderTargetBitmap(144,118,96,96,PixelFormats.Pbgra32);
            snapshot.Render(stage);
            byte[] pixels=new byte[144*118*4];
            snapshot.CopyPixels(pixels,144*4,0);
            int runoff=0,pot=0;
            for(int y=0;y<118;y++)
            for(int x=0;x<144;x++)
            {
                int offset=(y*144+x)*4;
                if(pixels[offset+3]<100) continue;
                if (x>=100 || y>=108) runoff++;
                if(x>=83 && y>=96 && y<=106 && pixels[offset+2]>200) pot++;
            }
            if(name=="tend") Check(pot>40 && runoff==0,"potted flower and water fit the desktop");
            else Check(runoff<10,"small props stay inside the window: "+name);
        }
    }

    private static void Cards(string path)
    {
        var art=Animation.Load();
        Props(art["idle"]);
        var canvas=new DrawingVisual();
        var pet=new PetActivity();
        pet.Measure(new Size(100,108));
        pet.Arrange(new Rect(0,0,100,108));
        using (var dc=canvas.RenderOpen())
        for (int i=0;i<7;i++)
        {
            pet.Keepsake=RoomSketchArt.Get((Motif)i,i%2==0);
            pet.SetFrame("postcard",3,art["idle"]);
            pet.UpdateLayout();
            var snap=new RenderTargetBitmap(200,216,192,192,PixelFormats.Pbgra32);
            snap.Render(pet);
            dc.DrawImage(snap,new Rect(i*200,0,200,216));
        }
        if (path==null) return;
        var target=new RenderTargetBitmap(1400,216,96,96,PixelFormats.Pbgra32);
        target.Render(canvas);
        var image=new PngBitmapEncoder();
        image.Frames.Add(BitmapFrame.Create(target));
        using(var output=File.Create(Path.Combine(path,"desktop-cards.png"))) image.Save(output);
    }

    internal static void Run(string path)
    {
        Check(Profile.Home==Environment.GetEnvironmentVariable("XIAOBA_TEST_PROFILE") &&
            !Directory.EnumerateFileSystemEntries(Profile.Home).Any(),"isolated profile");
        var bond=new RoomBond(new Random(991));
        Choices(bond);
        for(int i=0;i<3;i++) Behaviour(bond,i);
        Interrupted(bond);
        Endings(bond);
        InputPause(bond);
        Restart();
        PageHistory();
        AcrossMidnight();
        Cards(path);
        Check(!bond.Nature.HasData && bond.Pages.Count==0,"no phantom keepsakes");
    }
}
