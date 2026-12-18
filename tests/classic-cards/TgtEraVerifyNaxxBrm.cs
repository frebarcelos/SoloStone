using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static TgtEraScenarios;

// Naxxramas and Blackrock Mountain cards as they played on 24 August 2015, in the TGT era match. The synthetic catalog
// makes Classic cards 1/3 placeholders, so every supporting cast here comes from the expansions.
internal static class TgtEraVerifyNaxxBrm
{
    // Card ids whose 2015 assertion is skipped until the engine is fixed.
    private static readonly HashSet<string> KnownBugs = new HashSet<string>(StringComparer.Ordinal);

    internal static void Run()
    {
        Shade(); SpectralKnight(); Webspinner(); KelThuzad(); StalaggFeugen(); WailingSoul(); Weblord();
        Ambusher(); Gargoyle(); DancingSwords(); Resurrect(); Majordomo();
    }

    private static void Check(string id, bool ok, string what)
    {
        if (ok) return;
        if (KnownBugs.Contains(id)) { Console.WriteLine("KNOWN BUG " + id + ": " + what); return; }
        throw new InvalidDataException("Era " + id + ": " + what);
    }

    private static void EndTurn(Game game)
    {
        if (!game.Process(EndTurnTask.Any(game.CurrentPlayer))) throw new InvalidDataException("Could not end the turn.");
    }

    // Stealth; +1/+1 at the start of its owner's turn only.
    private static void Shade()
    {
        var game = Fresh(); var me = game.CurrentPlayer;
        var shade = Summon(me, "FP1_005");
        game.DeathProcessingAndAuraUpdate();
        Check("FP1_005", shade.HasStealth && shade.AttackDamage == 2 && shade.Health == 2, "not a 2/2 with Stealth");
        EndTurn(game);
        Check("FP1_005", shade.AttackDamage == 2 && shade.Health == 2, "grew at the start of the opponent's turn");
        EndTurn(game);
        Check("FP1_005", shade.AttackDamage == 3 && shade.Health == 3 && shade.HasStealth, "did not gain +1/+1 at the start of its turn");
        EndTurn(game); EndTurn(game);
        Check("FP1_005", shade.AttackDamage == 4 && shade.Health == 4, "did not keep growing");
        Console.WriteLine("PASS era Shade of Naxxramas");
    }

    // Can't be targeted by spells or Hero Powers (either side's); can be targeted by a Battlecry and attacked.
    private static void SpectralKnight()
    {
        var game = Fresh(CardClass.MAGE); var me = game.CurrentPlayer; var op = me.Opponent;
        var enemy = Summon(op, "FP1_008");
        var mine = Summon(me, "FP1_008");
        var plain = Summon(op, "GVG_013");
        game.DeathProcessingAndAuraUpdate();
        var darkbomb = Generic.DrawCard(me, Cards.FromId("GVG_015"));
        Check("FP1_008", !darkbomb.IsValidPlayTarget(enemy) && !darkbomb.IsValidPlayTarget(mine) && darkbomb.IsValidPlayTarget(plain),
            "a spell could target it");
        HeroPowerTargets(me, out _, out var targets);
        Check("FP1_008", !targets.Contains(enemy.Id) && !targets.Contains(mine.Id) && targets.Contains(plain.Id), "a Hero Power could target it");
        var corruptor = Generic.DrawCard(me, Cards.FromId("BRM_034"));
        Generic.DrawCard(me, Cards.FromId("BRM_004"));
        int before = enemy.Damage;
        Play(game, corruptor, enemy);
        Check("FP1_008", enemy.Damage == before + 3, "a Battlecry could not target it");
        Console.WriteLine("PASS era Spectral Knight");
    }

