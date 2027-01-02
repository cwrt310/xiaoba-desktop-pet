using System;
using System.IO;
using System.Linq;

namespace XiaobaDesktop
{
    // Local opt-in. The nine digits are three trait scores for each part of
    // the day. No timestamps, dates, event codes or task details belong here.
    internal sealed class RoomPatterns
    {
        private const int Limit=13;
        private static readonly string FileName=Path.Combine(Profile.Home,"room-patterns.txt");
        private readonly RoomHabits habits;
        private string snapshot;
        private int[] scores=new int[9];
        private bool enabled;
        internal bool Unavailable { get; private set; }
        internal bool SaveFailed { get; private set; }
        internal bool Enabled { get { return enabled && !Unavailable; } }
        internal bool Active { get { return Enabled && habits.Enabled; } }
        internal bool HasData { get { return scores.Any(x=>x!=0); } }

        internal RoomPatterns(RoomHabits owner)
        {
            habits=owner;
            try
            {
                snapshot=AssistantOptions.ReadSmall(FileName,Limit);
                if (snapshot==null) return;
                if (snapshot.Length!=Limit || (snapshot.Substring(0,4)!="1|0|" && snapshot.Substring(0,4)!="1|1|") ||
                    snapshot.Skip(4).Any(c=>c<'0' || c>'9')) throw new FormatException();
                var values=snapshot.Skip(4).Select(c=>c-'0').ToArray();
                for (int i=0;i<9;i+=3)
                    if (values[i]+values[i+1]+values[i+2]>9) throw new FormatException();
                scores=values;
                enabled=snapshot[2]=='1';
            }
            catch (Exception ex)
            {
                if (!(ex is IOException || ex is UnauthorizedAccessException ||
                    ex is System.Security.SecurityException || ex is FormatException)) throw;
                Unavailable=true;
            }
        }

        internal static int Period(int hour) { return !MindFrame.Day(hour) ? 2 : hour<12 ? 0 : 1; }

        internal int Score(int period,Trait trait) { return scores[period*3+(int)trait]; }

        // The diary can still show the scores while paused. Decisions must
        // use Preference, which checks both switches.
        internal Trait? Leader(int period)
        {
            for (int i=0;i<3;i++)
            {
                int score=scores[period*3+i];
                if (score>=2 && score>scores[period*3+(i+1)%3] && score>scores[period*3+(i+2)%3])
                    return (Trait)i;
            }
            return null;
        }

        internal Trait? Preference(int hour) { return Active ? Leader(Period(hour)) : null; }

        // Called only when RoomNature accepted a new daily trait. Reuse its
        // de-duplication across restarts without keeping a second history.
        internal void Observe(Trait trait,int hour)
        {
            if (!Active) return;
            var next=(int[])scores.Clone();
            int start=Period(hour)*3;
            // Give new habits room to emerge. Time away never ages a score.
            if (next[start]+next[start+1]+next[start+2]>=9)
                for (int i=start;i<start+3;i++) next[i]/=2;
            next[start+(int)trait]++;
            Commit(true,next);
        }

        internal bool SetEnabled(bool value)
        {
            return (!value || habits.Enabled) && Commit(value,scores);
        }

        internal bool Clear() { return Commit(false,new int[9]); }

        private bool Commit(bool on,int[] next)
        {
            if (Unavailable) return false;
            try
            {
                if (AssistantOptions.ReadSmall(FileName,Limit)!=snapshot) { Unavailable=true; return false; }
                string value=!on && !next.Any(x=>x!=0) ? null :
                    (on ? "1|1|" : "1|0|")+new string(next.Select(n=>(char)('0'+n)).ToArray());
                if (value!=snapshot)
                {
                    if (value==null) File.Delete(FileName);
                    else Messages.WriteSetting(FileName,value);
                }
                snapshot=value;
                scores=next;
                enabled=on;
                SaveFailed=false;
                return true;
            }
            catch (Exception ex)
            {
                if (!(ex is IOException || ex is UnauthorizedAccessException || ex is System.Security.SecurityException)) throw;
                SaveFailed=true;
                return false;
            }
        }
    }
}
