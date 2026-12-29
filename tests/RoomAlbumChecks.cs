using System;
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
        Func<CompanionWindow> open=()=>new CompanionWindow(new Companion(),art["idle"].Frames[0],
            a=>{},id=>{},ids=>{},lakeMotions:art);
        var panel=open();
        var root=(Grid)panel.Content;
        Action<string> click=name=>((Button)root.FindName(name)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Func<string,bool> visible=name=>((FrameworkElement)root.FindName(name)).Visibility==Visibility.Visible;
        click("RoomTab"); click("VisitAlbum");
        Check(visible("Album") && !visible("AlbumGreet") && !visible("AlbumRibbon"),"day one photo and locked rewards");
        RuntimeChecks.Render(root,474,340,output,"album-small");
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
        Check(year.Stars==journal.Stars && year.FocusDays==183 && year.TeaDays==122 && year.PatDays==243 &&
            CompanionWindow.AlbumLetter(year).Contains("183 天"),"memoir uses actual totals");
        panel=open();
        root=(Grid)panel.Content;
        click("RoomTab"); click("RoomLog"); click("AlbumToggle");
        RuntimeChecks.Render(root,620,690,output,"album-year");
        var dates=(Panel)root.FindName("AlbumDates");
        Check(dates.Children.Count==7 && dates.Children.OfType<Button>().All(b=>b.IsEnabled) &&
            visible("AlbumGreet") && visible("AlbumRibbon"),"retroactive rewards");
        foreach (Button b in dates.Children)
        {
            b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(((TextBlock)root.FindName("AlbumTitle")).Text.Contains("第 "+b.Content+" 天"),"select milestone "+b.Content);
            if (b.Content.ToString()=="30") RuntimeChecks.Render(root,620,670,output,"album-month");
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
        click("RoomLog"); click("AlbumToggle"); click("AlbumGreet");
        var scene=(RoomScene)((Viewbox)root.FindName("RoomFrame")).Child;
        Check(scene.Activity=="greet" && !visible("Album"),"manual heart greeting");
        scene.Advance(.9);
        RuntimeChecks.Render(root,620,670,output,"album-greeting");
        panel.Close();
        panel=open(); root=(Grid)panel.Content;
        click("RoomTab"); click("RoomLog"); click("AlbumToggle");
        Check(((Button)root.FindName("AlbumRibbon")).Content.ToString().Contains("摘下"),"ribbon remembered");
        click("AlbumRibbon");
        Check(File.ReadAllText(setting)=="0" && new RoomJournal().TotalDays==365,"remove ribbon preserves visits");
        panel.Close();
    }

    private static void Checkpoint(bool ok)
    {
        if (!ok) throw new InvalidOperationException("seed visit");
    }
}
