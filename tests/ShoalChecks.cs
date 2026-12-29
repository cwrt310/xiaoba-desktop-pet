using System;
using System.IO;
using System.Linq;

namespace XiaobaDesktop
{
    internal static class ShoalChecks
    {
        private static void Check(bool ok, string label)
        {
            if (!ok) throw new InvalidOperationException("Shoal rules: " + label);
        }

        internal static void Run()
        {
            Check(Profile.Home == Environment.GetEnvironmentVariable("XIAOBA_TEST_PROFILE") &&
                !Directory.EnumerateFileSystemEntries(Profile.Home).Any(), "requires an empty test profile");
            Check(ShoalGame.Side == 6 && ShoalGame.MaxMoves == 10 && ShoalGame.SweepSize == 5, "round rules");
            Check(ShoalGame.Threshold(1) == 300 && ShoalGame.Threshold(2) == 500 &&
                ShoalGame.Threshold(3) == 700, "star goals");
            CheckGroups();
            CheckRescue();
            CheckDaily();
            foreach (int seed in new[] { int.MinValue, -1, 0, 1, int.MaxValue }) CheckRound(seed);
            CheckJournal(new DateTime(2026, 12, 29), Path.Combine(Profile.Home, "shoal.json"));
        }

        // A diagonal pattern has no connected fish until we place the marked group.
        private static ShoalGame Pattern(params int[] marked)
        {
            var game = new ShoalGame(0);
            for (int i = 0; i < 36; i++) game.Cells[i] = 1 + (i / 6 + i % 6) % 4;
            foreach (int i in marked) game.Cells[i] = 5;
            return game;
        }

        private static void CheckGroups()
        {
            var game = Pattern(5, 6, 10);
            int[] before = (int[])game.Cells.Clone();
            foreach (int i in new[] { -1, 36, 5, 6, 10 })
                Check(game.Group(i).Length == 0 && !game.Play(i), "ignore invalid, diagonal and wrapped taps");
            Check(game.MovesLeft == 10 && game.Score == 0 && game.Cells.SequenceEqual(before), "invalid tap is free");

            game = Pattern(7, 8, 14, 20, 35);
            before = (int[])game.Cells.Clone();
            Check(game.Hint() == 7 && game.Group(20).SequenceEqual(new[] { 7, 8, 14, 20 }), "orthogonal bend");
            Check(game.Play(20) && !game.Swept && game.Cleared.Length == 4 && game.LastPoints == 60 &&
                game.Origins[35] == 35, "a four leaves the isolated fish");
            CheckFall(game, before);

            game = Pattern(7, 8, 14, 19, 20, 30, 35);
            before = (int[])game.Cells.Clone();
            Check(game.Group(14).Length == 5 && game.Play(14) && game.Swept &&
                game.Cleared.SequenceEqual(new[] { 7, 8, 14, 19, 20, 30, 35 }) &&
                game.Score == 100 && game.LastPoints == 100, "five clear every fish of that kind");
            CheckFall(game, before);
            Check(!game.Play(-1) && game.Swept && game.LastPoints == 100 && game.Cleared.Length == 7 &&
                game.MovesLeft == 9, "invalid taps preserve the previous move");
        }

        private static void CheckFall(ShoalGame game, int[] before)
        {
            Check(!game.Reshuffled && game.Origins.Length == 36, "stable board");
            for (int col = 0; col < 6; col++)
            {
                var column = Enumerable.Range(0, 6).Select(row => 6 * row + col).ToArray();
                var old = column.Except(game.Cleared).ToArray();
                var expected = Enumerable.Repeat(-1, 6 - old.Length).Concat(old);
                Check(column.Select(i => game.Origins[i]).SequenceEqual(expected), "refill above surviving fish in order");
                Check(column.All(i => game.Origins[i] == -1 || before[game.Origins[i]] == game.Cells[i]),
                    "each falling fish retains its kind");
            }
        }

        private static void CheckRescue()
        {
            // This seed refills the only available pair with two isolated fish.
            var game = new ShoalGame(0);
            for (int i = 0; i < 36; i++) game.Cells[i] = 1 + (i / 6 + i % 6 + 1) % 5;
            game.Cells[0] = game.Cells[1] = 5;
            Check(game.Play(0) && game.Reshuffled && game.Origins.All(i => i == -1) &&
                game.Cleared.SequenceEqual(new[] { 0, 1 }), "dead board reshuffles automatically");
            Check(game.MovesLeft == 9 && game.Score == 20 && game.Play(game.Hint()), "no extra move or points");
        }

