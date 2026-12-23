using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// The Grand Tournament, part 1: each card checked against how it played on 24 August 2015 in the Classic-through-TGT era.
internal static class TgtEraVerifyTgt1
{
    // Cards whose 2015 behaviour the engine does not yet match: the failing assertion is skipped and reported.
    private static readonly HashSet<string> KnownBugs = new HashSet<string>(StringComparer.Ordinal) {
    };

    private const int RandomGames = 20;

    internal static void Run()
    {
        FlameLance();
        DalaranAspirant();
        Spellslinger();
        HolyChampion();
        SpawnOfShadows();
        PowerWordGlory();
        Convert();
        ConfessorPaletress();
        TinyKnightOfEvil();
        Demonfuse();
        ShadoPanRider();
        Burgle();
        PoisonedBlade();
        SavageCombatant();
        HealingWave();
        ThunderBluffValiant();
    }

    private static void Check(string id, bool ok, string what)
    {
        if (ok) return;
        if (KnownBugs.Contains(id)) { Console.WriteLine("KNOWN BUG " + id + ": " + what); return; }
        throw new InvalidDataException("Era " + id + ": " + what);
    }

    // An era game with chosen classes per seat (TgtEraScenarios.Fresh gives both seats one class).
    private static Game Fresh(CardClass p1, CardClass p2)
    {
        var deck = "FP1_001 FP1_002 FP1_007 FP1_024 FP1_028 GVG_006 GVG_013 GVG_082 GVG_096 BRM_033 BRM_034 AT_089 AT_100 AT_119 GVG_044"
            .Split(' ').SelectMany(id => Enumerable.Repeat(Cards.FromId(id), 2)).ToList();
        var game = new Game(new GameConfig { FormatType = FormatType.FT_CLASSIC, ClassicEra = ClassicEra.GrandTournament,
            Player1HeroClass = p1, Player2HeroClass = p2,
            Player1Deck = deck.ToList(), Player2Deck = deck.ToList(), SkipMulligan = true, Shuffle = false });
        game.StartGame();
        foreach (var p in new[] { game.Player1, game.Player2 }) {
            p.BaseMana = 10; p.UsedMana = 0;
            foreach (var card in p.HandZone.ToArray()) p.HandZone.Remove(card);
        }
        return game;
    }

    private static bool InEraPool(Game game, Card card) =>
        Cards.RandomPool(game).All.Contains(card)
        && (card.Id.StartsWith("VAN_", StringComparison.Ordinal)
            || card.Set == CardSet.NAXX || card.Set == CardSet.GVG || card.Set == CardSet.BRM || card.Set == CardSet.TGT || card.Set == CardSet.LOE);

    private static Minion Ready(Minion m) { m.IsExhausted = false; m.NumAttacksThisTurn = 0; return m; }

    private static void Flush(Game game) => game.DeathProcessingAndAuraUpdate();

    // Flame Lance: 5 mana, 8 damage to a minion only (spell damage adds).
    private static void FlameLance()
    {
        var game = TgtEraScenarios.Fresh(CardClass.MAGE); var me = game.CurrentPlayer; var op = me.Opponent;
        var lance = Generic.DrawCard(me, Cards.FromId("AT_001"));
        var big = TgtEraScenarios.Summon(op, "AT_020"); // Fearsome Doomguard 6/8
        Flush(game);
        Check("AT_001", lance.Cost == 5, "cost is not 5");
        Check("AT_001", !lance.IsValidPlayTarget(op.Hero) && !lance.IsValidPlayTarget(me.Hero), "could target a hero");
        Check("AT_001", lance.IsValidPlayTarget(big), "could not target a minion");
        TgtEraScenarios.Play(game, Generic.DrawCard(me, Cards.FromId("AT_024")), big); // 9/11
        TgtEraScenarios.Play(game, lance, big);
        Check("AT_001", big.Damage == 8 && big.Zone == op.BoardZone, "did not deal exactly 8 damage (" + big.Damage + ")");
        var small = TgtEraScenarios.Summon(op, "AT_020");
        TgtEraScenarios.Play(game, Generic.DrawCard(me, Cards.FromId("AT_001")), small);
        Check("AT_001", small.Zone != op.BoardZone, "8 damage did not kill an 8-Health minion");
        Console.WriteLine("PASS era Flame Lance");
    }

