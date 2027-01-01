using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace XiaobaDesktop
{
    internal sealed class FocusClock
    {
        private static readonly string FileName = Path.Combine(Profile.Home, "focus.json");

        // All fields are values or immutable strings. Mutate a copy, then publish
        // it only after the timer and its counters have been replaced together.
        private struct State
        {
            public int Minutes;
            public string Label;
            public bool IsBreak;
            public long StartedUtcTicks, SegmentUtcTicks, RemainingTicks;
            public long DayTicks;
            public int DayRounds, DayMinutes, TotalRounds;

            internal void ResetTimer()
            {
                Minutes = 0;
                Label = "";
                IsBreak = false;
                StartedUtcTicks = SegmentUtcTicks = RemainingTicks = 0;
            }

            internal bool Valid()
            {
                if (TotalRounds < DayRounds || DayRounds < 0 || DayMinutes < DayRounds ||
                    DayMinutes > 120L * DayRounds || DayTicks < 0 || DayTicks > DateTime.MaxValue.Ticks ||
                    DayTicks % TimeSpan.TicksPerDay != 0) return false;
                if (Minutes == 0)
                    return Label == "" && !IsBreak && StartedUtcTicks == 0 &&
                        SegmentUtcTicks == 0 && RemainingTicks == 0;
                return Minutes > 0 && Minutes <= 120 && Label.Length <= 80 &&
                    StartedUtcTicks >= 0 && StartedUtcTicks <= DateTime.MaxValue.Ticks - Minutes * TimeSpan.TicksPerMinute &&
                    RemainingTicks > 0 && RemainingTicks <= Minutes * TimeSpan.TicksPerMinute &&
                    SegmentUtcTicks >= -1 && SegmentUtcTicks <= DateTime.MaxValue.Ticks - RemainingTicks;
            }
        }

        private State state;
        private bool damaged;
        internal FocusClock() { state = Load(); }
        internal bool Unavailable { get; private set; }

        internal bool TryRestore()
        {
            if (Unavailable) state = Load();
            return !Unavailable;
        }
        internal bool Active { get { return state.Minutes != 0; } }
        internal bool Paused { get { return state.SegmentUtcTicks == -1; } }
        internal bool IsBreak { get { return state.IsBreak; } }
        internal int Minutes { get { return state.Minutes; } }
        internal string Label { get { return state.Label; } }
        internal DateTime StartedUtc { get { return new DateTime(state.StartedUtcTicks, DateTimeKind.Utc); } }
        internal DateTime DueUtc
        {
            get
            {
                if (!Active || Paused) return DateTime.MinValue;
                return new DateTime(state.SegmentUtcTicks + state.RemainingTicks, DateTimeKind.Utc);
            }
        }
        internal int TotalRounds { get { return state.TotalRounds; } }

        internal int TodayMinutes(DateTime utc)
        {
            return state.DayTicks == utc.ToLocalTime().Date.Ticks ? state.DayMinutes : 0;
        }

        internal int TodayRounds(DateTime utc)
        {
            return state.DayTicks == utc.ToLocalTime().Date.Ticks ? state.DayRounds : 0;
        }

        private long RemainingTicks(DateTime utc)
        {
            if (Paused) return state.RemainingTicks;
            long elapsed = Math.Max(0, utc.Ticks - state.SegmentUtcTicks);
            return Math.Max(0, state.RemainingTicks - elapsed);
        }

        internal int RemainingSeconds(DateTime utc)
        {
            // Round up only for display. Pausing never adds fractional seconds.
            return (int)((RemainingTicks(utc) + TimeSpan.TicksPerSecond - 1) / TimeSpan.TicksPerSecond);
        }

        internal void Start(int minutes, string label, bool isBreak, DateTime utc)
        {
            if (minutes < 1 || minutes > 120) throw new ArgumentOutOfRangeException("minutes");
            if (label != null && label.Length > 80) throw new ArgumentException("Label exceeds 80 characters.", "label");
            var next = state;
            next.Minutes = minutes;
            next.Label = label ?? "";
            next.IsBreak = isBreak;
            next.StartedUtcTicks = next.SegmentUtcTicks = utc.Ticks;
            next.RemainingTicks = minutes * TimeSpan.TicksPerMinute;
            Save(next);
        }

        internal void Pause(DateTime utc)
        {
            if (!Active || Paused) return;
            var next = state;
            next.RemainingTicks = RemainingTicks(utc);
            if (next.RemainingTicks == 0) return; // Leave an expired session for FinishIfDue.
            next.SegmentUtcTicks = -1;
            Save(next);
        }

        internal void Resume(DateTime utc)
        {
            if (!Paused) return;
            var next = state;
            next.SegmentUtcTicks = utc.Ticks;
            Save(next);
        }

        internal void Cancel()
        {
            if (!Active) return;
            var next = state;
            next.ResetTimer();
            Save(next);
        }

        internal bool FinishIfDue(DateTime utc)
        {
            if (!Active || Paused || RemainingTicks(utc) > 0) return false;
            var next = state;
            if (!IsBreak)
            {
                // A delayed poll or relaunch credits the local day of the actual deadline.
                var due = DueUtc;
                next.DayTicks = due.ToLocalTime().Date.Ticks;
                next.DayRounds = (int)Math.Min(Int32.MaxValue, (long)TodayRounds(due) + 1);
                next.DayMinutes = (int)Math.Min(Int32.MaxValue, (long)TodayMinutes(due) + Minutes);
                if (next.TotalRounds < Int32.MaxValue) next.TotalRounds++;
            }
            next.ResetTimer();
            Save(next);
            return true;
        }

        internal void ClearStats()
        {
            var next = state;
            next.DayTicks = next.DayRounds = next.DayMinutes = next.TotalRounds = 0;
            Save(next);
        }

        private void Save(State next)
        {
            if (Unavailable) throw new IOException("The previous timer could not be read.");
            if (!next.Valid()) throw new ArgumentOutOfRangeException("utc");
            if (damaged && File.Exists(FileName))
            {
                // Never overwrite malformed user data without a recoverable copy.
                string backup=FileName+".damaged-"+Guid.NewGuid().ToString("N")+".bak";
                File.Copy(FileName,backup,false);
                damaged=false;
            }
            Messages.WriteSetting(FileName, new JavaScriptSerializer().Serialize(next));
            state = next;
        }

        // Avoid the framework serializer's implicit conversions of malformed fields.
        private static T Field<T>(Dictionary<string, object> data, string name)
        {
            object value;
            if (!data.TryGetValue(name, out value)) throw new FormatException();
            if (typeof(T) == typeof(long) && value is int) value = (long)(int)value;
            if (!(value is T)) throw new FormatException();
            return (T)value;
        }

        private State Load()
        {
            Unavailable = false;
            damaged=false;
            var empty = new State { Label = "" };
            try
            {
                using (var file = new FileStream(FileName, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))
                using (var reader = new StreamReader(file, new UTF8Encoding(false, true)))
                {
                    damaged=true;
                    if (file.Length > 4096) return empty;
                    var json = new JavaScriptSerializer { RecursionLimit = 4, MaxJsonLength = 4096 };
                    var data = json.DeserializeObject(reader.ReadToEnd()) as Dictionary<string, object>;
                    if (data == null) return empty;
                    var saved = new State {
                        Minutes = Field<int>(data, "Minutes"), Label = Field<string>(data, "Label"),
                        IsBreak = Field<bool>(data, "IsBreak"), StartedUtcTicks = Field<long>(data, "StartedUtcTicks"),
                        SegmentUtcTicks = Field<long>(data, "SegmentUtcTicks"), RemainingTicks = Field<long>(data, "RemainingTicks"),
                        DayTicks = Field<long>(data, "DayTicks"), DayRounds = Field<int>(data, "DayRounds"),
                        DayMinutes = Field<int>(data, "DayMinutes"), TotalRounds = Field<int>(data, "TotalRounds")
                    };
                    damaged=!saved.Valid();
                    return damaged ? empty : saved;
                }
            }
            catch (FileNotFoundException) { }
            catch (DirectoryNotFoundException) { }
            catch (IOException) { Unavailable = true; }
            catch (UnauthorizedAccessException) { Unavailable = true; }
            catch (ArgumentException) { }
            catch (InvalidOperationException) { }
            catch (FormatException) { }
            catch (OverflowException) { }
            catch (InvalidCastException) { }
            catch (MissingMethodException) { } // Malformed JSON type metadata.
            return empty;
        }
    }
}
