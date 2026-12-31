using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// The Year of the Kraken Standard (5 April 2017 without the October 2016 changes): legality, pools, snapshots, the values
// of 2017 and the rewritten cards. Sources: hearthstone.wiki.gg patch notes and each card's "Patch changes". The Classic
// printings, which take no 2016 nerf, need the real Classic catalog: ClassicScenarios "kraken-*" (classic-cards-client).
internal static class KrakenEraScenarios
{
    private static readonly string[] NeutralPairs =
        "OG_326 OG_327 OG_141 OG_142 OG_153 OG_247 OG_248 OG_323 CFM_653 CFM_655 CFM_854 CFM_665 KAR_029 KAR_011 BRM_033".Split(' ');

    internal static void Run()
    {
        Legality();
        Pools();
        Stats();
        Races();
        Scripted();
        Discover();
        Console.WriteLine("PASS Kraken era legality, variants, pools, snapshots and rewritten cards");
    }

    private static GameConfig Config(ClassicEra era = ClassicEra.Kraken)
    {
        var deck = NeutralPairs.SelectMany(id => Enumerable.Repeat(Cards.FromId(id), 2)).ToList();
        return new GameConfig { FormatType = FormatType.FT_CLASSIC, ClassicEra = era,
            Player1Deck = deck.ToList(), Player2Deck = deck.ToList(), SkipMulligan = true, Shuffle = false,
            Player1HeroClass = CardClass.MAGE, Player2HeroClass = CardClass.MAGE };
    }

    private static Game Fresh(int seed = 42)
    {
        var config = Config();
        config.RandomSeed = seed;
        var game = new Game(config);
        game.StartGame();
        foreach (var p in new[] { game.Player1, game.Player2 }) {
            p.BaseMana = 10; p.UsedMana = 0;
            foreach (var card in p.HandZone.ToArray()) p.HandZone.Remove(card);
        }
        return game;
    }

    private static Card Era(Game game, string id) => ClassicMatchCatalog.Resolve(game, Cards.FromId(id));

    private static void Check(bool ok, string message) { if (!ok) throw new InvalidDataException(message); }

    private static void Throws(Action action, string message)
    {
        try { action(); }
        catch (Exception error) when (error is InvalidOperationException || error is ArgumentException) { return; }
        throw new InvalidDataException(message);
    }

    private static void Legality()
    {
        bool Legal(string id) => Cards.IsFormatLegal(Cards.FromId(id), FormatType.FT_CLASSIC, ClassicEra.Kraken);
        foreach (string id in "OG_280 KAR_114 CFM_637 BRM_002 AT_036 LOE_011 VAN_CS2_120".Split(' '))
            Check(Legal(id), "The Kraken era refused " + id);
        foreach (string id in "LOE_118 FP1_001 GVG_087 UNG_015 CS2_120 OG_279 AT_036t".Split(' '))
            Check(!Legal(id), "The Kraken era admitted " + id);
        Check(!Cards.IsFormatLegal(Cards.FromId("OG_280"), FormatType.FT_CLASSIC, ClassicEra.GrandTournament)
            && Cards.IsFormatLegal(Cards.FromId("FP1_001"), FormatType.FT_CLASSIC, ClassicEra.GrandTournament),
            "The Kraken era changed the League of Explorers era's cards.");
        // Every collectible card of the six sets but Cursed Blade.
        var sets = new[] { CardSet.BRM, CardSet.TGT, CardSet.LOE, CardSet.OG, CardSet.KARA, CardSet.GANGS };
        var cards = Cards.All.Where(c => sets.Contains(c.Set) && c.Collectible && c.Type != CardType.HERO).ToArray();
        var missing = cards.Where(c => !Cards.IsFormatLegal(c, FormatType.FT_CLASSIC, ClassicEra.Kraken)).Select(c => c.Id).ToArray();
        Check(cards.Length == 519 && missing.SequenceEqual(new[] { "LOE_118" }),
            $"The Kraken era plays {cards.Length - missing.Length} of {cards.Length} cards; missing: {string.Join(" ", missing)}");
        var ids = NeutralPairs.SelectMany(id => new[] { id, id }).ToArray();
        DeckbuildingRules.Validate(ids, null, FormatType.FT_CLASSIC, ClassicEra.Kraken);
        Throws(() => DeckbuildingRules.Validate(ids, null, FormatType.FT_CLASSIC, ClassicEra.GrandTournament),
            "the League of Explorers era took Whispers of the Old Gods cards");
        var naxx = ids.Take(28).Concat(new[] { "FP1_001", "FP1_001" }).ToArray();
        Throws(() => DeckbuildingRules.Validate(naxx, null, FormatType.FT_CLASSIC, ClassicEra.Kraken), "the Kraken era took Naxxramas");
        Throws(() => new Game(new GameConfig { FormatType = FormatType.FT_STANDARD, ClassicEra = ClassicEra.Kraken }),
            "a Standard match took a Classic era");
    }

