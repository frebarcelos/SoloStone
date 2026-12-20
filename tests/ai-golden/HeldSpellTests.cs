using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static ReplyTests;

// held-spell-value and friendly-buffs. Era playtests 2026-12-19: the NPC priest cast Power Word: Shield on the player's
// Annoy-o-Tron only to draw a card, and an aggro hunter fired Arcane Shot at a 27-life face on an empty board.
public static class HeldSpellTests
{
    public static void TestFlagsRegistered()
    {
        foreach (string id in new[] { "held-spell-value", "friendly-buffs" }) {
            Check(AiFixes.Registered.Contains(id) && new AiFixes().On(id), id + ": default ON");
            Check(!new AiFixes(new[] { id }).On(id), id + ": can be disabled by id");
        }
    }

    public static void TestCardTextShapes()
    {
        foreach (string id in new[] { "CS2_004", "CS2_009", "CS2_073", "CS2_087", "CS2_092", "CS2_236", "EX1_371" })
            Check(CardText.BuffOnly(id), id + " is a pure buff");
        foreach (string id in new[] { "CS2_029", "DS1_185", "EX1_124", "CS2_062", "EX1_622" })
            Check(!CardText.BuffOnly(id), id + " is not a pure buff");
        Check(CardText.BurnDamage("DS1_185") == 2, "Arcane Shot holds 2 burn");
        Check(CardText.BurnDamage("CS2_029") == 6, "Fireball holds 6 burn");
        Check(CardText.BurnDamage("CS2_062") == 0, "an area spell is not held burn");
        Check(CardText.BurnDamage("CS2_004") == 0, "a buff is not burn");
    }

    public static void TestEnemyBuffTargetsDropped()
    {
        var g = Fixture(CardClass.PRIEST, CardClass.WARRIOR);
        Board(g, true, "CS2_182"); var enemy = Board(g, false, "CS2_120");
        Entity.FromCard(g.Player1, Cards.FromId("CS2_004"), zone: g.Player1.HandZone);
        var view = View(g);
        var shield = view.Facts.Own.Hand.Single(c => c.CardId == "CS2_004").EntityId;
        var legal = view.Actions.ToArray();
        Check(legal.Any(a => a.Type == PlayerTaskType.PLAY_CARD && a.Source == shield && a.Target == enemy.Id), "the client allows the enemy target");
        var kept = TurnBeam.DropEnemyBuffs(view.Facts, legal);
        Check(!kept.Any(a => a.Type == PlayerTaskType.PLAY_CARD && a.Source == shield && a.Target == enemy.Id), "a pure buff never targets an enemy minion");
        Check(kept.Any(a => a.Type == PlayerTaskType.PLAY_CARD && a.Source == shield), "the buff stays playable on our own minion");
        Check(kept.Length == legal.Length - 1, "nothing else is dropped");
    }
}
