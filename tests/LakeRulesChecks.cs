using System;
using System.IO;
using System.Linq;
using XiaobaDesktop;

internal static class LakeRulesChecks
{
    private static void Check(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException("Lake rules: " + label);
    }

    private static void Until(LakeGame game, LakePhase phase, int fps)
    {
        for (int i = 0; i < 6 * fps && game.Phase != phase; i++) game.Advance(1.0 / fps);
        Check(game.Phase == phase, "expected " + phase + " at " + fps + " fps, got " + game.Phase);
    }

    internal static void Run()
    {
        Check(Profile.Home == Environment.GetEnvironmentVariable("XIAOBA_TEST_PROFILE") &&
            !Directory.EnumerateFileSystemEntries(Profile.Home).Any(), "requires an empty test profile");
        string path = Path.Combine(Profile.Home, "fishing.json");
        CheckFrameRates();
        var game = new LakeGame(new LakeBook(), new Random(42));
        Check(!game.Active && !game.Held && !game.Help && game.Phase == LakePhase.Ready, "fresh game");
        CheckRetry(game);
        CheckTension(game);
        Check(!File.Exists(path) && game.Caught == 0, "no credit for partial or abandoned rounds");
        CheckCatches(game);
        var reopened = new LakeGame(new LakeBook(), new Random(7));
        Check(reopened.Phase == LakePhase.Ready && reopened.Caught == 0 &&
            reopened.Book.Total == game.Caught, "reopening restores the book but starts a new session");
        CheckUnavailable(game, path);
    }

    private static void CheckFrameRates()
    {
        // Replay the same input against the same fish, stopping before a catch.
        LakeGame reference = null;
        foreach (int fps in new[] { 120, 10, 30, 60, 144 })
        {
            var game = new LakeGame(new LakeBook(), new Random(42));
            game.Press();
            game.Release();
            Until(game, LakePhase.Bite, fps);
            game.Press();
            for (int i = 0; i < fps; i++) game.Advance(1.0 / fps);
            Check(game.Phase == LakePhase.Reel && game.Progress > 0 && game.Progress < 1, "one second of reeling");
            if (reference == null) reference = game;
            Check(Math.Abs(game.Clock - reference.Clock) < .12 &&
                Math.Abs(game.Tension - reference.Tension) < .01 &&
                Math.Abs(game.Progress - reference.Progress) < .01, "frame rate independence at " + fps);
        }
    }

    private static void CheckRetry(LakeGame game)
    {
        game.Press();
        foreach (double bad in new[] { 0, -1, Double.NaN, Double.NegativeInfinity, Double.PositiveInfinity })
            game.Advance(bad);
        Check(game.Clock == 0 && game.Age == 0, "ignore invalid steps");
        game.Advance(3600);
        game.Press();
        Check(game.Active && game.Phase == LakePhase.Cast && game.Age > 0 && game.Clock <= .121,
            "a stalled frame or repeated press cannot skip or restart a cast");
        Until(game, LakePhase.Wait, 60);
        game.Advance(.1);
        double wait = game.WaitProgress;
        game.Release();
        game.Press();
        Check(wait > 0 && wait < 1 && game.Phase == LakePhase.Wait && game.WaitProgress == wait,
            "early press cannot restart the wait");
        int fish = game.Kind, size = game.Size;
        Until(game, LakePhase.Bite, 60);
        double first = game.BiteTime;
        game.Press();
        Check(game.Held && game.Phase == LakePhase.Bite, "holding through a bite cannot hook the fish");
        Until(game, LakePhase.Wait, 60);
        Check(game.Missed == 1 && game.BiteTime > first && game.Caught == 0, "a miss gives more time");
        Until(game, LakePhase.Bite, 60);
        game.Release();
        game.Press();
        Check(game.Phase == LakePhase.Reel && game.Kind == fish && game.Size == size && game.Progress == 0,
            "a new press hooks the same fish on the next bite");
    }

    private static void CheckTension(LakeGame game)
    {
        for (int i = 0; i < 30; i++) game.Advance(.1);
        double partial = game.Progress;
        Check(game.Tension == 1 && !game.InZone && partial > 0 && partial < 1, "holding reaches the upper limit");
        for (int i = 0; i < 200; i++) game.Advance(.1);
        Check(game.Progress == partial && game.Phase == LakePhase.Reel, "no progress or timeout outside green");
        game.Release();
        for (int i = 0; i < 30; i++) game.Advance(.1);
        Check(game.Tension == 0 && game.Progress > partial && game.Progress < 1,
            "release crosses green and reaches the lower limit");
    }

    private static void CastAndHook(LakeGame game, int fps)
    {
        game.Release();
        game.Press();
        game.Release();
        Check(game.Phase == LakePhase.Cast && game.Progress == 0 && game.Tension == 0 && game.Missed == 0,
            "recast resets the round");
        Until(game, LakePhase.Bite, fps);
        game.Advance(.1);
        Check(game.Phase == LakePhase.Bite && !game.Held, "even with help a hook requires a press");
        game.Press();
        game.Release();
        Check(game.Phase == LakePhase.Reel && !game.Held, "tap to hook");
    }

    private static void CheckCatches(LakeGame game)
    {
        bool improved = false, shorter = false;
        int[] rates = { 10, 30, 60, 144 };
        for (int round = 0; round < 9; round++)
        {
            int fps = rates[round % rates.Length];
            game.Help = round % 2 == 1;
            if (round > 0) CastAndHook(game, fps);
            int fish = game.Kind, size = game.Size, count = game.Book.Count(fish), best = game.Book.Best(fish);
            for (int i = 0; i < 6 * fps && game.Phase == LakePhase.Reel; i++)
            {
                if (!game.Help)
                {
                    if (game.Tension < game.Center) game.Press();
                    else game.Release();
                }
                double before = game.Progress;
                game.Advance(1.0 / fps);
                Check(game.Progress >= before && game.Progress <= 1 && game.Tension >= 0 && game.Tension <= 1,
                    "bounded tension and monotone progress");
            }
            Check(game.Phase == LakePhase.Landing && game.Active && game.Progress == 1 && game.Saved &&
                game.Caught == round + 1 && game.Book.Total == round + 1, "save exactly once on landing");
            Check(game.NewFish == (count == 0) && game.Best == (count > 0 && size > best), "result flags");
            improved |= game.Best;
            shorter |= size < best;
            game.Press();
            Until(game, LakePhase.Caught, fps);
            game.Press();
            game.Advance(.1);
            var restored = new LakeBook();
            Check(!game.Active && game.Phase == LakePhase.Caught && game.Caught == round + 1 &&
                restored.Total == round + 1 && restored.Count(fish) == count + 1 &&
                restored.Best(fish) == Math.Max(best, size), "holding through landing cannot recast or resave");
        }
        Check(improved && shorter && game.Book.Discovered == LakeBook.Species, "discoveries and repeat catches");
    }

    private static void CheckUnavailable(LakeGame game, string path)
    {
        const string damaged = "{";
        for (int i = 0; i < 2; i++)
        {
            if (i == 1) game = new LakeGame(new LakeBook(), new Random(7));
            int total = game.Book.Total, caught = game.Caught;
            game.Help = true;
            CastAndHook(game, 30);
            if (i == 0) File.WriteAllText(path, damaged);
            Until(game, LakePhase.Caught, 30);
            Check(game.Caught == caught + 1 && !game.Saved && game.Book.Unavailable &&
                game.Book.Total == total && File.ReadAllText(path) == damaged,
                "finish locally without overwriting a changed or unreadable book");
        }
    }
}