    private static void Pools()
    {
        var config = Config();
        var game = new Game(config);
        game.StartGame();
        Check(game.ClassicEra == ClassicEra.Kraken && game.OfflinePools.PolicyVersion == "kraken-v1",
            "The Kraken match did not pin its own pool policy.");
        var global = Cards.FromId("OG_282");
        var variant = Era(game, "OG_282");
        var wild = new Game(new GameConfig { FormatType = FormatType.FT_WILD });
        Check(!ReferenceEquals(variant, global) && variant.Cost == 9 && global.Cost != 9
            && ReferenceEquals(ClassicMatchCatalog.Resolve(wild, global), global), "The Kraken variant leaked or kept today's cost.");
        var tgt = new Game(Config(ClassicEra.GrandTournament).Also(c => {
            var deck = "FP1_001 FP1_002 FP1_007 FP1_024 FP1_028 GVG_006 GVG_013 GVG_082 GVG_096 BRM_033 BRM_034 AT_089 AT_100 AT_119 GVG_044"
                .Split(' ').SelectMany(id => Enumerable.Repeat(Cards.FromId(id), 2)).ToList();
            c.Player1Deck = deck.ToList(); c.Player2Deck = deck.ToList(); }));
        tgt.StartGame();
        Check(ClassicMatchCatalog.Resolve(tgt, Cards.FromId("LOE_009t")).Races.Count == 0 && Era(game, "LOE_009t").IsRace(Race.BEAST),
            "The Scarab is a Beast in 2017 only.");
        Check(ClassicMatchCatalog.Resolve(tgt, Cards.FromId("AT_036")).Cost == 9 && Era(game, "AT_036").Cost == 9,
            "The Kraken era lost the League of Explorers era's Anub'arak.");
        var pool = Cards.RandomPool(game).All;
        Check(pool.Contains(variant) && !pool.Contains(global), "The Kraken pool holds today's Blade of C'Thun.");
        foreach (var set in new[] { CardSet.BRM, CardSet.TGT, CardSet.LOE, CardSet.OG, CardSet.KARA, CardSet.GANGS })
            Check(pool.Any(c => c.Set == set), "The Kraken pool misses " + set);
        Check(!pool.Any(c => c.Set == CardSet.NAXX || c.Set == CardSet.GVG || c.Set == CardSet.UNGORO || c.Set == CardSet.EXPERT1),
            "The Kraken pool holds cards of another time.");
        Check(pool.Any(c => c.Id.StartsWith("VAN_", StringComparison.Ordinal)), "The Kraken pool misses the Classic printings.");
        Check(Cards.RandomPool(game).All.Where(c => c.Cost == 9).Contains(variant), "The Kraken pool bucketed by today's cost.");
        Check(game.Player1.DeckZone.All(p => ReferenceEquals(p.Card, ClassicMatchCatalog.Resolve(game, p.Card))),
            "A deck entity was not created from its era definition.");
        var restored = Game.LoadSnapshot(game.SaveSnapshot(), config);
        Check(restored.ClassicEra == ClassicEra.Kraken && restored.OfflinePools.Hash == game.OfflinePools.Hash
            && restored.Player1.DeckZone.Select(p => p.Card.Health).SequenceEqual(game.Player1.DeckZone.Select(p => p.Card.Health))
            && restored.Player1.DeckZone.All(p => ReferenceEquals(p.Card, ClassicMatchCatalog.Resolve(restored, p.Card))),
            "The Kraken match did not survive a snapshot.");
        var clone = game.Clone();
        Check(clone.ClassicEra == ClassicEra.Kraken && Cards.RandomPool(clone).All.Contains(variant), "The Kraken match did not survive a clone.");
        Check(game.OfflinePools.Hash != tgt.OfflinePools.Hash, "The two eras share a pool manifest.");
    }

