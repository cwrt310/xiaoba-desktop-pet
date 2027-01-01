using System;

namespace XiaobaDesktop
{
    // Runs on the pet's existing clock. The current action owns its end time:
    // an interruption cancels the rest, including any unspoken second line.
    internal sealed class DesktopDay
    {
        private readonly RoomBond bond;
        private readonly DesktopStories stories;
        private readonly Random random;
        private long nextActivity, nextSpeech, stepDue, deadline, lineDue, hideAt, lastTick;
        private int index, revision, cadence;
        private DateTime date;
        private bool speaking, firstSpoken, readingEnding;
        private bool restoreCooldown=true, deferredOnce;
        private long inputWait;
        internal DesktopMoment Scene { get; private set; }
        internal bool Active { get { return Scene!=null; } }
        internal bool Playing { get; private set; }
        internal bool Showing { get; private set; }
        internal string Action { get { return Active ? Scene.Steps[index] : null; } }

        internal DesktopDay(RoomBond owner,Random source)
        {
            bond=owner; random=source; revision=owner.Generation;
            stories=new DesktopStories(owner,source);
            nextActivity=random.Next(14500,18501);
        }

        internal void Hush()
        {
            Showing=speaking=false;
            lineDue=0;
            if (readingEnding) Scene=null;
            readingEnding=false;
        }

        internal void Cancel(long now)
        {
            Hush();
            inputWait=0;
            if (Active) nextActivity=Math.Max(nextActivity,now+45000);
            Scene=null;
            Playing=false;
        }

        // User changes take effect after a little breathing space, not the old
        // 65-minute cooldown. Today's silence always wins over a due slot.
        internal void FrequencyChanged(long now)
        {
            Hush();
            restoreCooldown=deferredOnce=false;
            inputWait=0;
            nextActivity=nextSpeech=now+random.Next(18000,30001);
        }

        // Never replay an old conversation after sleep, midnight, focus, a
        // generation change or loss of notification priority.
        internal bool Check(long now,DateTime local,bool available)
        {
            bool gap=now<lastTick || now-lastTick>4000;
            lastTick=now;
            bool changed=revision!=bond.Generation;
            revision=bond.Generation;
            if (changed) restoreCooldown=true;
            if (readingEnding && now>=hideAt) Hush();
            if (available && !gap && !changed && (!Active || (now<deadline && local.Date==date &&
                (!Scene.DayOnly || (local.Hour>=6 && local.Hour<19))))) return true;
            Cancel(now);
            nextActivity=Math.Max(nextActivity,now+20000);
            return false;
        }

        internal bool Due(long now) { return !Active && now>=nextActivity; }

        internal void Begin(long now,DateTime local,PetOptions options,bool recentInput=false)
        {
            if (!Due(now)) return;
            if (restoreCooldown)
            {
                if (bond.Habits.Enabled) nextSpeech=Math.Max(nextSpeech,now+bond.Mind.Rhythm.Remaining(local));
                restoreCooldown=false;
            }
            date=local.Date;
            speaking=options.CanSpeak(local) && now>=nextSpeech && (!bond.Habits.Enabled || !bond.Mind.Rhythm.Unavailable);
            // Look for a brief pause before starting. No input history or
            // keystrokes are read. Defer at most one entire speaking turn.
            if (speaking && recentInput)
            {
                if (inputWait==0) inputWait=now+8000;
                if (now<inputWait) { nextActivity=Math.Min(inputWait,now+1000); return; }
                speaking=deferredOnce;
                deferredOnce=true;
            }
            if (speaking) deferredOnce=false;
            inputWait=0;
            firstSpoken=false;
            cadence=options.Speech;
            Scene=stories.Choose(local,speaking);
            index=0;
            stepDue=now;
            deadline=now+3500;
            nextActivity=now+random.Next(150000,270001);
        }

        internal string Take(long now)
        {
            if (!Active || Playing || readingEnding || now<stepDue || now>=deadline) return null;
            Playing=true;
            deadline=now+(long)(PetActivity.Duration(Action)*1000)+2500;
            if (speaking && (index==0 || (firstSpoken && index==Scene.Steps.Length-1)))
                lineDue=now+(index==0 ? 480 : 930);
            return Action;
        }

        internal void Finish(long now)
        {
            if (!Active || !Playing) return;
            Playing=false;
            // A short pose (especially a catch) may finish while the reader
            // still has a few seconds left. Return the sprite to idle while
            // keeping the same cancellable scene, with no step left to replay.
            if (index==Scene.Steps.Length-1 && Showing && now<hideAt && now<deadline)
            {
                readingEnding=true;
                deadline=hideAt;
                return;
            }
            if (index==Scene.Steps.Length-1 || now>=deadline) { Cancel(now); return; }
            if (!firstSpoken) Hush();
            lineDue=0;
            index++;
            stepDue=now+(Action=="catch" ? 550 : random.Next(740,1271));
            if (Showing) stepDue=Math.Max(stepDue,hideAt);
            deadline=stepDue+3800;
        }

        internal bool HasLine(long now) { return lineDue>0 && now>=lineDue; }

        internal string Speak(long now,DateTime local,PetOptions options,bool clear)
        {
            if (!Active || !speaking) return null;
            if (!options.CanSpeak(local) || date!=local.Date || now>=deadline) { Hush(); return null; }
            if (Showing && now>=hideAt) Showing=false;
            if (!HasLine(now)) return null;
            if (now-lineDue>1600) { Hush(); return null; }
            if (!clear) return null;
            lineDue=0;
            if (!firstSpoken)
            {
                // Count from the first visible line even if dismissed straight away.
                bool day=MindFrame.Day(local.Hour);
                int seconds=cadence==2 ? random.Next(day ? 720 : 1020,1321) : random.Next(day ? 2100 : 3000,3901);
                if (!stories.MarkSpoken(Scene,local,seconds)) { Hush(); return null; }
                nextSpeech=now+seconds*1000L;
                firstSpoken=true;
            }
            string text=index==0 ? Scene.Opening : Scene.Ending;
            hideAt=now+Math.Min(5800,3000+text.Length*120);
            Showing=true;
            return text;
        }
    }
}
