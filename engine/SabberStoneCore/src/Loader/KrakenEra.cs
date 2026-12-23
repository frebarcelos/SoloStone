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
    /// The Year of the Kraken Standard (ClassicEra.Kraken): the June 2014 Classic and Basic cards (the installed VAN_
    /// catalog) plus Blackrock Mountain, The Grand Tournament, The League of Explorers, Whispers of the Old Gods, One Night
    /// in Karazhan and Mean Streets of Gadgetzan, every card as it played on 5 April 2017 without the October 2016 changes.
    /// A card that played differently has a match-scoped variant: the League of Explorers era's (TgtEraRules), then the
    /// Kraken era's on top (KrakenEraRules). The global definitions are never changed.
    /// The era is played in a Classic match, so the VAN_ catalog and the pool manifest work as in the other Classic eras;
    /// the client shows it as Standard.
    /// </summary>
    internal static class KrakenEraCatalog
    {
        internal const string Policy = "kraken-v1";
        internal static readonly IReadOnlyList<CardSet> ExpansionSets = Array.AsReadOnly(new[] {
            CardSet.BRM, CardSet.TGT, CardSet.LOE, CardSet.OG, CardSet.KARA, CardSet.GANGS });
        internal static readonly IReadOnlyList<string> ManifestSets = Array.AsReadOnly(new[] {
            "VANILLA", "BRM", "TGT", "LOE", "OG", "KARA", "GANGS" });

        private static readonly Dictionary<string, Card> Variants = new Dictionary<string, Card>(StringComparer.Ordinal);
        internal static IEnumerable<Card> ScopedDefinitions => Variants.Values;

        /// <summary>A collectible card of the era's six expansions that the era plays (its variant when the era changed it).</summary>
        internal static bool IsExpansionCard(Card card)
        {
            if (card == null || !card.Collectible || card.Type == CardType.HERO || KrakenEraRules.Excluded.Contains(card.Id)
                || !ExpansionSets.Contains(card.Set) || card.Id.StartsWith("HERO", StringComparison.Ordinal)) return false;
            return Variant(card).Implemented;
        }

        /// <summary>The definition the era plays for this card: its variant, or the card itself.</summary>
        internal static Card Variant(Card card) => card != null && Variants.TryGetValue(card.Id, out var variant) ? variant : card;

        internal static bool IsVariant(Card card) => card != null && Variants.TryGetValue(card.Id, out var variant) && ReferenceEquals(variant, card);

        internal static bool Active(Game game) => game != null && game.ClassicEra == ClassicEra.Kraken;

        internal static void Bind(Dictionary<string, Card> cards)
        {
            Variants.Clear();
            var tgt = new HashSet<string>(TgtEraRules.Changed, StringComparer.Ordinal);
            foreach (string id in tgt.Concat(KrakenEraRules.Changed).Distinct(StringComparer.Ordinal).OrderBy(id => id, StringComparer.Ordinal))
            {
                if (!cards.TryGetValue(id, out var original)) continue;   // a VAN_ card without the Classic catalog
                var variant = original.Clone();
                if (tgt.Contains(id)) TgtEraRules.Apply(variant, cards);
                KrakenEraRules.Apply(variant, cards);
                Variants[id] = variant;
            }
        }
    }

    /// <summary>The historical eras a Classic match can play, for the code that asks any of them.</summary>
    internal static class HistoricEras
    {
        internal static Card Variant(Card card, ClassicEra era) =>
            era == ClassicEra.GrandTournament ? TgtEraCatalog.Variant(card)
            : era == ClassicEra.Kraken ? KrakenEraCatalog.Variant(card) : card;

        /// <summary>A card an era adds to the Classic printings.</summary>
        internal static bool IsExpansionCard(Card card, ClassicEra era) =>
            era == ClassicEra.GrandTournament ? TgtEraCatalog.IsExpansionCard(card)
            : era == ClassicEra.Kraken && KrakenEraCatalog.IsExpansionCard(card);

        internal static string Policy(ClassicEra era) =>
            era == ClassicEra.GrandTournament ? TgtEraCatalog.Policy : era == ClassicEra.Kraken ? KrakenEraCatalog.Policy : "classic-v2";

        internal static ClassicEra FromPolicy(string policy) =>
            policy == TgtEraCatalog.Policy ? ClassicEra.GrandTournament : policy == KrakenEraCatalog.Policy ? ClassicEra.Kraken : ClassicEra.Launch;

        internal static Card Resolve(Game game, Card card) => game == null ? card : Variant(card, game.ClassicEra);

        /// <summary>Whether a later era's game rules apply (Discover as in 2015-2017, the nine classes only).</summary>
        internal static bool Active(Game game) => game != null && game.ClassicEra != ClassicEra.Launch;
    }
}
