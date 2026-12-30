using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

public sealed partial class LocalProfile
{
    // NPC world seams (spec S9). The plugin wires them to NpcWorldRuntime (LocalProfileNpcWorld.cs); tests may set fakes.
    // Null = legacy: no Legend numbers, no Challengers, deck-named opponents. A failing seam never blocks a settlement.
    internal static Func<double, int, int?> NpcLegendNumber;            // (rating after, settled match count) -> Legend number
    internal static Func<int, double> NpcLegendTopRating;               // settled match count -> #1 field rating
    internal static Func<string, IReadOnlyList<string>> NpcChallengers; // milestone id -> notable NPC ids of that band
    internal static Func<string, string> NpcDisplayName;                // NPC id -> display name

    private static T Seam<T>(Func<T> lookup) where T : class
    {
        try { return lookup(); } catch (Exception) { return null; }
    }

    // Legend numbers count the NPC field at the ranked match count after this settlement (the match is not yet in history).
    // An abandoned match (RecoverInterrupted) never pays them: its grants would never be presented.
    private static int? LegendNumberAfter(LocalProfileData next, LocalMatchRecord match)
    {
        if (match.Result == "Abandoned" || match.Ladder.StarsAfter < LadderRules.LegendIndex || !match.Ladder.RatingAfter.HasValue) return null;
        string format = LadderFormat(match.Mode);
        return LegendNumberAt(match.Ladder.RatingAfter.Value, RankedMatches(next, format).Count + 1);
    }

    // The rating a Legend player's opponent counts as. On a shifted difficulty (Easy, Medium, an ascended ladder) the opponent
    // is shown beside the player, so it is also scored there: with its real rating, below the whole Legend field, the
    // player's rating stopped just above it and #1 could not be reached. Null = the real rating.
    internal static Func<string, double, int, double, double> NpcShownRating;   // (difficulty, rating, player stars, player rating)

    private static double? LadderOpponentRating(LocalMatchRecord match, int starsBefore, double ratingBefore, double? rating)
    {
        if (!rating.HasValue || match.NpcDifficulty == null || starsBefore < LadderRules.LegendIndex) return rating;
        try {
            double? shown = NpcShownRating?.Invoke(match.NpcDifficulty, rating.Value, starsBefore, ratingBefore);
            return shown.HasValue && !double.IsNaN(shown.Value) && !double.IsInfinity(shown.Value) ? shown : rating;
        } catch (Exception) { return rating; }
    }

    private static int? LegendNumberAt(double rating, int matchCount)
    {
        try {
            int? number = NpcLegendNumber?.Invoke(rating, matchCount);
            return number.HasValue && number.Value >= 1 ? number : null;
        } catch (Exception) { return null; }
    }

    public LocalMilestoneCatchUp PendingMilestoneCatchUp => data.MilestoneCatchUp == null || data.MilestoneCatchUp.Acknowledged
        ? null : Clone(data.MilestoneCatchUp);

    public bool AcknowledgeMilestoneCatchUp(string id)
    {
        if (data.MilestoneCatchUp == null || data.MilestoneCatchUp.Id != id)
            throw new InvalidOperationException("Unknown milestone catch-up acknowledgement.");
        if (data.MilestoneCatchUp.Acknowledged) return false;
        var next = Snapshot();
        next.MilestoneCatchUp.Acknowledged = true;
        Commit(next);
        return true;
    }

    // Runs on every load: floors at or below the best that are still unpaid (pre-catalogue progress, or floors a
    // later catalogue adds) are paid once; an existing receipt keeps its grants and becomes unacknowledged again.
    private void ApplyMilestoneCatchUp()
    {
        // A seeded Legend tier is not earned historical progress, including after its first settlement.
        if (profileOptions.StartLegendOne) return;
        var ladder = LadderOf(data);
        var rewards = LocalLadderMilestones.EvaluateCatchUp(Math.Max(data.LadderState?.BestStarIndex ?? 0, ladder.BestStarIndex),
            data.LadderState?.FloorsRewarded ?? new List<string>(), MilestoneCatalog.V1);
        if (rewards.Count == 0) return;
        var next = Snapshot();
        if (next.LadderState == null) next.LadderState = new LocalLadderState { StarIndex = ladder.StarIndex, BestStarIndex = ladder.BestStarIndex };
        var granted = ApplyMilestoneGrants(next, rewards, null, null);
        if (next.MilestoneCatchUp == null) next.MilestoneCatchUp = new LocalMilestoneCatchUp { Id = "catchup:v1" };
        next.MilestoneCatchUp.TierRewards.AddRange(granted);
        next.MilestoneCatchUp.Acknowledged = false;
        Commit(next);
    }