    // Dalaran Aspirant: 4 mana 3/5, Inspire: gain Spell Damage +1 (stacking).
    private static void DalaranAspirant()
    {
        var game = TgtEraScenarios.Fresh(CardClass.PALADIN); var me = game.CurrentPlayer; var op = me.Opponent;
        var aspirant = TgtEraScenarios.Summon(me, "AT_006");
        Flush(game);
        Check("AT_006", aspirant.Card.Cost == 4 && aspirant.AttackDamage == 3 && aspirant.Health == 5, "not a 4-mana 3/5");
        Check("AT_006", me.CurrentSpellPower == 0, "had Spell Damage before any Inspire");
        TgtEraScenarios.UsePower(game, null);
        Check("AT_006", me.CurrentSpellPower == 1, "first Inspire did not give Spell Damage +1");
        TgtEraScenarios.UsePower(game, null);
        Check("AT_006", me.CurrentSpellPower == 2, "second Inspire did not stack to Spell Damage +2");
        Check("AT_006", aspirant.AttackDamage == 3 && aspirant.Health == 5, "Inspire changed its stats");
        var target = TgtEraScenarios.Summon(op, "AT_020");
        TgtEraScenarios.Play(game, Generic.DrawCard(me, Cards.FromId("AT_024")), target); // 9/11
        TgtEraScenarios.Play(game, Generic.DrawCard(me, Cards.FromId("AT_001")), target);
        Check("AT_006", target.Damage == 10, "Flame Lance did not deal 8+2 (" + target.Damage + ")");
        Console.WriteLine("PASS era Dalaran Aspirant");
    }

    // Spellslinger: 3 mana 3/4, Battlecry: add a random spell to each player's hand.
    private static void Spellslinger()
    {
        for (int i = 0; i < RandomGames; i++) {
            var game = TgtEraScenarios.Fresh(); var me = game.CurrentPlayer; var op = me.Opponent;
            var slinger = Generic.DrawCard(me, Cards.FromId("AT_007"));
            Check("AT_007", slinger.Cost == 3 && slinger.Card.ATK == 3 && slinger.Card.Health == 4, "not a 3-mana 3/4");
            TgtEraScenarios.Play(game, slinger);
            Check("AT_007", me.HandZone.Count == 1 && op.HandZone.Count == 1, "did not give one card to each player");
            foreach (var (p, owner) in new[] { (me.HandZone[0], me), (op.HandZone[0], op) })
                Check("AT_007", p.Card.Type == CardType.SPELL && p.Controller == owner && InEraPool(game, p.Card),
                    "generated a non-era or non-spell card: " + p.Card.Id);
        }
        Console.WriteLine("PASS era Spellslinger");
    }

    // Holy Champion: 4 mana 3/5, whenever a character is healed, gain +2 Attack (a full-Health target is not healed).
    private static void HolyChampion()
    {
        var game = TgtEraScenarios.Fresh(CardClass.PRIEST); var me = game.CurrentPlayer; var op = me.Opponent;
        var champion = TgtEraScenarios.Summon(me, "AT_011");
        Flush(game);
        Check("AT_011", champion.Card.Cost == 4 && champion.AttackDamage == 3 && champion.Health == 5, "not a 4-mana 3/5");
        me.Hero.Damage = 5;
        TgtEraScenarios.UsePower(game, me.Hero);
        Check("AT_011", champion.AttackDamage == 5, "healing its own hero did not give +2 Attack");
        op.Hero.Damage = 5;
        TgtEraScenarios.UsePower(game, op.Hero);
        Check("AT_011", champion.AttackDamage == 7, "healing the enemy hero did not give +2 Attack");
        var enemy = TgtEraScenarios.Summon(op, "AT_020");
        Flush(game);
        enemy.Damage = 3;
        TgtEraScenarios.UsePower(game, enemy);
        Check("AT_011", champion.AttackDamage == 9, "healing an enemy minion did not give +2 Attack");
        TgtEraScenarios.UsePower(game, enemy); // 1 damage left
        TgtEraScenarios.UsePower(game, enemy); // undamaged: no heal
        Check("AT_011", champion.AttackDamage == 11, "healing a full-Health minion counted (" + champion.AttackDamage + ")");
        Console.WriteLine("PASS era Holy Champion");
    }

