using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace XiaobaDesktop
{
    // Keep only the two seeds and the taps, never a second copy of a board.
    internal sealed class ShoalJournal
    {
        private sealed class Round
        {
            internal readonly int Seed;
            internal readonly List<int> Taps = new List<int>();
            internal bool Undone;
            internal ShoalGame Game;

            internal Round(int seed)
            {
                Seed = seed;
                Game = new ShoalGame(seed);
            }

            internal void Replay()
            {
                Game = new ShoalGame(Seed);
                foreach (int tap in Taps)
                    if (!Game.Play(tap)) throw new FormatException();
            }
        }

        private static readonly string FileName = Path.Combine(Profile.Home, "shoal.json");
        private readonly Random rng = new Random();
        private Round daily, free;
        private string snapshot;
        private bool blocked;
        internal bool Saved { get; private set; }
        internal bool Daily { get; set; }
        internal int DayBest { get; private set; }
        internal int FreeBest { get; private set; }
        internal bool Starfish { get; private set; }
        private Round Current { get { return Daily ? daily : free; } }
        internal ShoalGame Game { get { return Current.Game; } }
        internal bool CanUndo { get { return !Game.Finished && !Current.Undone && Current.Taps.Count > 0; } }

        internal ShoalJournal(DateTime day)
        {
            Daily = true;
            Saved = Access(delegate {
                snapshot = Read();
                if (snapshot == null) return;
                var data = Serializer().DeserializeObject(snapshot) as Dictionary<string,object>;
                if (data == null || Number(data,"Version") != 1) throw new FormatException();
                var d = Restore(data,"Daily");
                var f = Restore(data,"Free");
                int best = Number(data,"DayBest"), record = Number(data,"FreeBest");
                var won = Flag(data,"Starfish");
                daily = d;
                free = f;
                FreeBest = record;
                DayBest = best;
                Starfish = won;
            });
            blocked = !Saved;
            if (free == null) free = new Round(rng.Next());
            ChangeDay(day);
        }

        internal bool ChangeDay(DateTime day)
        {
            int seed = ShoalGame.DailySeed(day);
            if (daily != null && daily.Seed == seed) return false;
            daily = new Round(seed);
            DayBest = 0;
            Starfish = false;
            return true;
        }

        internal bool Play(int index)
        {
            if (!Game.Play(index)) return false;
            Current.Taps.Add(index);
            if (Game.Finished)
            {
                if (Daily) DayBest = Math.Max(DayBest, Game.Score);
                else FreeBest = Math.Max(FreeBest, Game.Score);
                Starfish |= Game.Stars > 0;
            }
            Save();
            return true;
        }

        internal void Undo()
        {
            if (!CanUndo) return;
            Current.Taps.RemoveAt(Current.Taps.Count - 1);
            Current.Replay();
            Current.Undone = true;
            Save();
        }

        internal void Again()
        {
            if (!Game.Finished) return;
            if (Daily) daily = new Round(daily.Seed);
            else free = new Round(rng.Next());
            Save();
        }

        private static JavaScriptSerializer Serializer()
        {
            return new JavaScriptSerializer { RecursionLimit = 4, MaxJsonLength = 4096 };
        }

        private static int Number(Dictionary<string,object> data, string key)
        {
            object value;
            if (!data.TryGetValue(key,out value) || !(value is int) || (int)value < 0) throw new FormatException();
            return (int)value;
        }

        private static bool Flag(Dictionary<string,object> data, string key)
        {
            object value;
            if (!data.TryGetValue(key,out value) || !(value is bool)) throw new FormatException();
            return (bool)value;
        }

        private static Round Restore(Dictionary<string,object> data, string key)
        {
            var round = new Round(Number(data,key));
            round.Undone = Flag(data,key+"Undo");
            object taps;
            if (!data.TryGetValue(key+"Taps",out taps) || !(taps is object[]) ||
                ((object[])taps).Length > ShoalGame.MaxMoves) throw new FormatException();
            foreach (object tap in (object[])taps)
            {
                if (!(tap is int)) throw new FormatException();
                round.Taps.Add((int)tap);
            }
            round.Replay();
            return round;
        }

        private static string Read()
        {
            try
            {
                using (var file = File.OpenRead(FileName))
                using (var reader = new StreamReader(file,new UTF8Encoding(false,true),false))
                {
                    if (file.Length > 4096) throw new FormatException();
                    return reader.ReadToEnd();
                }
            }
            catch (FileNotFoundException) { return null; }
            catch (DirectoryNotFoundException) { return null; }
        }

        private static bool Access(Action action)
        {
            try { action(); return true; }
            catch (Exception e)
            {
                if (e is IOException || e is UnauthorizedAccessException || e is System.Security.SecurityException ||
                    e is FormatException || e is ArgumentException || e is InvalidOperationException ||
                    e is OverflowException || e is InvalidCastException || e is MissingMethodException) return false;
                throw;
            }
        }

        private void Save()
        {
            Saved = !blocked && Access(delegate {
                if (Read() != snapshot) { blocked = true; throw new IOException(); }
                string json = Serializer().Serialize(new {
                    Version = 1, Daily = daily.Seed, DailyTaps = daily.Taps, DailyUndo = daily.Undone,
                    Free = free.Seed, FreeTaps = free.Taps, FreeUndo = free.Undone,
                    DayBest, FreeBest, Starfish
                });
                Messages.WriteSetting(FileName,json);
                snapshot = json;
            });
        }
    }
}
