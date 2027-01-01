using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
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
        private void CheckScene(string key)
        {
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
                for (int phase=0; phase<4; phase++) {
                    // Isolate each phase so a prior message's cooldown cannot mask delivery.
                    EndStory(true); Dismiss(); Play("idle");
                    if (dirty) { ReadNext(); DispatchUntil(()=>!reading); }
                    day.FrequencyChanged(ElapsedMs);
                    bool hit=false,first=false;
                    for (long stop=ElapsedMs+108000;ElapsedMs<stop; ) {
                        Step(ElapsedMs+100);
                        if (!day.Active) continue;
                        bool open=aside!=null && aside.IsVisible;
                        int current=day.Action==day.Scene.Steps[0] && !first ? 0 : !first ? 0 : 2;
                        if (open && !first) { first=true; current=1; }
                        else if (open && first) current=day.Action==day.Scene.Steps[0] ? 1 : 3;
                        if (current!=phase) continue;
                        ShowNotice(new Notice {source="Build",title="Ready",text="Test",state="review"});
                        Test(!day.Active && (aside==null || !aside.IsVisible) && bubble.IsVisible && !bubble.ShowActivated,"real notification preempts phase "+phase);
                        Dismiss(); Step(ElapsedMs+200);
                        Test(!day.Active && (aside==null || !aside.IsVisible),"no replay");
                        hit=true; break;
                    }
                    Test(hit,"delivery phase reached "+phase);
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