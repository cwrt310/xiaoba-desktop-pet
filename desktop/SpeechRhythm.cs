using System;
using System.Globalization;
using System.IO;
using System.Linq;

namespace XiaobaDesktop
{
    // One bounded record, independent of mail, chat and the diary. No text,
    // interaction log or exact time of a user's input is needed to resume.
    internal sealed class SpeechRhythm
    {
        private static readonly string FileName=Path.Combine(Profile.Home,"room-rhythm.txt");
        private const int Limit=64;
        private string snapshot;
        private DateTime nextUtc,lastPage;
        private int[] spoken=new int[0];
        internal bool Unavailable { get; private set; }
        internal bool SaveFailed { get; private set; }
        internal bool HasData { get { return snapshot!=null; } }

        internal SpeechRhythm()
        {
            try
            {
                snapshot=AssistantOptions.ReadSmall(FileName,Limit);
                if (snapshot==null) return;
                var fields=snapshot.Split('|');
                if (fields.Length!=4 || fields[0]!="1") throw new FormatException();
                if (fields[1]!="") nextUtc=DateTime.ParseExact(fields[1],"yyyyMMddHHmm",CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal);
                if (fields[2]!="") lastPage=DateTime.ParseExact(fields[2],"yyyyMMdd",CultureInfo.InvariantCulture);
                if (fields[3]!="") spoken=fields[3].Split(',').Select(s=>Int32.Parse(s,CultureInfo.InvariantCulture)).ToArray();
                if (spoken.Length>6 || spoken.Any(i=>i<1 || i>99) || spoken.Distinct().Count()!=spoken.Length ||
                    (spoken.Length==0)!=(nextUtc==DateTime.MinValue) || Encode(nextUtc,lastPage,spoken)!=snapshot)
                    throw new FormatException();
            }
            catch (Exception ex)
            {
                if (!(ex is IOException || ex is UnauthorizedAccessException || ex is System.Security.SecurityException ||
                    ex is FormatException || ex is OverflowException)) throw;
                Unavailable=true;
            }
        }

        private static string Encode(DateTime until,DateTime page,int[] ids)
        {
            if (until==DateTime.MinValue && page==DateTime.MinValue) return null;
            var culture=CultureInfo.InvariantCulture;
            return "1|"+(until==DateTime.MinValue ? "" : until.ToString("yyyyMMddHHmm",culture))+"|"+
                (page==DateTime.MinValue ? "" : page.ToString("yyyyMMdd",culture))+"|"+
                String.Join(",",ids.Select(i=>i.ToString(culture)));
        }

        // Restore once on the monotonic clock. A system clock rollback cannot
        // make a new launch chatter immediately or postpone speech for years.
        internal long Remaining(DateTime local)
        {
            if (Unavailable) return 3900000;
            return Math.Max(0,Math.Min(3960000,(long)(nextUtc-local.ToUniversalTime()).TotalMilliseconds));
        }

        internal bool Heard(int id) { return !Unavailable && Array.IndexOf(spoken,id)>=0; }

        internal bool CanMention(SketchPage page,DateTime local)
        {
            return !Unavailable && page.Day>lastPage && local.Date>=page.Day && (local.Date-page.Day).Days<=1;
        }

        internal bool Mention(SketchPage page,DateTime local)
        {
            return CanMention(page,local) && Commit(nextUtc,page.Day,spoken);
        }

        internal bool Spoke(int id,DateTime local,int seconds,SketchPage page)
        {
            if (Unavailable || id<1 || id>99 || seconds<=0 || seconds>3900 ||
                (page!=null && !CanMention(page,local))) return false;
            var utc=local.ToUniversalTime();
            if ((DateTime.MaxValue-utc).TotalSeconds<seconds+60) return false;
            var until=utc.AddSeconds(seconds);
            long minute=TimeSpan.TicksPerMinute;
            until=new DateTime((until.Ticks+minute-1)/minute*minute,DateTimeKind.Utc);
            var ids=new[]{id}.Concat(spoken.Where(i=>i!=id)).Take(6).ToArray();
            return Commit(until,page==null ? lastPage : page.Day,ids);
        }

        internal bool Clear() { return Commit(DateTime.MinValue,DateTime.MinValue,new int[0]); }

        private bool Commit(DateTime until,DateTime page,int[] ids)
        {
            if (Unavailable) return false;
            try
            {
                if (AssistantOptions.ReadSmall(FileName,Limit)!=snapshot) { Unavailable=true; return false; }
                string value=Encode(until,page,ids);
                if (value!=null) Messages.WriteSetting(FileName,value);
                else if (snapshot!=null) File.Delete(FileName);
                snapshot=value;
                nextUtc=until;
                lastPage=page;
                spoken=ids;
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
