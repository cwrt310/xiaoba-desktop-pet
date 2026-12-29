using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using XiaobaDesktop;

internal static class RoomDesignChecks
{
    private static void Check(bool ok,string why)
    {
        if (!ok) throw new InvalidOperationException(why);
        Console.WriteLine("PASS "+why);
    }

    internal static void Run(string output)
    {
        Check(Profile.Home==Environment.GetEnvironmentVariable("XIAOBA_TEST_PROFILE") &&
            !Directory.EnumerateFileSystemEntries(Profile.Home).Any(),"isolated room design");
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        string path=Path.Combine(Profile.Home,"room-style.txt");
        var journal=new RoomJournal();
        for (int i=7;i>=1;i--) Check(journal.Visit(DateTime.Today.AddDays(-i),15,0,false,"pat"),"seed legacy visit");
        var fish=new LakeBook();
        foreach (int i in new[]{1,2,4}) Check(fish.Record(i,17),"seed aquarium");
        var art=Animation.Load();
        int changes=0;
        Func<CompanionWindow> open=()=>new CompanionWindow(new Companion(),art["idle"].Frames[0],
            a=>{if (a=="wardrobe") changes++;},id=>{},ids=>{},lakeMotions:art);
        var panel=open();
        var root=(Grid)panel.Content;
        Action<Button> tap=b=>b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Action<string> click=name=>tap((Button)root.FindName(name));
        Action<string,int> pick=(name,i)=>tap((Button)((Panel)root.FindName(name)).Children[i]);
        Action<string> snapshot=name=>RuntimeChecks.Render(root,620,670,output,name);
        click("RoomTab");
        var scene=(RoomScene)((Viewbox)root.FindName("RoomFrame")).Child;
        Check(!File.Exists(path) && panel.SavedOutfit==0 && scene.StudyX==146,"old saves start with original layout");
        click("RoomDecor");
        pick("Looks",1);
        click("DesignTab1");
        pick("Desks",1); pick("Skies",1);
        Check(panel.HasDraft && changes==0 && !File.Exists(path) && scene.Rainy && scene.StudyX==84,"live preview without writing");
        click("RoomUndo");
        Check(!scene.Rainy && scene.StudyX==84,"undo just the latest choice");
        click("BackHome"); click("RoomTab"); click("RoomCancel");
        Check(!panel.HasDraft && !File.Exists(path) && scene.StudyX==146 && changes==0,"cancel after switching pages");
        click("RoomDecor");
        ((TextBox)root.FindName("RoomName")).Text="小巴";
        pick("Looks",2);
        panel.Refresh(DateTime.Today.AddHours(12).ToUniversalTime());
        snapshot("room-closet");
        click("DesignTab1");
        pick("FurniturePicker",(int)Furnishing.Lamp); pick("Lights",2);
        pick("FurniturePicker",(int)Furnishing.Desk); pick("Desks",2);
        pick("FurniturePicker",(int)Furnishing.Tank); pick("Tanks",2);
        pick("FurniturePicker",(int)Furnishing.Rug); click("Rug1"); pick("Skies",1);
        panel.Refresh(DateTime.Today.AddHours(18).ToUniversalTime());
        scene.Advance(.56);
        snapshot("room-decor");
        RuntimeChecks.Render(root,474,340,output,"room-design-small");
        Check(((Button)root.FindName("RoomSave")).ActualWidth>38 &&
            ((Button)root.FindName("Rug1")).ActualWidth>60,"compact design controls have room");
        click("DesignTab2");
        Check(((Panel)root.FindName("RoomCollection")).Children.Count==6,"collection summary");
        snapshot("room-collection");
        click("RoomSave");
        Check(!panel.HasDraft && changes==1 && File.ReadAllText(path)=="1|22221" &&
            new RoomJournal().Rug==1 && new RoomJournal().TotalDays==8,"joint save keeps visits");
        panel.Close();
        panel=open();
        root=(Grid)panel.Content;
        click("RoomTab");
        scene=(RoomScene)((Viewbox)root.FindName("RoomFrame")).Child;
        Check(scene.Rainy && scene.StudyX==167 && panel.SavedOutfit==2,"restore outfit, furniture and rain");
        int stars=new RoomJournal().Stars;
        click("DailyMenu");
        pick("DailyScenes",2);
        scene.Advance(3);
        panel.Refresh(DateTime.Today.AddHours(18).ToUniversalTime());
        snapshot("room-daily");
        Check(scene.Touring && scene.ListeningToRain && scene.Activity=="rain","playlist starts without an extra window");
        click("EndRoutine"); scene.Advance(1);
        Check(!scene.Touring && scene.Resting && scene.Rainy,"stopping a scene keeps the saved weather");
        pick("DailyScenes",1);
        for (int i=0;i<260;i++) scene.Advance(.1);
        Check(!scene.Touring && new RoomJournal().Stars==stars,"daily scenes give no interaction credits");
        panel.Close();

        var current=new RoomStyle();
        Check(!current.Save(new RoomDesign(),()=>false) && new RoomStyle().Saved.Outfit==2,"journal failure restores style");
        Check(!current.Save(new RoomDesign(),()=>{throw new IOException();}) &&
            new RoomStyle().Saved.Outfit==2,"journal exception restores style");
        using (var stream=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.None))
            Check(new RoomStyle().Unavailable && !current.Save(new RoomDesign(),()=>true),"locked file preserved");
        File.WriteAllText(path,"1|31110");
        Check(!current.Save(new RoomDesign(),()=>true) && File.ReadAllText(path)=="1|31110","stale save blocked");
        Check(new RoomStyle().Save(new RoomDesign(),()=>true,true) && !File.Exists(path),"explicit reset");
        foreach (var bad in new[]{"","1|40000","1|03210","1|10102","2|00000","1|00000\n"})
        {
            File.WriteAllText(path,bad);
            var invalid=new RoomStyle();
            Check(invalid.Unavailable && !invalid.Save(new RoomDesign(),()=>true) && File.ReadAllText(path)==bad,
                "invalid style preserved");
        }
        panel=open();
        root=(Grid)panel.Content;
        click("RoomTab"); click("RoomPat");
        Check(!((Button)root.FindName("RoomDecor")).IsEnabled &&
            ((TextBlock)root.FindName("RoomError")).Text.Contains("room-style.txt"),"persistent style warning after interaction");
        panel.Close();
    }
}