        private static void CheckDaily()
        {
            DateTime day = new DateTime(2026, 12, 29);
            var game = new ShoalGame(ShoalGame.DailySeed(day));
            Check(String.Join("", game.Cells) == "510111205220352352255530113031302230", "daily opening");
            foreach (int tap in new[] { 13, 21, 7, 2, 2, 2, 27, 22, 21, 8 }) Check(game.Play(tap), "daily replay");
            Check(game.Score == 660 && game.Stars == 2 &&
                String.Join("", game.Cells) == "203331205052552321335335115155313331", "daily result");

            day = new DateTime(2028, 2, 26);
            for (int i = 0; i < 60; i++, day = day.AddDays(1))
            {
                int seed = ShoalGame.DailySeed(day);
                Check(seed == ShoalGame.DailySeed(day.AddDays(1).AddTicks(-1)) &&
                    seed + 1 == ShoalGame.DailySeed(day.AddDays(1)), "daily rollover");
                CheckRound(seed);
            }
        }

        private static void CheckRound(int seed)
        {
            var game = new ShoalGame(seed);
            var replay = new ShoalGame(seed);
            int missing = (int)(unchecked((uint)seed) % 6);
            Check(game.Cells.Length == 36 && game.Cells.Distinct().Count() == 5 && !game.Cells.Contains(missing) &&
                game.Group(game.Hint()).Length >= 4 && game.Score == 0 && game.Stars == 0, "playable opening");
            for (int move = 1; move <= 10; move++)
            {
                int hint = game.Hint();
                int[] group = game.Group(hint);
                Check(group.Length >= 2 && Enumerable.Range(0, 36).All(i => game.Group(i).Length <= group.Length),
                    "hint finds a largest group");
                int score = game.Score;
                Check(!game.Play(-1) && game.Play(hint) && replay.Play(group.Last()), "any member plays the group");
                Check(game.Cells.SequenceEqual(replay.Cells) && game.Cleared.SequenceEqual(replay.Cleared) &&
                    game.Origins.SequenceEqual(replay.Origins) && game.Score == replay.Score, "repeatable refill");
                Check(game.Cells.All(i => i >= 0 && i < 6 && i != missing), "daily rotation survives refill");
                Check(game.MovesLeft == 10 - move && game.Score == score + game.LastPoints &&
                    game.Stars == Enumerable.Range(1, 3).Count(n => game.Score >= ShoalGame.Threshold(n)),
                    "move, score and star accounting");
            }
            Check(game.Finished && game.Hint() == -1 && Enumerable.Range(0, 36).All(i =>
                game.Group(i).Length == 0 && !game.Play(i)) && game.MovesLeft == 0, "no play after ten moves");
        }

        private static void CheckJournal(DateTime day, string path)
        {
            var log = new ShoalJournal(day);
            int[] opening = log.Game.Cells;
            log.Undo();
            log.Again();
            Check(log.Saved && log.Daily && !log.CanUndo && !log.Starfish && log.DayBest == 0 &&
                log.FreeBest == 0 && !log.Play(-1) && !File.Exists(path), "no writes before a valid tap");
            Check(log.Play(13) && log.Saved && log.CanUndo, "first daily save");
            string valid = File.ReadAllText(path);
            int[] one = log.Game.Cells;
            Check(log.Play(21) && log.Saved, "second daily save");
            int[] two = log.Game.Cells;
            log.Again();
            Check(log.Game.MovesLeft == 8 && !log.ChangeDay(day.AddHours(23)), "keep unfinished daily round");

            log.Daily = false;
            int[] free = log.Game.Cells;
            Check(log.Game.MovesLeft == 10 && !log.CanUndo && log.Play(log.Game.Hint()), "independent free board");
            int[] freeOne = log.Game.Cells;
            log = new ShoalJournal(day);
            Check(log.Saved && log.Daily && log.Game.Cells.SequenceEqual(two) && log.Game.Score == 120 &&
                log.Game.MovesLeft == 8 && log.CanUndo, "restore daily taps and score");
            log.Undo();
            Check(log.Saved && !log.CanUndo && log.Game.Cells.SequenceEqual(one) &&
                log.Game.MovesLeft == 9 && log.Game.Score == 60, "undo restores the previous daily state");
            log = new ShoalJournal(day);
            Check(!log.CanUndo && log.Play(21) && !log.CanUndo, "undo allowance survives reopening");
            log.Undo();
            Check(log.Game.Cells.SequenceEqual(two) && log.Game.MovesLeft == 8, "identical refill and no second undo");
            log.Daily = false;
            Check(log.Game.Cells.SequenceEqual(freeOne) && log.CanUndo, "restore free taps and separate undo");
            log.Undo();
            Check(log.Saved && log.Game.Cells.SequenceEqual(free) && !log.CanUndo, "free undo restores its own seed");
            log.Daily = true;
            while (log.Game.MovesLeft > 1) Check(log.Play(log.Game.Hint()), "continue daily round");
            Check(log.DayBest == 0 && !log.Starfish && log.Game.Stars > 0, "only completed games earn rewards");
            Check(log.Play(log.Game.Hint()) && log.Saved && log.Game.Finished && !log.CanUndo, "finish daily");
            log.Undo();
            log = new ShoalJournal(day);
            Check(log.Game.Finished && log.DayBest == 660 && log.FreeBest == 0 && log.Starfish,
                "finished board, daily record and starfish persist");
            log.Again();
            Check(log.Game.Cells.SequenceEqual(opening) && log.Play(13) && log.CanUndo, "daily retry resets undo");
            while (!log.Game.Finished)
            {
                int smallest = Enumerable.Range(0, 36).Select(log.Game.Group).Where(g => g.Length > 0)
                    .OrderBy(g => g.Length).First()[0];
                Check(log.Play(smallest), "lower scoring daily retry");
            }
            Check(log.Game.Score < 660 && log.DayBest == 660 && log.Starfish, "retry cannot reduce the record");
            CheckMidnight(log, day);
            CheckUnavailable(day, path, valid);
        }

