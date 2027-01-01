using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using XiaobaDesktop;

internal static class AssistantChecks
{
    static void Check(bool ok,string label)
    {
        if (!ok) throw new InvalidOperationException(label);
        Console.WriteLine("PASS "+label);
    }

    internal static void Run(string output)
    {
        Check(Profile.Home==Environment.GetEnvironmentVariable("XIAOBA_TEST_PROFILE") &&
            !Directory.EnumerateFileSystemEntries(Profile.Home).Any(),"isolated assistant");
        var app=new Application { ShutdownMode=ShutdownMode.OnExplicitShutdown };
        SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
        var now=DateTime.UtcNow;
        int minutes;
        Check(!AssistantOptions.ParseTime("24:60",out minutes) && AssistantOptions.ParseTime("9:30",out minutes) &&
            minutes==570,"validate local schedule");
        Check(AssistantOptions.Load().EnabledCount==0 && !Directory.EnumerateFileSystemEntries(Profile.Home).Any(),
            "no opt-in or files on first use");
        var memories=new MemoryBook();
        Check(memories.Save("每周三整理读书笔记",now.AddDays(-2))==null && memories.Save("我喜欢在午后喝茶",now)==null,"sample memories");
        var state=new Companion();
        int reads=0;
        bool failRefresh=false;
        var context=new DesktopContext(new PetOptions { Aware=false },()=>{ throw new InvalidOperationException(); });
        var panel=new CompanionWindow(state,Animation.Load()["idle"].Frames[0],a=>{},id=>reads++,ids=>{
            if (failRefresh) throw new IOException("Synthetic notification failure");
        },context);
        var root=(Grid)panel.Content;
        Action<string> click=id=>((Button)root.FindName(id)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Action<string,bool> toggle=(id,on)=>{
            var c=(CheckBox)root.FindName(id);
            c.IsChecked=on;
            c.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
        };
        Func<string,string> label=id=>((TextBlock)root.FindName(id)).Text;
        Func<string,TextBox> edit=id=>(TextBox)root.FindName(id);
        Func<string,bool> shown=id=>((FrameworkElement)root.FindName(id)).Visibility==Visibility.Visible;
        Check(shown("HomeView") && !shown("MindView") && !shown("TodayStats"),"opt-in landing");
        Check(((System.Windows.Controls.Primitives.UniformGrid)root.FindName("MainTabs")).Children.Count==3 &&
            root.FindName("AssistantView")==null && root.FindName("RoomWrite")==null && root.FindName("ModelConfig")==null,
            "three primary destinations with no model or temporary diary");
        RuntimeChecks.Render(root,620,670,output,"panel-home");
        click("TodayMore");
        Check(shown("SettingsDrawer") && shown("PermissionsPage"),"permissions from daily summary");
        bool opened=false;
        panel.OpenDesktopPreferences=delegate {
            var desktop=new DesktopPreferences(new PetOptions(),delegate { throw new InvalidOperationException("render wrote settings"); });
            try
            {
                var surface=(FrameworkElement)desktop.Content;
                surface.SetValue(Control.BackgroundProperty,desktop.Background);
                RuntimeChecks.Render(surface,520,662,output,PanelTheme.IsDark ? "preferences-dark" : "preferences");
                Check(surface.ActualWidth==520 && surface.ActualHeight==662,"desktop preferences fit the window");
                opened=true;
            }
            finally { desktop.Close(); }
        };
        click("DesktopPreferences");
        Check(opened,"desktop preferences callback");
        edit("MeetingStart").Text="28:90";
        toggle("AssistMeetings",true);
        Check(!state.Assistant.Meetings && shown("AssistError"),"invalid meeting rejected");
        edit("MeetingStart").Text="09:30"; edit("MeetingEnd").Text="10:15";
        toggle("AssistMeetings",true);
        edit("MeetingStart").Text="08:45";
        toggle("AssistToday",true); toggle("AssistBuild",true);
        click("SenseTab"); click("PermissionsTab");
        Check(edit("MeetingStart").Text=="08:45","other settings keep unsaved schedule");
        var saved=AssistantOptions.Load();
        Check(saved.EnabledCount==3 && saved.StartMinute==570 && saved.EndMinute==615,"permissions persisted");
        edit("MeetingStart").Text="09:30";
        int round=0;
        Action<int,bool> finish=(length,rest)=>{
            var due=now.AddSeconds(-(++round));
            state.Clock.Start(length,"sample-private-label",rest,due.AddMinutes(-length));
            var pending=state.FinishAsync(due);
            RuntimeChecks.WaitForView(()=>pending.IsCompleted,"finish signal");
            Check(pending.GetAwaiter().GetResult(),"finish succeeded");
        };
        finish(20,false);
        Check(!File.Exists(Path.Combine(Profile.Home,"focus-habits.txt")),"disabled habit tracking");
        toggle("AssistHabits",true);
        finish(25,false); finish(15,false); finish(25,false); finish(5,true);
        var history=new WorkHabits();
        Check(history.Rounds==3 && history.Usual==25 && !File.ReadAllText(Path.Combine(Profile.Home,"focus-habits.txt")).Contains("private"),
            "only finished focus, no titles");
        click("PermissionsTab");
        edit("BuildText").Text=edit("BuildText").Text.Replace(System.Reflection.Assembly.GetExecutingAssembly().Location, @".\XiaobaDesktop.exe");
        RuntimeChecks.Render(root,620,670,output,"panel-access");
        RuntimeChecks.Render(root,366,485,output,"panel-access-small");
        Action<string,string,string> notice=(source,title,status)=>Messages.SaveNotice(new Notice {
            source=source,title=title,text="PRIVATE-NOTICE",state=status},DateTime.UtcNow,Guid.NewGuid(),true);
        notice("构建","构建失败 · 星湖","failed");
        notice("GitHub","等待代码审查","waiting");
        notice("Codex","需要你确认下一步","waiting");
        click("SettingsBack");
        var rows=(StackPanel)root.FindName("TodayRows");
        RuntimeChecks.WaitForView(()=>shown("TodayStats") && rows.Children.Count==3,"resolve actionable messages");
        Check(label("TodayFailed")=="1" && label("TodayWaiting")=="2" && reads==0 && shown("HabitStart"),"prioritized without reading");
        var meeting=new DateTime(2026,12,28,9,45,0,DateTimeKind.Local).ToUniversalTime();
        context.Observe(meeting,0,false);
        panel.Refresh(meeting);
        Check(label("TodayQuiet").Contains("会议"),"live quiet start");
        context.Observe(meeting.AddMinutes(30),1000,false);
        panel.Refresh(meeting.AddMinutes(30));
        Check(!label("TodayQuiet").Contains("会议"),"live quiet end");
        RuntimeChecks.Render(root,620,670,output,"panel-today");
        RuntimeChecks.Render(root,366,485,output,"panel-today-small");
        click("Mind"); click("MemoryTab");
        Check(shown("MemoryPane") && ((StackPanel)root.FindName("Facts")).Children.Count==2,"memory editor in settings");
        edit("NewFact").Text="unsaved input";
        click("Theme"); click("Language");
        Check(PanelTheme.IsDark && PanelTheme.English && edit("NewFact").Text=="unsaved input" && panel.HasDraft,
            "instant style switch preserves memory draft");
        RuntimeChecks.Render(root,620,670,output,"panel-memory-dark");
        edit("NewFact").Clear();
        click("PermissionsTab");
        RuntimeChecks.Render(root,474,620,output,"panel-permissions-dark");
        click("DesktopPreferences");
        click("SenseTab");
        RuntimeChecks.Render(root,620,670,output,"panel-notifications-dark");
        click("SettingsBack");
        RuntimeChecks.WaitForView(()=>shown("TodayStats") && label("TodayHint").Contains("unread"),"localized live briefing");
        RuntimeChecks.Render(root,620,670,output,"panel-home-dark");
        edit("Input").Text="todo Keep this literal";
        click("Send");
        Check(state.Items.Any(m=>m.Text=="Keep this literal"),"English task verb preserves body");
        click("MessagesTab");
        var inbox=(Grid)((Border)root.FindName("MessageHost")).Child;
        var mark=(Button)inbox.FindName("MarkAll");
        var undo=(Button)inbox.FindName("UndoRead");
        RuntimeChecks.WaitForView(()=>mark.IsEnabled,"dark inbox loaded");
        RuntimeChecks.Render(root,620,670,output,"panel-inbox-dark");
        failRefresh=true;
        mark.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        RuntimeChecks.WaitForView(()=>undo.IsEnabled && ((TextBlock)inbox.FindName("BatchStatus")).Text.Contains("could not refresh"),
            "failed notification callback keeps undo available");
        failRefresh=false;
        undo.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        RuntimeChecks.WaitForView(()=>mark.IsEnabled && !undo.IsEnabled,"undo after notification failure");
        click("RoomTab");
        RuntimeChecks.Render(root,620,670,output,"panel-room-dark");
        Check(label("RoomGrowth").Contains("focus days"),"room growth follows panel language");
        click("RoomDecor");
        RuntimeChecks.Render(root,620,670,output,"panel-outfit-dark");
        click("DesignTab1");
        RuntimeChecks.Render(root,620,670,output,"panel-layout-dark");
        click("RoomCancel"); click("DailyMenu");
        RuntimeChecks.Render(root,620,670,output,"panel-daily-dark");
        click("DailyMenu");
        var quick=new QuickPanel(new PetOptions { SpeechMutedOn=DateTime.Today.AddDays(1) },Animation.Load()["idle"].Frames[0],2,delegate {});
        var menu=(Grid)quick.Content;
        Action<string> openMenu=id=>((Button)menu.FindName(id)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        quick.Refresh("自在",true,DateTime.MinValue);
        RuntimeChecks.Render(menu,312,334,output,"quick-menu-dark");
        openMenu("More");
        RuntimeChecks.Render(menu,312,413,output,"quick-actions-dark");
        openMenu("Back"); openMenu("Options");
        RuntimeChecks.Render(menu,312,386,output,"quick-preferences-dark");
        Check(((TextBlock)menu.FindName("Heading")).Text=="Preferences","quick menu uses the selected language");
        Check(((TextBlock)menu.FindName("SpeechStatus")).Text=="Off today","chat stays muted after clock rollback");
        quick.Close();
        click("LakeTab"); Check(shown("LakeView"),"games are inside the room");
        click("BackToRoom"); click("RoomLog");
        RuntimeChecks.Render(root,620,670,output,"panel-journal-dark");
        click("AlbumToggle");
        RuntimeChecks.Render(root,620,670,output,"panel-album-dark");
        click("AlbumBack");
        click("Mind"); click("SettingsBack");
        Check(shown("RoomDiary") && shown("RoomView"),"settings returns to room journal");
        click("Mind"); click("PermissionsTab");
        click("Theme"); click("Language");
        Check(!PanelTheme.IsDark && !PanelTheme.English && !panel.HasDraft,"switch back in place");
        click("DisableAssistant");
        Check(AssistantOptions.Load().EnabledCount==0 && !shown("TodayStats") && rows.Children.Count==0 &&
            history.Rounds==3,"one-click opt-out");
        finish(17,false);
        Check(new WorkHabits().Rounds==3,"no new observations after opt-out");
        WorkHabits.Delete();
        Check(new WorkHabits().Rounds==0 && new MemoryBook().Items.Count()==2,"delete aggregates independently");
        click("SettingsBack");
        click("BackHome");
        Check(shown("HomeView") && !shown("SettingsDrawer"),"return home");
        panel.Close();
        var file=Path.Combine(Profile.Home,"assistant-settings.txt");
        string permissions=File.ReadAllText(file);
        Check(!permissions.Contains("example") && !permissions.Contains("SAMPLE") && !permissions.Contains("午后"),"no private material in switches");
        File.WriteAllText(file,"1|00001|540|600");
        var legacy=AssistantOptions.Load();
        Check(!legacy.Unavailable && legacy.EnabledCount==0,"legacy diary flag never enables a feature");
        legacy.Build=true; legacy.Save();
        Check(File.ReadAllText(file)=="1|01001|540|600","unrelated edits preserve legacy data");
        File.WriteAllText(file,"damaged");
        var damaged=AssistantOptions.Load();
        Check(damaged.Unavailable && damaged.EnabledCount==0 && File.ReadAllText(file)=="damaged","corrupt settings fail closed");
        Check(app.Windows.Count==0,"single window");
    }
}
