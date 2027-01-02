using System;

namespace XiaobaDesktop
{
    // Take one snapshot per decision. Both surfaces share the same clock,
    // temperament, current feeling and last completed action.
    internal sealed class MindFrame
    {
        private readonly RoomNature nature;
        private readonly Trait? routine;
        private readonly string favorite, previous;
        internal readonly Feeling Mood;
        internal readonly Furnishing? Place;
        internal readonly bool Daylight;
        internal readonly string Event;

        internal MindFrame(RoomBond bond,DateTime now,string last,string cue)
        {
            Daylight=Day(now.Hour);
            if (!bond.Habits.Enabled) return;
            nature=bond.Nature;
            routine=bond.Patterns.Preference(now.Hour);
            Mood=bond.Feelings.At(now);
            Place=bond.Habits.Favorite(now);
            if (Place.HasValue) favorite=RoomBounds.Actions[(int)Place.Value];
            previous=last;
            Event=cue;
        }

        internal static bool Day(int hour) { return hour>=6 && hour<19; }

        internal static bool DayOnly(string action)
        {
            return action=="invite" || action=="watchfish" || action=="catch" ||
                action=="fishing" || action=="tend" || action=="waving";
        }

        internal double Bias(Trait trait)
        {
            return nature==null ? 1 : nature.Bias(trait)*(routine==trait ? 1.6 : 1);
        }

        internal double Weight(string action)
        {
            if (!Daylight && DayOnly(action)) return 0;
            double weight=RoomFeelings.Weight(Mood,action);
            if (action==favorite) weight*=1.8;
            if (action==previous) weight*=.22;
            if ((Event=="focus" && (action=="stretch" || action=="tea")) ||
                (Event=="build_fail" && (action=="tea" || action=="stretch" || action=="rugrest")) ||
                (Event=="work_done" && (action=="write" || action=="tea" || action=="stretch")) ||
                (Event=="pat" && (action=="groom" || action=="tea")) ||
                (Event=="star" && (action=="light" || action=="invite")) ||
                (Event=="miss" && (action=="rugrest" || action=="stretch")) ||
                (Event=="catch" && (action=="watchfish" || action=="write")) ||
                (Event=="study" && action=="write") || (Event=="tea" && action=="rugrest"))
                weight*=1.7;
            return weight;
        }
    }

    internal sealed class XiaobaMind
    {
        private readonly RoomBond bond;
        private readonly Random random;
        private string lastAction, cue;
        private DateTime actionAt, eventAt;
        private bool answered;
        internal readonly SpeechRhythm Rhythm=new SpeechRhythm();
        private static readonly string[] Moods={"自在","好奇","害羞","犯困","雀跃","专心"};

        internal XiaobaMind(RoomBond owner,Random source)
        {
            bond=owner;
            random=source;
        }

        internal void Reset()
        {
            lastAction=cue=null;
            actionAt=eventAt=DateTime.MinValue;
            answered=false;
        }

        // Priority delivery can show a newer failure before an older success.
        // Use the publication time. Neither the notice nor its ID enters the mind.
        internal void WorkNotice(string source,string state,DateTime publishedUtc,DateTime nowUtc)
        {
            if (!bond.Habits.Enabled || (source!="构建" && source!="Build" &&
                source!="Codex" && source!="Claude Code")) return;
            if (state!="failed" && state!="review") return;
            var local=publishedUtc.ToLocalTime();
            if (publishedUtc>nowUtc || nowUtc-publishedUtc>=TimeSpan.FromMinutes(10) ||
                local.Date!=nowUtc.ToLocalTime().Date || local<=eventAt) return;
            Event(state=="failed" ? "build_fail" : "work_done",local);
        }

        // Only real interactions train traits. Work cues, scripted catches,
        // previews and automatic sketches must never train the player profile.
        internal void Event(string action,DateTime when,bool allowRoutine=true)
        {
            if (!bond.Habits.Enabled) return;
            DateTime local=when.Kind==DateTimeKind.Utc ? when.ToLocalTime() : when;
            switch (action)
            {
                case "focus": case "study": case "write": bond.Experience(Trait.Study,local,allowRoutine); break;
                case "tea": case "pat": case "waving": bond.Experience(Trait.Close,local); break;
                case "catch": case "star": case "layout": case "sketch": bond.Experience(Trait.Explore,local); break;
                case "miss": case "tend": case "light": case "watchfish": case "build_fail": case "work_done": break;
                default: return;
            }
            // A delayed focus notification can arrive after a newer input.
            if (action=="focus" && local<eventAt) return;
            if (cue!=action || !Fresh(local,eventAt,120)) answered=false;
            eventAt=local;
            cue=action;
            bond.Feelings.Notice(action,local);
        }

