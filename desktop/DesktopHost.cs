using System;
using System.IO;
using System.Linq;
using System.Media;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Microsoft.Win32;
using Forms=System.Windows.Forms;

namespace XiaobaDesktop
{
    // Use the destination monitor's scale for a tray popup or a saved room.
    internal struct MonitorSpace
    {
        internal Rect Work;
        private double scale;
        internal Point Dip(double x,double y) { return new Point(x*scale,y*scale); }
        internal Point Pixel(Point p) { return new Point(p.X/scale,p.Y/scale); }
        internal Point SavedOrigin(Point screen)
        {
            var p=Dip(screen.X,screen.Y);
            return new Point(p.X-Work.X,p.Y-Work.Y);
        }
        internal Point Restored(double x,double y,double width,double height)
        {
            return Pixel(PetLayout.Fit(Work,width,height,Work.X+x,Work.Y+y));
        }
        [DllImport("user32.dll")] private static extern IntPtr MonitorFromPoint(System.Drawing.Point p,uint flags);
        [DllImport("shcore.dll")] private static extern int GetDpiForMonitor(IntPtr h,int kind,out uint x,out uint y);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int cx,int cy,uint flags);
        internal static MonitorSpace FromPixels(System.Drawing.Rectangle area,double scale)
        {
            var m=new MonitorSpace { scale=scale };
            m.Work=new Rect(m.Dip(area.Left,area.Top),m.Dip(area.Right,area.Bottom));
            return m;
        }
        internal static MonitorSpace For(Forms.Screen screen,double fallback)
        {
            var area=screen.WorkingArea;
            try {
                uint x,y;
                if (GetDpiForMonitor(MonitorFromPoint(new System.Drawing.Point(area.Left+1,area.Top+1),2),0,out x,out y)==0 && x>0)
                    return FromPixels(area,96.0/x);
            } catch (DllNotFoundException) { } catch (EntryPointNotFoundException) { }
            return FromPixels(area,fallback);
        }
        // Drag in physical coordinates. WPF remeasures on WM_DPICHANGED.
        internal static bool Move(Window w,Point p)
        {
            return SetWindowPos(new WindowInteropHelper(w).Handle,IntPtr.Zero,(int)Math.Round(p.X),(int)Math.Round(p.Y),0,0,0x15);
        }
    }

    internal sealed partial class CompanionWindow
    {
        internal void Unfloat() { if (floating) ExpandRoom(); }
        internal bool DesktopVisit(DateTime utc)
        {
            return !resetRoom && CreditVisit(RoomData,utc,model.Clock,Collection);
        }
        internal static bool CreditVisit(RoomJournal data,DateTime utc,FocusClock clock,LakeBook lake)
        {
            var day=utc.ToLocalTime().Date;
            if (data.Unavailable) return false;
            if (data.Days.Any(d=>d.Date==day)) return true;
            return data.Visit(day,clock.Unavailable ? 0 : clock.TodayMinutes(utc),
                lake.Unavailable ? 0 : lake.Discovered,false);
        }
    }

    internal sealed partial class PetWindow
    {
        private readonly DesktopAudio audio=new DesktopAudio();
        private bool watchingAudio, audioLocked;
        // Windows pushes lock/unlock events. Stop sound even when desktop
        // polling is off. Do not query the session, record it or train habits.
        private void WatchAudioSession()
        {
            bool enabled=options.FocusRain || options.RainAudio || options.Chime;
            if (watchingAudio==enabled) return;
            if (enabled) SystemEvents.SessionSwitch+=AudioSessionChanged;
            else { SystemEvents.SessionSwitch-=AudioSessionChanged; audioLocked=false; }
            watchingAudio=enabled;
        }
        private void AudioSessionChanged(object sender,SessionSwitchEventArgs e)
        {
            if (e.Reason!=SessionSwitchReason.SessionLock && e.Reason!=SessionSwitchReason.SessionUnlock) return;
            if (Dispatcher.HasShutdownStarted) return;
            bool locked=e.Reason==SessionSwitchReason.SessionLock;
            Dispatcher.BeginInvoke(new Action(delegate {
                if (closed || !watchingAudio) return;
                audioLocked=locked;
                if (locked) audio.Silence();
                nextSample=0;
            }));
        }
        private bool folded;
        private DateTime creditedDate, lastUtc;
        private long lastBeat, nextDesktopDay=90000;
        private void CreditDesktop(long now)
        {
            nextDesktopDay=now+60000;
            if (creditedDate==DateTime.Today || SilentDesktop || !IsVisible || folded || !bond.Habits.Enabled) return;
            var utc=DateTime.UtcNow;
            if (desk!=null ? desk.DesktopVisit(utc) :
                CompanionWindow.CreditVisit(new RoomJournal(),utc,companion.Clock,new LakeBook()))
                creditedDate=utc.ToLocalTime().Date;
        }
        private void RestoreActor()
        {
            if (folded && desk!=null) desk.Unfloat();
            SyncRoom();
        }
        private void SyncRoom()
        {
            bool hide=options.HideWhenFloating && desk!=null && desk.FloatingRoom;
            if (hide==folded || closed) return;
            folded=hide;
            // Avoid Hide(): a hidden owner also hides owned notifications.
            Opacity=hide ? 0 : 1;
            IsHitTestVisible=!hide;
            if (hide) {
                EndStory(false); desktopDelight.Stop(); intent.Cancel(); desktopLife.Cancel();
                SetRendering(false); idleWake.Stop();
            } else Play("idle");
        }
        private bool CompleteCatch(double elapsed)
        {
            if (!activity.TryCatch(elapsed)) return false;
            catches++;
            mood.Touch(ElapsedMs);
            bond.Mind.Event("catch",DateTime.Now);
            // Keep the hook-up animation and the story's second line.
            if (!day.Playing && !desktopLife.Pending) ConsiderResponse(false);
            return true;
        }
        private void PowerChanged(object sender,PowerModeChangedEventArgs e)
        {
            if (e.Mode==PowerModes.Resume && !Dispatcher.HasShutdownStarted)
                Dispatcher.BeginInvoke(new Action(ResumeDesktop));
        }
        private void ResumeDesktop()
        {
            if (closed) return;
            EndStory(true); intent.Cancel(); desktopLife.Cancel(); desktopDelight.Stop();
            nextSample=0;
            if (!pressed) Play("idle");
        }
        private void CheckResume(long now,DateTime utc)
        {
            if (lastUtc!=default(DateTime) && Math.Abs((utc-lastUtc).TotalMilliseconds-(now-lastBeat))>4000)
                ResumeDesktop();
            lastBeat=now; lastUtc=utc;
        }
        private void ShowDesktopPreferences()
        {
            if (desk==null) return;
            new DesktopPreferences(options,delegate {
                SaveOptions();
                Topmost=options.Pin;
                WatchAudioSession();
                ObserveContext(); SyncRoom(); if (desk!=null) desk.ShowOptions();
                audio.SetRain(ShouldPlayRain);
                if (motion=="idle") Play("idle");
            }) { Owner=desk }.ShowDialog();
        }
    }

    // Two optional local sound effects. A player is only allocated on demand.
    internal sealed class DesktopAudio : IDisposable
    {
        private SoundPlayer player;
        private bool raining, unavailable;
        private DateTime last;
        internal static bool ShouldRain(PetOptions options,FocusClock clock,DesktopContext context,
            bool quiet,bool rainScene,DateTime utc)
        {
            if (quiet || context.Suppress || context.Locked || clock.Unavailable) return false;
            // An active timer takes precedence over rain in the room, even while paused.
            if (clock.Active)
                return options.FocusRain && Companion.Focusing(clock) && utc>=clock.StartedUtc && utc<clock.DueUtc;
            return options.RainAudio && rainScene;
        }
        internal static MemoryStream Sound(bool rain)
        {
            const int rate=22050;
            int count=rain ? rate*8 : rate/3;
            var stream=new MemoryStream(44+count*2);
            var w=new BinaryWriter(stream);
            w.Write(0x46464952); w.Write(36+count*2); w.Write(0x45564157);
            w.Write(0x20746D66); w.Write(16); w.Write((short)1); w.Write((short)1);
            w.Write(rate); w.Write(rate*2); w.Write((short)2); w.Write((short)16);
            w.Write(0x61746164); w.Write(count*2);
            if (rain) {
                // Write the middle straight into the WAV. Only keep the first
                // half-second to blend with the samples immediately after the loop.
                var r=new Random(264);
                double drop=0,low=0,mid=0;
                int fade=rate/2;
                var head=new float[fade];
                long start=stream.Position;
                stream.Position+=fade*2;
                for (int i=-2000;i<count+fade;i++) {
                    double noise=r.NextDouble()*2-1;
                    low+=.028*(noise-low); mid+=.38*(noise-mid);
                    drop=r.Next(750)==0 ? r.NextDouble() : drop*.995;
                    if (i<0) continue; // Filter warm-up.
                    double v=1050*mid+3000*low+2000*drop*noise;
                    if (i<fade) { head[i]=(float)v; continue; }
                    if (i>=count) {
                        int j=i-count;
                        if (j==0) stream.Position=start;
                        double a=j*(Math.PI*.5/fade);
                        v=head[j]*Math.Sin(a)+v*Math.Cos(a);
                    }
                    // Max. 6050 per source, even a full overlap fits in Int16.
                    w.Write((short)Math.Round(v));
                }
            } else {
                for (int i=0;i<count;i++) {
                    double t=i/(double)rate;
                    double v=3500*Math.Sin(2*Math.PI*920*t)*Math.Exp(-14*t)*Math.Min(1,t*180);
                    w.Write((short)(v*Math.Min(1,Math.Min(i,count-i)/85.0)));
                }
            }
            w.Flush(); stream.Position=0; return stream;
        }
        private void Start(bool loop)
        {
            if (unavailable) return;
            Dispose();
            try {
                player=new SoundPlayer(Sound(loop));
                if (loop) player.PlayLooping(); else player.Play();
            } catch (Exception ex) {
                if (!(ex is InvalidOperationException || ex is IOException || ex is TimeoutException ||
                    ex is System.ComponentModel.Win32Exception)) throw;
                unavailable=true; Dispose();
            }
        }
        internal void SetRain(bool play)
        {
            if (raining==play) return;
            raining=play;
            if (play) Start(true); else Dispose();
        }
        internal void Silence()
        {
            raining=false;
            Dispose();
        }
        internal void Chime()
        {
            if (raining || (DateTime.UtcNow-last).TotalSeconds<10) return;
            last=DateTime.UtcNow; Start(false);
        }
        public void Dispose()
        {
            if (player==null) return;
            var stream=player.Stream; player.Stop(); player.Dispose(); player=null;
            if (stream!=null) stream.Dispose();
        }
    }
}
