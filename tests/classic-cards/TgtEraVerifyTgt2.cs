using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Zones;
using SabberStoneCore.Tasks.PlayerTasks;
using static TgtEraScenarios;

// The Grand Tournament, part 2: each card as it played on 24 August 2015 in the Classic-through-TGT era.
internal static class TgtEraVerifyTgt2
{
    // Cards whose 2015 behaviour the engine does not reproduce yet: the expectation stays, the assertion is skipped.
    private static readonly HashSet<string> KnownBugs = new HashSet<string>(StringComparer.Ordinal);

    private static bool IsRecruit(Card card) => ClassicMatchCatalog.BaseId(card.Id) == "CS2_101t";

    internal static void Run()
    {
        ElementalDestruction();
        AncestralKnowledge();
        BraveArcher();
        LockAndLoad();
        BallOfSpiders();
        Acidmaw();
        Dreadscale();
        WarhorseTrainer();
        BoneguardLieutenant();
        SilverHandRegent();
        InjuredKvaldir();
        Chillmaw();
        SkeletonKnight();
        SeaReaver();
    }

    private static void Check(string id, bool ok, string what)
    {
        if (ok) return;
        if (KnownBugs.Contains(id)) { Console.WriteLine("KNOWN BUG " + id + ": " + what); return; }
        throw new InvalidDataException(id + ": " + what);
    }

    private static void Stats(Game game, string id, int cost, int atk, int health)
    {
        var card = ClassicMatchCatalog.Resolve(game, Cards.FromId(id));
        Check(id, card.Cost == cost && (atk < 0 || card.ATK == atk) && (health < 0 || card.Health == health),
            $"era stats {card.Cost}/{card.ATK}/{card.Health}, expected {cost}/{atk}/{health}");
    }

    // A generated card must come from the era pool: a Classic printing or a Naxx, GvG, BRM, TGT or LOE card, by its era definition.
    private static bool EraLegal(Game game, Card card) =>
        Cards.RandomPool(game).All.Contains(card) && ReferenceEquals(card, ClassicMatchCatalog.Resolve(game, card))
        && (card.Set == CardSet.VANILLA || card.Set == CardSet.NAXX || card.Set == CardSet.GVG || card.Set == CardSet.BRM || card.Set == CardSet.TGT || card.Set == CardSet.LOE);

    private static void EndTurn(Game game)
    {
        if (!game.Process(EndTurnTask.Any(game.CurrentPlayer))) throw new InvalidDataException("Could not end the turn.");
    }

    private static void ClearDeck(Controller c)
    {
        foreach (var p in c.DeckZone.ToArray()) c.DeckZone.Remove(p);
    }

    private static void ToDeck(Controller c, string id) => Entity.FromCard(c, Cards.FromId(id), zone: c.DeckZone);

    // Deal $4-$5 damage to all minions (each minion rolls its own 4 or 5), never the heroes; Overload (5) is tested in TgtEraScenarios.
    private static void ElementalDestruction()
    {
        const string id = "AT_051";
        bool four = false, five = false, mixed = false;
        for (int i = 0; i < 20; i++) {
            var game = Fresh(); var me = game.CurrentPlayer; var op = me.Opponent;
            if (i == 0) Stats(game, id, 3, -1, -1);
            var minions = new List<Minion>();
            for (int k = 0; k < 3; k++) { minions.Add(Summon(me, "AT_102")); minions.Add(Summon(op, "AT_102")); }
            int myHero = me.Hero.Health, opHero = op.Hero.Health;
            Play(game, Generic.DrawCard(me, Cards.FromId(id)));
            var dealt = minions.Select(m => m.Damage).ToArray();
            Check(id, dealt.All(d => d == 4 || d == 5), "damage outside 4..5: " + string.Join(",", dealt));
            Check(id, me.Hero.Health == myHero && op.Hero.Health == opHero, "hit a hero");
            four |= dealt.Contains(4); five |= dealt.Contains(5); mixed |= dealt.Distinct().Count() > 1;
        }
        Check(id, four && five && mixed, "did not roll 4 and 5 independently per minion");
        Console.WriteLine("PASS era Elemental Destruction");
    }