    // Deathrattle: a random collectible Beast of any class from the era pool, by its era definition.
    private static void Webspinner()
    {
        bool sawSelf = false; int expectedCount = 0; bool selfInPool = false;
        for (int seed = 0; seed < 40; seed++)
        {
            var game = Fresh(); var me = game.CurrentPlayer;
            var pool = Cards.RandomPool(game).All;
            var beasts = pool.Where(c => c.Type == CardType.MINION && c.IsRace(Race.BEAST)).ToHashSet();
            expectedCount = beasts.Count;
            selfInPool = beasts.Any(c => c.Id == "FP1_011");
            Check("FP1_011", !beasts.Any(c => c.Id == "GVG_048" || c.Id == "GVG_030" || c.Id == "GVG_034" || c.Id == "GVG_076"),
                "the era pool counted a 2015 Mech as a Beast");
            Kill(game, Summon(me, "FP1_011"));
            Check("FP1_011", me.HandZone.Count == 1, "did not add exactly one card");
            var card = me.HandZone[0].Card;
            Check("FP1_011", card.Type == CardType.MINION && card.IsRace(Race.BEAST) && beasts.Contains(card) && card.Collectible
                && ReferenceEquals(card, ClassicMatchCatalog.Resolve(game, card)), "gave a card outside the era Beasts: " + card.Id);
            sawSelf |= card.Id == "FP1_011";
        }
        Console.WriteLine($"INFO Webspinner era Beasts={expectedCount} webspinnerInPool={selfInPool} rolledItself={sawSelf}");
        Console.WriteLine("PASS era Webspinner");
    }

    // At the end of each turn, summon all friendly minions that died this turn; never itself.
    private static void KelThuzad()
    {
        // My turn: a friendly minion dies and comes back fresh at the end of the turn; an enemy one does not.
        var game = Fresh(); var me = game.CurrentPlayer; var op = me.Opponent;
        Summon(me, "FP1_013");
        var chow = Summon(me, "FP1_001");
        var enemy = Summon(op, "GVG_013");
        game.DeathProcessingAndAuraUpdate();
        Kill(game, chow); Kill(game, enemy);
        Check("FP1_013", me.BoardZone.Count == 1 && op.BoardZone.Count == 0, "setup");
        EndTurn(game);
        Check("FP1_013", me.BoardZone.Count == 2 && me.BoardZone.Any(m => m.Card.Id == "FP1_001" && m.Damage == 0 && m != chow)
            && op.BoardZone.Count == 0, "did not resummon the friendly minion at the end of its owner's turn (or took an enemy one)");

        // Opponent's turn: my minion that dies then comes back at the end of that turn.
        var mech = Summon(me, "GVG_013");
        game.DeathProcessingAndAuraUpdate();
        Kill(game, mech);
        EndTurn(game);
        Check("FP1_013", me.BoardZone.Any(m => m.Card.Id == "GVG_013"), "did not resummon at the end of the opponent's turn");

        // A minion that died on an earlier turn stays dead.
        game = Fresh(); me = game.CurrentPlayer;
        var early = Summon(me, "FP1_001");
        game.DeathProcessingAndAuraUpdate();
        Kill(game, early);
        EndTurn(game);
        Summon(me, "FP1_013");
        game.DeathProcessingAndAuraUpdate();
        EndTurn(game);
        Check("FP1_013", me.BoardZone.Count == 1, "resummoned a minion that died on an earlier turn");

        // Killed during the turn: nothing comes back at its end, itself included.
        game = Fresh(); me = game.CurrentPlayer;
        var kt = Summon(me, "FP1_013"); var other = Summon(me, "FP1_001");
        game.DeathProcessingAndAuraUpdate();
        Kill(game, kt); Kill(game, other);
        EndTurn(game);
        Check("FP1_013", me.BoardZone.Count == 0, "a dead Kel'Thuzad still resummoned");

        // Killed at the end of the turn by an earlier trigger (Fel Cannon here; Ragnaros in the 2014 bug): no self-resummon.
        game = Fresh(); me = game.CurrentPlayer;
        Summon(me, "GVG_020");
        kt = Summon(me, "FP1_013");
        game.DeathProcessingAndAuraUpdate();
        kt.Damage = kt.Health - 2;
        EndTurn(game);
        Check("FP1_013", !me.BoardZone.Any(m => m.Card.Id == "FP1_013"), "resummoned itself after dying at the end of the turn");
        Check("FP1_013", me.BoardZone.Count == 1 && me.BoardZone[0].Card.Id == "GVG_020", "end-of-turn setup went wrong");
        // Minions killed by another end-of-turn effect die after the end-of-turn phase and are not revived (in either order).
        foreach (bool cannonFirst in new[] { true, false })
        {
            bool hit = false;
            for (int seed = 0; seed < 30 && !hit; seed++)
            {
                game = Fresh(); me = game.CurrentPlayer;
                if (cannonFirst) Summon(me, "GVG_020");
                Summon(me, "FP1_013");
                if (!cannonFirst) Summon(me, "GVG_020");
                var victim = Summon(me, "FP1_001");
                game.DeathProcessingAndAuraUpdate();
                victim.Damage = victim.Health - 1;
                EndTurn(game);
                if (victim.Zone == me.BoardZone) continue;
                hit = true;
                Check("FP1_013", !me.BoardZone.Any(m => m.Card.Id == "FP1_001"), "revived a minion killed by another end-of-turn effect");
            }
            Check("FP1_013", hit, "Fel Cannon never hit the other minion");
        }

        // Resurrect a Kel'Thuzad that died this turn: at the end of the turn it resummons its previous copy (two in play).
        game = Fresh(CardClass.PRIEST); me = game.CurrentPlayer;
        Kill(game, Summon(me, "FP1_013"));
        Play(game, Generic.DrawCard(me, Cards.FromId("BRM_017")));
        Check("FP1_013", me.BoardZone.Count == 1 && me.BoardZone[0].Card.Id == "FP1_013", "Resurrect did not bring Kel'Thuzad back");
        EndTurn(game);
        Check("FP1_013", me.BoardZone.Count(m => m.Card.Id == "FP1_013") == 2, "a resurrected Kel'Thuzad did not resummon its previous copy");
        Console.WriteLine("PASS era Kel'Thuzad");
    }

