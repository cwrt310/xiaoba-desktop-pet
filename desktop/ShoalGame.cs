using System;
using System.Collections.Generic;

namespace XiaobaDesktop
{
    // The seed and the sequence of valid taps completely determine a round.
    internal sealed class ShoalGame
    {
        internal const int Side = 6, MaxMoves = 10, SweepSize = 5;
        private const int Count = Side * Side, Species = 6;
        private static readonly int[] Empty = new int[0];
        private static readonly int[] Goals = { 0, 300, 500, 700 };
        private readonly int missing;
        private uint state;

        internal int MovesLeft { get; private set; }
        internal int Score { get; private set; }
        internal bool Finished { get { return MovesLeft == 0; } }
        internal int Stars { get { return Score >= Goals[3] ? 3 : Score >= Goals[2] ? 2 : Score >= Goals[1] ? 1 : 0; } }
        internal int[] Cells { get; private set; }
        internal int[] Cleared { get; private set; }
        internal int[] Origins { get; private set; }
        internal int LastPoints { get; private set; }
        internal bool Swept { get; private set; }
        internal bool Reshuffled { get; private set; }

        internal static int Threshold(int stars) { return Goals[stars]; }
        internal static int DailySeed(DateTime day) { return (int)(day.Date.Ticks / TimeSpan.TicksPerDay); }

        internal ShoalGame(int seed)
        {
            state = unchecked((uint)seed * 2654435761u);
            missing = (int)(unchecked((uint)seed) % Species);
            MovesLeft = MaxMoves;
            Cleared = Empty;
            Origins = new int[Count];
            Cells = new int[Count];
            // Start with all five fish in roughly equal numbers and at least one large group.
            int offset = Next(Species - 1);
            for (int i = 0; i < Count; i++)
            {
                Cells[i] = Fish((i + offset) % (Species - 1));
                Origins[i] = -1;
            }
            Shuffle();
            if (Group(Hint()).Length < 4)
            {
                int corner = Next(Side - 1) * Side + Next(Side - 1);
                Cells[corner + 1] = Cells[corner + Side] = Cells[corner + Side + 1] = Cells[corner];
            }
        }

        // Fixed 32-bit arithmetic keeps daily replays independent of System.Random versions.
        private int Next(int limit)
        {
            state = unchecked(state * 1664525u + 1013904223u);
            return (int)(((ulong)state * (uint)limit) >> 32);
        }

        private int Fish(int n) { return n < missing ? n : n + 1; }

        private void Shuffle()
        {
            for (int i = Count - 1; i > 0; i--)
            {
                int j = Next(i + 1), temp = Cells[i];
                Cells[i] = Cells[j];
                Cells[j] = temp;
            }
        }

        private void Collect(int i, int fish, bool[] seen, List<int> group)
        {
            if (i < 0 || i >= Count || seen[i] || Cells[i] != fish) return;
            seen[i] = true;
            group.Add(i);
            if (i % Side > 0) Collect(i - 1, fish, seen, group);
            if (i % Side < Side - 1) Collect(i + 1, fish, seen, group);
            Collect(i - Side, fish, seen, group);
            Collect(i + Side, fish, seen, group);
        }

        internal int[] Group(int index)
        {
            if (Finished || index < 0 || index >= Count) return Empty;
            var group = new List<int>();
            Collect(index, Cells[index], new bool[Count], group);
            if (group.Count < 2) return Empty;
            group.Sort();
            return group.ToArray();
        }

        internal int Hint()
        {
            if (Finished) return -1;
            int best = -1, largest = 1;
            var seen = new bool[Count];
            var group = new List<int>();
            for (int i = 0; i < Count; i++)
            {
                if (seen[i]) continue;
                group.Clear();
                Collect(i, Cells[i], seen, group);
                if (group.Count > largest)
                {
                    largest = group.Count;
                    best = i;
                }
            }
            return best;
        }

        internal bool Play(int index)
        {
            int[] group = Group(index);
            if (group.Length == 0) return false;
            Swept = group.Length >= SweepSize;
            Cleared = group;
            if (Swept)
            {
                var all = new List<int>();
                for (int i = 0; i < Count; i++)
                    if (Cells[i] == Cells[index]) all.Add(i);
                Cleared = all.ToArray();
            }

            // Ten per fish, plus ten per connected fish beyond the first pair.
            LastPoints = 10 * (Cleared.Length + group.Length - 2);
            Score += LastPoints;
            MovesLeft--;
            Refill();
            Reshuffled = !Finished && Hint() < 0;
            if (Reshuffled) Rescue();
            return true;
        }

        private void Refill()
        {
            var removed = new bool[Count];
            foreach (int i in Cleared) removed[i] = true;
            var next = new int[Count];
            Origins = new int[Count];
            for (int col = 0; col < Side; col++)
            {
                int target = Count - Side + col;
                for (int source = target; source >= 0; source -= Side)
                {
                    if (removed[source]) continue;
                    next[target] = Cells[source];
                    Origins[target] = source;
                    target -= Side;
                }
                for (; target >= 0; target -= Side)
                {
                    next[target] = Fish(Next(Species - 1));
                    Origins[target] = -1;
                }
            }
            Cells = next;
        }

        private void Rescue()
        {
            for (int i = 0; i < Count; i++) Origins[i] = -1;
            Shuffle();
            if (Hint() >= 0) return;
            // Six cells of five kinds guarantee a duplicate even if the shuffle also stalled.
            for (int i = 0; i < Side; i++)
                for (int j = i + 2; j < Side; j++)
                    if (Cells[i] == Cells[j])
                    {
                        Cells[j] = Cells[i + 1];
                        Cells[i + 1] = Cells[i];
                        return;
                    }
        }
    }
}