        internal void Finished(string action,DateTime local)
        {
            if (!bond.Habits.Enabled || action=="idle") return;
            lastAction=action;
            actionAt=local;
            if (action==cue && Fresh(local,eventAt,15)) return;
            bond.Feelings.Notice(action,local);
        }

        private static bool Fresh(DateTime now,DateTime then,int seconds)
        {
            return now.Date==then.Date && now>=then && (now-then).TotalSeconds<seconds;
        }

        internal MindFrame At(DateTime local)
        {
            return new MindFrame(bond,local,Fresh(local,actionAt,120) ? lastAction : null,Pending(local));
        }

        internal string Pending(DateTime local)
        {
            return bond.Habits.Enabled && !answered && Fresh(local,eventAt,600) ? cue : null;
        }

        internal bool Answer(string action,DateTime local)
        {
            if (action==null || action!=Pending(local)) return false;
            if (action=="sketch" && (bond.Pages.Count==0 || !bond.Pages[0].Shared ||
                !Rhythm.Mention(bond.Pages[0],local))) return false;
            answered=true;
            return true;
        }

        internal Trait? Preference(DateTime now)
        {
            if (!bond.Habits.Enabled) return null;
            // For short plans a familiar routine sometimes takes the lead,
            // leaving plenty of turns for personality and the current mood.
            var usual=bond.Patterns.Preference(now.Hour);
            if (usual.HasValue && random.Next(3)==0) return usual;
            var mood=bond.Feelings.At(now);
            Trait? current=mood==Feeling.Absorbed ? Trait.Study : mood==Feeling.Bashful ? Trait.Close :
                mood==Feeling.Curious ? Trait.Explore : (Trait?)null;
            return bond.Nature.Preference(random,current);
        }

        internal string Mood(DateTime local)
        {
            return bond.Habits.Enabled ? MoodName(bond.Feelings.At(local)) : null;
        }

        internal static string MoodName(Feeling feeling) { return Moods[(int)feeling]; }

        // Keep the shuffled deck as the main source of variety. Context can
        // nominate another gesture, but never bypass night or repeat filters.
        internal string DesktopAction(DateTime local,string candidate,string suggestion)
        {
            var frame=At(local);
            if (!frame.Daylight && MindFrame.DayOnly(candidate))
                candidate=candidate=="waving" ? "groom" : "rain";
            string pick=candidate;
            double sum=3*frame.Weight(candidate);
            Action<string,double> offer=(action,bias)=>{
                if (action==null || action==candidate) return;
                double weight=bias*frame.Weight(action);
                sum+=weight;
                if (random.NextDouble()*sum<weight) pick=action;
            };
            if (suggestion!=null)
            {
                double bias=suggestion!="nap" ? 5 :
                    !frame.Daylight || frame.Mood==Feeling.Drowsy ? 3.2 : 1.1;
                offer(suggestion,bias);
            }
            var trait=Preference(local);
            if (trait.HasValue)
            {
                bool first=random.Next(2)==0;
                string action=trait==Trait.Study ? (first ? "study" : "write") :
                    trait==Trait.Close ? (first && frame.Daylight ? "invite" : "tea") :
                    (first && frame.Daylight ? "fishing" : "stretch");
                offer(action,frame.Bias(trait.Value));
            }
            if (frame.Place.HasValue)
            {
                // A standalone gesture must have a registered tray action.
                string spot=RoomBounds.Actions[(int)frame.Place.Value];
                offer(spot=="watchfish" ? "fishing" : spot=="light" ? "rain" :
                    spot=="rugrest" ? "nap" : spot=="tend" ? "stretch" : spot,1.1);
            }
            if (frame.Mood==Feeling.Drowsy) offer("nap",.8);
            else if (frame.Mood==Feeling.Bashful) offer("groom",2);
            else if (frame.Mood==Feeling.Thrilled) offer("stretch",2);
            else if (frame.Mood==Feeling.Absorbed) offer("write",1);
            else if (frame.Mood==Feeling.Curious) offer(frame.Daylight ? "fishing" : "rain",1);
            return pick;
        }
    }
}
