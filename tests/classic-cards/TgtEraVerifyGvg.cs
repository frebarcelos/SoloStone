using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// Goblins vs Gnomes cards as they played on 24 August 2015, in a Classic-through-TGT era match. Supporting casts are
// expansion cards: Classic cards are placeholders in the synthetic catalog.
internal static class TgtEraVerifyGvg
{
    // Cards whose 2015 behaviour the engine does not yet reproduce: the expectation stays, the assertion is skipped.
    private static readonly HashSet<string> KnownBugs = new HashSet<string>(StringComparer.Ordinal) {
    };

    internal static void Run()
    {
        GoblinBlastmage();
        FlameLeviathan();
        Shrinkmeister();
        Darkbomb();
        MalGanis();
        KingOfBeasts();
        Ogres();
        Coghammer();
        MusterForBattle();
        SneedsOldShredder();
        WeeSpellstopper();
        SootSpewer();
    }

    private static void Check(bool ok, string id, string what)
    {
        if (ok) return;
        if (KnownBugs.Contains(id)) { Console.WriteLine("KNOWN BUG " + id + ": " + what); return; }
        throw new InvalidDataException("Era " + id + ": " + what);
    }

    private static void Stats(Game game, string id, int cost, int atk = -1, int health = -1)
    {
        var card = ClassicMatchCatalog.Resolve(game, Cards.FromId(id));
        Check(card.Cost == cost && (atk < 0 || card.ATK == atk)
            && (health < 0 || (card.Type == CardType.WEAPON ? card[GameTag.DURABILITY] : card.Health) == health),
            id, $"2015 stats {cost}/{atk}/{health}, engine {card.Cost}/{card.ATK}/{card.Health}");
    }

    private static Minion PlayMinion(Game game, string id, ICharacter target = null)
    {
        var me = game.CurrentPlayer;
        var card = Generic.DrawCard(me, Cards.FromId(id));
        TgtEraScenarios.Play(game, card, target);
        return (Minion)card;
    }

    private static Game FreshMana(CardClass? both = null)
    {
        var game = TgtEraScenarios.Fresh(both);
        return game;
    }

    // Battlecry: If you have a Mech, deal 4 damage randomly split among all enemies.
    private static void GoblinBlastmage()
    {
        const string id = "GVG_004";
        var game = FreshMana(); var me = game.CurrentPlayer; var op = me.Opponent;
        Stats(game, id, 4, 5, 4);
        var enemy = TgtEraScenarios.Summon(op, "FP1_031");
        var friend = TgtEraScenarios.Summon(me, "FP1_031");
        game.DeathProcessingAndAuraUpdate();
        PlayMinion(game, id);
        Check(op.Hero.Damage == 0 && enemy.Damage == 0 && friend.Damage == 0 && me.Hero.Damage == 0, id, "fired without a Mech");

        bool hero = false, minion = false;
        for (int i = 0; i < 30; i++) {
            game = FreshMana(); me = game.CurrentPlayer; op = me.Opponent;
            enemy = TgtEraScenarios.Summon(op, "FP1_031");
            friend = TgtEraScenarios.Summon(me, "FP1_031");
            var mech = TgtEraScenarios.Summon(me, "GVG_006");
            PlayMinion(game, id);
            Check(op.Hero.Damage + enemy.Damage == 4, id, "did not deal 4 damage split among enemies: hero " + op.Hero.Damage + ", minion " + enemy.Damage);
            Check(friend.Damage == 0 && mech.Damage == 0 && me.Hero.Damage == 0, id, "hit a friendly character");
            hero |= op.Hero.Damage > 0; minion |= enemy.Damage > 0;
        }
        Check(hero && minion, id, "the split never reached both the enemy hero and an enemy minion");
        Console.WriteLine("PASS era Goblin Blastmage");
    }