        private static void CheckMidnight(ShoalJournal log, DateTime day)
        {
            log.Daily = false;
            while (!log.Game.Finished) Check(log.Play(log.Game.Hint()), "complete free play");
            int best = log.Game.Score;
            Check(log.FreeBest == best && log.DayBest == 660, "separate free record");
            log.Again();
            Check(log.Play(log.Game.Hint()) && log.CanUndo && log.Saved, "free retry");
            int[] pending = log.Game.Cells;
            DateTime tomorrow = day.AddDays(1);
            Check(log.ChangeDay(tomorrow) && !log.Daily && log.Game.Cells.SequenceEqual(pending) && log.CanUndo &&
                log.FreeBest == best && log.DayBest == 0 && !log.Starfish, "midnight preserves active free play");
            log = new ShoalJournal(tomorrow);
            Check(log.Game.Cells.SequenceEqual(new ShoalGame(ShoalGame.DailySeed(tomorrow)).Cells) &&
                log.DayBest == 0 && !log.Starfish && !log.CanUndo, "reopen yesterday's file on a new day");
            Check(log.Play(log.Game.Hint()) && log.Saved, "save the new daily challenge");
            log = new ShoalJournal(tomorrow);
            log.Daily = false;
            Check(log.Game.Cells.SequenceEqual(pending) && log.FreeBest == best && log.CanUndo,
                "the daily reset preserves the free board, record and undo on disk");
        }

        private static void CheckUnavailable(DateTime day, string path, string valid)
        {
            var live = new ShoalJournal(day);
            var stale = new ShoalJournal(day);
            string original = File.ReadAllText(path);
            using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                Check(live.Play(13) && !live.Saved, "a lock permits local play");
            Check(File.ReadAllText(path) == original && Directory.GetFiles(Profile.Home).Length == 1,
                "failed replacement preserves the file and removes the temporary copy");
            Check(live.Play(21) && live.Saved && new ShoalJournal(day).Game.MovesLeft == 8, "save after unlock");
            Check(stale.Play(13) && !stale.Saved && new ShoalJournal(day).Game.MovesLeft == 8,
                "a stale session cannot replace newer progress");

            foreach (string bad in new[] { "", "{", "null", "[]", "{}", new string('x', 4097),
                valid.Replace("\"Version\":1", "\"Version\":2"), valid.Replace("[13]", "[36]"),
                valid.Replace("[13]", "[0]"), valid.Replace("[13]", "[\"13\"]"),
                valid.Replace("[13]", "[13,21,7,2,2,2,27,22,21,8,1]"), valid.Replace("[]", "null"),
                valid.Replace("\"DayBest\":0", "\"DayBest\":-1"), valid.Replace("false", "0") })
            {
                File.WriteAllText(path, bad);
                var log = new ShoalJournal(day);
                Check(!log.Saved && log.Game.MovesLeft == 10 && log.Play(13) && !log.Saved &&
                    File.ReadAllText(path) == bad, "preserve malformed saves and play locally");
            }
            byte[] invalid = { 123, 255, 125 };
            File.WriteAllBytes(path, invalid);
            var damaged = new ShoalJournal(day);
            Check(!damaged.Saved && damaged.Play(13) && File.ReadAllBytes(path).SequenceEqual(invalid),
                "preserve invalid UTF-8");
        }
    }
}
