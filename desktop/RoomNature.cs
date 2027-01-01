using System;
using System.Collections.Generic;
using System.IO;
using System.Web.Script.Serialization;

namespace XiaobaDesktop
{
    // The ordinal is both the saved counter index and the bit in a day's mask.
    internal enum Trait { Study, Close, Explore }

    internal sealed class RoomNature
    {
        private const int Window = 14, Limit = 1024;
        private static readonly string FileName = Path.Combine(Profile.Home, "room-nature.json");
        private readonly double[] rates = new double[3];
        private int active;
        private int[] totals = new int[3];
        // Oldest first. Each immutable pair is [local day number, observed traits].
        private List<int[]> recent = new List<int[]>();
        private string snapshot;
        private bool loaded, blocked;

        internal RoomNature() { Load(); }
        internal bool HasData { get { return active != 0; } }
        internal int ActiveDays { get { return active; } }
        internal bool Unavailable { get { return !loaded || blocked; } }
        internal bool SaveFailed { get; private set; }
        internal int Days(Trait trait) { return totals[(int)trait]; }

        internal Trait? Strongest
        {
            get
            {
                if (Unavailable) return null;
                for (int i = 0; i < 3; ++i)
                    if (totals[i] >= 2 && rates[i] >= .18 + Math.Max(rates[(i+1)%3], rates[(i+2)%3]))
                        return (Trait)i;
                return null;
            }
        }

        internal double Bias(Trait trait)
        {
            if (Unavailable || active < 2) return 1;
            int i = (int)trait;
            double lead = rates[i] - .5 * (rates[(i+1)%3] + rates[(i+2)%3]);
            double strength = Math.Min(1, (active - 1) / 5.0);
            return Math.Max(.85, Math.Min(2.3, 1 + strength * lead * (lead > 0 ? 1.3 : .3)));
        }

        // The diary needs a clear lead to show a label. A single plan can
        // still draw from multiple established interests on a mixed day.
        internal Trait? Preference(Random random,Trait? current)
        {
            if (Unavailable || active<2) return null;
            Trait? leader=Strongest;
            if (leader.HasValue) return leader;
            double sum=0;
            Trait? pick=null;
            for (int i=0;i<3;i++)
            {
                if (totals[i]==0) continue;
                double weight=rates[i]*Bias((Trait)i);
                if (current==(Trait)i) weight*=1.25;
                sum+=weight;
                if (random.NextDouble()*sum<weight) pick=(Trait)i;
            }
            return pick;
        }

        internal bool Observe(Trait trait, DateTime now)
        {
            int i = (int)trait;
            if (i < 0 || i >= 3 || !Load()) return false;
            if (now.Kind == DateTimeKind.Utc) now = now.ToLocalTime();
            int day = (int)(now.Ticks / TimeSpan.TicksPerDay);
            int index = recent.FindIndex(row => row[0] == day);
            int bit = 1 << i;
            // Revisited dates can earn missing bits, but never recreate an
            // evicted date or advance the window by turning the clock back.
            if (index < 0 && recent.Count > 0 && day < recent[recent.Count-1][0]) return false;
            if (index >= 0 && (recent[index][1] & bit) != 0) return false;

            var rows = new List<int[]>(recent);
            if (index < 0)
            {
                if (rows.Count == Window) rows.RemoveAt(0);
                rows.Add(new[] { day, bit });
            }
            else rows[index] = new[] { day, recent[index][1] | bit };
            int[] counts = (int[])totals.Clone();
            ++counts[i];
            return Commit(active + (index < 0 ? 1 : 0), counts, rows);
        }

        internal bool Clear()
        {
            return Load() && Commit(0, new int[3], new List<int[]>());
        }

        private void Publish(int days, int[] counts, List<int[]> rows)
        {
            active = days;
            totals = counts;
            recent = rows;
            // The window advances on real interactions only. Elapsed time
            // without a visit has no influence on either part of the score.
            for (int i = 0; i < 3; ++i)
            {
                int n = 0;
                foreach (var row in rows) n += (row[1] >> i) & 1;
                rates[i] = days == 0 ? 0 : .35 * counts[i] / days + .65 * n / rows.Count;
            }
        }

        private static JavaScriptSerializer Serializer()
        {
            return new JavaScriptSerializer { RecursionLimit = 5, MaxJsonLength = Limit };
        }

        private bool Commit(int days, int[] counts, List<int[]> rows)
        {
            SaveFailed = !Access(delegate {
                if (AssistantOptions.ReadSmall(FileName, Limit) != snapshot) throw new FormatException();
                string value = days == 0 ? null : Serializer().Serialize(new {
                    Version = 1, ActiveDays = days, Totals = counts, Recent = rows
                });
                if (value != null) Messages.WriteSetting(FileName, value);
                else if (snapshot != null) File.Delete(FileName);
                snapshot = value;
                Publish(days, counts, rows);
            });
            return !SaveFailed;
        }

        private bool Load()
        {
            if (blocked || loaded) return !blocked;
            return Access(delegate {
                snapshot = AssistantOptions.ReadSmall(FileName, Limit);
                if (snapshot != null) Restore(snapshot);
                loaded = true;
            });
        }

        private static int[] Numbers(object value, int length)
        {
            var a = value as object[];
            if (a == null || a.Length != length || Array.Exists(a, x => !(x is int))) throw new FormatException();
            return Array.ConvertAll(a, x => (int)x);
        }

        private void Restore(string text)
        {
            var data = Serializer().DeserializeObject(text) as Dictionary<string, object>;
            object version, count, values, history;
            if (data == null || data.Count != 4 || !data.TryGetValue("Version", out version) || !Equals(version, 1) ||
                !data.TryGetValue("ActiveDays", out count) || !(count is int) || (int)count < 1 ||
                !data.TryGetValue("Totals", out values) || !data.TryGetValue("Recent", out history) ||
                !(history is object[])) throw new FormatException();
            int days = (int)count;
            int[] counts = Numbers(values, 3);
            var entries = (object[])history;
            if (entries.Length != Math.Min(Window, days)) throw new FormatException();
            int older = days - entries.Length;
            int previous = older - 1;
            var rows = new List<int[]>();
            var observed = new int[3];
            foreach (object entry in entries)
            {
                var row = Numbers(entry, 2);
                if (row[0] <= previous || row[0] > DateTime.MaxValue.Ticks / TimeSpan.TicksPerDay ||
                    row[1] < 1 || row[1] > 7) throw new FormatException();
                previous = row[0];
                for (int i = 0; i < 3; ++i) observed[i] += (row[1] >> i) & 1;
                rows.Add(row);
            }
            // Each retired date contributed between one and three distinct bits.
            int retired = 0;
            for (int i = 0; i < 3; ++i)
            {
                if (counts[i] < observed[i] || counts[i] > observed[i] + older) throw new FormatException();
                retired += counts[i] - observed[i];
            }
            if (retired < older) throw new FormatException();
            Publish(days, counts, rows);
        }

        private bool Access(Action action)
        {
            try { action(); return true; }
            catch (Exception e)
            {
                if (e is FormatException || e is ArgumentException || e is InvalidOperationException ||
                    e is OverflowException || e is InvalidCastException || e is MissingMethodException)
                    blocked = true;
                else if (!(e is IOException || e is UnauthorizedAccessException ||
                    e is System.Security.SecurityException)) throw;
                return false;
            }
        }
    }
}
