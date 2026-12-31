using System;
using System.Collections.Generic;
using System.Linq;

public static partial class DeckPlans
{
    internal const string Miracle = "npc-classic-miracle-rogue", Savage = "npc-classic-savage-combo",
        Freeze = "npc-classic-alexstrasza-freeze", Handlock = "npc-classic-molten-handlock";

    // The era through The League of Explorers' lists of the same archetypes play the same hand-written plans (on the era
    // bench they helped Freeze and Handlock). The era's warlock is Renolock since the League of Explorers lists: it keeps
    // its derived plan, as the Handlock plan holds its hand for giants and never plans Reno Jackson. The Year of the
    // Kraken's Freeze Mage and Combo Druid play the same plans.
    internal static string ClassicArchetype(string deckId)
    {
        switch (deckId)
        {
            // The era's Miracle list keeps its derived plan: on the 2026-12-18 bench the Launch overlay lost all 12 of its games.
            case Miracle: return Miracle;
            case Savage: case "npc-classic-tgt-combo-druid": case "npc-kraken-combo-druid": return Savage;
            case Freeze: case "npc-classic-tgt-freeze-mage": case "npc-kraken-freeze-mage": return Freeze;
            case Handlock: return Handlock;
            default: return null;
        }
    }

    internal static DeckPlan ClassicOverlay(string deckId)
    {
        string[] keeps;
        CardRoleEntry[] roles;
        switch (ClassicArchetype(deckId))
        {
            case Miracle:
                keeps = new[] { "VAN_CS2_072", "VAN_CS2_074", "VAN_EX1_134", "VAN_EX1_095" };
                roles = new[] { new CardRoleEntry("VAN_EX1_095", CardRole.Refill), new CardRoleEntry("VAN_EX1_116", CardRole.Finisher) };
                break;
            case Savage:
                keeps = new[] { "VAN_EX1_169", "VAN_CS2_013", "VAN_EX1_154", "VAN_EX1_556" };
                roles = new[] { new CardRoleEntry("VAN_EX1_571", CardRole.Finisher), new CardRoleEntry("VAN_CS2_011", CardRole.Finisher) };
                break;
            case Freeze:
                // Later lists drop Novice Engineer for Mad Scientist and keep Arcane Intellect; a keep the list lacks is inert.
                keeps = new[] { "VAN_EX1_015", "VAN_EX1_096", "VAN_NEW1_021", "VAN_CS2_024", "FP1_004", "VAN_CS2_023" };
                roles = new[] { new CardRoleEntry("VAN_EX1_561", CardRole.Finisher), new CardRoleEntry("VAN_EX1_295", CardRole.Shield) };
                break;
            case Handlock:
                keeps = new[] { "VAN_EX1_105", "VAN_EX1_043", "VAN_EX1_045", "VAN_EX1_058" };
                roles = new[] { new CardRoleEntry("VAN_EX1_620", CardRole.Payoff), new CardRoleEntry("VAN_EX1_105", CardRole.Payoff) };
                break;
            default: return null;
        }
        // Keep the derived plan id so telemetry, saved deck versions and the pilot all resolve the same overlay.
        return new DeckPlan("auto:" + deckId, deckId, null, keeps.Select(id => new MulliganRule(id)), roles,
            null, null, null, null, null, null, null);
    }

    // Only the acting seat's hand and public board, life and mana enter these positional values.
    // The engine search still establishes lethal, including taunts, secrets, board space and mana costs.
    internal static double ClassicPosition(string deckId, FairPlayer own, FairPlayer enemy, IReadOnlyList<FairCard> hand,
        IEnumerable<FairCard> secrets, bool afterReply = false)
    {
        bool Has(string id) => hand.Any(c => c.CardId == id);
        switch (ClassicArchetype(deckId))
        {
            case Miracle:
                double draw = own.Board.Any(c => c.CardId == "VAN_EX1_095")
                    ? Math.Min(3, hand.Count(c => c.Type == SabberStoneCore.Enums.CardType.SPELL && c.Cost <= own.Mana)) * 1.5 : 0;
                return draw + (Has("VAN_EX1_116") && Has("VAN_EX1_144") ? 3 : 0);
            case Savage:
                if (!Has("VAN_EX1_571") || !Has("VAN_CS2_011")) return 0;
                int treants = Math.Min(3, 7 - own.Board.Count);
                int burst = 4 * treants + RoarFaceDamage(own.Hero) + own.Board.Sum(RoarFaceDamage);
                return own.BaseMana >= 8 && enemy.Hero.Health + enemy.Hero.Armor <= burst
                    && !enemy.Board.Any(c => c.Taunt) ? 5 : 2;
            case Freeze:
                bool block = secrets.Any(c => c.CardId == "VAN_EX1_295");
                int nextMana = Math.Max(0, Math.Min(10, own.BaseMana + 1) - own.OverloadOwed);
                int spellPower = SpellPower(own);
                int damage = MageBurn(hand, 0, nextMana, 0, false, spellPower);
                int target = enemy.Hero.Health + enemy.Hero.Armor;
                int gap = Math.Max(0, target - damage);
                int exposure = enemy.Board.Where(c => !c.Frozen && !c.CantAttack && !c.CantAttackHeroes && !c.Untouchable)
                    .Sum(c => c.Attack * c.AttackLimit) + (enemy.Hero.Frozen ? 0 : enemy.Weapon?.Attack ?? 0);
                // Ragnaros still fires on a frozen board. Count the face hit conservatively.
                exposure += 8 * enemy.Board.Count(c => c.CardId == "VAN_EX1_298" && c.CantAttack);
                bool survives = block || own.Hero.Health + own.Hero.Armor > exposure;
                // Preserve removal at high enemy life. Once the target is in range, value
                // damage already dealt as well as a mana-feasible follow-up from hand.
                double pressure = survives ? 1.6 * Math.Max(0, 16 - target) : 0;
                double finish = survives && damage > 0 ? 1.5 * Math.Max(0, 8 - gap) : 0;
                if (survives && gap == 0 && damage > 0) finish += 14;
                return pressure + finish + (block ? (own.Hero.Health <= 15 ? 5 : 2) : 0)
                    + (Has("VAN_EX1_561") && target > 15 && damage > 0 ? 2 : 0)
                    + (Has(Doomsayer) && Has("VAN_CS2_026") ? 4 : 0) + DoomsayerSwing(own, enemy, afterReply);
            case Handlock:
                int incoming = enemy.Board.Where(c => !c.Frozen).Sum(c => c.Attack) + (enemy.Weapon?.Attack ?? 0);
                if (own.Hero.Health + own.Hero.Armor <= incoming + 3 && !own.Board.Any(c => c.Taunt)) return -6;
                double tap = own.BaseMana <= 4 && own.Hero.Health > incoming + 8
                    && (Has("VAN_EX1_105") || Has("VAN_EX1_043")) ? Math.Min(8, hand.Count) * .8 : 0;
                bool cheapGiant = hand.Any(c => c.CardId == "VAN_EX1_620" && c.Cost <= own.Mana);
                return tap + (cheapGiant && (Has("VAN_EX1_058") || Has("VAN_EX1_093")) ? 3 : 0);
            default: return 0;
        }
    }