    // Draw 2 cards. Overload: (2).
    private static void AncestralKnowledge()
    {
        const string id = "AT_053";
        var game = Fresh(); var me = game.CurrentPlayer;
        Stats(game, id, 2, -1, -1);
        int deck = me.DeckZone.Count;
        Play(game, Generic.DrawCard(me, Cards.FromId(id)));
        Check(id, me.HandZone.Count == 2 && me.DeckZone.Count == deck - 2, "did not draw 2 cards");
        Check(id, me.OverloadOwed == 2, "Overload " + me.OverloadOwed + ", expected 2");
        Console.WriteLine("PASS era Ancestral Knowledge");
    }

    // Inspire: if your hand is empty, deal 2 damage to the enemy hero. Only its owner's Hero Power inspires it.
    private static void BraveArcher()
    {
        const string id = "AT_059";
        var game = Fresh(CardClass.HUNTER); var me = game.CurrentPlayer; var op = me.Opponent;
        Stats(game, id, 1, 2, 1);
        Summon(me, id);
        Summon(op, id);
        int health = op.Hero.Health, mine = me.Hero.Health;
        UsePower(game, null);   // Steady Shot 2 + Archer 2
        Check(id, op.Hero.Health == health - 4 && me.Hero.Health == mine, "empty hand: enemy hero took " + (health - op.Hero.Health) + ", expected 4");
        Generic.DrawCard(me, Cards.FromId("AT_102"));
        health = op.Hero.Health;
        UsePower(game, null);
        Check(id, op.Hero.Health == health - 2, "non-empty hand still dealt the Archer's damage");
        Console.WriteLine("PASS era Brave Archer");
    }

    // Each time you cast a spell this turn, add a random Hunter card to your hand. Lock and Load itself does not count.
    private static void LockAndLoad()
    {
        const string id = "AT_061";
        for (int i = 0; i < 15; i++) {
            var game = Fresh(CardClass.HUNTER); var me = game.CurrentPlayer; var op = me.Opponent;
            if (i == 0) Stats(game, id, 2, -1, -1);
            Play(game, Generic.DrawCard(me, Cards.FromId(id)));
            Check(id, me.HandZone.Count == 0, "Lock and Load gave a card for itself");
            Play(game, Generic.DrawCard(me, Cards.FromId("AT_064")), op.Hero);
            Play(game, Generic.DrawCard(me, Cards.FromId("AT_064")), op.Hero);
            Check(id, me.HandZone.Count == 2, "gave " + me.HandZone.Count + " cards for two spells");
            foreach (var p in me.HandZone)
                Check(id, p.Card.Class == CardClass.HUNTER && EraLegal(game, p.Card), "gave a card outside the era Hunter pool: " + p.Card.Id);
            if (i == 0) {
                foreach (var p in me.HandZone.ToArray()) me.HandZone.Remove(p);
                EndTurn(game); EndTurn(game);
                foreach (var p in me.HandZone.ToArray()) me.HandZone.Remove(p);   // the turn's draw
                Play(game, Generic.DrawCard(me, Cards.FromId("AT_064")), op.Hero);
                Check(id, game.CurrentPlayer == me && me.HandZone.Count == 0, "still active on a later turn");
            }
        }
        Console.WriteLine("PASS era Lock and Load");
    }