    // When you draw this, deal 2 damage to all characters (Mechs included; no Rush in 2015).
    private static void FlameLeviathan()
    {
        const string id = "GVG_007";
        var game = FreshMana(); var me = game.CurrentPlayer; var op = me.Opponent;
        Stats(game, id, 7, 7, 7);
        var myMech = TgtEraScenarios.Summon(me, "GVG_006");
        var myOther = TgtEraScenarios.Summon(me, "FP1_031");
        var opMech = TgtEraScenarios.Summon(op, "GVG_006");
        var opOther = TgtEraScenarios.Summon(op, "FP1_031");
        game.DeathProcessingAndAuraUpdate();
        var leviathan = Entity.FromCard(me, Cards.FromId(id), zone: me.DeckZone);
        Generic.Draw(me, leviathan);
        Check(leviathan.Zone == me.HandZone, id, "did not stay in hand when drawn");
        Check(myOther.Damage == 2 && opOther.Damage == 2 && me.Hero.Damage == 2 && op.Hero.Damage == 2, id,
            "did not deal 2 damage to every non-Mech character");
        Check(myMech.Damage == 2 && opMech.Damage == 2, id, "skipped Mechs (the 'except Mechs' text came later)");
        Check(leviathan.Card[GameTag.RUSH] == 0, id, "has Rush (added after 2015)");
        Console.WriteLine("PASS era Flame Leviathan");
    }

    // Battlecry: Give a minion -2 Attack this turn.
    private static void Shrinkmeister()
    {
        const string id = "GVG_011";
        var game = FreshMana(); var me = game.CurrentPlayer; var op = me.Opponent;
        Stats(game, id, 2, 3, 2);
        var enemy = TgtEraScenarios.Summon(op, "GVG_100");
        game.DeathProcessingAndAuraUpdate();
        int attack = enemy.AttackDamage;
        PlayMinion(game, id, enemy);
        Check(enemy.AttackDamage == attack - 2, id, "did not give -2 Attack");
        game.Process(EndTurnTask.Any(me));
        Check(enemy.AttackDamage == attack, id, "the -2 Attack outlasted the turn");
        Console.WriteLine("PASS era Shrinkmeister");
    }

    // Deal 3 damage.
    private static void Darkbomb()
    {
        const string id = "GVG_015";
        var game = FreshMana(); var me = game.CurrentPlayer; var op = me.Opponent;
        Stats(game, id, 2);
        var enemy = TgtEraScenarios.Summon(op, "FP1_031");
        game.DeathProcessingAndAuraUpdate();
        TgtEraScenarios.Play(game, Generic.DrawCard(me, Cards.FromId(id)), enemy);
        Check(enemy.Damage == 3, id, "did not deal 3 damage to a minion");
        TgtEraScenarios.Play(game, Generic.DrawCard(me, Cards.FromId(id)), op.Hero);
        Check(op.Hero.Damage == 3, id, "did not deal 3 damage to a hero");
        Console.WriteLine("PASS era Darkbomb");
    }

    // Your other Demons have +2/+2. Your hero is Immune.
    private static void MalGanis()
    {
        const string id = "GVG_021";
        var game = FreshMana(); var me = game.CurrentPlayer; var op = me.Opponent;
        Stats(game, id, 9, 9, 7);
        var demon = TgtEraScenarios.Summon(me, "GVG_100");
        var other = TgtEraScenarios.Summon(me, "FP1_031");
        var enemyDemon = TgtEraScenarios.Summon(op, "GVG_100");
        game.DeathProcessingAndAuraUpdate();
        var malganis = PlayMinion(game, id);
        var watcher = demon.Card;
        Check(demon.AttackDamage == watcher.ATK + 2 && demon.Health == watcher.Health + 2, id, "did not give a friendly Demon +2/+2");
        Check(enemyDemon.AttackDamage == watcher.ATK && enemyDemon.Health == watcher.Health, id, "buffed an enemy Demon");
        Check(other.AttackDamage == other.Card.ATK && malganis.AttackDamage == 9 && malganis.Health == 7, id, "buffed a non-Demon or itself");
        Check(me.Hero.IsImmune && !op.Hero.IsImmune, id, "did not make only its owner's hero Immune");
        TgtEraScenarios.Play(game, Generic.DrawCard(me, Cards.FromId("GVG_015")), me.Hero);
        Check(me.Hero.Damage == 0, id, "its owner's hero took damage while Immune");
        TgtEraScenarios.Kill(game, malganis);
        Check(!me.Hero.IsImmune && demon.AttackDamage == watcher.ATK, id, "kept its aura after dying");
        Console.WriteLine("PASS era Mal'Ganis");
    }