    // Thaddius only when the other half also died this game, in either order, either side's copy; never from a hand.
    private static void StalaggFeugen()
    {
        foreach (var (first, second) in new[] { ("FP1_014", "FP1_015"), ("FP1_015", "FP1_014") })
        {
            var game = Fresh(); var me = game.CurrentPlayer;
            Kill(game, Summon(me, first));
            Check(first, me.BoardZone.Count == 0, "summoned Thaddius alone");
            EndTurn(game); EndTurn(game);
            Kill(game, Summon(me, second));
            Check(second, me.BoardZone.Count == 1 && me.BoardZone[0].Card.Id == "FP1_014t"
                && me.BoardZone[0].AttackDamage == 11 && me.BoardZone[0].Health == 11, "did not summon an 11/11 Thaddius second");
        }
        // The opponent's half counts too; Thaddius goes to the one whose Deathrattle fired.
        var g = Fresh(); var p = g.CurrentPlayer;
        Kill(g, Summon(p.Opponent, "FP1_015"));
        Kill(g, Summon(p, "FP1_014"));
        Check("FP1_014", p.BoardZone.Count == 1 && p.BoardZone[0].Card.Id == "FP1_014t" && p.Opponent.BoardZone.Count == 0,
            "did not count the opponent's Feugen");
        // A half that never died (discarded from hand) does not count.
        g = Fresh(); p = g.CurrentPlayer;
        var held = Generic.DrawCard(p, Cards.FromId("FP1_015"));
        p.HandZone.Remove(held); p.GraveyardZone.Add(held);
        Kill(g, Summon(p, "FP1_014"));
        Check("FP1_014", p.BoardZone.Count == 0, "counted a Feugen that never died");
        // Both at once: both Deathrattles see the other dead, two Thaddius.
        g = Fresh(); p = g.CurrentPlayer;
        var s = Summon(p, "FP1_014"); var f = Summon(p, "FP1_015");
        g.DeathProcessingAndAuraUpdate();
        s.Damage = s.Health; f.Damage = f.Health;
        g.DeathProcessingAndAuraUpdate();
        Check("FP1_014", p.BoardZone.Count(m => m.Card.Id == "FP1_014t") == 2, "dying together did not summon two Thaddius");
        Console.WriteLine("PASS era Stalagg");
        Console.WriteLine("PASS era Feugen");
    }

