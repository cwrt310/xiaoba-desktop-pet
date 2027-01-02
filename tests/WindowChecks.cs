using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using System.IO;

namespace XiaobaDesktop
{
    internal sealed partial class CompanionWindow
    {
        internal void TestFloat(bool on) { if (on) FloatRoom(); else ExpandRoom(); }
    }
    internal sealed partial class PetWindow
    {
        private long? testTime;
        private static void Test(bool ok,string message)
        {
            if (!ok) throw new InvalidOperationException(message);
            Console.WriteLine("PASS "+message);
        }
        private static void DispatchUntil(Func<bool> done)
        {
            var end=DateTime.UtcNow.AddSeconds(7);
            while (!done()) {
                Dispatcher.CurrentDispatcher.Invoke(DispatcherPriority.Background,new Action(delegate {}));
                if (DateTime.UtcNow>end) throw new TimeoutException("Dispatcher operation");
                Thread.Sleep(5);
            }
        }
        internal static void TestHost(string key)
        {
            Test(Profile.Channel.StartsWith(@"Local\XiaobaTest-"),"isolated IPC");
            Directory.CreateDirectory(Messages.Inbox);
            var app=new Application { ShutdownMode=ShutdownMode.OnExplicitShutdown };
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            new PetOptions { Aware=false,AutoUpdate=false,Speech=2 }.Save();
            using (var signal=new EventWaitHandle(false,EventResetMode.AutoReset)) {
                var w=new PetWindow(signal,signal,signal,signal,signal,signal,new Dictionary<string,EventWaitHandle>());
                try {
                    w.testTime=0; w.Show(); w.timer.Stop();
                    DispatchUntil(()=>!w.reading && !w.ticking);
                    Test(new WindowInteropHelper(w).Handle!=IntPtr.Zero,"real WPF desktop");
                    w.SetRendering(false); w.idleWake.Stop(); w.testTime=0;
                    w.dirty=false; w.Play("idle"); w.idleWake.Stop();
                    w.CheckScene(key);
                } finally {
                    if (w.desk!=null) w.desk.Close();
                    if (!w.closed) w.Close();
                }
            }
            app.Shutdown();
        }
        private void Step(long at)
        {
            testTime=at; StoryTick(at); RenderMotion(this,EventArgs.Empty);
            SetRendering(false); idleWake.Stop();
        }
        private static void CheckRainPolicy()
        {
            File.WriteAllText(Path.Combine(Profile.Home,"preferences.txt"),"autoUpdate=off\nrain=on");
            var prefs=PetOptions.Load();
            Test(prefs.RainAudio && !prefs.FocusRain,"legacy rain preference does not enable focus audio");
            var utc=new DateTime(2026,8,12,14,0,0,DateTimeKind.Utc);
            var clock=new FocusClock();
            var signal=new DesktopSignals { NotificationKnown=true,IdleKnown=true };
            var desktop=new DesktopContext(prefs,()=>signal);
            desktop.Observe(utc,0,false);
            Func<bool,bool> play=scene=>DesktopAudio.ShouldRain(prefs,clock,desktop,false,scene,utc);
            Test(play(true) && !play(false),"scene audio needs a rain scene");
            clock.Start(25,"Focus",false,utc);
            Test(!play(true) && !play(false),"legacy rain stays silent during focus even in a rainy room");
            prefs.RainAudio=false; prefs.FocusRain=true; prefs.Save();
            var saved=PetOptions.Load();
            Test(saved.FocusRain && !saved.RainAudio && play(false),"focus audio is independent of scene audio");
            Test(!DesktopAudio.ShouldRain(prefs,clock,desktop,false,false,utc.AddTicks(-1)),
                "a clock rollback before the session start silences rain");
            prefs.RainAudio=true;
            Test(!DesktopAudio.ShouldRain(prefs,clock,desktop,true,true,utc),"manual quiet overrides both rain options");
            signal.Locked=true;
            desktop.Observe(utc,0,false);
            Test(!play(true),"lock silences rain");
            signal.Locked=false;
            desktop.Observe(utc.AddSeconds(1),1000,false);
            Test(!play(true),"keep rain silent during unlock confirmation");
            utc=utc.AddSeconds(5);
            desktop.Observe(utc,5000,false);
            Test(play(false),"resume focus rain after stable unlock");
            prefs.WatchSystem=false;
            signal.Locked=true;
            desktop.Observe(utc,5000,false);
            Test(play(false),"disabled system checks do not force a lock reading");
            signal.IdleSeconds=60*prefs.AwayMinutes;
            desktop.Observe(utc,5000,false);
            Test(!play(false),"idle suppression still applies with system checks off");
            prefs.Aware=false;
            desktop=new DesktopContext(prefs,delegate { throw new InvalidOperationException("unexpected sample"); });
            desktop.Observe(utc,5000,false);
            Test(play(false),"focus rain does not require sensing");
            clock.Pause(utc);
            Test(!play(true),"a rain scene cannot bypass a paused timer");
            utc=utc.AddMinutes(1);
            clock.Resume(utc);
            Test(play(false),"resuming a timer restores focus rain");
            var due=clock.DueUtc;
            Test(DesktopAudio.ShouldRain(prefs,clock,desktop,false,false,due.AddTicks(-1)) &&
                !DesktopAudio.ShouldRain(prefs,clock,desktop,false,true,due),"stop rain at the exact focus deadline");
            using (File.Open(Path.Combine(Profile.Home,"focus.json"),FileMode.Open,FileAccess.Read,FileShare.None)) {
                var blocked=new FocusClock();
                Test(blocked.Unavailable && !DesktopAudio.ShouldRain(prefs,blocked,desktop,false,true,utc),
                    "unreadable timer never starts rain");
            }
            clock.Start(5,"Rest",true,utc);
            Test(!play(true),"a break stays silent in a rainy room");
            clock.Cancel();
            Test(play(true),"scene audio returns when the timer is gone");
        }
        private void CheckScene(string key)
        {
            if (key=="clicks") {
                options.Reduced=true;
                foreach (var head in new[]{false,true}) {
                    Play("idle");
                    StartPress(1); touchedHead=head; FinishDrag(false);
                    Test(motion=="idle" && pendingTap.IsEnabled,"first release waits without playing an animation");
                    StartPress(2); FinishDrag(false);
                    Test(!pendingTap.IsEnabled && motion=="jumping" && !bond.Nature.HasData,
                        "second press cancels the wave or pat and does not add memory");
                    testTime=started+200;
                    RenderMotion(this,EventArgs.Empty);
                    Test(placement.Matrix.M22<Animation.Rest.M22 && stride.Visibility==Visibility.Collapsed,
                        "reduced double click stays grounded");
                    testTime=started+440;
                    RenderMotion(this,EventArgs.Empty);
                    Test(motion=="idle","reduced double click settles");
                }
                StartPress(1); touchedHead=false; FinishDrag(false);
                Play("idle");
                Test(pendingTap.IsEnabled,"returning to idle preserves a pending single tap");
                DispatchUntil(()=>!pendingTap.IsEnabled);
                Test(motion=="waving","an isolated single click still waves");
                options.Reduced=false;
                StartPress(1); touchedHead=true; FinishDrag(false);
                Test(motion=="pat" && !pendingTap.IsEnabled,"ordinary head pat stays immediate");
                return;
            }
            if (key=="display") {
                Test(envelope.Visibility==Visibility.Collapsed,"hide empty mail indicator");
                RenderEnvelope(true); Test(envelope.IsVisible,"show unread mail indicator");
                RenderEnvelope(false); Test(!envelope.IsVisible,"clear mail indicator");
                var left=MonitorSpace.FromPixels(new System.Drawing.Rectangle(-1920,0,1920,1080),2.0/3);
                var pos=PetLayout.Beside(left.Work,new Rect(left.Dip(-19,1040),new Size(1,1)),270,260);
                Test(left.Work.Contains(new Rect(pos,new Size(270,260))),"negative coordinates at 150%");
                var secondScreen=MonitorSpace.FromPixels(new System.Drawing.Rectangle(1920,0,1920,1080),.5);
                var d=secondScreen.SavedOrigin(new Point(2050,150));
                Test(secondScreen.Restored(d.X,d.Y,125,135)==new Point(2050,150),"overlapping logical coordinates on 200% display");
                SavePosition(); Test(File.ReadAllText(position).StartsWith("v2 "),"monitor identity persisted");
                File.WriteAllText(position,"15 25"); RestorePosition();
                Test(!Double.IsNaN(Left),"accept legacy two-column positions");
                var prefs=new DesktopPreferences(options,delegate {}) { Owner=this };
                prefs.Show(); prefs.UpdateLayout(); Test(prefs.IsVisible,"desktop preferences open"); prefs.Close();
                var saved=options.Copy(); saved.WatchIdle=false; saved.Pin=false; saved.Reduced=true; saved.Save();
                var reload=PetOptions.Load();
                Test(!reload.WatchIdle && reload.WatchSystem && !reload.Pin && reload.Reduced && !reload.Aware,"upgrade and options roundtrip");
                using (var wav=DesktopAudio.Sound(true)) {
                    byte[] raw=wav.ToArray();
                    const int samples=22050*8;
                    Test(raw.Length==44+samples*2,"rain wav length");
                    Func<int,int,double> rms=(start,len)=>{
                        double sum=0;
                        for (int i=0;i<len;i++) {
                            short s=BitConverter.ToInt16(raw,44+(start+i)*2);
                            sum+=s*(double)s;
                        }
                        return Math.Sqrt(sum/len);
                    };
                    double head=rms(0,512), mid=rms(samples/2,4096), tail=rms(samples-512,512);
                    Test(head>mid*.45 && tail>mid*.45 && head<mid*1.8 && tail<mid*1.8,"seamless rain loop without edge dip");
                    Func<int,int> sample=i=>BitConverter.ToInt16(raw,44+2*((i+samples)%samples));
                    foreach (int boundary in new[]{0,22050/2}) {
                        double step=0;
                        for (int n=-512;n<=512;n++) {
                            if (n==0) continue;
                            double delta=sample(boundary+n)-sample(boundary+n-1);
                            step+=delta*delta;
                        }
                        Test(Math.Abs(sample(boundary)-sample(boundary-1))<4*Math.Sqrt(step/1024),
                            "no abrupt jump at the loop or the end of the crossfade");
                    }
                }
                CheckRainPolicy();
                bool prevRain=options.FocusRain;
                options.FocusRain=true;
                companion.Clock.Start(25,"Focus",false,DateTime.UtcNow);
                Test(ShouldPlayRain,"rain audio enabled during active focus");
                companion.Clock.Pause(DateTime.UtcNow);
                Test(!ShouldPlayRain,"rain audio pauses when focus is paused");
                companion.Clock.Resume(DateTime.UtcNow);
                Test(ShouldPlayRain,"focus rain resumes with sensing off");
                WatchAudioSession();
                AudioSessionChanged(this,new Microsoft.Win32.SessionSwitchEventArgs(Microsoft.Win32.SessionSwitchReason.SessionLock));
                DispatchUntil(()=>audioLocked);
                Test(!ShouldPlayRain,"a lock event stops sound even when desktop sampling is off");
                AudioSessionChanged(this,new Microsoft.Win32.SessionSwitchEventArgs(Microsoft.Win32.SessionSwitchReason.SessionUnlock));
                DispatchUntil(()=>!audioLocked);
                Test(ShouldPlayRain,"unlock re-evaluates the active timer");
                quietUntil=DateTime.UtcNow.AddMinutes(5);
                Test(!ShouldPlayRain,"rain audio respects quiet mode");
                quietUntil=DateTime.MinValue;
                companion.Clock.Cancel();
                options.FocusRain=prevRain;
                WatchAudioSession();
                Test(!watchingAudio,"turning off sound removes the session listener");
                return;
            }
            if (key=="float") {
                CreditDesktop(92000); CreditDesktop(160000);
                Test(new RoomJournal().TotalDays==1,"desktop credits one day");
                OpenRoom(); desk.UpdateLayout(); desk.TestFloat(true); SyncRoom();
                Test(folded && Opacity==0 && !IsHitTestVisible,"one visible companion");
                RecallPet();
                Test(!folded && Opacity==1 && IsHitTestVisible && new RoomJournal().TotalDays==1,"return to desktop without double credit");
                return;
            }
            if (key=="clocks") {
                options.SpeechMutedOn=DateTime.Today;
                Test(!options.CanSpeak(DateTime.Today.AddDays(-1)) && options.CanSpeak(DateTime.Today.AddDays(1)),"clock rollback cannot unmute");
                QuickAction("speech2"); Test(options.CanSpeak(DateTime.Now),"intentional unmute");
                testTime=16000; QuickAction("speech2"); Test(day.Due(31000),"same frequency keeps schedule");
                for (long t=16000;t<=33000;t+=500) Step(t);
                // The synthetic gap can reschedule the first activity.
                for (long t=33500;t<=70000 && !day.Active;t+=500) Step(t);
                Test(day.Active,"started a scene");
                var utc=DateTime.UtcNow;
                CheckResume(ElapsedMs,utc); CheckResume(ElapsedMs+100,utc.AddHours(8));
                Test(!day.Active && motion=="idle","wall clock discontinuity cancels");
                return;
            }
            if (key=="interrupt") {
                for (int phase=0; phase<6; phase++) {
                    // Isolate each phase so a prior message's cooldown cannot mask delivery.
                    EndStory(true); Dismiss(); Play("idle");
                    if (dirty) { ReadNext(); DispatchUntil(()=>!reading); }
                    if (phase==5) Test(bond.Clear() && bond.Habits.SetEnabled(false),"pause memory for final reply");
                    day.FrequencyChanged(ElapsedMs);
                    bool hit=false,first=false;
                    for (long stop=ElapsedMs+108000;ElapsedMs<stop; ) {
                        Step(ElapsedMs+100);
                        if (!day.Active) continue;
                        bool open=aside!=null && aside.IsVisible;
                        int current=day.Action==day.Scene.Steps[0] && !first ? 0 : !first ? 0 : 2;
                        if (open && !first) { first=true; current=1; }
                        else if (open && first) current=day.Action==day.Scene.Steps[0] ? 1 : 3;
                        if (current!=(phase==4 ? 1 : phase==5 ? 3 : phase)) continue;
                        Button heart=null;
                        if (open) {
                            var body=((Grid)aside.Content).Children.OfType<StackPanel>().Single();
                            heart=body.Children.OfType<DockPanel>().Single().Children.OfType<Button>()
                                .Single(b=>AutomationProperties.GetName(b).Contains("摸摸"));
                        }
                        if (phase>=4) {
                            heart.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                            Test(!day.Active && !aside.IsVisible && motion=="pat" && !Messages.HasUnread(),
                                "heart replies to the first or last line without creating mail");
                            Test(bond.Nature.HasData==(phase==4) && (phase==5 || bond.Mind.Pending(DateTime.Now)=="pat"),
                                "only an enabled profile learns from the heart");
                            for (int i=0;i<80;i++) Step(ElapsedMs+100);
                            Test(!aside.IsVisible && !day.Showing,"no stale line after a pat");
                            hit=true; break;
                        }
                        ShowNotice(new Notice {source="Build",title="Ready",text="Test",state="review"});
                        Test(!day.Active && (aside==null || !aside.IsVisible) && bubble.IsVisible && !bubble.ShowActivated,"real notification preempts phase "+phase);
                        if (heart!=null) {
                            heart.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                            Test(motion=="review" && !bond.Nature.HasData,"obsolete heart cannot replace a real alert");
                        }
                        Dismiss(); Step(ElapsedMs+200);
                        Test(!day.Active && (aside==null || !aside.IsVisible),"no replay");
                        hit=true; break;
                    }
                    Test(hit,"delivery phase reached "+phase);
                }
                Test(bond.Habits.SetEnabled(true) && bond.Clear(),"resume memory");
                var sent=DateTime.UtcNow;
                Messages.SaveNotice(new Notice {source="Build",title="A",text="Test",state="review"},
                    sent.AddSeconds(-1),Guid.NewGuid(),false);
                Messages.SaveNotice(new Notice {source="构建",title="B",text="Test",state="failed"},
                    sent,Guid.NewGuid(),false);
                foreach (var expectedMotion in new[]{"failed","review"}) {
                    ReadNext(); DispatchUntil(()=>!reading);
                    Test(motion==expectedMotion && bubble!=null && bond.Mind.Pending(DateTime.Now)=="build_fail" &&
                        !bond.Nature.HasData,"mail priority cannot reverse the most recent build result");
                    Dismiss();
                }
                return;
            }
            bool seen=false,wasOpen=false;
            long openingAt=-1,second=-1;
            int expected=0;
            for (long t=0;t<82000;t+=100) {
                string was=motion;
                Step(t);
                if (was!=motion || wasOpen!=day.Showing)
                    Console.WriteLine("t={0} scene={1} motion={2} shown={3} dirty={4} free={5}",t,day.Active ? day.Scene.Id : -1,motion,day.Showing,dirty,FreeForStory);
                bool open=aside!=null && aside.IsVisible;
                if (open!=day.Showing) throw new InvalidOperationException("orphaned aside");
                if (open && !wasOpen) {
                    if (!seen) {
                        seen=true; openingAt=t;
                        Test(t>=14500 && t<=20000,"first greeting without clicks");
                        if (key=="privacy") {
                            Test(bond.Clear(),"memory reset"); Step(t+100);
                            Test(!day.Active && !aside.IsVisible,"memory generation cancels immediately");
                            ResumeDesktop(); Test(!day.Active,"no resume replay");
                            return;
                        }
                    } else {
                        second=t; expected=Math.Min(5800,3000+120*day.Scene.Ending.Length);
                    }
                }
                if (second>0 && !open) {
                    Test(t-second>=expected && t-second<expected+200 && second>openingAt,"second line visible for full duration");
                    Test(!Messages.HasUnread(),"no message pollution");
                    return;
                }
                wasOpen=open;
            }
            throw new InvalidOperationException("Story did not complete: "+key+" "+motion);
        }
    }
}