    // Taunt. Battlecry: Gain +1 Attack for each other Beast you have.
    private static void KingOfBeasts()
    {
        const string id = "GVG_046";
        var game = FreshMana(); var me = game.CurrentPlayer; var op = me.Opponent;
        Stats(game, id, 5, 2, 6);
        TgtEraScenarios.Summon(me, "FP1_002");
        TgtEraScenarios.Summon(me, "BRM_014");
        TgtEraScenarios.Summon(me, "GVG_006");
        TgtEraScenarios.Summon(op, "FP1_002");
        game.DeathProcessingAndAuraUpdate();
        var king = PlayMinion(game, id);
        Check(king.HasTaunt, id, "lacks Taunt");
        Check(king.AttackDamage == 4 && king.Health == 6, id, "did not gain +1 Attack per other friendly Beast: " + king.AttackDamage);
        PlayMinion(game, "FP1_002");
        Check(king.AttackDamage == 4, id, "kept counting Beasts after its Battlecry");
        Console.WriteLine("PASS era King of Beasts");
    }

    // 50% chance to attack the wrong enemy: Ogre Warmaul (the hero's attacks), Ogre Brute, Ogre Ninja, Dunemaul Shaman.
    private static void Ogres()
    {
        foreach (var (id, name) in new[] { ("GVG_054", "Ogre Warmaul"), ("GVG_065", "Ogre Brute"), ("GVG_088", "Ogre Ninja"),
            ("GVG_066", "Dunemaul Shaman") }) {
            int right = 0, wrong = 0;
            for (int i = 0; i < 60; i++) {
                var game = FreshMana(); var me = game.CurrentPlayer; var op = me.Opponent;
                if (i == 0) {
                    if (id == "GVG_054") Stats(game, id, 3, 4, 2);
                    if (id == "GVG_065") Stats(game, id, 3, 4, 4);
                    if (id == "GVG_088") Stats(game, id, 5, 6, 6);
                    if (id == "GVG_066") Stats(game, id, 4, 5, 4);
                }
                var a = TgtEraScenarios.Summon(op, "FP1_031");
                var b = TgtEraScenarios.Summon(op, "FP1_031");
                game.DeathProcessingAndAuraUpdate();
                ICharacter attacker;
                if (id == "GVG_054") {
                    TgtEraScenarios.Play(game, Generic.DrawCard(me, Cards.FromId(id)));
                    attacker = me.Hero;
                    Check(me.Hero.Weapon?.Card.Id == id, id, "was not equipped");
                    if (!game.Process(HeroAttackTask.Any(me, op.Hero))) throw new InvalidDataException("Era " + id + ": hero attack refused");
                }
                else {
                    var ogre = PlayMinion(game, id);
                    attacker = ogre;
                    if (i == 0 && id == "GVG_066") {
                        Check(ogre.HasWindfury, id, "lacks Windfury");
                        Check(me.OverloadOwed == 1, id, "did not Overload (1): " + me.OverloadOwed);
                    }
                    if (i == 0 && id == "GVG_088") Check(ogre.HasStealth, id, "lacks Stealth");
                    ogre.IsExhausted = false;
                    if (!game.Process(MinionAttackTask.Any(me, ogre, op.Hero))) throw new InvalidDataException("Era " + id + ": attack refused");
                }
                int hits = (op.Hero.Damage > 0 ? 1 : 0) + (a.Damage > 0 ? 1 : 0) + (b.Damage > 0 ? 1 : 0);
                Check(hits == 1 && me.Hero.Damage == 0 + (id == "GVG_054" && (a.Damage > 0 || b.Damage > 0) ? 1 : 0),
                    id, "the attack hit something other than exactly one enemy character");
                if (op.Hero.Damage > 0) right++; else wrong++;
            }
            Check(right > 0 && wrong > 0, id, $"did not attack both the intended and a wrong enemy over 60 attacks ({right}/{wrong})");
            Check(right > 10 && wrong > 10, id, $"redirect rate far from 50% ({right}/{wrong})");

            // With no other enemy to hit, the attack goes where it was aimed.
            for (int i = 0; i < 10; i++) {
                var game = FreshMana(); var me = game.CurrentPlayer; var op = me.Opponent;
                if (id == "GVG_054") {
                    TgtEraScenarios.Play(game, Generic.DrawCard(me, Cards.FromId(id)));
                    game.Process(HeroAttackTask.Any(me, op.Hero));
                }
                else {
                    var ogre = PlayMinion(game, id); ogre.IsExhausted = false;
                    game.Process(MinionAttackTask.Any(me, ogre, op.Hero));
                }
                Check(op.Hero.Damage > 0, id, "missed the only enemy");
            }
            Console.WriteLine("PASS era " + name);
        }
    }

