using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// The Classic era through The Grand Tournament: legality, scoped variants, pools, snapshots and the rewritten cards.
internal static class TgtEraScenarios
{
    private static readonly string[] NeutralPairs =
        "FP1_001 FP1_002 FP1_007 FP1_024 FP1_028 GVG_006 GVG_013 GVG_082 GVG_096 BRM_033 BRM_034 AT_089 AT_100 AT_119 GVG_044".Split(' ');

    internal static void Run(IReadOnlyList<Card> launchDeck)
    {
        Legality();
        var config = Config();
        var game = new Game(config);
        game.StartGame();
        Pools(game, config, launchDeck);
        Scripted();
        Console.WriteLine("PASS TGT era legality, variants, pools, snapshots and rewritten cards");
    }

    private static GameConfig Config(ClassicEra era = ClassicEra.GrandTournament)
    {
        var deck = NeutralPairs.SelectMany(id => Enumerable.Repeat(Cards.FromId(id), 2)).ToList();
        return new GameConfig { FormatType = FormatType.FT_CLASSIC, ClassicEra = era,
            Player1Deck = deck.ToList(), Player2Deck = deck.ToList(), SkipMulligan = true, Shuffle = false };
    }

    private static void Legality()
    {
        var anubarak = Cards.FromId("AT_036");
        if (!Cards.IsFormatLegal(anubarak, FormatType.FT_CLASSIC, ClassicEra.GrandTournament)
            || Cards.IsFormatLegal(anubarak, FormatType.FT_CLASSIC, ClassicEra.Launch)
            || Cards.IsFormatLegal(anubarak, FormatType.FT_CLASSIC)
            || Cards.IsFormatLegal(Cards.FromId("GVG_087"), FormatType.FT_CLASSIC, ClassicEra.GrandTournament)
            || Cards.IsFormatLegal(Cards.FromId("AT_036t"), FormatType.FT_CLASSIC, ClassicEra.GrandTournament)
            || Cards.IsFormatLegal(Cards.FromId("LOE_011"), FormatType.FT_CLASSIC, ClassicEra.GrandTournament)
            || Cards.IsFormatLegal(Cards.FromId("CS2_120"), FormatType.FT_CLASSIC, ClassicEra.GrandTournament)
            || !Cards.IsFormatLegal(Cards.FromId("VAN_CS2_120"), FormatType.FT_CLASSIC, ClassicEra.GrandTournament))
            throw new InvalidDataException("TGT era legality admits the wrong cards.");
        var ids = NeutralPairs.SelectMany(id => new[] { id, id }).ToArray();
        DeckbuildingRules.Validate(ids, null, FormatType.FT_CLASSIC, ClassicEra.GrandTournament);
        Throws(() => DeckbuildingRules.Validate(ids, null, FormatType.FT_CLASSIC), "a Launch Classic deck took expansion cards");
        Throws(() => DeckbuildingRules.Validate(ids, null, FormatType.FT_WILD, ClassicEra.GrandTournament), "a Wild deck took an era");
        var mixed = ids.Take(28).Concat(new[] { "GVG_087", "GVG_087" }).ToArray();
        Throws(() => DeckbuildingRules.Validate(mixed, null, FormatType.FT_CLASSIC, ClassicEra.GrandTournament), "the era took an excluded card");
        Throws(() => new Game(new GameConfig { FormatType = FormatType.FT_WILD, ClassicEra = ClassicEra.GrandTournament }),
            "a Wild match took a Classic era");
        Throws(() => new Game(Config(ClassicEra.Launch)), "a Launch Classic match took expansion cards");
    }