    // Cost, attack and health on 5 April 2017 (hearthstone.wiki.gg, each card's Patch changes); -1 is not checked.
    private static void Stats()
    {
        var game = Fresh();
        foreach (var (id, cost, atk, health) in new[] {
            ("CFM_325", 1, 1, 1), ("KAR_063", 2, 1, -1),
            ("OG_044", 4, 3, 5), ("OG_044a", 5, 4, 6), ("OG_131", 7, 4, 6), ("OG_162", 3, 2, 1), ("OG_202", 4, 3, 3), ("OG_282", 9, 4, 4),
            ("OG_295", 5, 4, 4), ("OG_301", 7, 6, 6), ("OG_310", 3, 3, 3), ("OG_313", 3, 2, 2), ("OG_116", 3, -1, -1),
            ("KAR_009", 1, 1, 1), ("KAR_021", 4, 3, 4), ("KAR_057", 6, 4, 4), ("KAR_062", 2, 1, 3), ("KAR_065", 6, 5, 5),
            ("KAR_076", 7, -1, -1), ("KAR_077", 4, -1, -1), ("KAR_089", 1, 1, 3), ("KAR_091", 5, -1, -1), ("KAR_114", 4, 3, 4),
            ("KAR_205", 3, 3, 3),
            ("CFM_061", 4, 3, 6), ("CFM_312", 7, 5, 5), ("CFM_334", 1, -1, -1), ("CFM_336", 3, 3, 3), ("CFM_343", 6, 3, 6),
            ("CFM_344", 5, 2, 4), ("CFM_631", 4, 2, -1), ("CFM_639", 5, 4, 4), ("CFM_662", 6, -1, -1), ("CFM_665", 4, 6, 3),
            ("CFM_691", 2, 1, 1), ("CFM_750", 9, 7, 9), ("CFM_754", 4, 4, 3), ("CFM_756", 5, 2, 7), ("CFM_760", 6, 5, 5),
            ("CFM_637", 1, 1, 1), ("CFM_020", 5, 5, 5), ("OG_211", 8, -1, -1), ("OG_134", 10, 7, 5) })
        {
            var card = Era(game, id);
            Check(card.Cost == cost && (atk < 0 || card.ATK == atk) && (health < 0 || card.Health == health),
                $"{id}: era stats {card.Cost}/{card.ATK}/{card.Health}, expected {cost}/{atk}/{health}");
        }
    }

    private static void Races()
    {
        var game = Fresh();
        foreach (string id in "OG_120 OG_138 OG_149 OG_209 OG_221 OG_229 OG_248 OG_335 KAR_036 CFM_063 CFM_120 CFM_308 CFM_341 CFM_606 CFM_610 CFM_636 CFM_688 CFM_715 CFM_760 CFM_808 CFM_809 CFM_810".Split(' '))
            Check(Era(game, id).Races.Count == 0, id + ": a minion type that came after 2017.");
        foreach (string id in new[] { "CFM_637", "CFM_651" })
            Check(Era(game, id).Races.SequenceEqual(new[] { Race.PIRATE }), id + ": a Pirate only in 2017.");
        Check(Era(game, "AT_123").Races.SequenceEqual(new[] { Race.DRAGON }) && !Era(game, "LOE_038").IsRace(Race.NAGA),
            "The Kraken era lost the League of Explorers era's minion types.");
    }

