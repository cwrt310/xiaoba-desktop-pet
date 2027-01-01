using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace XiaobaDesktop
{
    // Only what changed, never the layout, outfit, nickname or exact time.
    internal sealed class RoomChange
    {
        internal readonly DateTime Date;
        internal readonly int Moves, Styles, Weather; // 0 unchanged, 1 clear, 2 rain
        internal bool WeatherChanged { get { return Weather != 0; } }
        internal bool Rain { get { return Weather == 2; } }
        internal bool Moved(Furnishing item) { return (Moves & Bit(item)) != 0; }
        internal bool Restyled(Furnishing item) { return (Styles & Bit(item)) != 0; }
        internal Furnishing[] Items
        {
            get
            {
                return Enumerable.Range(0, RoomBounds.Count).Select(i => (Furnishing)i)
                    .Where(item => Moved(item) || Restyled(item)).ToArray();
            }
        }

        private static int Bit(Furnishing item)
        {
            return (uint)item < RoomBounds.Count ? 1 << (int)item : 0;
        }

        internal RoomChange(DateTime date, int moves, int styles, int weather)
        {
            int allowed = Bit(Furnishing.Desk) | Bit(Furnishing.Tank) | Bit(Furnishing.Lamp) | Bit(Furnishing.Rug);
            if ((uint)moves >= 1 << RoomBounds.Count || (styles & ~allowed) != 0 ||
                (uint)weather > 2 || (moves | styles | weather) == 0) throw new FormatException();
            Date = date.Date;
            Moves = moves;
            Styles = styles;
            Weather = weather;
        }

        internal static RoomChange Compare(RoomDesign before, RoomDesign after, DateTime date, RoomChange sameDay)
        {
            int moves = 0, styles = 0, weather = 0;
            for (int i = 0; i < RoomBounds.Count; i++)
            {
                var item = (Furnishing)i;
                if (before.Offsets[item] != after.Offsets[item]) moves |= Bit(item);
            }
            if (before.Desk != after.Desk) styles |= Bit(Furnishing.Desk);
            if (before.Tank != after.Tank) styles |= Bit(Furnishing.Tank);
            if (before.Light != after.Light) styles |= Bit(Furnishing.Lamp);
            if (before.Rug != after.Rug) styles |= Bit(Furnishing.Rug);
            if (before.Rain != after.Rain) weather = after.Rain ? 2 : 1;
            if ((moves | styles | weather) == 0) return null;
            if (sameDay != null)
            {
                moves |= sameDay.Moves;
                styles |= sameDay.Styles;
                if (weather == 0) weather = sameDay.Weather;
            }
            return new RoomChange(date, moves, styles, weather);
        }
    }

    internal sealed class RoomHabits
    {
        private static readonly string FileName = Path.Combine(Profile.Home, "room-habits.txt");
        private const int Days = 7, DailyLimit = 3, CooldownSeconds = 10, VisitWeight = 4;
        // The per-item debounce lives only in this process.
        private readonly DateTime?[] lastUse = new DateTime?[RoomBounds.Count];
        private string snapshot;
        private History data = new History();

        private sealed class History
        {
            internal bool Enabled = true;
            internal DateTime? Recall, Surprise;
            internal RoomChange Latest, Previous;
            // Seven manual counts then seven completed visits, both in RoomOffsets order.
            internal SortedDictionary<DateTime, string> Uses = new SortedDictionary<DateTime, string>();
            internal bool HasData { get { return Latest != null || Recall.HasValue || Surprise.HasValue || Uses.Count > 0; } }

            internal History Copy()
            {
                var next = (History)MemberwiseClone();
                next.Uses = new SortedDictionary<DateTime, string>(Uses);
                return next;
            }
        }

        internal bool Unavailable { get; private set; }
        internal bool SaveFailed { get; private set; }
        internal bool Enabled { get { return !Unavailable && data.Enabled; } }
        internal bool HasData { get { return data.HasData; } }
        internal RoomChange Latest { get { return data.Latest; } }
        internal RoomChange Previous { get { return data.Previous; } }

        internal RoomHabits()
        {
            try
            {
                snapshot = Read();
                if (snapshot != null) data = Decode(snapshot);
            }
            catch (IOException) { Unavailable = true; }
            catch (UnauthorizedAccessException) { Unavailable = true; }
            catch (System.Security.SecurityException) { Unavailable = true; }
            catch (FormatException) { Unavailable = true; }
            catch (OverflowException) { Unavailable = true; }
        }

        internal bool SetEnabled(bool enabled)
        {
            var next = data.Copy();
            next.Enabled = enabled;
            return Commit(next);
        }

        internal bool Clear()
        {
            if (!Commit(new History { Enabled = data.Enabled })) return false;
            Array.Clear(lastUse, 0, lastUse.Length);
            return true;
        }

        private RoomChange OnDay(DateTime day)
        {
            if (data.Latest != null && data.Latest.Date == day) return data.Latest;
            return Previous != null && Previous.Date == day ? Previous : null;
        }

        internal RoomChange Yesterday(DateTime now)
        {
            return now.Date == DateTime.MinValue ? null : OnDay(now.Date.AddDays(-1));
        }

        // Call only after both room saves have committed. Include the journal's rug.
        internal bool Remember(RoomDesign before, RoomDesign after, DateTime now)
        {
            if (!Enabled || !RoomBounds.Valid(before) || !RoomBounds.Valid(after) ||
                (uint)before.Rug > 2 || (uint)after.Rug > 2) return false;
            var change = RoomChange.Compare(before, after, now.Date, OnDay(now.Date));
            if (change == null) return false;
            var next = data.Copy();
            if (Latest != null && Latest.Date != now.Date) next.Previous = Latest;
            next.Latest = change;
            return Commit(next, now);
        }

        internal bool Use(Furnishing item, DateTime now)
        {
            if (!Enabled || (uint)item >= RoomBounds.Count) return false;
            int i = (int)item;
            if (lastUse[i].HasValue && (now - lastUse[i].Value).Duration().TotalSeconds < CooldownSeconds) return false;
            if (!Increment(i, now)) return false;
            lastUse[i] = now;
            return true;
        }

        // Only the end of a self-chosen activity counts. A suggestion or interrupted walk earns nothing.
        internal bool AddVisit(Furnishing item, DateTime now)
        {
            return Enabled && (uint)item < RoomBounds.Count && Increment(RoomBounds.Count + (int)item, now);
        }

        private bool Increment(int i, DateTime now)
        {
            if (data.Uses.Count > 0 && (data.Uses.Keys.Last() - now.Date).Days >= Days) return false;
            string counts;
            if (!data.Uses.TryGetValue(now.Date, out counts)) counts = new string('0', 2 * RoomBounds.Count);
            if (counts[i] - '0' >= DailyLimit) return false;
            var row = counts.ToCharArray();
            row[i]++;
            var next = data.Copy();
            next.Uses[now.Date] = new string(row);
            return Commit(next, now);
        }

        private struct Activity
        {
            internal int Clicks, Visits, Score;
        }

        private Activity Total(Furnishing item, DateTime now)
        {
            var total = new Activity();
            if ((uint)item >= RoomBounds.Count) return total;
            foreach (var day in data.Uses)
            {
                int age = (now.Date - day.Key).Days;
                if (age < 0 || age >= Days) continue;
                int clicks = day.Value[(int)item] - '0';
                int visits = day.Value[RoomBounds.Count + (int)item] - '0';
                total.Clicks += clicks;
                total.Visits += visits;
                total.Score += (clicks + VisitWeight * visits) * (Days - age);
            }
            return total;
        }

        internal bool UsedOn(Furnishing item, DateTime date)
        {
            string row;
            return Enabled && (uint)item < RoomBounds.Count &&
                data.Uses.TryGetValue(date.Date, out row) && row[(int)item] != '0';
        }

        internal int Count(Furnishing item, DateTime now) { return Total(item, now).Clicks; }
        internal int Visits(Furnishing item, DateTime now) { return Total(item, now).Visits; }

        internal Furnishing? Favorite(DateTime now)
        {
            Furnishing? result = null;
            int best = 0;
            for (int i = 0; i < RoomBounds.Count; i++)
            {
                var item = (Furnishing)i;
                var total = Total(item, now);
                if (total.Visits == 0 || total.Clicks + total.Visits < 2 || total.Score <= best) continue;
                result = item;
                best = total.Score;
            }
            return result;
        }

        // A clock rollback cannot claim a second automatic moment for the same date.
        internal bool CanRecall(DateTime now)
        {
            return Enabled && (!data.Recall.HasValue || now.Date > data.Recall.Value);
        }

        internal bool CanSurprise(DateTime now)
        {
            return Enabled && (!data.Surprise.HasValue || now.Date > data.Surprise.Value);
        }

        internal bool TryRecall(DateTime now,Func<bool> deliver=null)
        {
            if (!CanRecall(now)) return false;
            var before = data;
            var next = data.Copy();
            next.Recall = now.Date;
            if (!Commit(next, now)) return false;
            if (deliver==null || deliver()) return true;
            // A second file (speech cooldown or page marker) may be locked.
            // Give back the unused allowance via the normal snapshot guard.
            Commit(before);
            return false;
        }

        internal bool TrySurprise(DateTime now)
        {
            if (!CanSurprise(now)) return false;
            var next = data.Copy();
            next.Surprise = now.Date;
            return Commit(next, now);
        }

        private static string Read() { return AssistantOptions.ReadSmall(FileName, 256); }

        private bool Commit(History next, DateTime? now = null)
        {
            if (Unavailable) return false;
            if (now.HasValue)
                foreach (var day in next.Uses.Keys.Where(d => (now.Value.Date - d).Days >= Days).ToArray())
                    next.Uses.Remove(day);
            try
            {
                if (Read() != snapshot) { Unavailable = true; return false; }
                string value = next.Enabled && !next.HasData ? null : Encode(next);
                if (value != snapshot)
                {
                    if (value == null) File.Delete(FileName);
                    else Messages.WriteSetting(FileName, value);
                }
                snapshot = value;
                data = next;
                SaveFailed = false;
                return true;
            }
            catch (IOException) { SaveFailed = true; return false; }
            catch (UnauthorizedAccessException) { SaveFailed = true; return false; }
            catch (System.Security.SecurityException) { SaveFailed = true; return false; }
        }

        private static string Day(DateTime? date)
        {
            return date.HasValue ? date.Value.ToString("yyyyMMdd", CultureInfo.InvariantCulture) : "";
        }

        private static DateTime ParseDay(string day)
        {
            return DateTime.ParseExact(day, "yyyyMMdd", CultureInfo.InvariantCulture);
        }

        private static string ChangeText(RoomChange change)
        {
            return change == null ? "" : String.Format(CultureInfo.InvariantCulture, "{0},{1},{2},{3}",
                Day(change.Date), change.Moves, change.Styles, change.Weather);
        }

        private static RoomChange ParseChange(string value)
        {
            if (value.Length == 0) return null;
            var fields = value.Split(',');
            if (fields.Length != 4) throw new FormatException();
            return new RoomChange(ParseDay(fields[0]), Int32.Parse(fields[1], CultureInfo.InvariantCulture),
                Int32.Parse(fields[2], CultureInfo.InvariantCulture), Int32.Parse(fields[3], CultureInfo.InvariantCulture));
        }

        // v2 | switch | last recall | last surprise | latest change | previous change | up to 7 use rows
        private static string Encode(History history, bool legacy = false)
        {
            var parts = new List<string> { legacy ? "1" : "2", history.Enabled ? "1" : "0", Day(history.Recall),
                Day(history.Surprise), ChangeText(history.Latest), ChangeText(history.Previous) };
            foreach (var row in history.Uses)
                parts.Add(Day(row.Key) + "," + (legacy ? row.Value.Substring(0, RoomBounds.Count) : row.Value));
            return String.Join("|", parts);
        }

        private static History Decode(string raw)
        {
            var parts = raw.Split('|');
            bool legacy = parts[0] == "1";
            if (parts.Length < 6 || parts.Length > 6 + Days || (!legacy && parts[0] != "2")) throw new FormatException();
            var history = new History { Enabled = parts[1] == "1" };
            if (parts[2].Length > 0) history.Recall = ParseDay(parts[2]);
            if (parts[3].Length > 0) history.Surprise = ParseDay(parts[3]);
            history.Latest = ParseChange(parts[4]);
            history.Previous = ParseChange(parts[5]);
            if (history.Previous != null && (history.Latest == null || history.Previous.Date == history.Latest.Date))
                throw new FormatException();
            for (int i = 6; i < parts.Length; i++)
            {
                var row = parts[i].Split(',');
                if (row.Length != 2 || row[1].Length != (legacy ? 1 : 2) * RoomBounds.Count || row[1].All(c => c == '0') ||
                    row[1].Any(c => c < '0' || c > '0' + DailyLimit)) throw new FormatException();
                var date = ParseDay(row[0]);
                if (history.Uses.Count > 0 && (date - history.Uses.Keys.First()).Days >= Days)
                    throw new FormatException();
                history.Uses[date] = legacy ? row[1] + new string('0', RoomBounds.Count) : row[1];
            }
            // Also reject unknown switch values, duplicate dates, padding and out-of-order rows.
            if (Encode(history, legacy) != raw) throw new FormatException();
            return history;
        }
    }
}