    // Summon three 1/1 Webspinners; each Deathrattle adds a random Beast card from the era pool.
    private static void BallOfSpiders()
    {
        const string id = "AT_062";
        for (int i = 0; i < 10; i++) {
            var game = Fresh(CardClass.HUNTER); var me = game.CurrentPlayer;
            if (i == 0) Stats(game, id, 6, -1, -1);
            Play(game, Generic.DrawCard(me, Cards.FromId(id)));
            var spiders = me.BoardZone.ToArray();
            Check(id, spiders.Length == 3 && spiders.All(m => m.Card.Id == "FP1_011" && m.AttackDamage == 1 && m.Health == 1
                && m.Card.IsRace(Race.BEAST) && m.HasDeathrattle), "did not summon three 1/1 Beast Webspinners");
            foreach (var s in spiders) Kill(game, s);
            Check(id, me.HandZone.Count == 3, "Webspinners gave " + me.HandZone.Count + " cards");
            foreach (var p in me.HandZone)
                Check(id, p.Card.Type == CardType.MINION && p.Card.IsRace(Race.BEAST) && EraLegal(game, p.Card),
                    "Webspinner gave a card outside the era Beast pool: " + p.Card.Id);
        }
        Console.WriteLine("PASS era Ball of Spiders");
    }

    // Whenever another minion (either side) takes damage, destroy it. Undamaged minions survive.
    private static void Acidmaw()
    {
        const string id = "AT_063";
        var game = Fresh(); var me = game.CurrentPlayer; var op = me.Opponent;
        Stats(game, id, 7, 4, 2);
        var acidmaw = Summon(me, id);
        var enemy = Summon(op, "AT_102");
        var friend = Summon(me, "AT_102");
        var bystander = Summon(op, "AT_102");
        Play(game, Generic.DrawCard(me, Cards.FromId("AT_064")), enemy);
        Check(id, enemy.Zone == op.GraveyardZone, "a damaged enemy minion survived");
        Play(game, Generic.DrawCard(me, Cards.FromId("AT_064")), friend);
        Check(id, friend.Zone == me.GraveyardZone, "a damaged friendly minion survived");
        Check(id, bystander.Zone == op.BoardZone && acidmaw.Zone == me.BoardZone, "destroyed an undamaged minion");
        Console.WriteLine("PASS era Acidmaw");
    }

    // At the end of your turn, deal 1 damage to all other minions; with Acidmaw, every other minion dies.
    private static void Dreadscale()
    {
        const string id = "AT_063t";
        var game = Fresh(); var me = game.CurrentPlayer; var op = me.Opponent;
        Stats(game, id, 3, 4, 2);
        var dread = Summon(me, id);
        var a = Summon(me, "AT_102");
        var b = Summon(op, "AT_102");
        int myHero = me.Hero.Health, opHero = op.Hero.Health;
        EndTurn(game);
        Check(id, a.Damage == 1 && b.Damage == 1 && dread.Damage == 0, "did not deal 1 to all other minions");
        Check(id, me.Hero.Health == myHero && op.Hero.Health == opHero, "hit a hero");
        EndTurn(game);   // the opponent's end of turn
        Check(id, a.Damage == 1 && b.Damage == 1, "triggered at the end of the opponent's turn");

        game = Fresh(); me = game.CurrentPlayer; op = me.Opponent;
        dread = Summon(me, id);
        var acid = Summon(me, "AT_063");
        var others = new[] { Summon(me, "AT_102"), Summon(op, "AT_102"), Summon(op, "AT_102") };
        EndTurn(game);
        Check(id, others.All(m => m.Zone == m.Controller.GraveyardZone), "with Acidmaw, a damaged minion survived");
        Check(id, acid.Zone == me.BoardZone && acid.Damage == 1 && dread.Zone == me.BoardZone && dread.Damage == 0,
            "Acidmaw destroyed itself or Dreadscale was hit");
        Console.WriteLine("PASS era Dreadscale (and Acidmaw combo)");
    }

