using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets
{
    /// <summary>
    /// Each card that plays differently in the Year of the Kraken Standard than its definition does now. The era is the
    /// Standard of 5 April 2017 without the October 2016 changes (6.1.3.14830 and 6.2.0.15181, by the owner's choice on
    /// 2026-12-23): the Classic and Basic printings as the League of Explorers era plays them (TgtEraRules) with the Standard
    /// launch nerfs of 5.0.0.12574 (24 April 2016), Blackrock Mountain, The Grand Tournament and The League of Explorers as
    /// that era plays them, and Whispers of the Old Gods, One Night in Karazhan and Mean Streets of Gadgetzan with the
    /// 7.1.0.17720 nerfs (28 February 2017) and without every later change.
    /// Sources: the patch notes and the "Patch changes" section of each card on hearthstone.wiki.gg. Every collectible card of
    /// the three 2016 sets was checked there. Wording-only changes ("Lifesteal", "Poisonous", "Overheal", targeting text)
    /// play the same and are not listed.
    /// </summary>
    internal static class KrakenEraRules
    {
        // Cards of the era's sets it leaves out, each with the reason.
        internal static readonly HashSet<string> Excluded = new HashSet<string>(StringComparer.Ordinal) {
            // Cursed Blade: the engine has no hero damage multiplier (as in TgtEraRules).
            "LOE_118",
        };

        // Minion types the era did not have yet: Elemental (2017), Undead and Naga (2022), Draenei (2024), Quilboar (2019),
        // and Patches the Pirate's Demon (2022). The Scarab token was a Beast from 4.2.0.12051 (March 2016), which the League
        // of Explorers era takes away.
        private static readonly Dictionary<string, Race[]> EraRaces = new Dictionary<string, Race[]>(StringComparer.Ordinal) {
            ["LOE_009t"] = new[] { Race.BEAST },
            ["OG_031a"] = new Race[0], ["OG_120"] = new Race[0], ["OG_138"] = new Race[0], ["OG_149"] = new Race[0],
            ["OG_195c"] = new Race[0], ["OG_209"] = new Race[0], ["OG_221"] = new Race[0], ["OG_229"] = new Race[0],
            ["OG_248"] = new Race[0], ["OG_335"] = new Race[0], ["KAR_036"] = new Race[0],
            ["CFM_063"] = new Race[0], ["CFM_120"] = new Race[0], ["CFM_308"] = new Race[0], ["CFM_341"] = new Race[0],
            ["CFM_606"] = new Race[0], ["CFM_606t"] = new Race[0], ["CFM_610"] = new Race[0], ["CFM_636"] = new Race[0],
            ["CFM_637"] = new[] { Race.PIRATE }, ["CFM_651"] = new[] { Race.PIRATE }, ["CFM_688"] = new Race[0],
            ["CFM_715"] = new Race[0], ["CFM_760"] = new Race[0], ["CFM_808"] = new Race[0], ["CFM_809"] = new Race[0],
            ["CFM_810"] = new Race[0],
        };

        // Cost, attack and health on 5 April 2017; null keeps the value the card has (or the League of Explorers era's).
        private static readonly Dictionary<string, (int? Cost, int? Attack, int? Health)> EraStats =
            new Dictionary<string, (int?, int?, int?)>(StringComparer.Ordinal) {
            // Standard launch, 5.0.0.12574 (24 April 2016).
            ["VAN_CS2_084"] = (1, null, null),      // Hunter's Mark
            ["VAN_CS2_203"] = (3, null, null),      // Ironbeak Owl
            ["VAN_CS2_233"] = (4, null, null),      // Blade Flurry
            ["VAN_EX1_005"] = (5, null, null),      // Big Game Hunter
            ["VAN_EX1_029"] = (null, 1, null),      // Leper Gnome
            ["VAN_EX1_089"] = (null, 4, 4),         // Arcane Golem
            ["VAN_EX1_166"] = (null, null, 2),      // Keeper of the Grove
            ["VAN_EX1_571"] = (5, null, null),      // Force of Nature
            ["VAN_EX1_620"] = (25, null, null),     // Molten Giant
            ["VAN_NEW1_019"] = (null, 2, null),     // Knife Juggler
            // Mean Streets of Gadgetzan and One Night in Karazhan, 7.1.0.17720 (28 February 2017).
            ["CFM_325"] = (null, null, 1),          // Small-Time Buccaneer
            ["KAR_063"] = (2, null, null),          // Spirit Claws
            // Whispers of the Old Gods, changed after April 2017.
            ["OG_044"] = (null, null, 5),           // Fandral Staghelm, 32.0.0.217964
            ["OG_044a"] = (5, 4, 6),                // Druid of the Claw with both forms (Fandral), the Classic forms combined
            ["OG_131"] = (null, 4, 6),              // Twin Emperor Vek'lor, 27.2.0.183876
            ["OG_162"] = (null, null, 1),           // Disciple of C'Thun, 27.2.0.183876
            ["OG_202"] = (null, null, 3),           // Mire Keeper, 27.2.0.183876
            ["OG_282"] = (9, null, null),           // Blade of C'Thun, 27.2.0.183876 and 27.4.2.186852
            ["OG_295"] = (5, null, null),           // Cult Apothecary, 27.2.0.183876
            ["OG_301"] = (7, null, null),           // Ancient Shieldbearer, 27.2.0.183876
            ["OG_310"] = (null, 3, null),           // Steward of Darkshire, 27.2.0.183876
            ["OG_313"] = (3, 2, 2),                 // Addled Grizzly, 27.2.0.183876
            // One Night in Karazhan, changed after April 2017.
            ["KAR_009"] = (null, null, 1),          // Babbling Book, 26.0.0.170824
            ["KAR_021"] = (4, null, null),          // Wicked Witchdoctor, 27.2.0.183876
            ["KAR_057"] = (6, null, null),          // Ivory Knight, 27.2.0.183876
            ["KAR_062"] = (null, 1, null),          // Netherspite Historian, 32.0.0.217964
            ["KAR_065"] = (6, 5, 5),                // Menagerie Warden, 20.0.0.77662 and 27.2.0.183876
            ["KAR_076"] = (7, null, null),          // Firelands Portal, 27.2.0.183876 (text below)
            ["KAR_077"] = (4, null, null),          // Silvermoon Portal, 27.2.0.183876
            ["KAR_089"] = (1, null, null),          // Malchezaar's Imp, 34.0.2.231191
            ["KAR_091"] = (5, null, null),          // Ironforge Portal, 27.2.0.183876
            ["KAR_114"] = (4, null, null),          // Barnes, 15.0.4.33402
            ["KAR_205"] = (null, null, 3),          // Silverware Golem, 27.2.0.183876
            // Mean Streets of Gadgetzan, changed after April 2017.
            ["CFM_061"] = (null, 3, null),          // Jinyu Waterspeaker, 27.2.2.184727
            ["CFM_312"] = (7, null, null),          // Jade Chieftain, 27.2.0.183876
            ["CFM_334"] = (1, null, null),          // Smuggler's Crate, 27.2.0.183876
            ["CFM_336"] = (null, 3, null),          // Shaky Zipgunner, 27.2.0.183876
            ["CFM_343"] = (6, null, null),          // Jade Behemoth, 27.2.0.183876
            ["CFM_344"] = (null, 2, 4),             // Finja, the Flying Star, 32.0.0.217964
            ["CFM_631"] = (4, null, null),          // Brass Knuckles, 27.2.0.183876
            ["CFM_639"] = (5, null, null),          // Grimestreet Enforcer, 27.2.0.183876
            ["CFM_662"] = (6, null, null),          // Dragonfire Potion, 27.4.2.186852
            ["CFM_665"] = (null, null, 3),          // Worgen Greaser, 23.0.0.135540 and 27.2.0.183876
            ["CFM_691"] = (2, null, null),          // Jade Swarmer, 27.2.0.183876
            ["CFM_750"] = (null, 7, null),          // Krul the Unshackled, 27.2.0.183876
            ["CFM_754"] = (4, null, null),          // Grimy Gadgeteer, 27.2.0.183876
            ["CFM_756"] = (null, 2, null),          // Alley Armorsmith, 27.2.0.183876
            ["CFM_760"] = (null, 5, null),          // Kabal Crystal Runner, 27.2.0.183876
        };

        // Rules text on 5 April 2017 where the effect itself differs.
        private static readonly Dictionary<string, string> EraText = new Dictionary<string, string>(StringComparer.Ordinal) {
            ["VAN_CS2_233"] = "Destroy your weapon and deal its damage to all enemy minions.",
            ["VAN_EX1_089"] = "<b>Battlecry:</b> Give your opponent a Mana Crystal.",
            ["VAN_EX1_571"] = "Summon three 2/2 Treants.",
            ["VAN_NEW1_008"] = "<b>Choose One -</b> Draw a card; or Restore #5 Health.",
            ["VAN_NEW1_008a"] = "Draw a card.",
            ["VAN_NEW1_014"] = "<b>Battlecry:</b> Give a friendly minion <b>Stealth</b> until your next turn.",
            ["OG_044"] = "Your <b>Choose One</b> cards have both effects combined.",
            ["OG_044a"] = "<b>Charge</b>\n<b>Taunt</b>",
            ["OG_116"] = "Deal $9 damage randomly split among ALL characters.",
            ["OG_313"] = "After you summon a minion, give it +1/+1.",
            ["KAR_076"] = "Deal $5 damage. Summon a random 5-Cost minion.",
            ["CFM_637"] = "<b>Charge</b>\nAfter you play a Pirate, summon this minion from your deck.",
        };

        // Cards whose behaviour is rewritten below (the rest change by data alone).
        private static readonly string[] Scripted = {
            "VAN_CS2_233", "VAN_EX1_089", "VAN_EX1_571", "VAN_EX1_tk9", "VAN_NEW1_008a", "VAN_NEW1_014",
            "OG_044a", "OG_116", "OG_313", "KAR_076", "CFM_020", "CFM_020e", "CFM_637", "CFM_690",
        };

        internal static IEnumerable<string> Changed =>
            EraRaces.Keys.Concat(EraStats.Keys).Concat(EraText.Keys).Concat(Scripted).Distinct(StringComparer.Ordinal)
                .OrderBy(id => id, StringComparer.Ordinal);

        internal static void Apply(Card card, IReadOnlyDictionary<string, Card> cards)
        {
            if (EraStats.TryGetValue(card.Id, out var stats))
            {
                if (stats.Cost.HasValue) card.SetPrintedCost(stats.Cost.Value);
                if (stats.Attack.HasValue || stats.Health.HasValue)
                    card.SetPrintedStats(stats.Attack ?? card.ATK, stats.Health ?? card.Health);
            }
            if (EraRaces.TryGetValue(card.Id, out var races))
                card.SetPrintedRaces(races.Length == 0 ? Race.INVALID : races[0], races.Skip(1).ToArray());
            if (EraText.TryGetValue(card.Id, out string text)) card.Text = text;
            switch (card.Id)
            {
                // Blade Flurry after 5.0.0.12574: enemy minions only, as the card plays today.
                case "VAN_CS2_233":
                    card.Power = cards["CS2_233"].Power;
                    break;
                // Arcane Golem lost Charge in 5.0.0.12574.
                case "VAN_EX1_089":
                    card.SetPrintedCharge(false);
                    break;
                // Force of Nature's Treants no longer charge or die at the end of the turn (the Classic Treant token).
                case "VAN_EX1_571":
                    card.Power = new Power { PowerTask = new SummonTask(card: cards["VAN_EX1_tk9"], amount: 3) };
                    break;
                case "VAN_EX1_tk9":
                    card.Power = null;
                    break;
                // Ancient Teachings draws one card.
                case "VAN_NEW1_008a":
                    card.Power = new Power { PowerTask = new DrawTask() };
                    break;
                // Master of Disguise's Stealth lasts until its owner's next turn.
                case "VAN_NEW1_014":
                    card.Power = cards["NEW1_014"].Power;
                    card.SetPlayRequirements(new Dictionary<PlayReq, int>(cards["NEW1_014"].PlayRequirements));
                    break;
                // Druid of the Claw's combined form has Charge, as its Classic cat form, not today's Rush.
                case "OG_044a":
                    card.Rush = false;
                    card.Tags.Remove(GameTag.RUSH);
                    card.Tags.Remove((GameTag)1584);
                    card.SetPrintedCharge(true);
                    break;
                // Spreading Madness dealt 9 (13 since 27.2.0.183876).
                case "OG_116":
                    card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) => SplitHits.Inline(g, c, s,
                        SpellDamageRules.Amount((IPlayable)s, 9),
                        ComplexTask.DamageRandomTargets(1, EntityType.ALL, 1), deathProcessing: false)) };
                    break;
                // Addled Grizzly buffed every minion summoned after it, not only Beasts (27.2.0.183876).
                case "OG_313":
                    card.Power = new Power { Trigger = new Trigger(TriggerType.AFTER_SUMMON) {
                        TriggerSource = TriggerSource.MINIONS_EXCEPT_SELF,
                        SingleTask = new AddEnchantmentTask("OG_313e", EntityType.TARGET) } };
                    break;
                // Firelands Portal: 5 damage and a 5-Cost minion (6 and 6 since 27.2.0.183876).
                case "KAR_076":
                    card.Power = new Power { PowerTask = ComplexTask.Create(
                        new DamageTask(5, EntityType.TARGET, true),
                        ComplexTask.SummonRandomMinion(GameTag.COST, 5)) };
                    break;
                // Raza the Chained set the Hero Power to (0) (1 from 10.2.0.23180 to 16.6.0.43246).
                case "CFM_020":
                    card.Text = card.Text?.Replace("(1)", "(0)");
                    break;
                case "CFM_020e":
                    card.Power = new Power { Aura = new Aura(AuraType.HEROPOWER, Effects.SetCost(0)) };
                    break;
                // Patches the Pirate had Charge until 10.2.0.23180.
                case "CFM_637":
                    card.SetPrintedCharge(true);
                    break;
                // Jade Shuriken dealt 2 (3 since 27.2.0.183876).
                case "CFM_690":
                    card.Text = card.Text?.Replace("$3", "$2");
                    card.Power = new Power {
                        PowerTask = new DamageTask(2, EntityType.TARGET, true),
                        ComboTask = ComplexTask.Create(
                            new DamageTask(2, EntityType.TARGET, true),
                            ComplexTask.SummonJadeGolem(SummonSide.SPELL)) };
                    break;
                default:
                    return;
            }
            card.Implemented = true;
        }
    }
}