    // Spawn of Shadows: 4 mana 5/4, Inspire: deal 4 damage to each hero.
    private static void SpawnOfShadows()
    {
        var game = TgtEraScenarios.Fresh(CardClass.PALADIN); var me = game.CurrentPlayer; var op = me.Opponent;
        var spawn = TgtEraScenarios.Summon(me, "AT_012");
        Flush(game);
        Check("AT_012", spawn.Card.Cost == 4 && spawn.AttackDamage == 5 && spawn.Health == 4, "not a 4-mana 5/4");
        TgtEraScenarios.UsePower(game, null);
        Check("AT_012", me.Hero.Damage == 4 && op.Hero.Damage == 4, "did not deal 4 to each hero");
        Check("AT_012", me.BoardZone.All(m => m.Damage == 0) && op.BoardZone.All(m => m.Damage == 0), "damaged a minion");
        Console.WriteLine("PASS era Spawn of Shadows");
    }

    // Power Word: Glory: 1 mana, choose a minion; whenever it attacks, restore 4 Health to the caster's hero.
    private static void PowerWordGlory()
    {
        var game = TgtEraScenarios.Fresh(CardClass.PRIEST); var me = game.CurrentPlayer; var op = me.Opponent;
        var glory = Generic.DrawCard(me, Cards.FromId("AT_013"));
        Check("AT_013", glory.Cost == 1, "cost is not 1");
        Check("AT_013", !glory.IsValidPlayTarget(me.Hero), "could target a hero");
        var mine = TgtEraScenarios.Summon(me, "AT_089"); // Boneguard Lieutenant 3/2
        var theirs = TgtEraScenarios.Summon(op, "AT_089");
        Flush(game);
        TgtEraScenarios.Play(game, glory, mine);
        TgtEraScenarios.Play(game, Generic.DrawCard(me, Cards.FromId("AT_013")), theirs);
        me.Hero.Damage = 10;
        Ready(mine);
        if (!game.Process(MinionAttackTask.Any(me, mine, op.Hero))) throw new InvalidDataException("Glory minion could not attack.");
        Check("AT_013", me.Hero.Damage == 6, "friendly attack did not restore 4 to the caster's hero (" + me.Hero.Damage + ")");
        Check("AT_013", op.Hero.Damage == 3, "the attack did not land");
        int opDamage = op.Hero.Damage;
        game.Process(EndTurnTask.Any(me));
        Ready(theirs);
        if (!game.Process(MinionAttackTask.Any(op, theirs, me.Hero))) throw new InvalidDataException("Enemy Glory minion could not attack.");
        // 6 damage + 3 from the attack - 4 restored to the caster (me), none to the attacker's hero.
        Check("AT_013", me.Hero.Damage == 5 && op.Hero.Damage == opDamage,
            "an enemy minion's attack did not restore 4 to the caster's hero (" + me.Hero.Damage + "/" + op.Hero.Damage + ")");
        Console.WriteLine("PASS era Power Word: Glory");
    }

    // Convert: 2 mana, put a copy of an enemy minion (a fresh card) into your hand; enemy minions only.
    private static void Convert()
    {
        var game = TgtEraScenarios.Fresh(CardClass.PRIEST); var me = game.CurrentPlayer; var op = me.Opponent;
        var convert = Generic.DrawCard(me, Cards.FromId("AT_015"));
        Check("AT_015", convert.Cost == 2, "cost is not 2");
        var mine = TgtEraScenarios.Summon(me, "AT_089");
        var enemy = TgtEraScenarios.Summon(op, "AT_020");
        Flush(game);
        enemy.Damage = 3;
        Check("AT_015", !convert.IsValidPlayTarget(mine) && !convert.IsValidPlayTarget(op.Hero), "could target a friendly minion or a hero");
        TgtEraScenarios.Play(game, convert, enemy);
        Check("AT_015", me.HandZone.Count == 1 && me.HandZone[0].Card.Id == "AT_020" && me.HandZone[0].Controller == me
            && me.HandZone[0] is Minion copy && copy.Damage == 0 && copy.Cost == 7, "did not put a fresh copy in its caster's hand");
        Check("AT_015", op.BoardZone.Contains(enemy), "removed the original");
        Console.WriteLine("PASS era Convert");
    }

