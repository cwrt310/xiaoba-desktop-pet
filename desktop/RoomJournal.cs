using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace XiaobaDesktop
{
    internal sealed class RoomDay
    {
        internal const int PatBit = 1, TeaBit = 2, FocusBit = 4, PuzzleBit = 8;
        internal readonly DateTime Date;
        internal readonly int TotalDays, FocusMinutes, Species, Events;
        internal bool Pat { get { return (Events & PatBit) != 0; } }
        internal bool Tea { get { return (Events & TeaBit) != 0; } }
        internal bool Focused { get { return (Events & FocusBit) != 0; } }
        internal bool PuzzleStar { get { return (Events & PuzzleBit) != 0; } }

        internal RoomDay(DateTime date, int totalDays, int minutes, int species, int events)
        {
            Date = date;
            TotalDays = totalDays;
            FocusMinutes = minutes;
            Species = species;
            Events = events;
        }
    }

    internal sealed class RoomJournal
    {
        // A date earns the entry star once. Keep only its date and four extra credits
        // after the detail row expires, so rewinding the clock can't award them twice.
        private struct VisitStamp
        {
            public int Day, Events;
        }

        private static readonly string FileName = Path.Combine(Profile.Home, "room.json");
        private const int RecentLimit = 30, MaxBytes = 2 * 1024 * 1024;
        private const string DefaultName = "小巴";
        // First-visit order gives each date a stable, one-based TotalDays value.
        // The short list follows actual visit order even if the clock moves backwards.
        private List<VisitStamp> visits = new List<VisitStamp>();
        private List<RoomDay> recent = new List<RoomDay>();
        private string snapshot;
        private bool loaded, blocked;

        internal string Nickname { get; private set; }
        internal int Rug { get; private set; }
        internal int TotalDays { get { return visits.Count; } }
        internal DateTime? StartDate { get { return TotalDays == 0 ? (DateTime?)null : DateOf(visits[0]); } }
        internal int Stars { get; private set; }
        internal int FocusDays { get; private set; }
        internal int Growth { get { return Math.Min(3,FocusDays); } }
        internal int Level { get { return Stars >= 18 ? 3 : Stars >= 8 ? 2 : Stars >= 3 ? 1 : 0; } }
        internal int NextLevelAt { get { return Level == 0 ? 3 : Level == 1 ? 8 : Level == 2 ? 18 : 0; } }
        internal bool Unavailable { get { return blocked || !loaded; } }
        internal bool Saved { get; private set; }
        internal IEnumerable<RoomDay> Days { get { return recent.OrderByDescending(d => d.Date); } }

        // Rebuild each keepsake from the original visit order. The 30 detailed
        // diary rows can expire without losing a milestone or earning it twice.
        internal VisitSummary Through(int day)
        {
            if (day<1 || day>TotalDays || Unavailable) return null;
            var copy=new VisitSummary { Met=DateOf(visits[0]), Date=DateOf(visits[day-1]), Days=day };
            for (int i=0;i<day;i++)
            {
                int mask=visits[i].Events;
                foreach (int bit in VisitSummary.Activities)
                    if ((mask&bit)!=0) copy.Include(bit,visits[i].Day);
            }
            return copy;
        }

        internal sealed class VisitSummary
        {
            internal DateTime Date,Met;
            internal int Days;
            internal static readonly int[] Activities={RoomDay.PatBit,RoomDay.TeaBit,RoomDay.FocusBit,RoomDay.PuzzleBit};
            // Index by the existing one-bit credits. "First" means first in
            // visit order, even if the local clock was later set backwards.
            private readonly int[] counts=new int[RoomDay.PuzzleBit+1], first=new int[RoomDay.PuzzleBit+1];
            private readonly int[] latest=new int[RoomDay.PuzzleBit+1];
            internal void Include(int bit,int day)
            {
                if (counts[bit]++==0) first[bit]=day;
                latest[bit]=day;
            }
            internal int Count(int bit) { return counts[bit]; }
            internal DateTime First(int bit) { return new DateTime(first[bit]*TimeSpan.TicksPerDay); }
            internal DateTime Latest(int bit) { return new DateTime(latest[bit]*TimeSpan.TicksPerDay); }
            internal int FocusDays { get { return Count(RoomDay.FocusBit); } }
            internal int PatDays { get { return Count(RoomDay.PatBit); } }
            internal int TeaDays { get { return Count(RoomDay.TeaBit); } }
            internal int PuzzleDays { get { return Count(RoomDay.PuzzleBit); } }
            internal int Stars { get { return Days+FocusDays+PatDays+TeaDays+PuzzleDays; } }
        }

        internal RoomJournal()
        {
            Nickname = DefaultName;
            Load();
        }

        internal static bool ValidName(string name)
        {
            if (String.IsNullOrWhiteSpace(name) || name.Length > 12 || name.Contains('\u2028') ||
                name.Contains('\u2029') || name.Any(c => Char.IsControl(c) ||
                    Char.GetUnicodeCategory(c) == UnicodeCategory.Format)) return false;
            try { name.Normalize(); }
            catch (ArgumentException) { return false; }
            return true;
        }

        internal bool Customize(string nickname, int rug)
        {
            if (!ValidName(nickname) || rug < 0 || rug > 2 || !Load()) return false;
            nickname = nickname.Trim();
            if (nickname == Nickname && rug == Rug) return Saved = true;
            return Commit(nickname, rug, visits, recent);
        }

        internal bool Visit(DateTime localDate, int focusMinutes, int species, bool puzzleStar, string interaction = null)
        {
            if (interaction != null && interaction != "pat" && interaction != "tea") return false;
            if (focusMinutes < 0 || species < 0 || species > LakeBook.Species || !Load()) return false;
            DateTime date = localDate.Date;
            int day = (int)(date.Ticks / TimeSpan.TicksPerDay);
            int index = visits.FindLastIndex(v => v.Day == day);
            int events = index < 0 ? 0 : visits[index].Events;
            if (interaction == "pat") events |= RoomDay.PatBit;
            if (interaction == "tea") events |= RoomDay.TeaBit;
            if (focusMinutes > 0) events |= RoomDay.FocusBit;
            if (puzzleStar) events |= RoomDay.PuzzleBit;

            // A visible room can refresh often. Identical observations do no I/O.
            var last = recent.FirstOrDefault();
            if (last != null && last.Date == date && last.Events == events &&
                last.FocusMinutes == focusMinutes && last.Species == species) return Saved = true;

            var updated = new List<VisitStamp>(visits);
            var stamp = new VisitStamp { Day = day, Events = events };
            if (index < 0) { index = updated.Count; updated.Add(stamp); }
            else updated[index] = stamp;
            var rows = recent.Where(d => d.Date != date).Take(RecentLimit - 1).ToList();
            rows.Insert(0, new RoomDay(date, index + 1, focusMinutes, species, events));
            return Commit(Nickname, Rug, updated, rows);
        }

        internal bool Reset()
        {
            return Load() && Commit(DefaultName, 0, new List<VisitStamp>(), new List<RoomDay>(), true);
        }

        private static DateTime DateOf(VisitStamp stamp)
        {
            return new DateTime(stamp.Day * TimeSpan.TicksPerDay);
        }

        private void Publish(string name, int rug, List<VisitStamp> stamps, List<RoomDay> rows)
        {
            int stars = stamps.Count;
            foreach (var stamp in stamps)
                for (int bits = stamp.Events; bits != 0; bits >>= 1) stars += bits & 1;
            Nickname = name;
            Rug = rug;
            visits = stamps;
            recent = rows;
            Stars = stars;
            FocusDays = stamps.Count(v=>(v.Events & RoomDay.FocusBit)!=0);
        }

        private static JavaScriptSerializer Serializer()
        {
            return new JavaScriptSerializer { RecursionLimit = 5, MaxJsonLength = MaxBytes };
        }

        private bool Commit(string name, int rug, List<VisitStamp> stamps, List<RoomDay> rows, bool reset = false)
        {
            return Access(delegate {
                string value = reset ? null : Serializer().Serialize(new {
                    Version = 1, Nickname = name, Rug = rug, Visits = stamps,
                    Days = rows.Select(d => new { d.TotalDays, d.FocusMinutes, d.Species })
                });
                if (value != null && Encoding.UTF8.GetByteCount(value) > MaxBytes) throw new IOException();
                // Never replace or delete a different file from the one we loaded.
                if (Read() != snapshot) throw new FormatException();
                if (!reset) Messages.WriteSetting(FileName, value);
                else if (snapshot != null) File.Delete(FileName);
                snapshot = value;
                Publish(name, rug, stamps, rows);
            });
        }

        private bool Load()
        {
            if (blocked || loaded) return !blocked;
            return Access(delegate {
                snapshot = Read();
                if (snapshot != null) Restore(snapshot.TrimStart('\uFEFF'));
                loaded = true;
            });
        }

        private static T Field<T>(Dictionary<string, object> data, string key)
        {
            object value;
            if (!data.TryGetValue(key, out value) || !(value is T)) throw new FormatException();
            return (T)value;
        }

        private void Restore(string text)
        {
            var data = Serializer().DeserializeObject(text) as Dictionary<string, object>;
            if (data == null || data.Count != 5 || Field<int>(data, "Version") != 1) throw new FormatException();
            string name = Field<string>(data, "Nickname");
            int rug = Field<int>(data, "Rug");
            if (!ValidName(name) || name != name.Trim() || rug < 0 || rug > 2) throw new FormatException();
            var stamps = new List<VisitStamp>();
            var seen = new HashSet<int>();
            foreach (object item in Field<object[]>(data, "Visits"))
            {
                var pair = item as Dictionary<string, object>;
                if (pair == null || pair.Count != 2) throw new FormatException();
                int day = Field<int>(pair, "Day"), events = Field<int>(pair, "Events");
                if (day < 0 || day > DateTime.MaxValue.Ticks / TimeSpan.TicksPerDay ||
                    !seen.Add(day) || events < 0 || events > 15) throw new FormatException();
                stamps.Add(new VisitStamp { Day = day, Events = events });
            }
            var rows = new List<RoomDay>();
            var days = Field<object[]>(data, "Days");
            if (days.Length != Math.Min(stamps.Count, RecentLimit)) throw new FormatException();
            foreach (object item in days)
            {
                var row = item as Dictionary<string, object>;
                if (row == null || row.Count != 3) throw new FormatException();
                int n = Field<int>(row, "TotalDays"), minutes = Field<int>(row, "FocusMinutes");
                int species = Field<int>(row, "Species");
                if (n < 1 || n > stamps.Count || rows.Any(d => d.TotalDays == n) ||
                    minutes < 0 || species < 0 || species > LakeBook.Species) throw new FormatException();
                var stamp = stamps[n - 1];
                if (minutes > 0 && (stamp.Events & RoomDay.FocusBit) == 0) throw new FormatException();
                rows.Add(new RoomDay(DateOf(stamp), n, minutes, species, stamp.Events));
            }
            Publish(name, rug, stamps, rows);
        }

        private static string Read()
        {
            try
            {
                using (var file = File.OpenRead(FileName))
                using (var reader = new StreamReader(file, new UTF8Encoding(false, true), false))
                {
                    if (file.Length > MaxBytes) throw new FormatException();
                    return reader.ReadToEnd();
                }
            }
            catch (FileNotFoundException) { return null; }
            catch (DirectoryNotFoundException) { return null; }
        }

        private bool Access(Action action)
        {
            try { action(); return Saved = true; }
            catch (Exception e)
            {
                if (e is FormatException || e is ArgumentException || e is InvalidOperationException ||
                    e is OverflowException || e is InvalidCastException || e is MissingMethodException)
                    blocked = true;
                else if (!(e is IOException || e is UnauthorizedAccessException ||
                    e is System.Security.SecurityException)) throw;
                return Saved = false;
            }
        }
    }
}