    // Battlecry: Give a random friendly minion Divine Shield and Taunt.
    private static void Coghammer()
    {
        const string id = "GVG_059";
        var seen = new HashSet<int>();
        for (int i = 0; i < 30; i++) {
            var game = FreshMana(); var me = game.CurrentPlayer; var op = me.Opponent;
            if (i == 0) Stats(game, id, 3, 2, 3);
            var mine = new[] { TgtEraScenarios.Summon(me, "FP1_031"), TgtEraScenarios.Summon(me, "FP1_031"), TgtEraScenarios.Summon(me, "FP1_031") };
            var theirs = TgtEraScenarios.Summon(op, "FP1_031");
            game.DeathProcessingAndAuraUpdate();
            TgtEraScenarios.Play(game, Generic.DrawCard(me, Cards.FromId(id)));
            Check(me.Hero.Weapon?.Card.Id == id && me.Hero.Weapon.AttackDamage == 2 && me.Hero.Weapon.Durability == 3, id, "not a 2/3 weapon");
            var buffed = mine.Where(m => m.HasDivineShield && m.HasTaunt).ToArray();
            Check(buffed.Length == 1 && mine.Count(m => m.HasDivineShield || m.HasTaunt) == 1, id, "did not give exactly one friendly minion both");
            Check(!theirs.HasDivineShield && !theirs.HasTaunt, id, "buffed an enemy minion");
            if (buffed.Length == 1) seen.Add(Array.IndexOf(mine, buffed[0]));
        }
        Check(seen.Count > 1, id, "always chose the same minion");
        var empty = FreshMana();
        TgtEraScenarios.Play(empty, Generic.DrawCard(empty.CurrentPlayer, Cards.FromId(id)));
        Check(empty.CurrentPlayer.Hero.Weapon?.Card.Id == id, id, "could not be played with no friendly minion");
        Console.WriteLine("PASS era Coghammer");
    }

    // Summon three 1/1 Silver Hand Recruits. Equip a 1/4 Weapon.
    private static void MusterForBattle()
    {
        const string id = "GVG_061";
        var game = FreshMana(); var me = game.CurrentPlayer;
        Stats(game, id, 3);
        TgtEraScenarios.Play(game, Generic.DrawCard(me, Cards.FromId(id)));
        Check(me.BoardZone.Count == 3 && me.BoardZone.All(m => m.Card.Id.EndsWith("CS2_101t", StringComparison.Ordinal)
            && m.AttackDamage == 1 && m.Health == 1), id, "did not summon three 1/1 Silver Hand Recruits");
        var weapon = me.Hero.Weapon;
        Check(weapon != null && weapon.Card.Id.EndsWith("CS2_091", StringComparison.Ordinal) && weapon.AttackDamage == 1
            && weapon.Durability == 4, id, "did not equip a 1/4 Light's Justice: " + weapon?.Card.Id);
        Console.WriteLine("PASS era Muster for Battle");
    }

