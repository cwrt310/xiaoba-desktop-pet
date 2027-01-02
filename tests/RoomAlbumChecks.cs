using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using XiaobaDesktop;

internal static class RoomAlbumChecks
{
    private static void Check(bool ok,string why)
    {
        if (!ok) throw new InvalidOperationException(why);
        Console.WriteLine("PASS "+why);
    }

    internal static void Run(string output)
    {
        Check(Profile.Home==Environment.GetEnvironmentVariable("XIAOBA_TEST_PROFILE") &&
            !Directory.EnumerateFileSystemEntries(Profile.Home).Any(),"isolated album");
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        var art=Animation.Load();
        CheckPreview(art,output);
        Func<CompanionWindow> open=()=>new CompanionWindow(new Companion(),art["idle"].Frames[0],
            a=>{},id=>{},ids=>{},lakeMotions:art);
        var panel=open();
        var root=(Grid)panel.Content;
        Action<string> click=name=>((Button)root.FindName(name)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Func<string,bool> visible=name=>((FrameworkElement)root.FindName(name)).Visibility==Visibility.Visible;
        Action<int> gift=i=>((Button)((Panel)root.FindName("AlbumGifts")).Children[i]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var preferences=Path.Combine(Profile.Home,"room-souvenir.txt");
        var ledger=Path.Combine(Profile.Home,"room.json");
        click("RoomTab"); click("VisitAlbum");
        Check(visible("Album") && !visible("AlbumGreet") && !visible("AlbumRibbon"),"day one photo and locked rewards");
        RuntimeChecks.Render(root,474,340,output,"album-small");
        var original=File.ReadAllText(ledger);
        var live=(RoomScene)((Viewbox)root.FindName("RoomFrame")).Child;
        click("AlbumShowcase");
        for(int i=0;i<3;i++)
        {
            gift(i); click("AlbumApply");
            var copy=(RoomScene)((Viewbox)root.FindName("AlbumRoom")).Child;
            Check(!visible("AlbumApply") && !visible("AlbumSave") && copy!=live && !copy.IsHitTestVisible &&
                copy.OnDisplay==RoomSouvenirs.Items[i] && live.OnDisplay==Souvenir.None,"locked gift is preview only "+i);
        }
        RuntimeChecks.Render(root,474,560,output,"album-preview-locked");
        click("AlbumShowcase");
        Check(!File.Exists(preferences) && File.ReadAllText(ledger)==original &&
            ((Viewbox)root.FindName("AlbumRoom")).Child==null && visible("AlbumPhoto"),"preview discarded without writing");
        click("AlbumBack");
        Check(!visible("Album") && visible("RoomEntries"),"return from album");
        click("TransferInfo");
        Check(visible("TransferHelp") && !visible("TransferLocate"),"portable missing tool guidance");
        panel.Close();

        var journal=new RoomJournal();
        Check(journal.Reset(),"reset first day in test profile");
        var start=DateTime.Today.AddDays(-728);
        for(int i=0;i<365;i++)
        {
            Checkpoint(journal.Visit(start.AddDays(2*i),i%2==0 ? 20 : 0,3,i%4==0,i%3==0 ? "tea" : "pat"));
        }
        journal=new RoomJournal();
        Check(journal.TotalDays==365 && journal.Days.Count()==30 && journal.Through(0)==null &&
            journal.Through(366)==null,"gaps, expiry, bounds");
        var early=journal.Through(3);
        Check(early.Date==start.AddDays(4) && early.TeaDays==1 && early.PatDays==2 && early.FocusDays==2 &&
            early.PuzzleDays==1 && early.Stars==9,"historical credit snapshot");
        var year=journal.Through(365);
        var month=journal.Through(30);
        Check(month.First(RoomDay.PatBit)==start.AddDays(2) && month.First(RoomDay.TeaBit)==start &&
            month.TeaDays==10 && month.PatDays==20 &&
            CompanionWindow.MemoryLetter(month,RoomDay.PatBit).Contains("20 天"),"memories use expired stamps through the chosen date");
        var boatDate=start.AddDays(114);
        Check(journal.Through(60).Latest(RoomDay.TeaBit)==boatDate &&
            CompanionWindow.MemoryLetter(journal.Through(60),RoomDay.TeaBit).Contains(boatDate.ToString("yyyy 年 M 月 d 日")),
            "boat carries a recorded moment from before day sixty");
        Check(year.Stars==journal.Stars && year.FocusDays==183 && year.TeaDays==122 && year.PatDays==243 &&
            CompanionWindow.AlbumLetter(year).Contains("183 天"),"memoir uses actual totals");
        panel=open();
        root=(Grid)panel.Content;
        click("RoomTab"); click("RoomLog"); click("AlbumToggle");
        RuntimeChecks.Render(root,620,690,output,"album-year");
        var dates=(Panel)root.FindName("AlbumDates");
        Check(dates.Children.Count==8 && dates.Children.OfType<Button>().All(b=>b.IsEnabled) &&
            visible("AlbumGreet") && visible("AlbumRibbon"),"retroactive rewards");
        foreach (Button b in dates.Children)
        {
            b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(((TextBlock)root.FindName("AlbumTitle")).Text.Contains("第 "+b.Content+" 天"),"select milestone "+b.Content);
            string day=b.Content.ToString();
            if (day!="30" && day!="60" && day!="100") continue;
            RuntimeChecks.Render(root,620,700,output,day=="30" ? "album-month" : "album-"+day);
            var stories=new HashSet<string>();
            var stamps=new HashSet<string>();
            for (int pass=0;pass<5;pass++)
            {
                stories.Add(((TextBlock)root.FindName("AlbumStory")).Text);
                stamps.Add(Convert.ToBase64String(Crop((BitmapSource)((Image)root.FindName("AlbumPhoto")).Source,
                    new Int32Rect(44,520,52,52))));
                click("AlbumMemory");
            }
            Check(stories.Count==5 && stamps.Count==5,"four real memories plus original photo "+day);
        }
        var picture=(BitmapSource)((Image)root.FindName("AlbumPhoto")).Source;
        var path=Path.Combine(Profile.Home,"image.png");
        CompanionWindow.SavePostcard(picture,path);
        try { CompanionWindow.SavePostcard(picture,path); throw new InvalidOperationException("replaced existing file"); }
        catch (IOException) { }
        using(var stream=File.OpenRead(path))
        {
            var image=new PngBitmapDecoder(stream,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
            Check(image.Frames[0].PixelWidth==picture.PixelWidth && image.Frames[0].PixelHeight==picture.PixelHeight,
                "standalone PNG, no overwrite");
        }
        click("AlbumRibbon");
        var setting=Path.Combine(Profile.Home,"room-ribbon.txt");
        Check(File.ReadAllText(setting)=="1" && !visible("RoomDiary"),"apply ribbon and return");
        original=File.ReadAllText(ledger);
        var chosen=Souvenir.None;
        var scene=(RoomScene)((Viewbox)root.FindName("RoomFrame")).Child;
        foreach (var item in RoomSouvenirs.Items)
        {
            int day=RoomSouvenirs.Day(item);
            click("VisitAlbum");
            dates.Children.OfType<Button>().Single(b=>b.Content.ToString()==day.ToString()).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            click("AlbumShowcase");
            Check(visible("AlbumApply") && scene.OnDisplay==chosen,"preview leaves live room alone "+day);
            RuntimeChecks.Render(root,620,670,output,"album-preview-"+day);
            click("AlbumApply");
            chosen|=item;
            Check(!visible("RoomDiary") && scene.OnDisplay==chosen && new RoomSouvenirs().Visible(365)==chosen &&
                File.ReadAllText(ledger)==original,"equip without changing the journal "+day);
            RuntimeChecks.Render(root,620,670,output,"room-souvenir-"+day);
        }
        click("RoomLog"); click("AlbumToggle"); click("AlbumGreet");
        Check(scene.Activity=="greet" && !visible("Album"),"manual heart greeting");
        scene.Advance(.9);
        RuntimeChecks.Render(root,620,670,output,"album-greeting");
        panel.Close();
        panel=open(); root=(Grid)panel.Content;
        click("RoomTab"); click("RoomLog"); click("AlbumToggle");
        scene=(RoomScene)((Viewbox)root.FindName("RoomFrame")).Child;
        Check(scene.OnDisplay==chosen,"reopen displays the three saved choices");
        Check(((Button)root.FindName("AlbumRibbon")).Content.ToString().Contains("摘下"),"ribbon remembered");
        click("AlbumRibbon");
        Check(File.ReadAllText(setting)=="0" && new RoomJournal().TotalDays==365,"remove ribbon preserves visits");
        click("VisitAlbum"); click("AlbumShowcase"); gift(1); click("AlbumApply");
        Check(scene.OnDisplay==(Souvenir.Chime|Souvenir.Crown) && File.ReadAllText(preferences)=="1|101" &&
            File.ReadAllText(ledger)==original,"put away boat only");
        panel.Close();
        var saved=new RoomSouvenirs();
        Check(saved.Toggle(Souvenir.Boat,60),"restore boat for boundary checks");
        var sample=new RoomScene(art,null);
        sample.Configure(21,0,3,false,false);
        sample.SetVisitDays(29);
        var prior=RuntimeChecks.Render(sample,600,300,null,"before");
        var regions=new[]{new Int32Rect(214,22,39,86),new Int32Rect(321,117,56,47),new Int32Rect(269,109,46,30)};
        for (int i=0;i<3;i++)
        {
            var item=RoomSouvenirs.Items[i];
            int day=RoomSouvenirs.Day(item);
            Check(!saved.Toggle(item,day-1) && (saved.Visible(day-1)&item)==0,"locked before day "+day);
            sample.SetVisitDays(day);
            sample.Display(saved);
            var after=RuntimeChecks.Render(sample,600,300,output,"souvenir-"+day);
            Check(!Crop(prior,regions[i]).SequenceEqual(Crop(after,regions[i])),"gift visible on day "+day);
            prior=after;
        }
        sample.ShowRibbon(true);
        var body=sample.Children.OfType<Grid>().Single(g=>g.Children.OfType<RoomStride>().Any());
        var crown=body.Children.OfType<Image>().Single(im=>im.Width==28);
        sample.Act("nap"); sample.Advance(.7);
        RuntimeChecks.Render(sample,600,300,output,"souvenir-walking");
        Check(sample.Walking && crown.Visibility==Visibility.Visible,"crown follows the walk");
        sample.Advance(3);
        Check(!sample.Walking && sample.Activity=="nap" && crown.Visibility!=Visibility.Visible,"crown rests during naps");
        sample.Greet(); sample.Advance(.8);
        Check(crown.Visibility==Visibility.Visible,"crown returns after waking");
        sample.Act("play");
        Check(sample.Playing && crown.Visibility!=Visibility.Visible,"star toss hides crown");
        sample.EndGame();
        sample.SetVisitDays(0);
        Check(sample.OnDisplay==Souvenir.None && saved.Reset() && !File.Exists(preferences),"reset removes souvenirs and preferences");
        File.WriteAllText(preferences,"1|2xx");
        var corrupt=new RoomSouvenirs();
        Check(corrupt.Unavailable && !corrupt.Toggle(Souvenir.Crown,365) && !saved.Toggle(Souvenir.Chime,365) &&
            File.ReadAllText(preferences)=="1|2xx","unreadable and externally changed choices preserved");
        journal=new RoomJournal(); // Opening the room can refresh today's minutes or species.
        Check(journal.Reset(),"reset test ledger");
        for (int i=0;i<100;i++) Checkpoint(journal.Visit(start.AddDays(i*3),0,0,false));
        Check(journal.Visit(start.AddDays(297),0,0,false) && journal.TotalDays==100 &&
            RoomJournal.VisitSummary.Activities.All(bit=>journal.Through(100).Count(bit)==0) &&
            new[]{30,60,100}.All(d=>CompanionWindow.AlbumLetter(journal.Through(d)).Contains(start.ToString("yyyy 年 M 月 d 日"))) &&
            !CompanionWindow.AlbumLetter(journal.Through(100)).Contains("喝茶"),"quiet visits unlock without invented interactions");
    }

    private static void CheckPreview(Dictionary<string,Animation> art,string output)
    {
        var live=new RoomScene(art,delegate { throw new InvalidOperationException("preview interaction"); });
        var design=new RoomDesign { Desk=2,Tank=1,Light=1,Rug=1,Rain=true,Outfit=2 };
        design.Offsets[Furnishing.Tank]=new Vector(-8,5);
        design.Offsets[Furnishing.Desk]=new Vector(-12,3);
        live.SetFurniture(design);
        live.SetOutfit(design.Outfit);
        live.Configure(18,design.Rug,3,false,false);
        live.SetVisitDays(29);
        live.SetGrowth(2);
        live.ShowRibbon(true);
        var saved=new RoomSouvenirs();
        var frame=new Viewbox();
        var aquarium=new Int32Rect(425,14,126,60);
        var body=new Int32Rect(249,164,86,95);
        var empty=RuntimeChecks.Render(live,600,300,null,"empty");
        var species=new[]{1,3,4,5};
        live.SetFish(species);
        Array.Clear(species,0,species.Length);
        var before=RuntimeChecks.Render(live,600,300,output,"souvenir-custom-room");
        live.PreviewSouvenirs(frame,saved,Souvenir.Chime,design.Rug,3,2);
        var preview=RuntimeChecks.Render(frame,600,300,output,"souvenir-custom-preview");
        var copy=(RoomScene)frame.Child;
        Check(copy.Arrangement.Equals(design) && copy.Resting && copy.Period==live.Period &&
            Crop(before,body).SequenceEqual(Crop(preview,body)),"preview keeps the outfit, furniture offsets and dusk lighting");
        Check(!Crop(empty,aquarium).SequenceEqual(Crop(before,aquarium)) &&
            Crop(before,aquarium).SequenceEqual(Crop(preview,aquarium)),"preview shows the same four fish from the room snapshot");

        live.SetFish(new int[0]); // The single guest must replace all previously collected fish.
        live.SetOutfit(3);
        var guest=RuntimeChecks.Render(live,600,300,null,"guest");
        live.PreviewSouvenirs(frame,saved,Souvenir.Boat,design.Rug,3,2);
        var refreshed=RuntimeChecks.Render(frame,600,300,output,"souvenir-guest-preview");
        Check(frame.Child==copy && !Crop(empty,aquarium).SequenceEqual(Crop(guest,aquarium)) &&
            !Crop(before,aquarium).SequenceEqual(Crop(guest,aquarium)) &&
            Crop(guest,aquarium).SequenceEqual(Crop(refreshed,aquarium)) &&
            !Crop(before,body).SequenceEqual(Crop(guest,body)) && Crop(guest,body).SequenceEqual(Crop(refreshed,body)),
            "switching previews refreshes both guest fish and current outfit without advancing the scene");
        Check(!Directory.EnumerateFileSystemEntries(Profile.Home).Any(),"preview leaves the empty profile untouched");
    }

    private static byte[] Crop(BitmapSource image,Int32Rect box)
    {
        var data=new byte[box.Width*box.Height*4];
        image.CopyPixels(box,data,box.Width*4,0);
        return data;
    }

    private static void Checkpoint(bool ok)
    {
        if (!ok) throw new InvalidOperationException("seed visit");
    }
}