    // Confessor Paletress: 7 mana 5/4 Legendary, Inspire: summon a random Legendary minion.
    private static void ConfessorPaletress()
    {
        for (int i = 0; i < RandomGames; i++) {
            var game = TgtEraScenarios.Fresh(CardClass.WARRIOR); var me = game.CurrentPlayer;
            var paletress = TgtEraScenarios.Summon(me, "AT_018");
            Flush(game);
            Check("AT_018", paletress.Card.Cost == 7 && paletress.AttackDamage == 5 && paletress.Health == 4
                && paletress.Card.Rarity == Rarity.LEGENDARY, "not a 7-mana 5/4 Legendary");
            TgtEraScenarios.UsePower(game, null);
            var summoned = me.BoardZone.Where(m => m != paletress).ToList();
            Check("AT_018", summoned.Count == 1, "did not summon exactly one minion");
            var card = summoned[0].Card;
            Check("AT_018", card.Type == CardType.MINION && card.Rarity == Rarity.LEGENDARY && InEraPool(game, card),
                "summoned a non-era or non-Legendary minion: " + card.Id);
        }
        Console.WriteLine("PASS era Confessor Paletress");
    }

    // Tiny Knight of Evil: 2 mana 3/2 Demon, whenever YOU discard a card, gain +1/+1.
    private static void TinyKnightOfEvil()
    {
        var game = TgtEraScenarios.Fresh(CardClass.WARLOCK); var me = game.CurrentPlayer; var op = me.Opponent;
        var knight = TgtEraScenarios.Summon(me, "AT_021");
        Flush(game);
        Check("AT_021", knight.Card.Cost == 2 && knight.AttackDamage == 3 && knight.Health == 2 && knight.Card.IsRace(Race.DEMON),
            "not a 2-mana 3/2 Demon");
        Generic.DiscardBlock(me, Generic.DrawCard(me, Cards.FromId("AT_089")));
        Check("AT_021", knight.AttackDamage == 4 && knight.Health == 3, "a discard did not give +1/+1");
        Generic.DiscardBlock(op, Generic.DrawCard(op, Cards.FromId("AT_089")));
        Flush(game);
        Check("AT_021", knight.AttackDamage == 4 && knight.Health == 3, "the opponent's discard counted ("
            + knight.AttackDamage + "/" + knight.Health + ")");
        int atk = knight.AttackDamage, hp = knight.Health;
        // Dark Bargain discards two: +2/+2.
        Generic.DrawCard(me, Cards.FromId("AT_089")); Generic.DrawCard(me, Cards.FromId("AT_089"));
        TgtEraScenarios.Summon(op, "AT_089"); TgtEraScenarios.Summon(op, "AT_089");
        Flush(game);
        TgtEraScenarios.Play(game, Generic.DrawCard(me, Cards.FromId("AT_025")));
        Check("AT_021", knight.AttackDamage == atk + 2 && knight.Health == hp + 2, "two discards did not give +2/+2 ("
            + knight.AttackDamage + "/" + knight.Health + ")");
        Console.WriteLine("PASS era Tiny Knight of Evil");
    }

    // Demonfuse: 2 mana, give a Demon (either side) +3/+3; the opponent gains an empty Mana Crystal.
    private static void Demonfuse()
    {
        var game = TgtEraScenarios.Fresh(CardClass.WARLOCK); var me = game.CurrentPlayer; var op = me.Opponent;
        var fuse = Generic.DrawCard(me, Cards.FromId("AT_024"));
        Check("AT_024", fuse.Cost == 2, "cost is not 2");
        var demon = TgtEraScenarios.Summon(me, "AT_020");
        var enemyDemon = TgtEraScenarios.Summon(op, "AT_021");
        var notDemon = TgtEraScenarios.Summon(me, "AT_089");
        Flush(game);
        Check("AT_024", !fuse.IsValidPlayTarget(notDemon) && !fuse.IsValidPlayTarget(me.Hero), "could target a non-Demon");
        Check("AT_024", fuse.IsValidPlayTarget(enemyDemon), "could not target an enemy Demon");
        op.BaseMana = 5; op.UsedMana = 0;
        TgtEraScenarios.Play(game, fuse, demon);
        Check("AT_024", demon.AttackDamage == 9 && demon.Health == 11, "did not give +3/+3");
        Check("AT_024", op.BaseMana == 6 && op.RemainingMana == 5, "the opponent did not gain one empty Mana Crystal ("
            + op.BaseMana + "/" + op.RemainingMana + ")");
        Check("AT_024", me.BaseMana == 10, "changed the caster's mana");
        Console.WriteLine("PASS era Demonfuse");
    }

