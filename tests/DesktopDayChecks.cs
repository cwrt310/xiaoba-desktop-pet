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

    private static void Choices(RoomBond bond)
    {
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
        }
        Check(found.Count==21 && !bond.Nature.HasData && bond.Pages.Count==0,"full repertoire without training");
        var counts=new int[3];
        for(int d=8;d>=0;d--) Check(bond.Nature.Observe(Trait.Study,Morning.AddDays(-d)),"remember study day");
        for(int i=0;i<800;i++) counts[(int)stories.Choose(Morning,false).Trait]++;
        Check(counts[0]>counts[1] && counts[0]>counts[2],"learned study preference");
        Check(bond.Habits.Use(Furnishing.Tea,Morning.AddDays(-1)),"user invited for tea");
        var tea=Enumerable.Range(0,100).Select(i=>stories.Choose(Morning,true)).First(s=>s.RecallTea);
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
        var bond=new RoomBond(new Random(991));
        Choices(bond);
        for(int i=0;i<3;i++) Behaviour(bond,i);
        Interrupted(bond);
        Cards(path);
        Check(!bond.Nature.HasData && bond.Pages.Count==0,"no phantom keepsakes");
    }
}