    // Deathrattle: Summon a random Legendary minion (from the era pool).
    private static void SneedsOldShredder()
    {
        const string id = "GVG_114";
        var ids = new HashSet<string>(StringComparer.Ordinal) {
    };
        for (int i = 0; i < 40; i++) {
            var game = FreshMana(); var me = game.CurrentPlayer;
            if (i == 0) Stats(game, id, 8, 5, 7);
            var pool = Cards.RandomPool(game).All;
            var sneed = TgtEraScenarios.Summon(me, id);
            game.DeathProcessingAndAuraUpdate();
            TgtEraScenarios.Kill(game, sneed);
            var summoned = me.BoardZone.ToArray();
            Check(summoned.Length >= 1, id, "summoned nothing");
            if (summoned.Length == 0) continue;
            // A legendary's own Battlecry does not run; the first minion is the one summoned.
            var card = summoned[0].Card;
            ids.Add(card.Id);
            Check(card.Type == CardType.MINION && card.Rarity == Rarity.LEGENDARY, id, "summoned a non-Legendary: " + card.Id);
            Check(pool.Contains(card) && ReferenceEquals(card, ClassicMatchCatalog.Resolve(game, card)), id,
                "summoned a minion outside the era pool: " + card.Id);
            Check(card.Id.StartsWith("VAN_", StringComparison.Ordinal) || card.Set == CardSet.NAXX || card.Set == CardSet.GVG
                || card.Set == CardSet.BRM || card.Set == CardSet.TGT || card.Set == CardSet.LOE, id, "summoned a minion from a later set: " + card.Id + " " + card.Set);
        }
        Check(ids.Count > 3, id, "summoned too few different Legendaries");
        Console.WriteLine("PASS era Sneed's Old Shredder");
    }

    // Adjacent minions can't be targeted by spells or Hero Powers (Battlecries still can).
    private static void WeeSpellstopper()
    {
        const string id = "GVG_122";
        var game = FreshMana(CardClass.MAGE); var me = game.CurrentPlayer; var op = me.Opponent;
        Stats(game, id, 4, 2, 5);
        var left = TgtEraScenarios.Summon(me, "FP1_031");
        game.DeathProcessingAndAuraUpdate();
        var stopper = PlayMinion(game, id);
        var right = TgtEraScenarios.Summon(me, "FP1_031");
        var far = TgtEraScenarios.Summon(me, "FP1_031");
        game.DeathProcessingAndAuraUpdate();
        Check(me.BoardZone.ToList().IndexOf(stopper) == 1 && me.BoardZone.ToList().IndexOf(right) == 2, id, "board order unexpected");
        var bomb = Generic.DrawCard(me, Cards.FromId("GVG_015"));
        Check(!bomb.IsValidPlayTarget(left) && !bomb.IsValidPlayTarget(right), id, "a spell could target an adjacent minion");
        Check(bomb.IsValidPlayTarget(far) && bomb.IsValidPlayTarget(stopper), id, "a spell could not target a non-adjacent minion or the Spellstopper");
        TgtEraScenarios.HeroPowerTargets(me, out _, out var targets);
        Check(targets.Count > 0, id, "the Mage Hero Power took no target at all");
        Check(!targets.Contains(left.Id) && !targets.Contains(right.Id) && targets.Contains(far.Id), id,
            "a Hero Power could target an adjacent minion, or not a far one");
        var shrink = Generic.DrawCard(me, Cards.FromId("GVG_011"));
        Check(shrink.IsValidPlayTarget(left), id, "a Battlecry could not target an adjacent minion");
        TgtEraScenarios.Kill(game, stopper);
        Check(bomb.IsValidPlayTarget(left), id, "the protection outlived the Spellstopper");
        Console.WriteLine("PASS era Wee Spellstopper");
    }

    // Spell Damage +1.
    private static void SootSpewer()
    {
        const string id = "GVG_123";
        var game = FreshMana(); var me = game.CurrentPlayer; var op = me.Opponent;
        Stats(game, id, 3, 3, 3);
        var spewer = PlayMinion(game, id);
        Check(me.CurrentSpellPower == 1 && spewer.Card.IsRace(Race.MECHANICAL), id, "not a Spell Damage +1 Mech");
        TgtEraScenarios.Play(game, Generic.DrawCard(me, Cards.FromId("GVG_015")), op.Hero);
        Check(op.Hero.Damage == 4, id, "Darkbomb did not deal 4 with Spell Damage +1: " + op.Hero.Damage);
        Console.WriteLine("PASS era Soot Spewer");
    }
}