    // Your Silver Hand Recruits have +1 Attack (not other minions, not the enemy's Recruits).
    private static void WarhorseTrainer()
    {
        const string id = "AT_075";
        var game = Fresh(CardClass.PALADIN); var me = game.CurrentPlayer; var op = me.Opponent;
        Stats(game, id, 3, 2, 4);
        var trainer = Summon(me, id);
        UsePower(game, null);
        var recruit = me.BoardZone.Last();
        var other = Summon(me, "AT_102");
        var enemyRecruit = Summon(op, "CS2_101t");
        game.DeathProcessingAndAuraUpdate();
        Check(id, IsRecruit(recruit.Card), "Reinforce summoned " + recruit.Card.Id);
        Check(id, recruit.AttackDamage == 2 && recruit.Health == 1, $"Recruit is {recruit.AttackDamage}/{recruit.Health}, expected 2/1");
        Check(id, other.AttackDamage == 5 && trainer.AttackDamage == 2 && enemyRecruit.AttackDamage == 1, "buffed a minion that is not its own Recruit");
        Kill(game, trainer);
        Check(id, recruit.AttackDamage == 1, "the buff outlived the Trainer");
        Console.WriteLine("PASS era Warhorse Trainer");
    }

    // Inspire: gain +1 Health. No minion type in 2015.
    private static void BoneguardLieutenant()
    {
        const string id = "AT_089";
        var game = Fresh(CardClass.HUNTER); var me = game.CurrentPlayer;
        Stats(game, id, 2, 3, 2);
        var lt = Summon(me, id);
        var enemyLt = Summon(me.Opponent, id);
        Check(id, lt.Card.Races.Count == 0, "has a minion type");
        UsePower(game, null);
        UsePower(game, null);
        Check(id, lt.AttackDamage == 3 && lt.BaseHealth == 4 && lt.Health == 4, $"is {lt.AttackDamage}/{lt.Health}, expected 3/4");
        Check(id, enemyLt.BaseHealth == 2, "the enemy's Hero Power inspired it");
        Console.WriteLine("PASS era Boneguard Lieutenant");
    }

    // Inspire: summon a 1/1 Silver Hand Recruit (to its right).
    private static void SilverHandRegent()
    {
        const string id = "AT_100";
        var game = Fresh(CardClass.HUNTER); var me = game.CurrentPlayer;
        Stats(game, id, 3, 3, 3);
        Summon(me, "AT_102");
        var regent = Summon(me, id);
        var right = Summon(me, "AT_102");
        UsePower(game, null);
        Check(id, me.BoardZone.Count == 4, "did not summon one Recruit");
        var recruit = me.BoardZone[regent.ZonePosition + 1];
        Check(id, IsRecruit(recruit.Card) && recruit.AttackDamage == 1 && recruit.Health == 1, "summoned " + recruit.Card.Id);
        Check(id, me.BoardZone[3] == right, "did not summon the Recruit to its right");
        Console.WriteLine("PASS era Silver Hand Regent");
    }

    // Battlecry: deal 3 damage to this minion (2/4 lands as a 2/1). No minion type in 2015.
    private static void InjuredKvaldir()
    {
        const string id = "AT_105";
        var game = Fresh(); var me = game.CurrentPlayer;
        Stats(game, id, 1, 2, 4);
        Play(game, Generic.DrawCard(me, Cards.FromId(id)));
        var k = me.BoardZone.Single();
        Check(id, k.Damage == 3 && k.Health == 1 && k.AttackDamage == 2 && k.Card.Races.Count == 0, $"landed as {k.AttackDamage}/{k.Health}");
        Console.WriteLine("PASS era Injured Kvaldir");
    }

