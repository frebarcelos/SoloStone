# Legend #1 and Ascension

Reaching Legend #1 on a ladder unlocks **Ascend** for that ladder. Ascending sends it back to Bronze 10, one ascension
level up, where its opponents play stronger. It is always the player's choice: a player may stay at Legend, and having
held #1 once keeps the choice open for that climb, also after a month ends ([SEASONS.md](SEASONS.md)). Gold, packs, cards, rank rewards and match history stay, and rank
rewards are still paid once per save.

Each ladder (Standard, Wild, Classic, the Classic era through The Grand Tournament) has its own level. Casual and Arena
never change. The page is Options > SoloStone Options > Ascension. The level is also written after the rank name, for
example `Gold 5 (A2)`.

## How Legend #1 is reached

The Legend number is 1 plus the Legend NPCs rated above the player.

- **Shown rating.** On Easy, Medium and any ascended ladder, the NPC is weaker or stronger than the rank it is shown at.
  In Legend the match is scored with the rating the NPC is shown at, beside the player. Scored with its real rating, far
  below the Legend field, the player's own rating stopped just above it and #1 was out of reach.
- **Arriving below the field.** Stars climb faster than the hidden rating, so a player can reach Legend rated below every
  Legend NPC. A win from there takes the rating to the Legend line (1600) plus an ordinary win, so the number moves at
  once instead of staying last for about ten net wins. Losses keep the ordinary step.
- **Pace.** A settled Legend match moves the rating by a step of `LadderRules.LegendK` (16), times the pace's Legend
  factor. A player who wins a bit over half of their games needs about 45 net wins on Easy and Medium and about 60 on
  Hard at the Normie pace. Measure it with `dotnet run --project tests/ladder-rules -c Release -- --legend-report`.

## How much harder a level is

One level moves the save's NPC difficulty up by 5 stars (20 rating points). Easy is 60 stars below the full ladder and
Medium 30, so Medium plays like Hard at level 6. Past Hard, opponents come from above the player's place, make fewer
mistakes, search deeper (never deeper than the strongest NPC tier) and bring strong decks earlier. Opponents stop getting
stronger at level 10; the level itself keeps counting.

The numbers are `AscensionStars` and `MaxAscension` in `plugin/NpcDifficultyIds.cs`; the scale is
`NpcDifficultyLevel.Ascended` in `plugin/Npc/World/NpcDifficulty.cs`.

## In the save

Save V25 adds the list of ascensions, a mark on a ladder that has held Legend #1, and the Legend step on each receipt.
A match on an ascended ladder records its difficulty with the level, for example `medium@3`. Loading a V24 save makes a
`.v24.bak` copy first; earlier matches keep the rules they were played under. Version 0.8.3 and older cannot open a V25
save.