    // Battlecry: Silence your other minions, not itself nor enemies.
    private static void WailingSoul()
    {
        var game = Fresh(); var me = game.CurrentPlayer; var op = me.Opponent;
        var mine = Summon(me, "FP1_005"); var enemy = Summon(op, "FP1_005");
        game.DeathProcessingAndAuraUpdate();
        Play(game, Generic.DrawCard(me, Cards.FromId("FP1_016")));
        var soul = me.BoardZone.Single(m => m.Card.Id == "FP1_016");
        Check("FP1_016", mine.IsSilenced && !mine.HasStealth && !enemy.IsSilenced && enemy.HasStealth && !soul.IsSilenced
            && soul.AttackDamage == 3 && soul.Health == 5, "silenced the wrong minions");
        Console.WriteLine("PASS era Wailing Soul");
    }

    // Minions with Battlecry cost (2) more in both hands while it is in play.
    private static void Weblord()
    {
        var game = Fresh(); var me = game.CurrentPlayer; var op = me.Opponent;
        var mineBc = Generic.DrawCard(me, Cards.FromId("BRM_034"));
        var opBc = Generic.DrawCard(op, Cards.FromId("BRM_034"));
        var plain = Generic.DrawCard(me, Cards.FromId("GVG_013"));
        var spell = Generic.DrawCard(me, Cards.FromId("GVG_015"));
        var inHand = Generic.DrawCard(me, Cards.FromId("FP1_017"));
        game.DeathProcessingAndAuraUpdate();
        Check("FP1_017", mineBc.Cost == 5 && opBc.Cost == 5, "worked from the hand");
        var weblord = Summon(me, "FP1_017");
        game.DeathProcessingAndAuraUpdate();
        Check("FP1_017", mineBc.Cost == 7 && opBc.Cost == 7 && plain.Cost == 1 && spell.Cost == 2,
            $"wrong costs: mine {mineBc.Cost}, theirs {opBc.Cost}, plain {plain.Cost}, spell {spell.Cost}");
        Kill(game, weblord);
        Check("FP1_017", mineBc.Cost == 5 && opBc.Cost == 5, "the extra cost stayed after it died");
        Console.WriteLine("PASS era Nerub'ar Weblord");
    }

    // Deathrattle: return a random friendly minion to your hand (never an enemy one).
    private static void Ambusher()
    {
        var seen = new HashSet<string>();
        for (int seed = 0; seed < 30; seed++)
        {
            var game = Fresh(); var me = game.CurrentPlayer; var op = me.Opponent;
            var amb = Summon(me, "FP1_026"); Summon(me, "GVG_013"); Summon(me, "FP1_001"); Summon(op, "AT_089");
            game.DeathProcessingAndAuraUpdate();
            Kill(game, amb);
            Check("FP1_026", me.BoardZone.Count == 1 && op.BoardZone.Count == 1 && me.HandZone.Count == 1 && op.HandZone.Count == 0
                && (me.HandZone[0].Card.Id == "GVG_013" || me.HandZone[0].Card.Id == "FP1_001"), "returned the wrong minion");
            seen.Add(me.HandZone[0].Card.Id);
        }
        Check("FP1_026", seen.Count == 2, "always returned the same minion");
        var g = Fresh(); var p = g.CurrentPlayer;
        Summon(p.Opponent, "AT_089");
        var a = Summon(p, "FP1_026");
        g.DeathProcessingAndAuraUpdate();
        Kill(g, a);
        Check("FP1_026", p.Opponent.BoardZone.Count == 1 && p.HandZone.Count == 0 && p.Opponent.HandZone.Count == 0,
            "returned something with no other friendly minion");
        Console.WriteLine("PASS era Anub'ar Ambusher");
    }

    // At the start of your turn, restore to full Health.
    private static void Gargoyle()
    {
        var game = Fresh(); var me = game.CurrentPlayer;
        var gargoyle = Summon(me, "FP1_027");
        game.DeathProcessingAndAuraUpdate();
        gargoyle.Damage = 3;
        EndTurn(game);
        Check("FP1_027", gargoyle.Damage == 3, "healed at the start of the opponent's turn");
        EndTurn(game);
        Check("FP1_027", gargoyle.Damage == 0 && gargoyle.Health == 4, "did not restore to full at the start of its turn");
        Console.WriteLine("PASS era Stoneskin Gargoyle");
    }