    private static void Pools(Game game, GameConfig config, IReadOnlyList<Card> launchDeck)
    {
        var global = Cards.FromId("AT_036");
        var wild = new Game(new GameConfig { FormatType = FormatType.FT_WILD });
        if (game.ClassicEra != ClassicEra.GrandTournament || game.OfflinePools.PolicyVersion != "classic-tgt-v1")
            throw new InvalidDataException("The TGT era match did not pin its own pool policy.");
        var variant = ClassicMatchCatalog.Resolve(game, global);
        if (ReferenceEquals(variant, global) || variant.Cost != 9 || global.Cost == 9
            || !ReferenceEquals(ClassicMatchCatalog.Resolve(wild, global), global))
            throw new InvalidDataException("The era variant leaked into Wild or kept the current cost.");
        foreach (var (id, cost, atk, health) in new[] { ("BRM_028", 6, 5, 5), ("GVG_109", 4, 4, -1), ("FP1_025", 2, -1, -1), ("AT_079", 6, 6, 6) })
        {
            var era = ClassicMatchCatalog.Resolve(game, Cards.FromId(id));
            if (era.Cost != cost || atk >= 0 && era.ATK != atk || health >= 0 && era.Health != health)
                throw new InvalidDataException("Wrong era stats for " + id);
        }
        if (ClassicMatchCatalog.Resolve(game, Cards.FromId("FP1_012")).IsRace(Race.UNDEAD)
            || !ClassicMatchCatalog.Resolve(game, Cards.FromId("GVG_048")).IsRace(Race.MECHANICAL)
            || ClassicMatchCatalog.Resolve(game, Cards.FromId("GVG_048")).IsRace(Race.BEAST))
            throw new InvalidDataException("Era minion types were not restored.");
        var pool = Cards.RandomPool(game).All;
        if (!pool.Contains(variant) || pool.Contains(global) || pool.Any(c => c.Id == "GVG_087" || c.Set == CardSet.LOE)
            || !pool.Any(c => c.Id.StartsWith("VAN_", StringComparison.Ordinal)))
            throw new InvalidDataException("The era random pool has the wrong members.");
        var bucket = Cards.RandomPool(game).All.Where(c => c.Cost == 9).ToArray();
        if (!bucket.Contains(variant))
            throw new InvalidDataException("The era random pool bucketed Anub'arak by its current cost.");
        if (game.Player1.DeckZone.Any(p => !ReferenceEquals(p.Card, ClassicMatchCatalog.Resolve(game, p.Card))))
            throw new InvalidDataException("A deck entity was not created from its era definition.");
        var restored = Game.LoadSnapshot(game.SaveSnapshot(), config);
        if (restored.ClassicEra != ClassicEra.GrandTournament || restored.OfflinePools.Hash != game.OfflinePools.Hash
            || !restored.Player1.DeckZone.Select(p => p.Card.Cost).SequenceEqual(game.Player1.DeckZone.Select(p => p.Card.Cost))
            || restored.Player1.DeckZone.Any(p => !ReferenceEquals(p.Card, ClassicMatchCatalog.Resolve(restored, p.Card))))
            throw new InvalidDataException("The era match did not survive a snapshot.");
        var clone = game.Clone();
        if (clone.ClassicEra != ClassicEra.GrandTournament || !Cards.RandomPool(clone).All.Contains(variant))
            throw new InvalidDataException("The era match did not survive a clone.");
        var launch = new Game(new GameConfig { FormatType = FormatType.FT_CLASSIC, SkipMulligan = true,
            Player1Deck = launchDeck.ToList(), Player2Deck = launchDeck.ToList() });
        launch.StartGame();
        if (launch.ClassicEra != ClassicEra.Launch || launch.OfflinePools.PolicyVersion != "classic-v2"
            || !ReferenceEquals(ClassicMatchCatalog.Resolve(launch, global), global))
            throw new InvalidDataException("A Launch Classic match took the TGT era.");
    }

    private static Game Fresh()
    {
        var game = new Game(Config());
        game.StartGame();
        foreach (var p in new[] { game.Player1, game.Player2 }) {
            p.BaseMana = 10; p.UsedMana = 0;
            foreach (var card in p.HandZone.ToArray()) p.HandZone.Remove(card);
        }
        return game;
    }