    internal const string CreationReceiptId = "creation:v1";

    // Start at Legend #1 already holds every floor, Legend, top 100 and #1: pay them once inside the creation
    // transaction, acknowledged (no catch-up popup), so the first settled match never pays them, win or loss.
    private static void GrantLegendOneCreation(LocalProfileData next)
    {
        var rewards = LocalLadderMilestones.EvaluateCreation(LadderRules.LegendIndex, 1, MilestoneCatalog.V1);
        next.LadderState = new LocalLadderState { StarIndex = LadderRules.LegendIndex, BestStarIndex = LadderRules.LegendIndex, LegendReached = true };
        var granted = ApplyMilestoneGrants(next, rewards, null, null, CreationReceiptId,
            DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture));
        next.MilestoneCatchUp = new LocalMilestoneCatchUp { Id = CreationReceiptId, TierRewards = granted, Acknowledged = true };
    }

    private const int ClassicMilestoneGold = 50;

    private static List<LocalTierReward> SettleMilestones(LocalProfileData next, LocalMatchRecord match)
    {
        var rewards = SettleRankMilestones(next, match);
        var back = SettleSeasonBack(next, match);
        if (back != null) rewards.Add(back);
        return rewards;
    }

    private static List<LocalTierReward> SettleRankMilestones(LocalProfileData next, LocalMatchRecord match)
    {
        var context = new MatchMilestoneContext(next, match);
        int? legendNumber = LegendNumberAfter(next, match);
        if (legendNumber == 1) LadderStateOf(next, LadderFormat(match.Mode)).LegendOne = true;   // Ascend is now open
        if (CasualRules.IsSideRanked(match.Mode)) {
            string format = LadderFormat(match.Mode);
            string prefix = SideMilestonePrefix(format);
            string packType = SideMilestonePack(format);
            var state = LadderStateOf(next, format);
            var paid = new List<LocalTierReward>();
            foreach (string floor in match.Ladder.FloorsReached.Concat(match.Ladder.LegendReached ? new[] { "legend" } : Array.Empty<string>())) {
                string id = prefix + floor;
                if (state.FloorsRewarded.Contains(id)) continue;
                state.FloorsRewarded.Add(id);
                AddPacks(next, packType, 1);
                next.GoldBalance = checked(next.GoldBalance + ClassicMilestoneGold);
                var receipt = new LocalTierReward { MilestoneId = id, FirstTime = true };
                receipt.Grants.Add(new LocalTierGrant { Kind = LocalTierGrantKind.Gold, Ref = "gold", Count = ClassicMilestoneGold });
                receipt.Grants.Add(new LocalTierGrant { Kind = LocalTierGrantKind.Pack, Ref = packType, Count = 1 });
                if (floor == "legend") {
                    var legendDeck = context.DeckSnapshot ?? new LocalLegendDeck { Legacy = true };
                    if (format == WildFormat) next.WildLegendDeck = legendDeck;
                    else if (format == ClassicTgtFormat) next.ClassicTgtLegendDeck = legendDeck;
                    else next.ClassicLegendDeck = legendDeck;
                    receipt.Grants.Add(new LocalTierGrant { Kind = LocalTierGrantKind.LegendDeck, Ref = prefix + "legend", Count = 1 });
                    GrantSeasonBack(next, receipt, SeasonRules.FirstLegendBack(format).Value);
                }
                paid.Add(receipt);
            }
            return paid;
        }
        var rewards = LocalLadderMilestones.Evaluate(match.Ladder.StarsBefore, match.Ladder.StarsAfter,
            legendNumber, next.LadderState.FloorsRewarded, MilestoneCatalog.V1, context);
        if (match.Ladder.LadderRuleVersion >= 2) {
            // Ladder receipts store floor indices, omit Legend, and report only new best floors.
            var expected = match.Ladder.FloorsReached.Select(floor => MilestoneCatalog.V1.Milestones.Single(m =>
                m.Kind == "StarIndex" && m.Threshold.ToString(CultureInfo.InvariantCulture) == floor).Id)
                .Concat(match.Ladder.LegendReached ? new[] { "legend" } : Array.Empty<string>())
                .Where(id => !next.LadderState.FloorsRewarded.Contains(id));
            // Legend-number milestones are not in the receipt; they follow the NPC field.
            if (!expected.SequenceEqual(rewards.Select(r => r.MilestoneId).Where(id => MilestoneCatalog.V1.Milestones
                .Single(m => m.Id == id).Kind == "StarIndex")))
                throw new InvalidOperationException("Milestone rewards differ from the ladder receipt.");
        }
        return ApplyMilestoneGrants(next, rewards, match,
            rewards.Any(r => r.MilestoneId == "legend") ? context.DeckSnapshot : null);
    }

    // Classic, Wild and the Classic era through The Grand Tournament pay each floor and Legend once: gold and one pack of
    // the format (the era pays Classic packs), and Legend also records the deck that reached it.
    private static string SideMilestonePrefix(string format) => format == WildFormat ? "wild-" : format == ClassicTgtFormat ? "classic-tgt-" : "classic-";
    private static string SideMilestonePack(string format) => format == WildFormat ? FairPackRules.Wild : FairPackRules.Classic;
    private static string SideFormatName(string format) => format == WildFormat ? "Wild" : format == ClassicTgtFormat ? "Classic TGT era" : "Classic";

    private static void ValidateSideMilestones(LocalProfileData profile, List<LocalMatchRecord> matches, string format)
    {
        string prefix = SideMilestonePrefix(format), packType = SideMilestonePack(format), name = SideFormatName(format);
        var floors = new List<string>();
        string legendMatch = null;
        foreach (var match in matches) {
            var ladder = match.Ladder;
            if (ladder?.FloorsReached == null || match.TierRewards == null)
                throw new InvalidOperationException("Missing " + name + " ranked receipt.");
            var tiers = match.TierRewards.Where(row => !SeasonRules.IsBackId(row.MilestoneId)).ToArray();
            // A climb after an ascension or a season reset passes floors that are already paid.
            var expected = ladder.FloorsReached.Select(id => prefix + id)
                .Concat(ladder.LegendReached ? new[] { prefix + "legend" } : Array.Empty<string>()).Where(id => !floors.Contains(id)).ToList();
            if (!expected.SequenceEqual(tiers.Select(t => t.MilestoneId)))
                throw new InvalidOperationException(name + " milestone receipt disagrees with the rank change.");
            foreach (var tier in tiers) {
                bool legend = tier.MilestoneId == prefix + "legend";
                // First Legend also pays the ladder's card back, unless it was owned or the receipt is older than seasons.
                int backs = legend ? tier.Grants.Count(g => g.Kind == LocalTierGrantKind.CardBack
                    && g.Ref == SeasonRules.FirstLegendBack(format).Value.ToString(CultureInfo.InvariantCulture) && g.Count == 1) : 0;
                if (!tier.FirstTime || backs > 1 || tier.Grants.Count != (legend ? 3 : 2) + backs ||
                    !tier.Grants.Any(g => g.Kind == LocalTierGrantKind.Gold && g.Ref == "gold" && g.Count == ClassicMilestoneGold) ||
                    !tier.Grants.Any(g => g.Kind == LocalTierGrantKind.Pack && g.Ref == packType && g.Count == 1) ||
                    legend && !tier.Grants.Any(g => g.Kind == LocalTierGrantKind.LegendDeck && g.Ref == prefix + "legend" && g.Count == 1))
                    throw new InvalidOperationException("Invalid " + name + " milestone grant.");
                if (legend) legendMatch = match.Id;
            }
            floors.AddRange(expected);
        }
        var legendDeck = format == WildFormat ? profile.WildLegendDeck : format == ClassicTgtFormat ? profile.ClassicTgtLegendDeck : profile.ClassicLegendDeck;
        if (!floors.SequenceEqual(LadderStateOf(profile, format)?.FloorsRewarded ?? new List<string>()) ||
            floors.Distinct().Count() != floors.Count || (legendMatch != null) != (legendDeck != null))
            throw new InvalidOperationException(name + " milestone history disagrees with the save.");
        if (legendDeck != null && !legendDeck.Legacy) {
            if (legendDeck.MatchId != legendMatch) throw new InvalidOperationException("Invalid " + name + " Legend match.");
            if (format == WildFormat) LocalDecks.WildDraft(legendDeck.DeckName, legendDeck.Hero, legendDeck.Cards.ToArray(), legendDeck.Sideboards, true);
            else if (format == ClassicTgtFormat) LocalDecks.ClassicTgtDraft(legendDeck.DeckName, legendDeck.Hero, legendDeck.Cards.ToArray(), legendDeck.Sideboards, true, stored: true);
            else LocalDecks.ClassicDraft(legendDeck.DeckName, legendDeck.Hero, legendDeck.Cards.ToArray(), legendDeck.Sideboards, true, stored: true);
        }
    }

    private static List<LocalTierReward> ApplyMilestoneGrants(LocalProfileData next,
        IReadOnlyList<MilestoneTierReward> rewards, LocalMatchRecord match, LocalLegendDeck snapshot,
        string origin = "catchup:v1", string originUtc = "1970-01-01T00:00:00.0000000Z")
    {
        var receipts = new List<LocalTierReward>();
        foreach (var reward in rewards) {
            var receipt = new LocalTierReward { MilestoneId = reward.MilestoneId, FirstTime = reward.FirstTime,
                OpponentNpcId = reward.OpponentNpcId, OpponentName = reward.OpponentName };
            foreach (var grant in reward.Grants) {
                var kind = (LocalTierGrantKind)Enum.Parse(typeof(LocalTierGrantKind), grant.Kind);
                string reference = grant.Ref;
                switch (kind) {
                    case LocalTierGrantKind.Pack:
                        // match.Packs is reserved for the economy's one-pack bonus; milestone packs have their own receipt.
                        AddPacks(next, FairPackRules.Standard, grant.Count);
                        break;
                    case LocalTierGrantKind.Token:
                        switch (grant.Ref) {
                            case "COMMON": next.CardTokens.Common = checked(next.CardTokens.Common + grant.Count); break;
                            case "RARE": next.CardTokens.Rare = checked(next.CardTokens.Rare + grant.Count); break;
                            case "EPIC": next.CardTokens.Epic = checked(next.CardTokens.Epic + grant.Count); break;
                            case "LEGENDARY": next.CardTokens.Legendary = checked(next.CardTokens.Legendary + grant.Count); break;
                            default: throw new InvalidOperationException("Unknown milestone token rarity.");
                        }
                        break;
                    case LocalTierGrantKind.DeckKit:
                        next.DeckKits.Add(new LocalDeckKit { Id = "kit:" + reward.MilestoneId,
                            MilestoneId = reward.MilestoneId, GoldCap = MilestoneCatalog.V1.DeckKitGoldCap });
                        break;
                    case LocalTierGrantKind.CardBack:
                        int back = LocalShop.LadderExclusiveCardBacks.Single(pair =>
                            "cardback:ladder-" + pair.Key.ToLowerInvariant() == grant.Ref).Value;
                        reference = back.ToString(CultureInfo.InvariantCulture);
                        if (!next.OwnedCardBacks.Contains(back)) next.OwnedCardBacks.Add(back);
                        break;
                    case LocalTierGrantKind.Trophy:
                        // V10 requires both fields, even for catch-up where no historical match is known.
                        next.Trophies.Add(new LocalTrophy { Id = grant.Ref, MilestoneId = reward.MilestoneId,
                            MatchId = match?.Id ?? origin, Utc = match?.StartedUtc ?? originUtc });
                        break;
                    case LocalTierGrantKind.LegendDeck:
                        if (next.LegendDeck == null) next.LegendDeck = match == null || snapshot == null || grant.Ref == "Legacy"
                            ? new LocalLegendDeck { Legacy = true } : Clone(snapshot);
                        break;
                    case LocalTierGrantKind.Recipe:
                        if (!next.OwnedRecipes.Contains(grant.Ref)) next.OwnedRecipes.Add(grant.Ref);
                        break;
                    case LocalTierGrantKind.Challengers:
                        break;
                    default: throw new InvalidOperationException("Unknown milestone grant kind.");
                }
                // Native card-back ids make presentation a direct integer parse; recipes retain Count when already owned.
                receipt.Grants.Add(new LocalTierGrant { Kind = kind, Ref = reference, Count = grant.Count });
            }
            next.LadderState.FloorsRewarded.Add(reward.MilestoneId);
            receipts.Add(receipt);
        }
        return receipts;
    }

    // Lookups here must never throw: a match must always settle. The deck snapshot is resolved only when a
    // Legend promotion asks for it, with the same rules as ResolveDeckHero; unresolvable means a Legacy claim.
    private sealed class MatchMilestoneContext : IMilestoneContext
    {
        private readonly LocalProfileData profile;
        private readonly LocalMatchRecord match;
        private readonly LocalDeck opponent;
        private LocalLegendDeck snapshot;
        private bool resolved;
        private readonly string npcName;
        public string OpponentNpcId { get; }
        // A world NPC is named only by the world (null when unresolved), never by a legacy deck or its raw id.
        public string OpponentName => match.NpcId != null ? npcName : opponent?.Opponent ?? OpponentNpcId;
        public bool HasLegendDeckSnapshot => DeckSnapshot != null;
        public IReadOnlyList<string> ChallengersFor(string milestoneId)
        {
            var lookup = NpcChallengers;
            return (lookup == null ? null : Seam(() => lookup(milestoneId)?.Where(LocalShop.ValidId).Distinct(StringComparer.Ordinal).ToArray()))
                ?? Array.Empty<string>();
        }
        private static IEnumerable<LocalDeck> Decks => LocalDecks.ClassicStarters.Concat(LocalDecks.KrakenStarters).Concat(LocalDecks.All).Concat(LocalDecks.TestLoaners).Concat(LocalDecks.TestOpponents)
            .Concat(LocalDecks.PlayerStarterDecks).Concat(LocalDecks.NpcDecks);

        internal MatchMilestoneContext(LocalProfileData profile, LocalMatchRecord match)
        {
            this.profile = profile; this.match = match;
            OpponentNpcId = match.NpcId ?? match.Opponent;
            opponent = Decks.FirstOrDefault(d => d.Id == match.Opponent);
            var name = NpcDisplayName;
            if (match.NpcId != null && name != null) {
                string value = Seam(() => name(match.NpcId));
                npcName = string.IsNullOrWhiteSpace(value) || value.Length > 128 || value.Any(char.IsControl) ? null : value;
            }
        }

        public LocalLegendDeck DeckSnapshot
        {
            get
            {
                if (!resolved) { snapshot = ResolveSnapshot(); resolved = true; }
                return snapshot;
            }
        }

        private LocalLegendDeck ResolveSnapshot()
        {
            string key = match.Deck;
            if (key == null) return null;
            LocalCustomDeck saved = null;
            if (key == "custom") saved = profile.CustomDecks.Count == 1 ? profile.CustomDecks[0] : null;
            else if (key.StartsWith("custom:", StringComparison.Ordinal)
                && long.TryParse(key.Substring(7), NumberStyles.None, CultureInfo.InvariantCulture, out long id))
                saved = profile.CustomDecks.FirstOrDefault(d => d.Id == id);
            if (saved != null) return new LocalLegendDeck { MatchId = match.Id, DeckName = saved.Name,
                Hero = saved.Hero, Cards = saved.Cards.ToList(), Sideboards = saved.Sideboards.Select(Clone).ToList() };
            var deck = LocalDecks.Resolve(Decks, key);
            return deck == null ? null : new LocalLegendDeck { MatchId = match.Id, DeckName = deck.Name,
                Hero = deck.Hero, Cards = deck.CardIds.ToList(), Sideboards = deck.Sideboards.Select(pair =>
                    new LocalSideboard { Source = pair.Key, Cards = pair.Value.ToList() }).ToList() };
        }

        public string ResolveOpponentRecipe()
        {
            if (opponent == null) return null;
            // shortcut: recipes have no source-deck/archetype mapping; use exact lists until the library supplies one.
            return LocalShop.Default.Recipes.FirstOrDefault(recipe => recipe.Hero == opponent.Hero
                && Sorted(Expand(recipe.Cards)).SequenceEqual(Sorted(opponent.CardIds))
                && recipe.Sideboards.Count == opponent.Sideboards.Count
                && recipe.Sideboards.All(board => opponent.Sideboards.TryGetValue(board.Owner, out var cards)
                    && Sorted(Expand(board.Cards)).SequenceEqual(Sorted(cards))))?.Id;
        }

        private static IEnumerable<string> Expand(IEnumerable<RecipeCard> rows) => rows.SelectMany(row => Enumerable.Repeat(row.Id, row.Count));
        private static IEnumerable<string> Sorted(IEnumerable<string> ids) => ids.OrderBy(id => id, StringComparer.Ordinal);
    }
}
