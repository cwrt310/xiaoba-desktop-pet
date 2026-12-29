# A puzzle for a break, an aquarium for work

[English guide](../README.md#play-with-xiaoba) · [中文玩法](../README.zh-CN.md) · [星湖夜钓的设计参考](lake-notes.md)

Fishing has a long quiet stretch between casting and reeling. In v1.7, the **Play** tab offers three ways to spend a few minutes with Xiaoba. Choose a move on the puzzle board, wait for a bite at the lake or keep an aquarium beside your work. Switching activities stays in one window.

## What informed the design

| Reference | What we took from it | How it works in Xiaoba |
| --- | --- | --- |
| [Fish Collector on Steam](https://store.steampowered.com/app/2386340/) | An aquarium can coexist with short puzzle games. | A ten-move game rewards planning. Clearing a connected school of five removes that species across the board. |
| [Spirit City on Steam](https://store.steampowered.com/app/2113850/) and [DesktopPet on GitHub](https://github.com/saagpatel/DesktopPEt) | A real focus session can produce a visible change in a companion’s world. | The same timer runs in Companion and Aquarium. One completed focus session lights up a pearl shell for the day. |
| [Desktop Purrfect on Steam](https://store.steampowered.com/app/3870120/) | Sometimes people only want quiet company. | Fish need no upkeep. Feeding is optional. Leaving the aquarium alone never harms your collection. |

## Decisions you can test

**Planning.** Try clearing a pair below two groups of the same species. As the board settles, the two groups can join. A school of five or more triggers a sweep. Xiaoba’s hint highlights the largest current group and makes no prediction about later turns. One undo lets you try another move before the round ends.

**Fair retries.** All players start the daily puzzle with the same arrangement on the same local date. The board uses a deterministic seed and a list of up to ten successful taps. Free play has a separate board. The two modes keep separate best scores and undo allowances. There is no online ranking.

**Small rewards.** Finish with 300 points for a starfish, or finish a focus session for a pearl shell. Both ornaments reset at local midnight. Only fishing adds permanent species to the tank. Your record lengths and catch counts stay in the original fishing journal.

**Privacy.** The new activities work locally. They use the existing focus counters and fishing journal. A separate `shoal.json` stores puzzle progress. Playing or feeding fish does not generate notifications.

[Board and scoring](../desktop/ShoalGame.cs) · [Save and replay](../desktop/ShoalJournal.cs) · [Automated checks](../tests/ShoalChecks.cs)
