using System;

namespace XiaobaDesktop
{
    internal enum LakePhase { Ready, Cast, Wait, Bite, Reel, Landing, Caught }

    // The host supplies active time. No desktop polling, timers or window handles in the rules.
    internal sealed class LakeGame
    {
        private static readonly int[] MinSize = { 9, 18, 26, 10, 7, 44 };
        private static readonly int[] MaxSize = { 23, 49, 81, 28, 18, 125 };
        private readonly Random random;
        private double wait, speed, targetPhase;
        internal readonly LakeBook Book;
        internal LakePhase Phase { get; private set; }
        internal double Age { get; private set; }
        internal double Clock { get; private set; }
        internal double Tension { get; private set; }
        internal double Progress { get; private set; }
        internal int Kind { get; private set; }
        internal int Size { get; private set; }
        internal int Caught { get; private set; }
        internal int Missed { get; private set; }
        internal bool NewFish { get; private set; }
        internal bool Best { get; private set; }
        internal bool Saved { get; private set; }
        internal bool Help;
        internal bool Held { get; private set; }
        internal const double CastTime = .9, LandingTime = 1.16;
        internal double BiteTime { get { return Missed > 0 || Help ? 4.5 : 3.1; } }
        internal double WaitProgress { get { return wait > 0 ? Age / wait : 0; } }
        internal double Center
        {
            get { return .52 + (.105 + .012 * Kind) * Math.Sin(Age * (1.32 + Kind * .04) + targetPhase); }
        }
        internal double Radius { get { return .192 - Kind * .009 + Math.Min(.065, Age * .004); } }
        internal bool InZone { get { return Math.Abs(Tension - Center) <= Radius; } }
        internal bool Active { get { return Phase != LakePhase.Ready && Phase != LakePhase.Caught; } }

        internal LakeGame(LakeBook book, Random rng)
        {
            Book = book;
            random = rng;
        }

        private void Enter(LakePhase phase)
        {
            Age = 0;
            Phase = phase;
        }

        internal void Press()
        {
            if (Held) return;
            Held = true;
            if (!Active)
            {
                Kind = Book.Pick(random);
                Size = random.Next(MinSize[Kind], MaxSize[Kind] + 1);
                Missed = 0;
                Tension = Progress = speed = 0;
                targetPhase = random.NextDouble() * Math.PI * 2;
                wait = 1.45 + random.NextDouble() * 1.8;
                Enter(LakePhase.Cast);
            }
            else if (Phase == LakePhase.Bite)
            {
                Tension = .21;
                Enter(LakePhase.Reel);
            }
        }

        internal void Release() { Held = false; }

        internal void Advance(double seconds)
        {
            if (Double.IsNaN(seconds) || Double.IsInfinity(seconds) || seconds <= 0) return;
            // Bound integration steps so input and inertia feel the same at different display rates.
            for (double remaining = Math.Min(seconds, .12); remaining > 0; )
            {
                double dt = Math.Min(remaining, 1.0 / 120);
                remaining -= dt;
                Clock += dt;
                Age += dt;
                switch (Phase)
                {
                    case LakePhase.Cast:
                        if (Age >= CastTime) Enter(LakePhase.Wait);
                        break;
                    case LakePhase.Wait:
                        if (Age >= wait) Enter(LakePhase.Bite);
                        break;
                    case LakePhase.Bite:
                        if (Age >= BiteTime)
                        {
                            Missed++;
                            wait = 1.65;
                            Enter(LakePhase.Wait);
                        }
                        break;
                    case LakePhase.Reel:
                        // Safe even without manual help: no timeout and no loss of earned progress.
                        double desired = Help ? Math.Max(-.72, Math.Min(.72, 5.5 * (Center - Tension))) :
                            Held ? .53 : -.41;
                        speed += (desired - speed) * (1 - Math.Exp(-dt * 14));
                        Tension = Math.Max(0, Math.Min(1, Tension + speed * dt));
                        if (InZone) Progress = Math.Min(1, Progress + dt / (2.15 + .12 * Kind));
                        if (Progress >= 1)
                        {
                            NewFish = Book.Count(Kind) == 0;
                            Best = !NewFish && Size > Book.Best(Kind);
                            Saved = Book.Record(Kind, Size);
                            Caught++;
                            Enter(LakePhase.Landing);
                        }
                        break;
                    case LakePhase.Landing:
                        if (Age >= LandingTime) Enter(LakePhase.Caught);
                        break;
                }
            }
        }
    }
}