    // Shado-Pan Rider: 5 mana 3/7, Combo: gain +3 Attack.
    private static void ShadoPanRider()
    {
        var game = TgtEraScenarios.Fresh(CardClass.ROGUE); var me = game.CurrentPlayer;
        var plain = Generic.DrawCard(me, Cards.FromId("AT_028"));
        Check("AT_028", plain.Cost == 5 && plain.Card.ATK == 3 && plain.Card.Health == 7, "not a 5-mana 3/7");
        TgtEraScenarios.Play(game, plain);
        Check("AT_028", ((Minion)plain).AttackDamage == 3, "gained Attack without a Combo");
        var combo = Generic.DrawCard(me, Cards.FromId("AT_028"));
        TgtEraScenarios.Play(game, combo);
        Check("AT_028", ((Minion)combo).AttackDamage == 6 && ((Minion)combo).Health == 7, "Combo did not give +3 Attack only");
        Console.WriteLine("PASS era Shado-Pan Rider");
    }

    // Burgle: 3 mana, add 2 random class cards of the opponent's class (never neutral) to your hand.
    private static void Burgle()
    {
        var classes = new[] { CardClass.MAGE, CardClass.PRIEST, CardClass.WARLOCK, CardClass.SHAMAN, CardClass.HUNTER,
            CardClass.DRUID, CardClass.PALADIN, CardClass.WARRIOR, CardClass.ROGUE };
        for (int i = 0; i < RandomGames; i++) {
            var game = Fresh(CardClass.ROGUE, classes[i % classes.Length]); var me = game.CurrentPlayer; var op = me.Opponent;
            var burgle = Generic.DrawCard(me, Cards.FromId("AT_033"));
            Check("AT_033", burgle.Cost == 3, "cost is not 3");
            TgtEraScenarios.Play(game, burgle);
            Check("AT_033", me.HandZone.Count == 2, "did not add 2 cards");
            foreach (var p in me.HandZone)
                Check("AT_033", p.Card.Class == op.HeroClass && InEraPool(game, p.Card) && p.Card.Type != CardType.HERO,
                    "generated " + p.Card.Id + " (" + p.Card.Class + ") against " + op.HeroClass);
        }
        Console.WriteLine("PASS era Burgle");
    }

    // Poisoned Blade: 4 mana 1/3, the Hero Power gives it +1 Attack instead of replacing it.
    private static void PoisonedBlade()
    {
        var game = TgtEraScenarios.Fresh(CardClass.ROGUE); var me = game.CurrentPlayer;
        var blade = Generic.DrawCard(me, Cards.FromId("AT_034"));
        Check("AT_034", blade.Cost == 4 && blade.Card.ATK == 1 && blade.Card[GameTag.DURABILITY] == 3, "not a 4-mana 1/3");
        TgtEraScenarios.Play(game, blade);
        TgtEraScenarios.UsePower(game, null);
        Check("AT_034", me.Hero.Weapon == blade && me.Hero.Weapon.AttackDamage == 2 && me.Hero.Weapon.Durability == 3,
            "Dagger Mastery did not give +1 Attack (" + me.Hero.Weapon?.Card.Id + " " + me.Hero.Weapon?.AttackDamage + ")");
        TgtEraScenarios.UsePower(game, null);
        Check("AT_034", me.Hero.Weapon == blade && me.Hero.Weapon.AttackDamage == 3 && me.Hero.Weapon.Durability == 3,
            "a second Dagger Mastery did not stack");
        Console.WriteLine("PASS era Poisoned Blade");
    }

