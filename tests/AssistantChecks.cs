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
        var context=new DesktopContext(new PetOptions { Aware=false },()=>{ throw new InvalidOperationException(); });
        var panel=new CompanionWindow(state,Animation.Load()["idle"].Frames[0],a=>{},id=>reads++,ids=>{},context);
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
        click("HomeAssistant");
        Check(shown("AssistantView") && !shown("MindView") && !shown("TodayStats"),"opt-in landing");
        RuntimeChecks.Render(root,620,670,output,"assistant-off");
        click("TodayMore");
        edit("MeetingStart").Text="28:90";
        toggle("AssistMeetings",true);
        Check(!state.Assistant.Meetings && shown("AssistError"),"invalid meeting rejected");
        edit("MeetingStart").Text="09:30"; edit("MeetingEnd").Text="10:15";
        toggle("AssistMeetings",true);
        edit("MeetingStart").Text="08:45";
        toggle("AssistToday",true); toggle("AssistDiary",true); toggle("AssistBuild",true);
        click("AssistTab1"); click("AssistTab3");
        Check(edit("MeetingStart").Text=="08:45","other settings keep unsaved schedule");
        var saved=AssistantOptions.Load();
        Check(saved.EnabledCount==4 && saved.StartMinute==570 && saved.EndMinute==615,"permissions persisted");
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
        click("AssistTab3");
        edit("BuildText").Text=edit("BuildText").Text.Replace(System.Reflection.Assembly.GetExecutingAssembly().Location, @".\XiaobaDesktop.exe");
        RuntimeChecks.Render(root,620,670,output,"assistant-access");
        RuntimeChecks.Render(root,366,485,output,"assistant-access-small");
        Action<string,string,string> notice=(source,title,status)=>Messages.SaveNotice(new Notice {
            source=source,title=title,text="PRIVATE-NOTICE",state=status},DateTime.UtcNow,Guid.NewGuid(),true);
        notice("构建","构建失败 · 星湖","failed");
        notice("GitHub","等待代码审查","waiting");
        notice("Codex","需要你确认下一步","waiting");
        click("AssistTab0");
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
        RuntimeChecks.Render(root,620,670,output,"assistant-today");
        RuntimeChecks.Render(root,366,485,output,"assistant-today-small");
        click("AssistTab1");
        var facts=(StackPanel)root.FindName("DiaryFacts");
        Check(facts.Children.Count==2 && !shown("DiaryPaper"),"no automatic diary inclusion");
        ((CheckBox)facts.Children[0]).IsChecked=true;
        click("WriteDiary");
        Check(label("DiaryBody").Contains("午后喝茶") && !label("DiaryBody").Contains("读书笔记") &&
            !label("DiaryBody").Contains("PRIVATE") && !label("DiaryBody").Contains("private"),"only selected fact");
        RuntimeChecks.Render(root,620,670,output,"assistant-diary");
        click("PolishDiary");
        Check(!shown("ModelConfig") && edit("ModelQuestion").Text.Contains("午后喝茶") && !shown("ModelConfirm"),"polish is a private preview");
        toggle("EnableModel",true);
        edit("ModelId").Text="local-example";
        click("ModelSend");
        Check(shown("ModelConfirm") && label("ModelHint").Contains("127.0.0.1"),"local destination preview");
        RuntimeChecks.Render(root,620,670,output,"assistant-model");
        var key=(PasswordBox)root.FindName("ModelKey");
        key.Password="FAKE-SAMPLE-KEY";
        edit("ModelUrl").Text="https://example.invalid/v1";
        Check(!shown("ModelConfirm") && key.Password=="","address edits drop key and invalidate approval");
        click("ModelSend");
        Check(shown("ModelConfirm") && label("ModelHint").Contains("外部服务"),"external warning");
        click("ModelCancel");
        Check(panel.HasDraft,"protect question on exit");
        click("AssistTab3"); toggle("AssistDiary",false);
        Check(facts.Children.Count==0 && label("DiaryBody")=="" && edit("ModelQuestion").Text=="" &&
            !edit("ModelQuestion").CanUndo && !panel.HasDraft,"revocation clears derived drafts");
        click("DisableAssistant");
        Check(AssistantOptions.Load().EnabledCount==0 && !shown("ModelConfig") && history.Rounds==3,"one-click opt-out");
        finish(17,false);
        Check(new WorkHabits().Rounds==3,"no new observations after opt-out");
        WorkHabits.Delete();
        Check(new WorkHabits().Rounds==0 && new MemoryBook().Items.Count()==2,"delete aggregates independently");
        click("AssistantBack");
        Check(shown("HomeView") && !shown("AssistantView"),"return home");
        click("Mind"); click("MindAssistant"); click("AssistantBack");
        Check(shown("MindView") && !shown("AssistantView"),"return to memory");
        click("RoomTab"); click("RoomLog"); click("RoomWrite"); click("AssistantBack");
        Check(shown("RoomDiary") && !shown("AssistantView"),"return to room diary");
        panel.Close();
        var file=Path.Combine(Profile.Home,"assistant-settings.txt");
        string permissions=File.ReadAllText(file);
        Check(!permissions.Contains("example") && !permissions.Contains("SAMPLE") && !permissions.Contains("午后"),"no private material in switches");
        File.WriteAllText(file,"damaged");
        var damaged=AssistantOptions.Load();
        Check(damaged.Unavailable && damaged.EnabledCount==0 && File.ReadAllText(file)=="damaged","corrupt settings fail closed");
        Check(app.Windows.Count==0,"single window");
    }
}