    // Taunt. Deathrattle: if you're holding a Dragon, deal 3 damage to all minions (both sides). A Dragon itself in 2015.
    private static void Chillmaw()
    {
        const string id = "AT_123";
        var game = Fresh(); var me = game.CurrentPlayer; var op = me.Opponent;
        Stats(game, id, 7, 6, 6);
        var chill = Summon(me, id);
        Check(id, chill.HasTaunt && chill.Card.IsRace(Race.DRAGON), "no Taunt or not a Dragon");
        var a = Summon(me, "AT_102"); var b = Summon(op, "AT_102");
        Kill(game, chill);
        Check(id, a.Damage == 0 && b.Damage == 0, "dealt damage without a Dragon in hand");

        foreach (string dragon in new[] { "BRM_004", "AT_123" }) {
            game = Fresh(); me = game.CurrentPlayer; op = me.Opponent;
            chill = Summon(me, id);
            a = Summon(me, "AT_102"); b = Summon(op, "AT_102");
            Generic.DrawCard(me, Cards.FromId(dragon));
            int myHero = me.Hero.Health, opHero = op.Hero.Health;
            Kill(game, chill);
            Check(id, a.Damage == 3 && b.Damage == 3, "holding " + dragon + ": did not deal 3 to all minions");
            Check(id, me.Hero.Health == myHero && op.Hero.Health == opHero, "hit a hero");
        }
        // Only its owner's hand counts.
        game = Fresh(); me = game.CurrentPlayer; op = me.Opponent;
        chill = Summon(me, id); a = Summon(op, "AT_102");
        Generic.DrawCard(op, Cards.FromId("BRM_004"));
        Kill(game, chill);
        Check(id, a.Damage == 0, "counted a Dragon in the opponent's hand");
        Console.WriteLine("PASS era Chillmaw");
    }

    // Deathrattle: Joust (a random minion from each deck; strictly higher Cost wins, no minion loses) - if you win, return this to your hand.
    private static void SkeletonKnight()
    {
        const string id = "AT_128";
        var cases = new (string Mine, string Theirs, bool Win)[] {
            ("AT_102", "FP1_001", true),    // 7 vs 1
            ("FP1_001", "AT_102", false),   // 1 vs 7
            ("AT_102", "AT_102", false),    // tie loses
            ("AT_102", null, true),         // the opponent has no minion
            (null, "FP1_001", false),       // you have no minion
        };
        foreach (var (mine, theirs, win) in cases) {
            var game = Fresh(); var me = game.CurrentPlayer; var op = me.Opponent;
            Stats(game, id, 6, 7, 4);
            ClearDeck(me); ClearDeck(op);
            if (mine != null) ToDeck(me, mine);
            if (theirs != null) ToDeck(op, theirs);
            ToDeck(me, "AT_064"); ToDeck(op, "AT_064");   // a spell is never a jouster
            var knight = Summon(me, id);
            knight.AttackDamage += 3;
            Kill(game, knight);
            bool returned = me.HandZone.Count == 1 && me.HandZone[0].Card.Id == id;
            Check(id, returned == win, $"{mine ?? "none"} vs {theirs ?? "none"}: returned={returned}, expected {win}");
            if (returned) {
                var back = (Minion)me.HandZone[0];
                Check(id, back.AttackDamage == 7 && back.Health == 4 && back.Cost == 6, "returned with changed stats");
            }
            Check(id, me.DeckZone.Count == (mine != null ? 2 : 1) && op.DeckZone.Count == (theirs != null ? 2 : 1), "a joust changed a deck");
        }
        Console.WriteLine("PASS era The Skeleton Knight");
    }

    // When you draw this, deal 1 damage to your minions (not the enemy's, not heroes). No minion type in 2015.
    private static void SeaReaver()
    {
        const string id = "AT_130";
        var game = Fresh(); var me = game.CurrentPlayer; var op = me.Opponent;
        Stats(game, id, 6, 6, 7);
        Check(id, ClassicMatchCatalog.Resolve(game, Cards.FromId(id)).Races.Count == 0, "has a minion type");
        var mine = new[] { Summon(me, "AT_102"), Summon(me, "AT_102") };
        var theirs = Summon(op, "AT_102");
        ClearDeck(me); ToDeck(me, id);
        int myHero = me.Hero.Health, opHero = op.Hero.Health;
        var drawn = Generic.Draw(me);
        Check(id, drawn?.Card.Id == id && drawn.Zone == me.HandZone, "was not drawn to hand");
        Check(id, mine.All(m => m.Damage == 1) && theirs.Damage == 0, "did not deal 1 to its owner's minions only");
        Check(id, me.Hero.Health == myHero && op.Hero.Health == opHero, "hit a hero");
        Play(game, drawn);
        Check(id, mine.All(m => m.Damage == 1), "triggered again when played");
        Console.WriteLine("PASS era Sea Reaver");
    }
}
