using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace XiaobaDesktop
{
    // Only the day, motif and shared star are persisted. Artwork is drawn from
    // these inputs, so a page needs no screen capture, message text or bitmap.
    internal enum Motif { Fish, Moon, Tea, Book, Daisy, Rain, Whale }

    internal sealed class SketchPage
    {
        internal readonly DateTime Day;
        internal readonly Motif Subject;
        internal readonly bool Shared;
        internal SketchPage(DateTime day,Motif subject,bool shared)
        {
            Day=day.Date; Subject=subject; Shared=shared;
        }
        internal string Title { get { return RoomSketch.Titles[(int)Subject]; } }
        internal string Encode()
        {
            return Day.ToString("yyyyMMdd",CultureInfo.InvariantCulture)+(char)('0'+(int)Subject)+(Shared ? "1" : "0");
        }
    }

    internal sealed class Sketchbook
    {
        private static readonly string FileName=Path.Combine(Profile.Home,"room-sketches.txt");
        private const int Capacity=7;
        private readonly List<SketchPage> pages=new List<SketchPage>();
        private string snapshot;
        internal bool Unavailable { get; private set; }
        internal bool SaveFailed { get; private set; }
        internal int Count { get { return pages.Count; } }
        internal SketchPage this[int i] { get { return pages[i]; } }

        internal Sketchbook()
        {
            try
            {
                snapshot=AssistantOptions.ReadSmall(FileName,128);
                if (snapshot==null) return;
                var fields=snapshot.Split('|');
                if (fields.Length<2 || fields.Length>Capacity+1 || fields[0]!="1") throw new FormatException();
                foreach (string field in fields.Skip(1))
                {
                    DateTime day;
                    if (field.Length!=10 || field[8]<'0' || field[8]>='0'+RoomSketch.Titles.Length ||
                        (field[9]!='0' && field[9]!='1') ||
                        !DateTime.TryParseExact(field.Substring(0,8),"yyyyMMdd",CultureInfo.InvariantCulture,
                            DateTimeStyles.None,out day) || (Count>0 && day>=pages[Count-1].Day))
                        throw new FormatException();
                    pages.Add(new SketchPage(day,(Motif)(field[8]-'0'),field[9]=='1'));
                }
            }
            catch (Exception ex)
            {
                if (!(ex is IOException || ex is FormatException || ex is UnauthorizedAccessException ||
                    ex is System.Security.SecurityException)) throw;
                Unavailable=true;
                pages.Clear();
            }
        }

        private bool Write(List<SketchPage> next)
        {
            if (Unavailable) return false;
            try
            {
                if (AssistantOptions.ReadSmall(FileName,128)!=snapshot) { Unavailable=true; return false; }
                string text=next.Count==0 ? null : "1|"+String.Join("|",next.Select(p=>p.Encode()));
                if (text!=null) Messages.WriteSetting(FileName,text);
                else if (snapshot!=null) File.Delete(FileName);
                pages.Clear(); pages.AddRange(next);
                snapshot=text; SaveFailed=false;
                return true;
            }
            catch (Exception ex)
            {
                if (!(ex is IOException || ex is UnauthorizedAccessException ||
                    ex is System.Security.SecurityException)) throw;
                SaveFailed=true;
                return false;
            }
        }

        internal bool CanAdd(DateTime date) { return !Unavailable && (Count==0 || pages[0].Day<date.Date); }
        internal bool Add(SketchPage page)
        {
            if (!CanAdd(page.Day) || (uint)page.Subject>=RoomSketch.Titles.Length) return false;
            var next=new List<SketchPage> {page};
            next.AddRange(pages.Take(Capacity-1));
            return Write(next);
        }
        internal bool Clear() { return Write(new List<SketchPage>()); }
    }

    internal sealed class RoomSketch
    {
        internal static readonly string[] Titles={"尾巴像扇子","灯里住着月亮","杯口的小云","星星书签","花瓣上的太阳","雨点合奏","地毯上的鲸"};
        internal static readonly string[] Activities={"watchfish","light","tea","study","tend","rain","rugrest"};
        private static readonly string[] First={
            "再游一圈，好不好？我想记住你的尾巴。",
            "从这里看，灯里像是藏着一弯月亮。",
            "先别吹散。杯子上面飘着一朵小云。",
            "这一页总是找不到，得给它做个记号。",
            "有片花瓣朝着我呢。让我仔细瞧瞧。",
            "听，雨点在窗户上弹琴。",
            "如果地毯是一片海，谁会从这里游过来呢？"};
        private static readonly string[] Pencil={
            "尾巴画大一点，它就能扇出风啦。",
            "画一弯月亮，给灯留一点光。",
            "小云画得有点歪，像刚睡醒的样子。",
            "把星星夹在这页，下次就能找到它。",
            "把太阳藏进花心，再画两片叶子。",
            "这一滴画得高一点，声音也高一点。",
            "画条鲸吧，让它在小屋里也能游个够。"};
        internal readonly Motif Subject;
        internal readonly bool Automatic;
        internal readonly DateTime Started;
        internal readonly string Opening;
        internal bool Shared,Stored,Failed;
        internal string Title { get { return Titles[(int)Subject]; } }

        internal RoomSketch(Motif subject,DateTime now,bool auto,string opening)
        {
            Subject=subject; Started=now; Automatic=auto; Opening=opening;
        }

        internal bool Fresh(DateTime now)
        {
            return now.Date==Started.Date && now>=Started && (now-Started).TotalMinutes<3;
        }

        internal RoomMoment Observe()
        {
            return new RoomMoment(Activities[(int)Subject],Opening,First[(int)Subject],freeChoice:false,sketch:this);
        }
        internal RoomMoment Paint()
        {
            return new RoomMoment("write",Shared ? "好，你的星星放在这里。" : "先不说话，我把它画下来。",
                Pencil[(int)Subject],freeChoice:false,sketch:this);
        }
    }

    internal sealed partial class RoomScene
    {
        internal Action<RoomSketch> SketchFinished;
        internal Func<RoomSketch,bool> MayContinue;
        private RoomMoment nextSketch;
        private RoomSketch finishedSketch;
        private DateTime drawnAt;
        internal void ExpireSketch(DateTime now)
        {
            var active=Painting ?? (requestedMoment!=null ? requestedMoment.Sketch : null);
            if (active!=null && !active.Fresh(now)) DropIntention();
            if (finishedSketch!=null && (now<drawnAt || now.Date!=drawnAt.Date || now-drawnAt>=TimeSpan.FromSeconds(6)))
                finishedSketch=null;
        }
        private bool PendingSketch { get { return nextSketch!=null; } }
        internal RoomSketch Painting { get { return moment!=null ? moment.Sketch : PendingSketch ? nextSketch.Sketch : null; } }
        internal RoomSketch Drawing { get { return Resting && elapsed<6 ? finishedSketch : null; } }
        internal bool WithPencil { get { return Painting!=null && activity=="write"; } }
        internal bool CanJoin { get { return Painting!=null && !Painting.Shared; } }
        internal double SketchProgress
        {
            get { return !WithPencil || Walking ? 0 : Math.Max(0,Math.Min(1,(elapsed-walk-.35)/5.4)); }
        }

        // Forget in-flight work as well as its text. A later transition out
        // of an old pose must not re-create a mood after a reset.
        internal void DropIntention()
        {
            bool working=moment!=null || requestedMoment!=null || PendingSketch;
            ClearMoment();
            if (working && !Playing) BeginAction("idle");
        }

        private void ClearSketch()
        {
            nextSketch=null;
            finishedSketch=null;
        }

        private bool ContinueSketch()
        {
            if (!PendingSketch) return false;
            var next=nextSketch;
            nextSketch=null;
            if (focusing || takingBreak || (next.Sketch.Automatic && !automatic) ||
                (MayContinue!=null && !MayContinue(next.Sketch))) return false;
            BeginAction(next.Action);
            moment=next;
            personalChoice=next.Sketch.Automatic;
            return true;
        }

        private void FinishSketch()
        {
            var trip=Painting;
            if (trip==null || focusing || takingBreak || (MayContinue!=null && !MayContinue(trip))) return;
            if (!WithPencil) nextSketch=trip.Paint();
            else
            {
                finishedSketch=trip;
                drawnAt=DateTime.Now;
                if (SketchFinished!=null) SketchFinished(trip);
            }
        }
    }
}
