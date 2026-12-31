using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets
{
    /// <summary>
    /// Each card that played differently on 12 November 2015 than its definition does now. Sources: the Hearthstone patch notes
    /// from June 2014 to the League of Explorers launch (1.1.0.6024 to 4.0.0.10833), and every later change to Naxx, GvG, BRM,
    /// TGT and LOE cards (hearthstone.wiki.gg card histories). The window from TGT to LOE changed one card, Warsong Commander
    /// (3.2.0.10604, 20 October 2015).
    /// Wording-only changes (keyword layout, "Lifesteal" for "restore that much Health to your hero", "Elusive", "Poisonous")
    /// play the same and are not listed.
    /// </summary>
    internal static class TgtEraRules
    {
        // Cards of those sets the era leaves out, each with the reason.
        internal static readonly HashSet<string> Excluded = new HashSet<string>(StringComparer.Ordinal) {
            // Cursed Blade: "Double all damage dealt to your hero" needs a hero damage multiplier applied after damage
            // redirection, which the engine does not have (LoeCardsGen leaves it unimplemented). Rarely played in 2015.
            "LOE_118",
        };

        // Minion types added after November 2015 (Undead 2022, Draenei 2024, Elemental 2017, Naga 2022, and the Beast halves of
        // Mechs), and the Scarab token's Beast (4.2.0.12051, March 2016).
        private static readonly Dictionary<string, Race[]> EraRaces = new Dictionary<string, Race[]>(StringComparer.Ordinal) {
            ["AT_030"] = new Race[0], ["AT_031"] = new Race[0], ["AT_036"] = new Race[0], ["AT_036t"] = new Race[0],
            ["AT_047"] = new Race[0], ["AT_054"] = new Race[0], ["AT_089"] = new Race[0], ["AT_092"] = new Race[0],
            ["AT_094"] = new Race[0], ["AT_103"] = new Race[0], ["AT_105"] = new Race[0], ["AT_119"] = new Race[0],
            ["AT_123"] = new[] { Race.DRAGON }, ["AT_128"] = new Race[0], ["AT_129"] = new Race[0], ["AT_130"] = new Race[0],
            ["AT_131"] = new Race[0], ["BRM_012"] = new Race[0], ["BRM_014"] = new[] { Race.BEAST },
            ["FP1_001"] = new Race[0], ["FP1_004"] = new Race[0], ["FP1_009"] = new Race[0], ["FP1_012"] = new Race[0],
            ["FP1_013"] = new Race[0], ["FP1_014"] = new Race[0], ["FP1_015"] = new Race[0], ["FP1_016"] = new Race[0],
            ["FP1_017"] = new Race[0], ["FP1_024"] = new Race[0], ["FP1_027"] = new Race[0], ["FP1_030"] = new Race[0],
            ["FP1_031"] = new Race[0], ["GVG_030"] = new[] { Race.MECHANICAL }, ["GVG_034"] = new[] { Race.MECHANICAL },
            ["GVG_042"] = new Race[0], ["GVG_048"] = new[] { Race.MECHANICAL }, ["GVG_076"] = new[] { Race.MECHANICAL },
            ["LOE_009t"] = new Race[0], ["LOE_012"] = new Race[0], ["LOE_016"] = new Race[0], ["LOE_019"] = new Race[0],
            ["LOE_023"] = new Race[0], ["LOE_038"] = new Race[0], ["LOE_039"] = new[] { Race.MECHANICAL }, ["LOE_053"] = new Race[0],
            ["LOE_073"] = new Race[0], ["LOE_110"] = new Race[0],
            // Goblins vs Gnomes (2.0.0.7234) made these Classic minions and tokens Mechs.
            ["VAN_EX1_006"] = new[] { Race.MECHANICAL }, ["VAN_EX1_102"] = new[] { Race.MECHANICAL },
            ["VAN_EX1_556"] = new[] { Race.MECHANICAL }, ["VAN_skele21"] = new[] { Race.MECHANICAL },
            ["VAN_EX1_025t"] = new[] { Race.MECHANICAL }, ["VAN_Mekka1"] = new[] { Race.MECHANICAL },
            ["VAN_Mekka2"] = new[] { Race.MECHANICAL }, ["VAN_Mekka3"] = new[] { Race.MECHANICAL },
            ["VAN_Mekka4"] = new[] { Race.MECHANICAL },
        };

        // Cost, attack and health (or durability) on 12 November 2015; null keeps the current value.
        private static readonly Dictionary<string, (int? Cost, int? Attack, int? Health)> EraStats =
            new Dictionary<string, (int?, int?, int?)>(StringComparer.Ordinal) {
            // Classic, changed after the June 2014 Classic printing.
            ["VAN_CS2_237"] = (5, 3, 2),    // Starving Buzzard, 1.2.0.6485
            ["VAN_EX1_116"] = (5, null, null),   // Leeroy Jenkins, 1.2.0.6485
            ["VAN_EX1_095"] = (6, null, null),   // Gadgetzan Auctioneer, 2.0.0.7234
            ["VAN_EX1_308"] = (1, null, null),   // Soulfire, 2.0.0.7234
            ["VAN_EX1_544"] = (2, null, null),   // Flare, 2.0.0.7234
            // Naxx, GvG, BRM and TGT, changed after August 2015.
            ["AT_008"] = (null, null, 6), ["AT_014"] = (3, 3, null), ["AT_025"] = (6, null, null), ["AT_036"] = (9, null, null),
            ["AT_043"] = (4, null, null), ["AT_046"] = (3, null, null), ["AT_047"] = (null, null, 4), ["AT_050"] = (4, null, 4),
            ["AT_064"] = (3, null, null), ["AT_078"] = (6, null, null), ["AT_079"] = (6, 6, 6), ["AT_090"] = (null, 4, null),
            ["AT_132"] = (6, null, 3), ["BRM_016"] = (null, null, 5), ["BRM_028"] = (6, 5, 5), ["FP1_012"] = (null, null, 5),
            ["FP1_025"] = (2, null, null), ["GVG_006"] = (2, 2, 3), ["GVG_009"] = (null, 2, null), ["GVG_050"] = (3, null, null),
            ["GVG_053"] = (6, null, null), ["GVG_109"] = (4, 4, null),
            ["AT_034"] = (4, null, null), ["AT_061"] = (2, null, null), ["AT_062"] = (6, null, null), ["BRM_008"] = (5, null, null),
            ["GVG_073"] = (5, null, null),
            // League of Explorers, changed after November 2015.
            ["LOE_003"] = (null, null, 3),  // Ethereal Conjurer, 20.0.0.77662
            ["LOE_012"] = (null, 5, null),  // Tomb Pillager, 27.2.0.183876
            ["LOE_017"] = (4, null, null),  // Keeper of Uldaman, 27.2.0.183876
            ["LOE_023"] = (null, null, 2),  // Dark Peddler, 27.2.0.183876
            ["LOE_038"] = (5, null, null),  // Naga Sea Witch, 11.1.1.24589
            ["LOE_039"] = (4, null, null),  // Gorillabot A-3, 23.0.0.135540
            ["LOE_105"] = (2, null, null),  // Explorer's Hat, 27.2.0.183876
        };

        // Rules text on 12 November 2015 where the effect itself differs.
        private static readonly Dictionary<string, string> EraText = new Dictionary<string, string>(StringComparer.Ordinal) {
            ["AT_019"] = "<b>Deathrattle:</b> Summon a Dreadsteed.",
            ["AT_036"] = "<b>Deathrattle:</b> Return this to your hand and summon a 4/4 Nerubian.",
            ["AT_036t"] = "",
            ["AT_041"] = "Whenever you summon a Beast, reduce the Cost of this card by (1).",
            ["AT_046"] = "<b>Battlecry:</b> Summon ANY random Totem.",
            ["AT_051"] = "Deal $4-$5 damage to all minions. <b>Overload:</b> (5)",
            ["BRM_034"] = "<b>Battlecry:</b> If you're holding a Dragon, deal 3 damage.",
            ["FP1_025"] = "Destroy a minion, then return it to life with full Health.",
            ["FP1_028"] = "Whenever you summon a minion with <b>Deathrattle</b>, gain +1 Attack.",
            ["GVG_035"] = "<b>Deathrattle:</b> Shuffle this minion into your deck.",
            ["GVG_056"] = "<b>Battlecry:</b> Shuffle a Mine into your opponent's deck. When drawn, it explodes for 10 damage.",
            ["GVG_072"] = "Whenever a character is healed, deal 1 damage to a random enemy.",
            ["LOE_006"] = "<b>Battlecry:</b> <b>Discover</b> a <b>Deathrattle</b> card.",
            ["LOE_073"] = "<b>Battlecry:</b> If you control a Beast, gain <b>Taunt</b>.",
            ["VAN_EX1_084"] = "Your <b>Charge</b> minions have +1 Attack.",
        };

        // Cards whose behaviour is rewritten below (the rest change by data alone).
        private static readonly string[] Scripted = {
            "VAN_EX1_536", "VAN_EX1_549", "AT_019", "AT_025", "AT_036", "AT_036t", "AT_041", "AT_046", "AT_051", "BRM_034", "FP1_025",
            "FP1_028e", "GVG_007", "GVG_035", "GVG_056", "GVG_066", "GVG_072", "GVG_087",
            "VAN_HERO_05bp", "VAN_HERO_05bp2", "DS1h_292", "AT_132_HUNTER", "VAN_EX1_084", "LOE_023",
        };

        // Steamwheedle Sniper: "Your Hero Power can target minions." Only the Hunter's Hero Powers (Steady Shot, Justicar's
        // Ballista Shot) hit the enemy hero, so these are the ones that take a target while an unsilenced Sniper is in play:
        // any minion or the enemy hero (the Hero Power is used on its owner's turn). Without one, they hit the enemy hero.
        private static readonly AvailabilityPredicate SniperInPlay =
            (controller, card) => controller.BoardZone.Any(m => m.Card.Id == "GVG_087" && !m.IsSilenced);
        private static readonly TargetingPredicate MinionOrEnemyHero =
            target => target is Minion || target is Hero hero && hero.Controller != hero.Game.CurrentPlayer;

        private static void SteadyShot(Card card, int damage)
        {
            card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                [PlayReq.REQ_TARGET_IF_AVAILABLE] = 0, [PlayReq.REQ_STEADY_SHOT] = 0, [PlayReq.REQ_MINION_OR_ENEMY_HERO] = 0 });
            card.SetTargetingPredicate(MinionOrEnemyHero);
            card.SetTargetingAvailability(SniperInPlay);
            var atTarget = new DamageTask(damage, EntityType.TARGET);
            var atHero = new DamageTask(damage, EntityType.OP_HERO);
            card.Power = new Power { PowerTask = new CustomTask((g, c, s, t, stack) =>
                (t == null ? atHero : atTarget).Process(g, c, s, t, stack)) };
        }

        internal static IEnumerable<string> Changed =>
            EraRaces.Keys.Concat(EraStats.Keys).Concat(EraText.Keys).Concat(Scripted).Distinct(StringComparer.Ordinal).OrderBy(id => id, StringComparer.Ordinal);

        internal static void Apply(Card card, IReadOnlyDictionary<string, Card> cards)
        {
            if (EraStats.TryGetValue(card.Id, out var stats))
            {
                if (stats.Cost.HasValue) card.SetPrintedCost(stats.Cost.Value);
                if (stats.Attack.HasValue || stats.Health.HasValue)
                    card.SetPrintedStats(stats.Attack ?? card.ATK, stats.Health ?? card.Health);
                if (stats.Health.HasValue && card.Type == CardType.WEAPON) card.Tags[GameTag.DURABILITY] = stats.Health.Value;
            }
            if (EraRaces.TryGetValue(card.Id, out var races))
                card.SetPrintedRaces(races.Length == 0 ? Race.INVALID : races[0], races.Skip(1).ToArray());
            if (EraText.TryGetValue(card.Id, out string text)) card.Text = text;
            switch (card.Id)
            {
                // Eaglehorn Bow (1.1.0.6024) and Bestial Wrath (2.0.0.7234) already played as they do now: undo the launch rules.
                case "VAN_EX1_536":
                    card.Power = cards["EX1_536"].Power;
                    break;
                case "VAN_EX1_549":
                    card.SetPlayRequirements(new Dictionary<PlayReq, int>(cards["EX1_549"].PlayRequirements));
                    break;
                // Warsong Commander after 3.2.0.10604 (20 October 2015): an aura, as the card plays today. The Launch
                // Classic rule (charge for 3 or less Attack) stays in Launch Classic.
                case "VAN_EX1_084":
                    card.Power = cards["EX1_084"].Power;
                    break;
                // Dark Peddler: "Battlecry: Discover a 1-Cost card." (the global definition leaves it unimplemented).
                case "LOE_023":
                    card.Power = new Power { PowerTask = new DiscoverTask(DiscoverType.ONE_COST) };
                    break;
                // Dreadsteed summoned its copy at once; the end-of-turn delay came later.
                case "AT_019":
                    card.Power = new Power { DeathrattleTask = new SummonTask("AT_019", SummonSide.DEATHRATTLE) };
                    break;
                // Dark Bargain needed two enemy minions, as its card data still says.
                case "AT_025":
                    card.SetPlayRequirements(new Dictionary<PlayReq, int> { [PlayReq.REQ_MINIMUM_ENEMY_MINIONS] = 2 });
                    break;
                // Anub'arak returned to its owner's hand and left a plain 4/4 Nerubian (rework 27.2.0.183876).
                case "AT_036":
                    card.Power = new Power { DeathrattleTask = ComplexTask.Create(
                        new ReturnHandTask(EntityType.SOURCE), new SummonTask("AT_036t", SummonSide.DEATHRATTLE)) };
                    break;
                case "AT_036t":
                    card.Power = null;
                    card.ClearPrintedDeathrattle();
                    break;
                // Knight of the Wild counted only the Beasts summoned while it was in hand.
                case "AT_041":
                    card.ConsumesHistory = false;
                    card.Power = new Power { Trigger = new Trigger(TriggerType.SUMMON) {
                        TriggerActivation = TriggerActivation.HAND, TriggerSource = TriggerSource.FRIENDLY,
                        Condition = SelfCondition.IsRace(Race.BEAST),
                        SingleTask = new AddEnchantmentTask("AT_041e", EntityType.SOURCE) } };
                    break;
                // Tuskarr Totemic could summon any Totem, not only the four basic ones.
                case "AT_046":
                    card.Power = new Power { PowerTask = ComplexTask.Create(
                        new IncludeTask(EntityType.SOURCE),
                        new FuncPlayablesTask(list => {
                            var game = list[0].Game;
                            var totems = Cards.BasicTotems.Concat(Cards.RandomPool(game, PoolDestination.Summon, list[0]).All
                                .Where(c => c.Type == CardType.MINION && c.IsRace(Race.TOTEM)))
                                .GroupBy(c => c.Id, StringComparer.Ordinal).Select(g => g.First()).OrderBy(c => c.Id, StringComparer.Ordinal).ToArray();
                            game.OnRandomHappened(true);
                            return new[] { Entity.FromCard(list[0].Controller, totems[game.Random.Next(totems.Length)]) };
                        }),
                        new SummonTask(SummonSide.RIGHT)) };
                    break;
                case "AT_051":
                    card.Overload = 5;
                    card.Tags[GameTag.OVERLOAD] = 5;
                    break;
                case "BRM_034":
                    card.Power = new Power { PowerTask = ComplexTask.Create(
                        new ConditionTask(EntityType.SOURCE, SelfCondition.IsDragonInHand),
                        new FlagTask(true, new DamageTask(3, EntityType.TARGET))) };
                    break;
                // Reincarnate could target a Legendary minion.
                case "FP1_025":
                    card.SetTargetingPredicate(null);
                    break;
                // Undertaker gained only Attack (2.1.0.7628 to 20.0.0.77662).
                case "FP1_028e":
                    card.Power = new Power { Enchant = new OngoingEnchant(Effects.Attack_N(1)) };
                    break;
                // Flame Leviathan hit every character when drawn, Mechs included (the Mech exemption came later).
                case "GVG_007":
                    card.Power = new Power { TopdeckTask = ComplexTask.Create(
                        new IncludeTask(EntityType.ALL), new DamageTask(2, EntityType.STACK)) };
                    break;
                // Malorne shuffled itself into its owner's deck.
                case "GVG_035":
                    card.ConsumesHistory = false;
                    card.Dormant = null;
                    card.Power = new Power { DeathrattleTask = new MoveToDeck(EntityType.SOURCE) };
                    break;
                // Iron Juggernaut had no Deathrattle.
                case "GVG_056":
                    card.Power = new Power { PowerTask = new AddCardTo("GVG_056t", EntityType.OP_DECK) };
                    card.ClearPrintedDeathrattle();
                    break;
                // Dunemaul Shaman: Windfury, Overload (1), and a 50% chance to attack the wrong enemy (as the Ogres).
                case "GVG_066":
                    card.Power = new Power { Trigger = ForgetfulRules.Trigger(TriggerSource.SELF) };
                    break;
                case "GVG_087":
                    break;
                case "VAN_HERO_05bp":
                case "DS1h_292":
                    SteadyShot(card, 2);
                    break;
                case "VAN_HERO_05bp2":
                case "AT_132_HUNTER":
                    SteadyShot(card, 3);
                    break;
                // Shadowboxer reacted to any character being healed, heroes included.
                case "GVG_072":
                    card.Power = new Power { Trigger = new Trigger(TriggerType.HEAL) {
                        TriggerSource = TriggerSource.ALL,
                        SingleTask = ComplexTask.Create(new RandomTask(1, EntityType.ENEMIES), new DamageTask(1, EntityType.STACK)) } };
                    break;
                default:
                    return;
            }
            card.Implemented = true;
        }
    }
}
