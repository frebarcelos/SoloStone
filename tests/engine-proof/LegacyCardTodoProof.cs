using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

// Issues #510/#511/#512, the three legacy-card TODOs: Festeroot Hulk's friendly-attack trigger, Mindgames'
// Shadow of Nothing fallback, and Stargazer Luna's right-most hand glow (LUNAHIGHLIGHTHINT hand aura).
internal static class LegacyCardTodoProof
{
    private static void Check(bool value, string message) => Core2026Proof.Check(value, "legacy card todos: " + message);

    [GroupProof("legacy-card-todos", ProofKind.Cards)]
    internal static void Run()
    {
        FesterootHulk();
        Mindgames();
        StargazerLuna();
        OwnSideOnly();
    }

    private static Game Fixture()
    {
        var game = new Game(new GameConfig { RandomSeed = 5, StartPlayer = 1, Shuffle = false, SkipMulligan = true,
            History = true, Logging = false, Player1HeroClass = CardClass.PRIEST, Player2HeroClass = CardClass.MAGE,
            Player1Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 30).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 30).ToList(), FormatType = FormatType.FT_WILD });
        game.StartGame();
        var owner = game.Player1;
        while (owner.HandZone.Count > 0) owner.SetasideZone.Add(owner.HandZone.Remove(owner.HandZone[0]));
        owner.BaseMana = 10;
        owner.UsedMana = 0;
        return game;
    }

    private static void EmptyDeck(Controller player)
    {
        while (player.DeckZone.Count > 0) player.SetasideZone.Add(player.DeckZone.Remove(player.DeckZone[0]));
    }

    // "Whenever you ..." cards react to their own controller only: a copy on the other side of the board (Mirror Entity on
    // Steward of Darkshire) must ignore what its opponent summons, casts, plays, draws or shuffles.
    private static void OwnSideOnly()
    {
        void Case(string id, Action<Game, Controller> act, Func<Controller, Minion, int> read, int own)
        {
            foreach (bool mine in new[] { true, false }) {
                var game = Fixture();
                var p = game.Player1;
                var watcher = Summon(mine ? p : p.Opponent, id);
                int before = read(watcher.Controller, watcher);
                act(game, p);
                int change = read(watcher.Controller, watcher) - before;
                Check(change == (mine ? own : 0), id + (mine ? ": its controller's action changed " : ": the opponent's action changed ") + change);
            }
        }
        int Shields(Controller c, Minion w) => w.Game.Player1.BoardZone.Count(m => m.HasDivineShield);
        void Bolt(Game g, Controller p) => Play(g, p, "EX1_238", p.Opponent.Hero);
        void Shuffle(Game g, Controller p) => Play(g, p, "LOE_002", p.Opponent.Hero); // Forgotten Torch
        void DrawBeast(Game g, Controller p) =>
            SabberStoneCore.Actions.Generic.Draw(p, Entity.FromCard(p, Cards.FromId("CS2_171"), zone: p.DeckZone));

        Case("OG_310", (g, p) => Play(g, p, "CS2_168"), Shields, 1);
        Case("EX1_258", Bolt, (c, w) => w.AttackDamage, 1);
        Case("TRL_131", Bolt, (c, w) => c.BoardZone.Count, 1);
        Case("DAL_049", (g, p) => Play(g, p, "CS2_168"), (c, w) => c.HandZone.Count, 1);
        Case("DAL_607", DrawBeast, (c, w) => c.BoardZone.Count, 1);
        Case("TRL_405", DrawBeast, (c, w) => w.Game.Player1.HandZone.OfType<Minion>().Sum(m => m.AttackDamage - m.Card.ATK), 2);
        Case("DAL_719", Shuffle, (c, w) => c.HandZone.Count, 1);
        Case("BOT_103", (g, p) => { Add(p, "CS2_182"); Play(g, p, "CS2_171"); }, (c, w) => c.DeckZone.Count + (c == w.Game.Player1 ? 2 : 0), -1);

        var weapon = Fixture();
        Play(weapon, weapon.Player1, "TRL_360");
        var hit = (Minion)Play(weapon, weapon.Player1, "CS2_182");
        End(weapon);
        var spared = (Minion)Play(weapon, weapon.Player2, "CS2_182");
        Check(hit.Damage == 1 && spared.Damage == 0, "TRL_360 damages only the minions its controller plays: " + hit.Damage + "/" + spared.Damage);
        Console.WriteLine("PASS legacy-card-todos own side only: nine 'whenever you' cards ignore the opponent");
    }

    // #510: "After a friendly minion attacks, gain +1 Attack." - every friendly minion attack counts (the Hulk's
    // own included), and neither hero attacks nor enemy minions count. The grow is the GIL_655e enchantment.
    private static void FesterootHulk()
    {
        var game = Fixture();
        var p = game.Player1;
        var hulk = Summon(p, "GIL_655");
        Check(hulk.AttackDamage == 2, "Festeroot Hulk starts at 2 Attack");
        Check(hulk.ActivatedTrigger != null, "the friendly-attack trigger is active");
        var ally = Summon(p, "CS2_182");
        var enemy = Summon(p.Opponent, "CS2_182");

        Attack(game, ally, p.Opponent.Hero);
        Check(hulk.AttackDamage == 3 && hulk.AppliedEnchantments.Any(e => e.Card.Id == "GIL_655e"),
            "a friendly minion attack grows Festeroot Hulk via GIL_655e");
        Attack(game, hulk, p.Opponent.Hero);
        Check(hulk.AttackDamage == 4, "Festeroot Hulk grows from its own attack");

        p.Hero.AddWeapon((Weapon)Entity.FromCard(p, Cards.FromId("CS2_106")));
        Check(game.Process(HeroAttackTask.Any(p, p.Opponent.Hero)), "the hero attack is accepted");
        Check(hulk.AttackDamage == 4, "a friendly hero attack does not grow Festeroot Hulk");

        Check(game.Process(EndTurnTask.Any(p)), "pass to the opponent");
        Attack(game, enemy, p.Hero);
        Check(hulk.AttackDamage == 4, "an enemy minion's attack does not grow Festeroot Hulk");

        var restored = Game.LoadSnapshotWithPools(game.SaveSnapshot(), game.OfflinePools);
        Check(((Minion)restored.IdEntityDic[hulk.Id]).AttackDamage == 4, "Grown enchantments persist in a snapshot");
        Console.WriteLine("PASS legacy-card-todos GIL_655: allied/self attacks grow it; hero and enemy attacks do not");
    }

    // #511: Mindgames copies a random opposing deck minion (without its Battlecry, deck unchanged) and falls back
    // to the 0/1 EX1_345t Shadow of Nothing when the opposing deck holds no minion - empty or spells only.
    // Classic ("VAN_EX1_345") shares this one EX1_345 definition: no separate classic implementation exists.
    private static void Mindgames()
    {
        var game = Fixture();
        var p = game.Player1;
        var enemy = p.Opponent;
        EmptyDeck(enemy);
        Entity.FromCard(enemy, Cards.FromId("EX1_015"), zone: enemy.DeckZone);  // Novice Engineer, 1/1
        for (int i = 0; i < 3; i++) Entity.FromCard(enemy, Cards.FromId("CS2_029"), zone: enemy.DeckZone);
        Play(game, p, "EX1_345");
        var copied = (Minion)p.BoardZone.Single();
        Check(copied.Card.Id == "EX1_015" && copied.AttackDamage == 1 && copied.Health == 1 && copied.Damage == 0
            && p.HandZone.Count == 0, "Mindgames copies the deck minion without its Battlecry");
        Check(enemy.DeckZone.Count == 4 && enemy.DeckZone.Count(c => c.Card.Id == "EX1_015") == 1
            && enemy.DeckZone.Count(c => c.Card.Id == "CS2_029") == 3,
            "the original minion stays in the opponent's deck");

        game = Fixture();
        p = game.Player1;
        enemy = p.Opponent;
        EmptyDeck(enemy);
        for (int i = 0; i < 3; i++) Entity.FromCard(enemy, Cards.FromId("CS2_029"), zone: enemy.DeckZone);
        Play(game, p, "EX1_345");
        var shadow = (Minion)p.BoardZone.Single();
        Check(shadow.Card.Id == "EX1_345t" && shadow.AttackDamage == 0 && shadow.Health == 1,
            "a spell-only opposing deck summons the 0/1 Shadow of Nothing");

        game = Fixture();
        p = game.Player1;
        EmptyDeck(p.Opponent);
        Play(game, p, "EX1_345");
        shadow = (Minion)p.BoardZone.Single();
        Check(shadow.Card.Id == "EX1_345t" && shadow.AttackDamage == 0 && shadow.Health == 1,
            "an empty opposing deck summons the 0/1 Shadow of Nothing");
        Console.WriteLine("PASS legacy-card-todos EX1_345: minion copy without Battlecry; Shadow of Nothing on spell-only and empty decks");
    }

    // #512: while Stargazer Luna is on board the right-most hand card carries LUNAHIGHLIGHTHINT=1, the rest 0;
    // the glow follows draws and plays, and clears when Luna dies or is silenced. Her right-most-play draw
    // trigger keeps working, and the glow reaches the engine power history for the client.
    private static void StargazerLuna()
    {
        var game = Fixture();
        var p = game.Player1;
        foreach (string id in new[] { "CS2_171", "CS2_182", "CS2_179" }) Add(p, id);
        Check(p.HandZone.Count == 3, "the fixture hand holds three cards");
        var luna = Summon(p, "BOT_103");

        IPlayable RightMost() => p.HandZone[p.HandZone.Count - 1];
        int GlowCount() => p.HandZone.Count(c => c[GameTag.LUNAHIGHLIGHTHINT] == 1);

        Check(RightMost()[GameTag.LUNAHIGHLIGHTHINT] == 1 && GlowCount() == 1,
            "the right-most hand card glows while Luna is on board");
        Check(game.PowerHistory.Last.OfType<PowerHistoryTagChange>().Any(t => t.EntityId == RightMost().Id
            && t.Tag == GameTag.LUNAHIGHLIGHTHINT && t.Value == 1), "the glow reaches the power history");

        var previous = RightMost();
        Add(p, "CS2_171");
        game.DeathProcessingAndAuraUpdate();
        Check(previous[GameTag.LUNAHIGHLIGHTHINT] == 0 && RightMost()[GameTag.LUNAHIGHLIGHTHINT] == 1 && GlowCount() == 1,
            "a draw moves the glow to the new right-most card");

        int handBefore = p.HandZone.Count;
        PlayEntity(game, p, RightMost());
        Check(p.HandZone.Count == handBefore, "playing the right-most card draws exactly one replacement (Luna's trigger)");
        Check(RightMost()[GameTag.LUNAHIGHLIGHTHINT] == 1 && GlowCount() == 1,
            "the glow follows the replacement card after the play");

        var restored = Game.LoadSnapshotWithPools(game.SaveSnapshot(), game.OfflinePools);
        var restoredHand = restored.Player1.HandZone;
        Check(restoredHand.Count == p.HandZone.Count
            && restoredHand.Count(c => c[GameTag.LUNAHIGHLIGHTHINT] == 1) == 1
            && restoredHand.Last()[GameTag.LUNAHIGHLIGHTHINT] == 1,
            "the glow survives a snapshot round-trip");
        restored.DeathProcessingAndAuraUpdate();
        Check(restoredHand.Last()[GameTag.LUNAHIGHLIGHTHINT] == 1
            && restoredHand.Count(c => c[GameTag.LUNAHIGHLIGHTHINT] == 1) == 1,
            "the restored aura renews onto the right-most card");

        Kill(game, luna);
        Check(GlowCount() == 0 && p.HandZone.All(c => c[GameTag.LUNAHIGHLIGHTHINT] == 0),
            "the glow clears when Luna dies");

        luna = Summon(p, "BOT_103");
        game.DeathProcessingAndAuraUpdate();
        Check(RightMost()[GameTag.LUNAHIGHLIGHTHINT] == 1 && GlowCount() == 1, "a fresh Luna glows the right-most card again");
        luna.Silence();
        game.DeathProcessingAndAuraUpdate();
        Check(GlowCount() == 0 && p.HandZone.All(c => c[GameTag.LUNAHIGHLIGHTHINT] == 0),
            "the glow clears when Luna is silenced");

        var opponent = Summon(p.Opponent, "BOT_103");
        game.DeathProcessingAndAuraUpdate();
        Check(p.Opponent.HandZone.Count(c => c[GameTag.LUNAHIGHLIGHTHINT] == 1) == 1
            && p.Opponent.HandZone.Last()[GameTag.LUNAHIGHLIGHTHINT] == 1,
            "the opponent's own Luna glows only the opponent's hand");
        Kill(game, opponent);
        game.DeathProcessingAndAuraUpdate();
        Check(p.Opponent.HandZone.All(c => c[GameTag.LUNAHIGHLIGHTHINT] == 0), "the opponent's glow clears with their Luna");
        Console.WriteLine("PASS legacy-card-todos BOT_103: right-most glow follows draws/plays, clears on death and silence, draw trigger intact");
    }
}