    // Savage Combatant: 4 mana 5/4 Beast, Inspire: give your hero +2 Attack this turn.
    private static void SavageCombatant()
    {
        var game = TgtEraScenarios.Fresh(CardClass.PALADIN); var me = game.CurrentPlayer; var op = me.Opponent;
        var combatant = TgtEraScenarios.Summon(me, "AT_039");
        Flush(game);
        Check("AT_039", combatant.Card.Cost == 4 && combatant.AttackDamage == 5 && combatant.Health == 4 && combatant.Card.IsRace(Race.BEAST),
            "not a 4-mana 5/4 Beast");
        TgtEraScenarios.UsePower(game, null);
        Check("AT_039", me.Hero.AttackDamage == 2 && op.Hero.AttackDamage == 0, "Inspire did not give its hero +2 Attack");
        TgtEraScenarios.UsePower(game, null);
        Check("AT_039", me.Hero.AttackDamage == 4, "a second Inspire did not stack");
        game.Process(EndTurnTask.Any(me));
        Check("AT_039", me.Hero.AttackDamage == 0, "the Attack lasted past the turn");
        Console.WriteLine("PASS era Savage Combatant");
    }

    // Healing Wave: 3 mana, restore 7; Joust (a minion from each deck): if yours costs more, restore 14 instead.
    private static void HealingWave()
    {
        foreach (var (mine, theirs, heal) in new[] {
            ("AT_020", "FP1_001", 14), ("FP1_001", "AT_020", 7), ("AT_089", "AT_089", 7), ("AT_020", null, 14), (null, "FP1_001", 7) }) {
            var game = TgtEraScenarios.Fresh(CardClass.SHAMAN); var me = game.CurrentPlayer; var op = me.Opponent;
            foreach (var (p, id) in new[] { (me, mine), (op, theirs) }) {
                foreach (var card in p.DeckZone.ToArray()) p.DeckZone.Remove(card);
                if (id != null) Entity.FromCard(p, Cards.FromId(id), zone: p.DeckZone);
            }
            var wave = Generic.DrawCard(me, Cards.FromId("AT_048"));
            Check("AT_048", wave.Cost == 3, "cost is not 3");
            me.Hero.Damage = 20;
            TgtEraScenarios.Play(game, wave, me.Hero);
            Check("AT_048", me.Hero.Damage == 20 - heal,
                $"restored {20 - me.Hero.Damage}, not {heal}, for {mine ?? "no minion"} vs {theirs ?? "no minion"}");
            Check("AT_048", me.DeckZone.Count == (mine == null ? 0 : 1) && op.DeckZone.Count == (theirs == null ? 0 : 1),
                "the Joust moved a card out of a deck");
        }
        Console.WriteLine("PASS era Healing Wave");
    }

    // Thunder Bluff Valiant: 5 mana 3/6, Inspire: give your Totems +2 Attack (permanently).
    private static void ThunderBluffValiant()
    {
        var game = TgtEraScenarios.Fresh(CardClass.PALADIN); var me = game.CurrentPlayer; var op = me.Opponent;
        var valiant = TgtEraScenarios.Summon(me, "AT_049");
        var golem = TgtEraScenarios.Summon(me, "AT_052");
        var other = TgtEraScenarios.Summon(me, "AT_089");
        var enemyGolem = TgtEraScenarios.Summon(op, "AT_052");
        Flush(game);
        Check("AT_049", valiant.Card.Cost == 5 && valiant.AttackDamage == 3 && valiant.Health == 6, "not a 5-mana 3/6");
        TgtEraScenarios.UsePower(game, null);
        Check("AT_049", golem.AttackDamage == 5 && golem.Health == 4, "a friendly Totem did not gain +2 Attack");
        Check("AT_049", other.AttackDamage == 3 && valiant.AttackDamage == 3 && enemyGolem.AttackDamage == 3,
            "a non-Totem or an enemy Totem gained Attack");
        game.Process(EndTurnTask.Any(me));
        Check("AT_049", golem.AttackDamage == 5, "the Attack did not last");
        Console.WriteLine("PASS era Thunder Bluff Valiant");
    }
}