    private const string Doomsayer = "VAN_NEW1_021";

    // Doomsayer destroys every minion at the start of its owner's next turn, which a one-turn search never reaches: it was
    // priced as a plain 0/7 and played alone into boards that killed it (104 of 110 plays on the 2026-12-23 bench, Frost Nova
    // beside it in 6). If it outlives the attacks the enemy board still has, both boards go; if not, it only soaked damage.
    private static double DoomsayerSwing(FairPlayer own, FairPlayer enemy, bool afterReply)
    {
        var doom = own.Board.FirstOrDefault(c => c.CardId == Doomsayer
            && !(c.Tags.TryGetValue(SabberStoneCore.Enums.GameTag.SILENCED, out int silenced) && silenced != 0));
        if (doom == null) return 0;
        // On the owner's turn Exhausted is left over from the enemy's last turn; after the reply it means the attack is spent.
        bool Ready(FairCard c) => !c.Frozen && !c.CantAttack && !c.Untouchable && !(afterReply && c.Exhausted);
        int incoming = enemy.Board.Where(Ready).Sum(c => c.Attack * c.AttackLimit)
            + (enemy.Hero.Frozen || afterReply && enemy.Hero.Exhausted ? 0 : enemy.Weapon?.Attack ?? 0);
        if (incoming >= doom.Health) return -6;
        double Body(FairCard c) => c.Untouchable ? 0 : 2 + 1.1 * c.Attack + c.Health + .6 * c.Cost;
        return .8 * (enemy.Board.Sum(Body) - own.Board.Where(c => c != doom).Sum(Body));
    }

    private static int SpellPower(FairPlayer own) => own.Board.Where(c => !c.Untouchable).Sum(c =>
        c.Tags.TryGetValue(SabberStoneCore.Enums.GameTag.SPELLPOWER, out int power) ? power : SabberStoneCore.Model.Cards.FromId(c.CardId).SpellPower);

    private static int RoarFaceDamage(FairCard c)
    {
        if (c.Frozen || c.Exhausted || c.CantAttack || c.CantAttackHeroes || c.RushOnly || c.Untouchable) return 0;
        return (c.Attack + 2) * Math.Max(0, c.AttackLimit - c.AttacksThisTurn);
    }

    // Enumerate only affordable direct-damage spells. A first Ice Lance can prime another
    // when Frostbolt is absent. Never assume a hero stays frozen through its own turn.
    private static int MageBurn(IReadOnlyList<FairCard> hand, int start, int mana, int lances, bool frostbolt, int spellPower)
    {
        int best = Math.Max(0, lances - (frostbolt ? 0 : 1)) * (4 + spellPower);
        for (int i = start; i < hand.Count; i++) {
            var card = hand[i];
            if (card.Cost > mana) continue;
            int hit;
            switch (card.CardId) {
                case "VAN_CS2_029": hit = 6; break;
                case "VAN_EX1_279": hit = 10; break;
                case "VAN_CS2_024": hit = 3; break;
                case "LOE_002": hit = 3; break;       // Forgotten Torch
                case "LOE_002t": hit = 6; break;      // Roaring Torch
                case "VAN_CS2_031": hit = 0; break;
                default: continue;
            }
            int rest = MageBurn(hand, i + 1, mana - card.Cost, lances + (hit == 0 ? 1 : 0),
                frostbolt || card.CardId == "VAN_CS2_024", spellPower);
            best = Math.Max(best, rest + (hit == 0 ? 0 : hit + spellPower));
        }
        return best;
    }
}
