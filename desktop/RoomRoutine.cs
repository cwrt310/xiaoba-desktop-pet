using System;
using System.Collections.Generic;

namespace XiaobaDesktop
{
    // Only consulted when the scene is already idle and automatic play is allowed.
    internal sealed class RoomRoutine
    {
        private const int Study = 0, Tea = 1, Nap = 2, Wave = 3, Invite = 4;
        private static readonly string[] Actions = { "study", "tea", "nap", "waving", "invite" };
        private static readonly double[][] Weights = {
            new double[] { 36, 45,  7, 8, 4 }, // morning
            new double[] { 52, 24, 12, 7, 5 }, // day
            new double[] { 21, 36, 33, 7, 3 }, // dusk
            new double[] { 15, 25, 60, 0, 0 }  // night
        };

        private readonly Random random;
        private bool focusing, takingBreak;
        private int quietTurn;
        private double teaBonus, waveBonus;
        private string manual, last, previous;

        internal RoomRoutine() : this(new Random()) { }
        internal RoomRoutine(int seed) : this(new Random(seed)) { }
        private RoomRoutine(Random source) { random = source; }

        internal void Learn(IEnumerable<RoomDay> days)
        {
            // Use only deliberate interactions. A single visit has little influence,
            // and reopening the room replaces the estimates instead of adding to them.
            int visits = 0, teas = 0, pats = 0;
            foreach (var day in days)
            {
                visits++;
                if (day.Tea) teas++;
                if (day.Pat) pats++;
            }
            teaBonus = 14.0 * teas / (visits + 3);
            waveBonus = 5.0 * pats / (visits + 3);
        }

        internal void Remember(string key)
        {
            // A heart wave is always manual. Give it the same quiet follow-up
            // as a regular wave without adding it to the automatic choices.
            if (key == "greet") key = "waving";
            if (key == "pat" || Array.IndexOf(Actions, key) >= 0) manual = key;
        }

        internal void Mode(bool focus, bool onBreak)
        {
            if (focusing == focus && takingBreak == onBreak) return;
            focusing = focus;
            takingBreak = onBreak;
            quietTurn = 0;
        }

        internal string Next(int period)
        {
            string next;
            if (focusing) next = ++quietTurn % 4 == 0 ? "tea" : "study";
            else if (takingBreak) next = ++quietTurn % 2 == 1 ? "tea" : "nap";
            else next = Choose(period);
            previous = Greeting(manual) ? manual : last;
            last = next;
            manual = null;
            return next;
        }

        private static bool Greeting(string key)
        {
            return key == "waving" || key == "invite";
        }

        private string Choose(int period)
        {
            var weights = (double[])Weights[period].Clone();
            weights[Tea] += teaBonus;
            if (manual == "tea") weights[period < 2 ? Study : Nap] += 24;
            if (manual == "pat") weights[period == 3 ? Nap : Tea] += 12;

            // Keep at least two quiet turns between greetings, and leave nights quiet.
            if (period == 3 || Greeting(manual) || Greeting(last) || Greeting(previous))
                weights[Wave] = weights[Invite] = 0;
            else
                weights[Wave] += waveBonus + (manual == "pat" ? 10 : 0);

            double total = 0;
            for (int i = 0; i < Actions.Length; i++)
            {
                if (Actions[i] == manual || Actions[i] == last) weights[i] = 0;
                else if (Actions[i] == previous) weights[i] *= .45;
                total += weights[i];
            }
            // Even with two exclusions, at least one quiet activity remains.
            double draw = random.NextDouble() * total;
            for (int i = 0; i < Actions.Length; i++)
                if ((draw -= weights[i]) < 0) return Actions[i];
            throw new InvalidOperationException("Missing room activity.");
        }

        internal double RestSeconds()
        {
            if (focusing) return random.Next(18, 29);
            if (takingBreak) return random.Next(12, 20);
            if (manual != null) return random.Next(11, 17);
            return last == "nap" ? random.Next(12, 18) : random.Next(7, 14);
        }
    }
}
