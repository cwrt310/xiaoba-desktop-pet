using System;
using System.IO;
using System.Linq;
using XiaobaDesktop;

internal static class ContextChecks
{
    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException("Desktop context: " + message);
    }

    internal static void Run()
    {
        Check(Environment.GetEnvironmentVariable("XIAOBA_TEST_PROFILE")==Profile.Home, "require isolated profile");
        CheckMeetings();
        CheckSpeech();
        var utc = new DateTime(2026,8,12,16,22,0,DateTimeKind.Utc);
        var settings = new PetOptions { Percent=150, Automatic=false, AutoUpdate=false, Prioritize=false,
            Speech=2, SpeechMutedOn=new DateTime(2026,8,12) };
        int calls = 0;
        var current = new DesktopSignals { IdleKnown=true, NotificationKnown=true };
        var context = new DesktopContext(settings, delegate { calls++; return current; });
        Action<int,bool> tick = (t,mute) => context.Observe(utc.AddSeconds(t),1000L*t,mute);
        tick(0,false);
        Check(!context.Suppress && calls==1, "normal use");
        current.IdleSeconds = 299;
        tick(1,false); Check(!context.Suppress,"under idle threshold");
        current.IdleSeconds = 300;
        tick(2,false); Check(context.Suppress && context.Away,"at threshold");
        current.IdleSeconds = 0;
        tick(3,false); tick(6,false);
        Check(context.Suppress && !context.HasReturn && context.Reason.Contains("1 秒") &&
            context.TakeReturn()==null,"do not announce on first keystroke");
        current.Presenting=true;
        tick(7,false);
        current.Presenting=false; current.NotificationKnown=false;
        tick(8,false); tick(16,false);
        Check(context.Suppress,"missing shell data during presentation");
        current.NotificationKnown=true;
        tick(17,false); tick(21,false);
        Check(!context.Suppress && context.TakeReturn()==utc.AddSeconds(2) && !context.TakeReturn().HasValue,"one stable return");
        current.WindowsFocus=true;
        tick(22,false);
        Check(context.Suppress && context.Description.Contains("Windows 专注"),"Windows focus blocks notifications");
        current.WindowsFocus=false;
        current.ToastMode=1;
        tick(23,false); tick(27,false);
        Check(context.Suppress && !context.HasReturn && context.Description.Contains("优先"),
            "toast restriction remains after focus ends");
        current.ToastMode=0;
        tick(28,false); tick(32,false); tick(33,false);
        Check(!context.Suppress && context.HasReturn && context.TakeReturn()==utc.AddSeconds(22) && !context.HasReturn,
            "pending report survives a deferred display and is consumed once");
        foreach (string mode in new[]{"busy","locked","game","presenting"})
        {
            current.Busy=mode=="busy"; current.Locked=mode=="locked";
            current.Fullscreen=mode=="game"; current.Presenting=mode=="presenting";
            tick(34,false);
            Check(context.Suppress,mode);
            current.Busy=current.Presenting=current.Locked=current.Fullscreen=false;
            tick(35,true); tick(39,false);
            Check(!context.Suppress && context.TakeReturn()==null,"manual quiet wins");
        }
        current.Busy = true;
        tick(40,false);
        context.Configure(false,10,false);
        int before = calls;
        tick(41,false); tick(90,false);
        Check(!context.Suppress && calls==before && context.TakeReturn()==null && !context.Description.Contains("秒"),
            "disable discards signals and stops sampling");
        var restored = PetOptions.Load();
        Check(!restored.Aware && !restored.ReturnBrief && restored.AwayMinutes==10 && restored.Percent==150 &&
            !restored.Automatic && !restored.AutoUpdate && !restored.Prioritize &&
            restored.Speech==2 && restored.SpeechMutedOn==settings.SpeechMutedOn,"unrelated preferences retained");
        using (File.Open(Path.Combine(Profile.Home,"preferences.txt"),FileMode.Open,FileAccess.Read,FileShare.None))
        {
            var unavailable=PetOptions.Load();
            Check(!unavailable.Aware && unavailable.Speech==0,"inaccessible settings do not silently opt back in");
        }
        current.NotificationKnown=false; current.Busy=false;
        var unknown = new DesktopContext(new PetOptions(),()=>current);
        unknown.Observe(utc,0,false);
        Check(unknown.Suppress,"unknown shell state at startup prevents a popup");
        current.NotificationKnown=true;
        context.Configure(true,3,false);
        current.Busy = false; current.IdleSeconds = 180;
        tick(100,false); Check(context.Suppress,"reconfigured threshold");
        current.IdleSeconds = 0;
        tick(105,false); tick(110,false);
        Check(!context.Suppress && context.TakeReturn()==null,"optional report disabled");
        context.Configure(true,5,true);
        current.Locked=true; tick(120,false);
        Messages.SaveNotice(new Notice { source="Private", title="Private title", text="never quote", state="failed" },
            utc.AddSeconds(122),Guid.NewGuid(),false);
        if (context.Suppress) Messages.SilencePending();
        current.Locked=false; tick(125,false); tick(130,false);
        var start=context.TakeReturn().Value;
        var brief=Messages.Brief(start,utc.AddSeconds(130));
        Check(brief.Unread==1 && brief.Failed==1 && !brief.Summary().Contains("Private") &&
            !brief.Summary().Contains("quote") && brief.ReturnSummary()==brief.Summary() &&
            !Directory.GetFiles(Messages.Inbox,"*.json").Any(),"anonymous counts without replay");
        CheckReturnSummary();
        Messages.MarkAsRead(brief.First.Id);
        Check(Messages.Brief(start).Unread==0,"already read is excluded");
        var held = new Messages.HeldMail();
        var deferred = new System.Collections.Generic.HashSet<string>();
        var stop=utc.AddHours(4);
        var n = new Notice {source="Test",title="hidden",text="secret",state="waiting"};
        Messages.SaveNotice(n,stop.AddMinutes(-5),Guid.NewGuid(),false);
        held.Capture(deferred,null);
        Messages.SaveNotice(n,stop.AddTicks(-1),Guid.NewGuid(),false);
        var locked=Directory.GetFiles(Messages.Inbox,"*.json").Single();
        Messages.SaveNotice(n,stop,Guid.NewGuid(),false);
        using(File.Open(locked,FileMode.Open,FileAccess.Read,FileShare.None))
        {
            held.Capture(deferred,stop);
            Check(held.Unread().Unread==1 && held.Unread().Incomplete && deferred.Contains(locked),
                "cold start counted, locked last arrival cannot expose text");
        }
        Check(held.Unread().Unread==2 && Directory.GetFiles(Messages.Inbox,"*.json").Length==2,
            "new arrivals after return excluded from summary");
        Notice chosen;
        Check(Messages.Next(out chosen,deferred)!=locked && chosen!=null,"held mail never replays after unlock");
        Messages.Archive(locked);
        Messages.MarkAsRead(held.Unread().First.Id);
        Check(held.Unread().Unread==1,"exclude items read during suppression");
        var book=new MemoryBook();
        Check(MemoryPreferences.Check("默认专注0分钟")!=null && MemoryPreferences.Check("默认休息121分钟")!=null,"bound preset");
        book.Save("默认专注40分钟",utc);
        book.Save("默认专注15分钟",utc.AddSeconds(3));
        book.Save("默认休息8分钟",utc);
        book.Save("我的工作是测试默认休息50分钟",utc);
        var prefs=MemoryPreferences.From(new MemoryBook());
        Check(prefs.Focus==15 && prefs.Break==8 && prefs.Expand("陪我专注")=="专注15分钟" &&
            prefs.Expand("专注22分钟")=="专注22分钟","use latest explicit setting but never override explicit time");
        book.Remove(book.Items.First().Id);
        Check(MemoryPreferences.From(book).Focus==40,"revert to previous setting");
        book.Clear();
        prefs=MemoryPreferences.From(new MemoryBook());
        Check(prefs.Focus==25 && !prefs.HasFocus && prefs.Break==5 && prefs.Expand("专注")=="专注","reset after clear");
    }

    private static void CheckSpeech()
    {
        var local = new DateTime(2026,12,31,23,59,59,DateTimeKind.Local);
        var file = Path.Combine(Profile.Home,"preferences.txt");
        Directory.CreateDirectory(Profile.Home);
        File.WriteAllText(file,"size=175\npriority=off");
        var options = PetOptions.Load();
        Check(options.Speech==1 && options.SpeechMutedOn==DateTime.MinValue && options.CanSpeak(local) &&
            !options.Prioritize && options.Percent==175,"legacy preferences keep the occasional default");
        options.Automatic=false;
        Check(!options.CanSpeak(local),"automatic play gates speech");
        options.Automatic=true;
        options.Speech=0;
        options.Save();
        Check(!PetOptions.Load().CanSpeak(local),"disable speech independently");
        options.Speech=2;
        options.SpeechMutedOn=local;
        options.Save();
        var read=PetOptions.Load();
        Check(read.Speech==2 && read.SpeechMutedOn==local.Date && !read.CanSpeak(local) &&
            read.CanSpeak(local.AddSeconds(1)),"mute lasts through this local calendar day only");
        read.SpeechMutedOn=DateTime.MinValue;
        read.Save();
        Check(PetOptions.Load().CanSpeak(local),"unmute persists");
        File.WriteAllText(file,"speech=99\nsize=150");
        read=PetOptions.Load();
        Check(read.Speech==0 && read.Percent==150,"malformed frequency stays quiet without losing other options");
        File.WriteAllText(file,"speech=1\nspeechMutedOn=2026-02-30");
        Check(!PetOptions.Load().CanSpeak(DateTime.Now),"bad mute date stays quiet today");
        File.WriteAllText(file,new string('x',1025));
        Check(PetOptions.Load().Speech==0,"oversized settings stay quiet");
    }

    private static void CheckMeetings()
    {
        var friday = new DateTime(2026,8,14,9,30,0,DateTimeKind.Local).ToUniversalTime();
        var desktop = DesktopSignals.FromReadings(0,0,5);
        var context = new DesktopContext(new PetOptions(), () => desktop);
        Action<int> tick = seconds => context.Observe(friday.AddSeconds(seconds),1000L*(seconds+1),false);
        context.Observe(friday.AddDays(-1),0,false);
        Check(!context.Suppress,"no implicit meeting");
        context.SetMeetings(true,9*60+30,10*60);
        tick(-1);
        Check(!context.Suppress,"before local meeting");
        int generation = context.Generation;
        tick(0);
        Check(context.Suppress && !context.Away && context.Reason.Contains("会议") &&
            generation != context.Generation,"local meeting starts inclusively and invalidates pending display");
        desktop = DesktopSignals.FromReadings(0,0,3);
        tick(30*60-1);
        Check(context.Suppress && context.Reason.Contains("会议"),"last meeting second");
        tick(30*60);
        tick(31*60);
        Check(context.Suppress && !context.HasReturn && context.Description.Contains("全屏") &&
            !context.Reason.Contains("会议"),"fullscreen keeps mail quiet past the scheduled end");
        desktop = DesktopSignals.FromReadings(0,0,5);
        tick(32*60);
        tick(32*60+4);
        Check(!context.Suppress && context.TakeReturn()==friday && !context.HasReturn,
            "one return after both meeting and fullscreen clear");

        var local = new DesktopContext(new PetOptions { Aware=false }, delegate {
            throw new InvalidOperationException("A local meeting must not sample the desktop.");
        });
        var night = new DateTime(2026,8,14,23,30,0,DateTimeKind.Local);
        Action<DateTime> observe = time => local.Observe(time.ToUniversalTime(),0,false);
        local.SetMeetings(true,1410,30);
        observe(night);
        Check(local.Suppress && !local.Away && local.Description.Contains("已关闭"),"schedule independent of sensing");
        observe(night.AddMinutes(59));
        Check(local.Suppress,"Friday meeting extends into Saturday");
        observe(night.AddHours(1));
        Check(!local.Suppress && !local.HasReturn,"end exclusive without sensing or summary");
        observe(night.AddDays(1));
        Check(!local.Suppress,"no Saturday meeting");
        observe(night.AddDays(2).AddMinutes(45));
        Check(!local.Suppress,"no Sunday meeting extending into Monday");
        observe(night.AddDays(3));
        Check(local.Suppress,"Monday starts a new interval");
        local.SetMeetings(false,1410,30);
        observe(night.AddDays(3));
        Check(!local.Suppress && !local.HasReturn,"schedule disabled while active");
        local.SetMeetings(true,1410,1410);
        observe(night.AddDays(3));
        Check(!local.Suppress,"equal endpoints do not mute a full day");
        local.SetMeetings(true,1410,1440);
        observe(night.AddDays(3));
        Check(!local.Suppress,"invalid schedule ignored");
    }

    private static void CheckReturnSummary()
    {
        var brief = new Briefing();
        Action<string,string,bool> include = (source,state,unread) => brief.Include(new HistoryEntry {
            Unread = unread, Notice = new Notice { source=source, state=state, title="Sensitive", text="Private" }
        });
        include("微信","review",true);
        include("WeChat","review",true);
        include("QQ","waiting",true);
        include("qq","failed",false);
        include("Codex","failed",true);
        include("QQ · Private","review",true);
        Check(brief.ReturnSummary()=="5 条未读 · 1 条失败 · 1 条待处理\nCodex 1 条 · QQ 1 条 · 微信 2 条 · 其他 1 条" &&
            !brief.Summary().Contains("QQ") && brief.First.Source=="Codex",
            "fixed labels, aliases, action-first order, read excluded, no titles or body");
        brief.Incomplete = true;
        Check(brief.ReturnSummary().Contains("暂时无法读取"),"partial source totals are labeled");
    }
}