    // Deathrattle: your opponent draws a card.
    private static void DancingSwords()
    {
        var game = Fresh(); var me = game.CurrentPlayer; var op = me.Opponent;
        int opDeck = op.DeckZone.Count, myDeck = me.DeckZone.Count;
        Kill(game, Summon(me, "FP1_029"));
        Check("FP1_029", op.HandZone.Count == 1 && op.DeckZone.Count == opDeck - 1 && me.HandZone.Count == 0 && me.DeckZone.Count == myDeck,
            "the wrong player drew");
        Console.WriteLine("PASS era Dancing Swords");
    }

    // Summon a random friendly minion that died this game; unplayable before one has died.
    private static void Resurrect()
    {
        var g = Fresh(CardClass.PRIEST); var p = g.CurrentPlayer;
        var spell = Generic.DrawCard(p, Cards.FromId("BRM_017"));
        Kill(g, Summon(p.Opponent, "GVG_013"));
        Check("BRM_017", spell.Cost == 2 && !p.Options().OfType<PlayCardTask>().Any(o => o.Source == spell),
            "was playable with no friendly minion dead");
        var seen = new HashSet<string>();
        for (int seed = 0; seed < 30; seed++)
        {
            var game = Fresh(CardClass.PRIEST); var me = game.CurrentPlayer; var op = me.Opponent;
            var chow = Summon(me, "FP1_001"); var mech = Summon(me, "GVG_013"); var foe = Summon(op, "AT_089");
            game.DeathProcessingAndAuraUpdate();
            Kill(game, chow); Kill(game, mech); Kill(game, foe);
            EndTurn(game); EndTurn(game);
            Play(game, Generic.DrawCard(me, Cards.FromId("BRM_017")));
            Check("BRM_017", me.BoardZone.Count == 1 && op.BoardZone.Count == 0, "did not summon exactly one friendly minion");
            var back = me.BoardZone[0];
            Check("BRM_017", (back.Card.Id == "FP1_001" || back.Card.Id == "GVG_013") && back.Damage == 0 && back != chow && back != mech,
                "summoned the wrong minion: " + back.Card.Id);
            seen.Add(back.Card.Id);
        }
        Check("BRM_017", seen.Count == 2, "always summoned the same minion");
        Console.WriteLine("PASS era Resurrect");
    }

    // Deathrattle: replace your hero with Ragnaros (8 Health; DIE, INSECT!: 8 damage to a random enemy).
    private static void Majordomo()
    {
        var game = Fresh(CardClass.WARRIOR); var me = game.CurrentPlayer; var op = me.Opponent;
        me.Hero.Damage = 10;
        Kill(game, Summon(me, "BRM_027"));
        Check("BRM_027", me.Hero.Card.Id == "BRM_027h" && me.Hero.Health == 8 && me.Hero.BaseHealth == 8,
            $"hero is {me.Hero.Card.Id} with {me.Hero.Health}/{me.Hero.BaseHealth}");
        Check("BRM_027", me.Hero.HeroPower.Card.Id == "BRM_027p" && me.Hero.HeroPower.Cost == 2, "wrong Hero Power " + me.Hero.HeroPower.Card.Id);
        Check("BRM_027", me.BoardZone.Count == 0 && !game.Player1.Hero.ToBeDestroyed && !game.Player2.Hero.ToBeDestroyed, "the game state broke");
        int health = op.Hero.Health;
        UsePower(game, null);
        Check("BRM_027", op.Hero.Health == health - 8, "DIE, INSECT! did not deal 8 to the only enemy");
        var enemy = Summon(op, "FP1_008");
        game.DeathProcessingAndAuraUpdate();
        health = op.Hero.Health;
        UsePower(game, null);
        Check("BRM_027", op.Hero.Health == health - 8 || enemy.Damage == 8 || enemy.Zone != op.BoardZone,
            "DIE, INSECT! did not hit a random enemy");
        // The replaced hero survives the turn cycle.
        EndTurn(game); EndTurn(game);
        Check("BRM_027", me.Hero.Card.Id == "BRM_027h" && me.Hero.HeroPower.Card.Id == "BRM_027p", "Ragnaros did not last");
        Console.WriteLine("PASS era Majordomo Executus");
    }
}
