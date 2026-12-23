using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using static TgtEraScenarios;

// The League of Explorers: each card as it played on 12 November 2015 in the
// Classic era (sources: hearthstone.wiki.gg card histories, patch notes 4.0.0.10833). Warsong Commander's October 2015
// nerf needs the real Classic printing: ClassicScenarios "warsong-era-nerf" (classic-cards-client).
internal static class TgtEraVerifyLoe
{
    internal static void Run()
    {
        // Every League of Explorers card but Cursed Blade (TgtEraRules.Excluded, with its reason).
        var loe = Cards.All.Where(c => c.Set == CardSet.LOE && c.Collectible && c.Type != CardType.HERO).ToArray();
        var missing = loe.Where(c => !Cards.IsFormatLegal(c, FormatType.FT_CLASSIC, SabberStoneCore.Config.ClassicEra.GrandTournament)).Select(c => c.Id).ToArray();
        if (loe.Length != 45 || !missing.SequenceEqual(new[] { "LOE_118" }))
            throw new InvalidDataException($"The era plays {loe.Length - missing.Length} of {loe.Length} League of Explorers cards; missing: {string.Join(" ", missing)}");
        var game = Fresh();
        Stats(game, "LOE_003", 5, 6, 3);   // Ethereal Conjurer
        Stats(game, "LOE_012", 4, 5, 4);   // Tomb Pillager
        Stats(game, "LOE_017", 4, 3, 4);   // Keeper of Uldaman
        Stats(game, "LOE_023", 2, 2, 2);   // Dark Peddler
        Stats(game, "LOE_038", 5, 5, 5);   // Naga Sea Witch
        Stats(game, "LOE_039", 4, 3, 4);   // Gorillabot A-3
        Stats(game, "LOE_105", 2, -1, -1); // Explorer's Hat
        Races(game);
        SirFinley();
        Discover();
        DarkPeddler();
        if (ClassicMatchCatalog.Resolve(game, Cards.FromId("LOE_006")).Text.Contains("less"))
            throw new InvalidDataException("LOE_006: Museum Curator kept the 2023 discount in its era text.");
    }

    private static void Stats(Game game, string id, int cost, int atk, int health)
    {
        var card = ClassicMatchCatalog.Resolve(game, Cards.FromId(id));
        if (card.Cost != cost || atk >= 0 && card.ATK != atk || health >= 0 && card.Health != health)
            throw new InvalidDataException($"{id}: era stats {card.Cost}/{card.ATK}/{card.Health}, expected {cost}/{atk}/{health}");
    }

    private static void Races(Game game)
    {
        Card Era(string id) => ClassicMatchCatalog.Resolve(game, Cards.FromId(id));
        if (!Era("LOE_039").IsRace(Race.MECHANICAL) || Era("LOE_039").IsRace(Race.BEAST))
            throw new InvalidDataException("LOE_039: Gorillabot A-3 is a Mech only in 2015.");
        foreach (string id in new[] { "LOE_009t", "LOE_019", "LOE_073" })
            if (Era(id).IsRace(Race.BEAST)) throw new InvalidDataException(id + ": no Beast in November 2015.");
        foreach (string id in new[] { "LOE_012", "LOE_023", "LOE_110", "LOE_019", "LOE_073" })
            if (Era(id).IsRace(Race.UNDEAD)) throw new InvalidDataException(id + ": Undead came in 2022.");
        foreach (string id in new[] { "LOE_016", "LOE_053" })
            if (Era(id).IsRace(Race.ELEMENTAL)) throw new InvalidDataException(id + ": Elemental came in 2017.");
        if (Era("LOE_038").IsRace(Race.NAGA)) throw new InvalidDataException("LOE_038: Naga came in 2022.");
    }

    // 2015: the nine basic Hero Powers, never Demon Claws or Ghoul Charge.
    private static void SirFinley()
    {
        for (int seed = 0; seed < 12; seed++)
        {
            var game = Fresh(CardClass.MAGE);
            var me = game.CurrentPlayer;
            for (int i = 0; i < seed; i++) game.Random.Next(9);
            Play(game, Entity.FromCard(me, Cards.FromId("LOE_076"), zone: me.HandZone));
            var offered = me.Choice?.Choices.Select(id => game.IdEntityDic[id].Card).ToArray();
            if (offered == null || offered.Length != 3 || offered.Any(c => c.Class == CardClass.DEMONHUNTER
                || c.Class == CardClass.DEATHKNIGHT || c.Class == CardClass.MAGE))
                throw new InvalidDataException("LOE_076: Sir Finley offered " + string.Join(",", offered?.Select(c => c.Id) ?? new string[0]));
        }
    }

    // Discover offers cards from the era pool, as the era defines them.
    private static void Discover()
    {
        for (int seed = 0; seed < 8; seed++)
        {
            var game = Fresh(CardClass.WARLOCK);
            var me = game.CurrentPlayer;
            for (int i = 0; i < seed; i++) game.Random.Next(9);
            Play(game, Entity.FromCard(me, Cards.FromId("LOE_029"), zone: me.HandZone));   // Jeweled Scarab: a 3-Cost card
            var offered = me.Choice?.Choices.Select(id => game.IdEntityDic[id].Card).ToArray();
            if (offered == null || offered.Length != 3)
                throw new InvalidDataException("LOE_029: Jeweled Scarab offered no three cards.");
            foreach (var card in offered)
                if (card.Cost != 3 || !Cards.RandomPool(game).All.Contains(card) || !ReferenceEquals(card, ClassicMatchCatalog.Resolve(game, card))
                    || card.Set > CardSet.LOE && card.Set != CardSet.VANILLA)
                    throw new InvalidDataException("LOE_029: offered " + card.Id + " from outside the era pool.");
        }
    }

    // Dark Peddler discovers a 1-Cost card from the era pool.
    private static void DarkPeddler()
    {
        var game = Fresh(CardClass.WARLOCK);
        var me = game.CurrentPlayer;
        Play(game, Entity.FromCard(me, Cards.FromId("LOE_023"), zone: me.HandZone));
        var offered = me.Choice?.Choices.Select(id => game.IdEntityDic[id].Card).ToArray();
        if (offered == null || offered.Length != 3 || offered.Any(c => c.Cost != 1 || !Cards.RandomPool(game).All.Contains(c)))
            throw new InvalidDataException("LOE_023: Dark Peddler offered " + string.Join(",", offered?.Select(c => c.Id + "/" + c.Cost) ?? new string[0]));
    }
}
