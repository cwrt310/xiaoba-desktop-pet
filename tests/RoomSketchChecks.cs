using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls.Primitives;
using System.Windows.Controls;
using System.Windows.Threading;
using XiaobaDesktop;

internal static class RoomSketchChecks
{
    private static void Check(bool ok,string reason)
    {
        if (!ok) throw new InvalidOperationException("Sketch: "+reason);
        Console.WriteLine("PASS "+reason);
    }

    private static void Until(RoomScene scene,Func<bool> ready,string label)
    {
        for (int i=0;i<380 && !ready();i++) scene.Advance(.1);
        Check(ready(),label);
    }

    internal static void Run(string output)
    {
        Check(Profile.Home==Environment.GetEnvironmentVariable("XIAOBA_TEST_PROFILE") &&
            !Directory.EnumerateFileSystemEntries(Profile.Home).Any(),"isolated sketch profile");
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        var now=DateTime.Today.AddHours(14);
        var path=Path.Combine(Profile.Home,"room-sketches.txt");
        var book=new Sketchbook();
        for (int i=0;i<11;i++)
        {
            var page=new SketchPage(now.AddDays(i-11),(Motif)(i%7),i%2==0);
            if (!book.Add(page) || book.Add(page)) throw new InvalidOperationException("duplicate day");
        }
        book=new Sketchbook();
        Check(book.Count==7 && book[0].Day==now.Date.AddDays(-1) && book[0].Shared &&
            book[6].Day==now.Date.AddDays(-7) && !book.CanAdd(now.AddDays(-11)) &&
            new FileInfo(path).Length<96,"seven most recent complete pages, no rollback duplicates");
        using (File.Open(path,FileMode.Open,FileAccess.Read,FileShare.None))
            Check(!book.Clear() && book.SaveFailed && book.Count==7,"locked book preserves pages");
        File.WriteAllText(path,"1|2026033101|2026033101");
        var bad=new Sketchbook();
        Check(bad.Unavailable && !bad.Clear() && !book.Clear() && File.ReadAllText(path)=="1|2026033101|2026033101",
            "unknown or externally modified file preserved");
        File.Delete(path);
        var bond=new RoomBond(new Random(75));
        var feelings=bond.Feelings;
        feelings.Notice("pat",now);
        Check(feelings.At(now.AddSeconds(3))==Feeling.Bashful && feelings.At(now.AddMinutes(1))==Feeling.Calm,"bashful then calm");
        feelings.Notice("star",now);
        Check(feelings.At(now)==Feeling.Thrilled && feelings.At(now.AddSeconds(33))==Feeling.Curious &&
            feelings.At(now.AddMinutes(5))==Feeling.Calm,"excitement settles into curiosity");
        for (int i=0;i<5;i++) feelings.Notice("study",now);
        Check(feelings.At(now)==Feeling.Drowsy && RoomFeelings.Weight(feelings.At(now),"nap")>
            RoomFeelings.Weight(feelings.At(now),"invite"),"tiredness affects choice");
        Check(feelings.At(now.AddMinutes(6))==Feeling.Calm && feelings.At(now.AddDays(1))==Feeling.Calm,
            "no carryover after an absence");
        feelings.Notice("nap",now);
        Check(feelings.At(now)==Feeling.Calm,"rest restores energy");
        for(int i=0;i<90;i++)
        {
            var pick=feelings.Think(now.AddHours(8),false,false,null);
            if (pick.Subject==Motif.Daisy || pick.Subject==Motif.Fish || pick.Subject==Motif.Rain)
                throw new InvalidOperationException("wrong motif after dark");
        }
        feelings.Reset();
        var art=Animation.Load();
        var scene=new RoomScene(art,a=>{});
        scene.MayContinue=t=>feelings.Valid(t,now);
        scene.SketchFinished=t=>feelings.Finish(t,now);
        scene.Configure(14,0,1,true,false);
        scene.PickMoment=last=>bond.Personality.Next(now,last,false,0,feelings);
        Until(scene,()=>scene.Painting!=null,"independent choice");
        Check(scene.Painting.Automatic && bond.Pages.Count==0,"intention is not a completed memory");
        Until(scene,()=>scene.Resting && scene.Painting!=null,"pause between looking and drawing");
        scene.Act("pat");
        for(int i=0;i<15;i++) scene.Advance(.1);
        Check(scene.Painting==null && bond.Pages.Count==0,"manual interruption cancels plan");
        var trial=feelings.Think(now,false,false,null);
        scene.ShowMoment(trial.Observe());
        Until(scene,()=>scene.WithPencil,"go to desk after observing");
        scene.Configure(14,0,1,true,true);
        Check(scene.Painting==null && !File.Exists(path),"focus cancels drawing without saving");
        Check(!feelings.Valid(trial,now.AddMinutes(4)) && !feelings.Valid(trial,now.AddMinutes(-1)),
            "expired ideas never become a memory");
        scene.Configure(14,0,1,false,false);
        scene.ShowMoment(trial.Observe());
        scene.ExpireSketch(now.AddMinutes(4));
        Check(scene.Resting && scene.Painting==null,"expired sketch drops stale reaction");
        scene.Water();
        Until(scene,()=>scene.PreviewSeconds>0,"pour completed");
        scene.ShowMoment(trial.Observe());
        Until(scene,()=>scene.CanJoin,"drawing replaces the flower preview");
        Check(!scene.WaterPending && scene.PreviewSeconds==0,"no hidden join control");
        scene.DropIntention();
        scene.Water();
        scene.ShowMoment(new RoomSketch(Motif.Daisy,now,false,"test").Observe());
        Check(!scene.WaterPending && scene.CanJoin,"pending pour cannot restart over same-action sketch");
        scene.DropIntention();
        bond.ResetSession();
        var desktop=new DesktopContext(new PetOptions { Aware=false, Automatic=false },()=>new DesktopSignals());
        var panel=new CompanionWindow(new Companion(),art["idle"].Frames[0],a=>{},id=>{},ids=>{},
            desktop:desktop,lakeMotions:art,bond:bond);
        var root=(Grid)panel.Content;
        Action<string> click=name=>((Button)root.FindName(name)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Action<string> shot=name=>RuntimeChecks.Render(root,620,670,output,name);
        click("RoomTab");
        var room=(RoomScene)((Viewbox)root.FindName("RoomFrame")).Child;
        click("RoomThoughts"); click("SketchStart");
        Check(room.CanJoin && !room.Painting.Automatic,"optional demo when automatic play disabled");
        click("AddSketchStar");
        Until(room,()=>room.WithPencil && !room.Walking,"drawing at the desk");
        room.Advance(1.8);
        panel.Refresh(DateTime.UtcNow);
        shot("sketch-pencil");
        Until(room,()=>room.Drawing!=null,"finished drawing");
        panel.Refresh(DateTime.UtcNow);
        shot("sketch-complete");
        var stored=new Sketchbook();
        Check(stored.Count==1 && stored[0].Shared && stored[0].Subject==room.Drawing.Subject &&
            bond.Nature.Days(Trait.Explore)==1 && bond.Habits.Visits(Furnishing.Desk,now)==0,"shared page persists without false preference");
        click("RoomThoughts");
        shot("sketch-shelf");
        RuntimeChecks.Render(root,490,540,output,"sketch-small");
        click("SketchStart");
        Until(room,()=>room.Drawing!=null,"second is a preview");
        Check(!room.Drawing.Stored && new Sketchbook()[0].Subject==stored[0].Subject,"preview does not replace first");
        var next=new RoomBond(new Random(81));
        var idea=next.Feelings.Think(now.AddDays(1),false,true,null);
        Check(idea!=null && idea.Subject!=stored[0].Subject && idea.Opening.Contains(stored[0].Title) &&
            idea.Opening.Contains("星") && next.Feelings.Think(now.AddDays(1),true,true,null)==null,
            "after restart refers to real shared page, avoids repetition");
        click("RoomThoughts"); click("SketchStart");
        Until(room,()=>room.WithPencil,"begin one final page");
        click("RoomThoughts"); click("BondToggle");
        Check(room.Painting==null && room.Resting,"stop learning in the middle of a picture");
        Check(feelings.Think(now.AddDays(1),true,true,null)==null && new Sketchbook().Count==1,
            "pause preserves page and stops future choices");
        click("BondForget"); click("BondConfirm");
        Check(!File.Exists(path) && ((Image)root.FindName("StoredPicture")).Source==null &&
            !new RoomHabits().Enabled,"forget removes persisted pages and displayed picture");
        panel.Close();
        var gallery=new UniformGrid {Rows=2,Columns=4,Background=Brushes.White};
        for (int i=0;i<7;i++)
        {
            var icon=RoomSketchArt.Get((Motif)i,true);
            if (!icon.IsFrozen || icon==RoomSketchArt.Get((Motif)i,false)) throw new InvalidOperationException("unexpected image");
            gallery.Children.Add(new Image{Source=icon,Margin=new Thickness(5)});
        }
        RuntimeChecks.Render(gallery,760,260,output,"sketch-gallery");
    }
}
