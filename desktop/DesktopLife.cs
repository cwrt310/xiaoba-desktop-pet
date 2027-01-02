using System;
using System.Windows;

namespace XiaobaDesktop
{
    internal sealed partial class CompanionWindow
    {
        // RoomVisible is an animation state. A diary or a deactivated floating
        // room may still be onscreen even though the render loop is asleep.
        internal bool InRoom
        {
            get { return current==PanelPage.Room && IsVisible && WindowState!=WindowState.Minimized; }
        }
    }

    internal sealed partial class PetWindow
    {
        private readonly DesktopDay day;
        private DesktopAside aside;

        private bool FreeForStory
        {
            get
            {
                return !closed && IsVisible && WindowState!=WindowState.Minimized &&
                    options.Automatic && !SilentDesktop && !companion.Clock.Active && !companion.Finishing &&
                    !pressed && bubble==null && recent==null && quick==null && !updates.Installing &&
                    !desktopDelight.Active && !intent.Active && !desktopLife.Pending &&
                    heldMail==null && !context.HasReturn &&
                    (desk==null || (!desk.InRoom && !desk.IsActive));
            }
        }

        private void CloseAside()
        {
            if (aside!=null && aside.IsVisible) aside.Hide();
        }

        private void HushToday()
        {
            day.Hush();
            CloseAside();
            options.SpeechMutedOn=DateTime.Today;
            SaveOptions();
            RefreshQuick();
        }

        private void EndStory(bool rest)
        {
            if (!day.Active) return;
            bool owned=day.Playing;
            day.Cancel(ElapsedMs);
            CloseAside();
            activity.Keepsake=null;
            if (owned && rest) Play("idle");
        }

        private void RespondAside()
        {
            // A deferred click must not replace a newer mail alert or drag.
            if (!day.Active || !day.Showing || aside==null || !aside.IsVisible ||
                !FreeForStory || motion=="settle") return;
            PatPet();
        }

        private void ShowAside(string text)
        {
            if (aside==null)
                aside=new DesktopAside(delegate { day.Hush(); CloseAside(); },HushToday,RespondAside) { Owner=this };
            aside.Place(new Rect(Left,Top,Width,Height),WorkArea());
            aside.Say(text);
        }

        private void StoryTick(long now)
        {
            var local=DateTime.Now;
            bool owned=day.Playing;
            bool ready=!reading && !dirty;
            bool start=day.Due(now) && FreeForGesture && now-started>=1500;
            // Check desktop state at the point of delivery too. Never reserve
            // the real mail slot, even between the two lines of an aside.
            if (ready && (start || day.HasLine(now)) && FreeForStory) ObserveContext();
            if (!day.Check(now,local,FreeForStory))
            {
                CloseAside();
                if (owned && !pressed && !waitingForUnlock) Play("idle");
                return;
            }
            if (start && ready && !dirty) day.Begin(now,local,options,context.RecentInput);
            // Check() can retire the final bubble without playing a new pose.
            if (!day.Active) { CloseAside(); return; }
            if (FreeForGesture && ready && !dirty)
            {
                string action=day.Take(now);
                if (action!=null)
                {
                    if (action=="postcard")
                        activity.Keepsake=RoomSketchArt.Get(day.Scene.Picture.Value,day.Scene.Shared);
                    Play(action,story:true);
                }
            }
            string line=day.Speak(now,local,options,ready && !dirty);
            if (line!=null) ShowAside(line);
            if (!day.Showing) CloseAside();
        }
    }
}