    private static IPlayable Play(Game game, string id, ICharacter target = null, int choose = 0)
    {
        var me = game.CurrentPlayer;
        me.UsedMana = 0;
        var card = Generic.DrawCard(me, Cards.FromId(id));
        Check(game.Process(PlayCardTask.Any(me, card, target, chooseOne: choose)), "Could not play " + id);
        return card;
    }

    private static Minion Summon(Controller owner, string id) =>
        (Minion)Entity.FromCard(owner, Cards.FromId(id), zone: owner.BoardZone);

    private static void Scripted()
    {
        // Spreading Madness deals 9 (13 since 2023).
        var game = Fresh(); var me = game.CurrentPlayer;
        Play(game, "OG_116");
        Check(me.Hero.Damage + me.Opponent.Hero.Damage == 9, "Era Spreading Madness did not deal 9 damage.");

        // Firelands Portal deals 5 and summons a 5-Cost minion.
        for (int seed = 0; seed < 8; seed++) {
            game = Fresh(seed); me = game.CurrentPlayer;
            var horror = Summon(me.Opponent, "OG_142");
            Play(game, "KAR_076", horror);
            var summoned = me.BoardZone.Single();
            Check(horror.Damage == 5 && summoned.Card.Cost == 5 && ReferenceEquals(summoned.Card, ClassicMatchCatalog.Resolve(game, summoned.Card)),
                "Era Firelands Portal: damage " + horror.Damage + ", summoned " + summoned.Card.Id + " cost " + summoned.Card.Cost);
        }

        // Jade Shuriken deals 2.
        game = Fresh(); me = game.CurrentPlayer;
        Play(game, "CFM_690", me.Opponent.Hero);
        Check(me.Opponent.Hero.Damage == 2, "Era Jade Shuriken did not deal 2 damage.");

        // Raza the Chained makes the Hero Power cost (0).
        game = Fresh(); me = game.CurrentPlayer;
        foreach (var card in me.DeckZone.ToArray()) me.DeckZone.Remove(card);
        Play(game, "CFM_020");
        Check(me.Hero.HeroPower.Cost == 0, "Era Raza the Chained left the Hero Power at " + me.Hero.HeroPower.Cost);

        // Patches the Pirate has Charge.
        game = Fresh(); me = game.CurrentPlayer;
        var patches = (Minion)Play(game, "CFM_637");
        Check(patches.HasCharge && patches.CanAttack, "Era Patches the Pirate has no Charge.");

        // Addled Grizzly gives +1/+1 to any minion summoned after it.
        game = Fresh(); me = game.CurrentPlayer;
        Summon(me, "OG_313");
        var tentacle = (Minion)Play(game, "OG_327");
        Check(tentacle.AttackDamage == 3 && tentacle.Health == 5, "Era Addled Grizzly did not buff a non-Beast.");

        // Steward of Darkshire shields its controller's 1-Health minions only (a Mirror Entity copy shielded the opponent's).
        foreach (bool mine in new[] { true, false }) {
            game = Fresh(); me = game.CurrentPlayer;
            Summon(mine ? me : me.Opponent, "OG_310");
            var squire = (Minion)Play(game, "CFM_637");
            Check(squire.Health == 1 && squire.HasDivineShield == mine, "Era Steward of Darkshire: shield " + squire.HasDivineShield + ", own side " + mine);
        }
    }

    // Discover offers only cards of the era, as the era plays them.
    private static void Discover()
    {
        for (int seed = 0; seed < 10; seed++) {
            var game = Fresh(seed); var me = game.CurrentPlayer;
            Play(game, "OG_072");
            var choice = me.Choice;
            Check(choice != null && choice.Choices.Count == 3, "Era Journey Below offered no choice.");
            foreach (int id in choice.Choices) {
                var card = game.IdEntityDic[id].Card;
                bool legal = Cards.IsFormatLegal(Cards.FromId(card.Id), FormatType.FT_CLASSIC, ClassicEra.Kraken);
                Check(legal && ReferenceEquals(card, ClassicMatchCatalog.Resolve(game, card)),
                    "Era Journey Below offered " + card.Id);
            }
        }
    }

    private static T Also<T>(this T value, Action<T> change) { change(value); return value; }
}
