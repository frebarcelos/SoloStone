using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.CardSets;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

namespace SabberStoneCore.Loader
{
    /// <summary>
    /// The Classic era through The League of Explorers (ClassicEra.GrandTournament, named for the set it first ended with):
    /// the June 2014 Classic cards (the installed VAN_ catalog) plus Curse of Naxxramas, Goblins vs Gnomes, Blackrock
    /// Mountain, The Grand Tournament and The League of Explorers, every card as it played on 12 November 2015. A card whose
    /// definition changed since then has a match-scoped variant (TgtEraRules); the global definitions are never changed, so
    /// Wild, Standard and Launch Classic play as before.
    /// </summary>
    internal static class TgtEraCatalog
    {
        // v2 added The League of Explorers and the October 2015 Warsong Commander.
        internal const string Policy = "classic-tgt-v2";
        internal static readonly IReadOnlyList<CardSet> ExpansionSets = Array.AsReadOnly(new[] { CardSet.NAXX, CardSet.GVG, CardSet.BRM, CardSet.TGT, CardSet.LOE });
        internal static readonly IReadOnlyList<string> ManifestSets = Array.AsReadOnly(new[] { "VANILLA", "NAXX", "GVG", "BRM", "TGT", "LOE" });

        private static readonly Dictionary<string, Card> Variants = new Dictionary<string, Card>(StringComparer.Ordinal);
        internal static IEnumerable<Card> ScopedDefinitions => Variants.Values;

        /// <summary>A collectible Naxx, GvG, BRM, TGT or LOE card the era plays (its variant when the era changed it).</summary>
        internal static bool IsExpansionCard(Card card)
        {
            if (card == null || !card.Collectible || card.Type == CardType.HERO || TgtEraRules.Excluded.Contains(card.Id)
                || !ExpansionSets.Contains(card.Set) || card.Id.StartsWith("HERO", StringComparison.Ordinal)) return false;
            return Variant(card).Implemented;
        }

        /// <summary>The definition the era plays for this card: its variant, or the card itself.</summary>
        internal static Card Variant(Card card) => card != null && Variants.TryGetValue(card.Id, out var variant) ? variant : card;

        /// <summary>Whether this is one of the era's own definitions (snapshots keep it by reference, as a catalogue card).</summary>
        internal static bool IsVariant(Card card) => card != null && Variants.TryGetValue(card.Id, out var variant) && ReferenceEquals(variant, card);

        internal static bool Active(Game game) => game != null && game.ClassicEra == ClassicEra.GrandTournament;

        internal static Card Resolve(Game game, Card card) => Active(game) ? Variant(card) : card;

        internal static void Bind(Dictionary<string, Card> cards)
        {
            Variants.Clear();
            foreach (string id in TgtEraRules.Changed)
            {
                if (!cards.TryGetValue(id, out var original)) continue;   // a VAN_ card without the Classic catalog
                var variant = original.Clone();
                TgtEraRules.Apply(variant, cards);
                Variants[id] = variant;
            }
        }
    }
}
