using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// The Classic era through The League of Explorers: legality, scoped variants, pools, snapshots and the rewritten cards.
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
        TgtEraVerifyNaxxBrm.Run();
        TgtEraVerifyGvg.Run();
        TgtEraVerifyTgt1.Run();
        TgtEraVerifyTgt2.Run();
        TgtEraVerifyLoe.Run();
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
            || !Cards.IsFormatLegal(Cards.FromId("GVG_087"), FormatType.FT_CLASSIC, ClassicEra.GrandTournament)
            || Cards.IsFormatLegal(Cards.FromId("AT_036t"), FormatType.FT_CLASSIC, ClassicEra.GrandTournament)
            || !Cards.IsFormatLegal(Cards.FromId("LOE_011"), FormatType.FT_CLASSIC, ClassicEra.GrandTournament)
            || Cards.IsFormatLegal(Cards.FromId("OG_280"), FormatType.FT_CLASSIC, ClassicEra.GrandTournament)
            || Cards.IsFormatLegal(Cards.FromId("CS2_120"), FormatType.FT_CLASSIC, ClassicEra.GrandTournament)
            || !Cards.IsFormatLegal(Cards.FromId("VAN_CS2_120"), FormatType.FT_CLASSIC, ClassicEra.GrandTournament))
            throw new InvalidDataException("TGT era legality admits the wrong cards.");
        var ids = NeutralPairs.SelectMany(id => new[] { id, id }).ToArray();
        DeckbuildingRules.Validate(ids, null, FormatType.FT_CLASSIC, ClassicEra.GrandTournament);
        Throws(() => DeckbuildingRules.Validate(ids, null, FormatType.FT_CLASSIC), "a Launch Classic deck took expansion cards");
        Throws(() => DeckbuildingRules.Validate(ids, null, FormatType.FT_WILD, ClassicEra.GrandTournament), "a Wild deck took an era");
        var mixed = ids.Take(28).Concat(new[] { "OG_280", "OG_280" }).ToArray();
        Throws(() => DeckbuildingRules.Validate(mixed, null, FormatType.FT_CLASSIC, ClassicEra.GrandTournament), "the era took a card from a later set");
        Throws(() => new Game(new GameConfig { FormatType = FormatType.FT_WILD, ClassicEra = ClassicEra.GrandTournament }),
            "a Wild match took a Classic era");
        Throws(() => new Game(Config(ClassicEra.Launch)), "a Launch Classic match took expansion cards");
    }

    private static void Pools(Game game, GameConfig config, IReadOnlyList<Card> launchDeck)
    {
        var global = Cards.FromId("AT_036");
        var wild = new Game(new GameConfig { FormatType = FormatType.FT_WILD });
        if (game.ClassicEra != ClassicEra.GrandTournament || game.OfflinePools.PolicyVersion != "classic-tgt-v2")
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
        if (!pool.Contains(variant) || pool.Contains(global) || !pool.Any(c => c.Id == "GVG_087") || !pool.Any(c => c.Set == CardSet.LOE) || pool.Any(c => c.Set == CardSet.OG)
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

    internal static Game Fresh(CardClass? both = null)
    {
        var config = Config();
        if (both.HasValue) { config.Player1HeroClass = both.Value; config.Player2HeroClass = both.Value; }
        var game = new Game(config);
        game.StartGame();
        foreach (var p in new[] { game.Player1, game.Player2 }) {
            p.BaseMana = 10; p.UsedMana = 0;
            foreach (var card in p.HandZone.ToArray()) p.HandZone.Remove(card);
        }
        return game;
    }

    internal static Minion Summon(Controller owner, string id) =>
        (Minion)Entity.FromCard(owner, Cards.FromId(id), zone: owner.BoardZone);

    internal static void Kill(Game game, Minion minion)
    {
        minion.Damage = minion.Health;
        game.DeathProcessingAndAuraUpdate();
    }

    internal static void Play(Game game, IPlayable card, ICharacter target = null)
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

        SniperAndJusticar();

        // Dark Bargain needs two enemy minions.
        game = Fresh(); me = game.CurrentPlayer;
        var bargain = Generic.DrawCard(me, Cards.FromId("AT_025"));
        Summon(me.Opponent, "AT_119");
        if (bargain.IsPlayable) throw new InvalidDataException("Era Dark Bargain was playable with one enemy minion.");
        Summon(me.Opponent, "AT_119");
        if (!bargain.IsPlayable) throw new InvalidDataException("Era Dark Bargain was not playable with two enemy minions.");
        Console.WriteLine("PASS era Dark Bargain");
    }

    // Steady Shot hits the enemy hero; with an unsilenced Steamwheedle Sniper it takes a target (any minion or the enemy
    // hero). Justicar Trueheart upgrades the era's Hero Power to Ballista Shot, which the Sniper retargets too.
    private static void SniperAndJusticar()
    {
        var game = Fresh(CardClass.HUNTER); var me = game.CurrentPlayer; var op = me.Opponent;
        var enemy = Summon(op, "CS2_182");
        var mine = Summon(me, "CS2_120");
        HeroPowerTargets(me, out bool untargeted, out var targets);
        if (!untargeted || targets.Count != 0) throw new InvalidDataException("Steady Shot took a target without the Sniper.");
        int health = op.Hero.Health;
        UsePower(game, null);
        if (op.Hero.Health != health - 2) throw new InvalidDataException("Era Steady Shot did not hit the enemy hero for 2.");

        var sniper = Summon(me, "GVG_087");
        HeroPowerTargets(me, out untargeted, out targets);
        if (untargeted || !targets.Contains(enemy.Id) || !targets.Contains(mine.Id) || !targets.Contains(sniper.Id)
            || !targets.Contains(op.Hero.Id) || targets.Contains(me.Hero.Id))
            throw new InvalidDataException("With the Sniper, Steady Shot did not target any minion or the enemy hero only.");
        health = op.Hero.Health;
        UsePower(game, enemy);
        if (enemy.Damage != 2 || op.Hero.Health != health) throw new InvalidDataException("Sniper Steady Shot did not hit the chosen minion.");

        sniper.Silence();
        HeroPowerTargets(me, out untargeted, out targets);
        if (!untargeted || targets.Count != 0) throw new InvalidDataException("A silenced Sniper still let Steady Shot take a target.");
        Console.WriteLine("PASS era Steamwheedle Sniper");

        game = Fresh(CardClass.HUNTER); me = game.CurrentPlayer; op = me.Opponent;
        var before = me.Hero.HeroPower.Card;
        Play(game, Generic.DrawCard(me, Cards.FromId("AT_132")));
        var upgraded = me.Hero.HeroPower.Card;
        if (ReferenceEquals(upgraded, before) || upgraded.Id != "AT_132_HUNTER" && upgraded.Id != "VAN_HERO_05bp2")
            throw new InvalidDataException("Era Justicar Trueheart did not upgrade the Hunter Hero Power: " + upgraded.Id);
        health = op.Hero.Health;
        UsePower(game, null);
        if (op.Hero.Health != health - 3) throw new InvalidDataException("Era Ballista Shot did not hit the enemy hero for 3.");
        Summon(me, "GVG_087");
        var target = Summon(op, "CS2_182");
        UsePower(game, target);
        if (target.Damage != 3) throw new InvalidDataException("Sniper Ballista Shot did not hit the chosen minion for 3.");
        Console.WriteLine("PASS era Justicar Trueheart upgrade and Ballista Shot");
    }

    internal static void HeroPowerTargets(Controller me, out bool untargeted, out List<int> targets)
    {
        me.UsedMana = 0; me.Hero.HeroPower.IsExhausted = false;
        var options = me.Options().OfType<HeroPowerTask>().ToList();
        untargeted = options.Any(o => o.Target == null);
        targets = options.Where(o => o.Target != null).Select(o => o.Target.Id).ToList();
    }

    internal static void UsePower(Game game, ICharacter target)
    {
        var me = game.CurrentPlayer;
        me.UsedMana = 0; me.Hero.HeroPower.IsExhausted = false;
        if (!game.Process(HeroPowerTask.Any(me, target))) throw new InvalidDataException("Could not use the Hero Power on " + target);
    }

    private static void Throws(Action action, string what)
    {
        try { action(); }
        catch (InvalidOperationException) { return; }
        catch (ArgumentException) { return; }
        throw new InvalidDataException("Accepted: " + what);
    }
}
