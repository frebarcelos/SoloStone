using HsSim;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using static Core2026Proof;

// Sylvanas's Deathrattle names the minion it takes. Without that TARGET the client aimed the trigger's missile at every
// entity the block changed: a live match showed the steal fly to Ragnaros, which only slid one slot, and then to the
// Sludge Belcher that was really taken.
internal static class SylvanasHistoryProof
{
    private static void Check(bool condition, string message) => Core2026Proof.Check(condition, message);

    [GroupProof("sylvanas-steal-target")]
    internal static void StealTarget()
    {
        for (int seed = 1; seed <= 6; seed++)
        {
            var game = new Game(new GameConfig {
                RandomSeed = seed, StartPlayer = 1, Shuffle = false, SkipMulligan = true,
                Player1HeroClass = CardClass.WARRIOR, Player2HeroClass = CardClass.PALADIN,
                History = true, Logging = false,
                Player1Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 30).ToList(),
                Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 30).ToList(),
                FormatType = FormatType.FT_WILD
            });
            game.StartGame();
            var sylvanas = Summon(game.Player2, "EX1_016");
            var enemies = new[] { Summon(game.Player1, "CS2_182"), Summon(game.Player1, "CS2_120") };
            int start = game.PowerHistory.Full.Count;
            Kill(game, sylvanas);
            var stolen = enemies.Single(minion => minion.Controller == game.Player2);

            var block = new List<IPowerHistoryEntry>();
            int depth = 0;
            foreach (var entry in game.PowerHistory.Full.Skip(start))
            {
                if (depth == 0 && !(entry is PowerHistoryBlockStart open && open.BlockType == BlockType.TRIGGER && open.Source == sylvanas.Id))
                    continue;
                block.Add(entry);
                if (entry is PowerHistoryBlockStart) depth++;
                if (entry is PowerHistoryBlockEnd && --depth == 0) break;
            }
            var targets = block.OfType<PowerHistoryMetaData>().Where(meta => meta.Type == MetaDataType.TARGET).ToArray();
            Check(targets.Length == 1 && targets[0].Info.SequenceEqual(new[] { stolen.Id }),
                "seed " + seed + ": Sylvanas's Deathrattle names only the stolen minion");
            Check(block.IndexOf(targets[0]) < block.FindIndex(entry => entry is PowerHistoryTagChange),
                "seed " + seed + ": the TARGET precedes the steal's tag changes");
        }
    }
}