    private static Minion Summon(Controller owner, string id) =>
        (Minion)Entity.FromCard(owner, Cards.FromId(id), zone: owner.BoardZone);

    private static void Kill(Game game, Minion minion)
    {
        minion.Damage = minion.Health;
        game.DeathProcessingAndAuraUpdate();
    }

    private static void Play(Game game, IPlayable card, ICharacter target = null)
    {
        game.CurrentPlayer.UsedMana = 0;
        if (!game.Process(PlayCardTask.Any(game.CurrentPlayer, card, target)))
            throw new InvalidDataException("Could not play " + card.Card.Id);
    }

    private static void Scripted()
    {
        // Anub'arak returns to its owner's hand and leaves a plain 4/4 Nerubian.
        var game = Fresh();
        var me = game.CurrentPlayer;
        var anub = Summon(me, "AT_036");
        Kill(game, anub);
        if (me.HandZone.Count != 1 || me.HandZone[0].Card.Id != "AT_036" || me.HandZone[0].Card.Cost != 9
            || me.BoardZone.Count != 1 || me.BoardZone[0].Card.Id != "AT_036t" || me.BoardZone[0].HasDeathrattle
            || me.BoardZone[0].AttackDamage != 4 || me.BoardZone[0].Health != 4)
            throw new InvalidDataException("Era Anub'arak did not return to hand with a plain 4/4 Nerubian.");
        Console.WriteLine("PASS era Anub'arak");

        // Dreadsteed summons its copy at once.
        game = Fresh(); me = game.CurrentPlayer;
        Kill(game, Summon(me, "AT_019"));
        if (me.BoardZone.Count != 1 || me.BoardZone[0].Card.Id != "AT_019")
            throw new InvalidDataException("Era Dreadsteed did not resummon itself at once.");
        Console.WriteLine("PASS era Dreadsteed");

        // Knight of the Wild counts only Beasts summoned while it is in hand.
        game = Fresh(); me = game.CurrentPlayer;
        Play(game, Generic.DrawCard(me, Cards.FromId("CS2_120")));
        var knight = Generic.DrawCard(me, Cards.FromId("AT_041"));
        if (knight.Cost != 7) throw new InvalidDataException("Era Knight of the Wild counted a Beast summoned before it was drawn.");
        Play(game, Generic.DrawCard(me, Cards.FromId("CS2_120")));
        if (knight.Cost != 6) throw new InvalidDataException("Era Knight of the Wild did not get cheaper for a Beast.");
        Play(game, Generic.DrawCard(me, Cards.FromId("CS2_182")));
        if (knight.Cost != 6) throw new InvalidDataException("Era Knight of the Wild got cheaper for a non-Beast.");
        Console.WriteLine("PASS era Knight of the Wild");

        // Undertaker gains only Attack.
        game = Fresh(); me = game.CurrentPlayer;
        var undertaker = Summon(me, "FP1_028");
        Play(game, Generic.DrawCard(me, Cards.FromId("FP1_001")));
        if (undertaker.AttackDamage != 2 || undertaker.Health != 2)
            throw new InvalidDataException("Era Undertaker did not gain only +1 Attack.");
        Console.WriteLine("PASS era Undertaker");

        // Malorne shuffles itself into its owner's deck.
        game = Fresh(); me = game.CurrentPlayer;
        int deck = me.DeckZone.Count;
        Kill(game, Summon(me, "GVG_035"));
        if (me.DeckZone.Count != deck + 1 || !me.DeckZone.Any(p => p.Card.Id == "GVG_035") || me.BoardZone.Count != 0)
            throw new InvalidDataException("Era Malorne did not shuffle itself into the deck.");
        Console.WriteLine("PASS era Malorne");

        // Iron Juggernaut has a Battlecry only.
        game = Fresh(); me = game.CurrentPlayer;
        int opDeck = me.Opponent.DeckZone.Count;
        Play(game, Generic.DrawCard(me, Cards.FromId("GVG_056")));
        var juggernaut = me.BoardZone.Single();
        if (me.Opponent.DeckZone.Count != opDeck + 1 || juggernaut.HasDeathrattle)
            throw new InvalidDataException("Era Iron Juggernaut did not shuffle one Mine without a Deathrattle.");
        Kill(game, juggernaut);
        if (me.Opponent.DeckZone.Count != opDeck + 1) throw new InvalidDataException("Era Iron Juggernaut shuffled a Mine on death.");
        Console.WriteLine("PASS era Iron Juggernaut");

        // Blackwing Corruptor deals 3 damage while a Dragon is held.
        game = Fresh(); me = game.CurrentPlayer;
        Generic.DrawCard(me, Cards.FromId("EX1_563"));
        int health = me.Opponent.Hero.Health;
        Play(game, Generic.DrawCard(me, Cards.FromId("BRM_034")), me.Opponent.Hero);
        if (me.Opponent.Hero.Health != health - 3) throw new InvalidDataException("Era Blackwing Corruptor did not deal 3 damage.");
        Console.WriteLine("PASS era Blackwing Corruptor");

        // Elemental Destruction overloads five.
        game = Fresh(); me = game.CurrentPlayer;
        Play(game, Generic.DrawCard(me, Cards.FromId("AT_051")));
        if (me.OverloadOwed != 5) throw new InvalidDataException("Era Elemental Destruction did not overload 5.");
        Console.WriteLine("PASS era Elemental Destruction");

        // Reincarnate targets a Legendary minion and costs 2.
        game = Fresh(); me = game.CurrentPlayer;
        var legend = Summon(me.Opponent, "EX1_116");
        var reincarnate = Generic.DrawCard(me, Cards.FromId("FP1_025"));
        if (reincarnate.Cost != 2 || !reincarnate.IsValidPlayTarget(legend))
            throw new InvalidDataException("Era Reincarnate cannot target a Legendary minion.");
        Play(game, reincarnate, legend);
        if (me.Opponent.BoardZone.Count != 1 || me.Opponent.BoardZone[0].Card.Id != "EX1_116")
            throw new InvalidDataException("Era Reincarnate did not return the Legendary minion.");
        Console.WriteLine("PASS era Reincarnate");

        // Shadowboxer reacts to a hero being healed.
        game = Fresh(); me = game.CurrentPlayer;
        Summon(me, "GVG_072");
        me.Hero.Damage = 5;
        health = me.Opponent.Hero.Health;
        Play(game, Generic.DrawCard(me, Cards.FromId("CS2_007")), me.Hero);
        if (me.Opponent.Hero.Health != health - 1) throw new InvalidDataException("Era Shadowboxer ignored a healed hero.");
        Console.WriteLine("PASS era Shadowboxer");

        // Tuskarr Totemic summons a Totem the era plays, by its era definition.
        for (int seed = 0; seed < 20; seed++) {
            game = Fresh(); me = game.CurrentPlayer;
            Play(game, Generic.DrawCard(me, Cards.FromId("AT_046")));
            var totem = me.BoardZone.Single(m => m.Card.Id != "AT_046");
            if (!totem.Card.IsRace(Race.TOTEM) || !ReferenceEquals(totem.Card, ClassicMatchCatalog.Resolve(game, totem.Card)))
                throw new InvalidDataException("Era Tuskarr Totemic summoned a non-Totem: " + totem.Card.Id);
        }
        Console.WriteLine("PASS era Tuskarr Totemic");
    }

    private static void Throws(Action action, string what)
    {
        try { action(); }
        catch (InvalidOperationException) { return; }
        catch (ArgumentException) { return; }
        throw new InvalidDataException("Accepted: " + what);
    }
}
