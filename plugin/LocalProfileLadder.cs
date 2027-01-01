using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

public sealed partial class LocalProfile
{
    // Effective ladder position. Rule version 0 is the untouched V10 reservation: its star index is kept and
    // the rest is seeded from settled history; the first settlement persists the seeded state.
    public LadderPosition Ladder => EffectiveLadder(data);
    // Direction of the last ladder move that changed stars, for the native medal's 0/3-vs-3/3 form (LadderRules.Medal).
    public int? ClassicLegendNumber => CurrentLegendNumber(ClassicFormat);
    public LadderPosition ClassicLadder => FormatLadder(data, ClassicFormat);
    public IReadOnlyList<LocalMatchRecord> ClassicRankedHistory => RankedMatches(data, ClassicFormat).Select(Copy).ToArray();
    public IReadOnlyList<LocalMatchRecord> ClassicCasualHistory => data.Matches.Where(m => m.Mode == CasualRules.ClassicMode).Select(Copy).ToArray();
    public double ClassicCasualRating => data.ClassicCasualRating ?? LadderRules.StartRating;
    public int? WildLegendNumber => CurrentLegendNumber(WildFormat);

    internal int? CurrentLegendNumber(string format)
    {
        var ladder = format == StandardFormat ? Ladder : FormatLadder(data, format);
        if (!ladder.LegendReached) return null;
        var history = RankedMatches(data, format);
        return history.LastOrDefault()?.Ladder?.LegendNumberAfter ?? LegendNumberAt(ladder.Rating, history.Count);
    }
    public LadderPosition WildLadder => FormatLadder(data, WildFormat);
    public IReadOnlyList<LocalMatchRecord> WildRankedHistory => RankedMatches(data, WildFormat).Select(Copy).ToArray();
    public IReadOnlyList<LocalMatchRecord> WildCasualHistory => data.Matches.Where(m => m.Mode == CasualRules.WildMode).Select(Copy).ToArray();
    public double WildCasualRating => data.WildCasualRating ?? LadderRules.StartRating;
    public int? ClassicTgtLegendNumber => CurrentLegendNumber(ClassicTgtFormat);
    public LadderPosition ClassicTgtLadder => FormatLadder(data, ClassicTgtFormat);
    public IReadOnlyList<LocalMatchRecord> ClassicTgtRankedHistory => RankedMatches(data, ClassicTgtFormat).Select(Copy).ToArray();
    public IReadOnlyList<LocalMatchRecord> ClassicTgtCasualHistory => data.Matches.Where(m => m.Mode == CasualRules.ClassicTgtMode).Select(Copy).ToArray();
    public double ClassicTgtCasualRating => data.ClassicTgtCasualRating ?? LadderRules.StartRating;
    // The ladder, ranked history and Casual rating of a deck format (StandardFormat, ClassicFormat, WildFormat, ClassicTgtFormat).
    public LadderPosition LadderFor(string format) => format == ClassicFormat ? ClassicLadder : format == WildFormat ? WildLadder
        : format == ClassicTgtFormat ? ClassicTgtLadder : Ladder;
    public IReadOnlyList<LocalMatchRecord> RankedHistoryFor(string format) => format == ClassicFormat ? ClassicRankedHistory
        : format == WildFormat ? WildRankedHistory : format == ClassicTgtFormat ? ClassicTgtRankedHistory : RankedHistory;
    public IReadOnlyList<LocalMatchRecord> CasualHistoryFor(string format) => format == ClassicFormat ? ClassicCasualHistory
        : format == WildFormat ? WildCasualHistory : format == ClassicTgtFormat ? ClassicTgtCasualHistory : CasualHistory;
    public double CasualRatingFor(string format) => format == ClassicFormat ? ClassicCasualRating : format == WildFormat ? WildCasualRating
        : format == ClassicTgtFormat ? ClassicTgtCasualRating : CasualRating;
    public int? LegendNumberFor(string format) => format == ClassicFormat ? ClassicLegendNumber : format == WildFormat ? WildLegendNumber
        : format == ClassicTgtFormat ? ClassicTgtLegendNumber : null;
    internal double? PlacementRatingFor(string format) => format == ClassicFormat ? ClassicPlacementRating : format == WildFormat ? WildPlacementRating
        : format == ClassicTgtFormat ? ClassicTgtPlacementRating : PlacementRating;
    // The ladders a player can climb, in menu order.
    internal static readonly IReadOnlyList<string> LadderFormats = Array.AsReadOnly(new[] { StandardFormat, WildFormat, ClassicFormat, ClassicTgtFormat });
    internal const string LegendOneMilestone = "legend:1";

    // Ascension (owner 2026-12-23): reaching Legend #1 lets the player send that ladder back to Bronze 10, one level up,
    // where its NPCs play stronger. It is always the player's choice, and collection, rewards and history stay.
    public int AscensionLevel(string format) => data.Ascensions.Count(row => row.Format == format);
    // The save's difficulty as this ladder plays it. Casual and Arena keep the plain setting.
    public string NpcDifficultyFor(string format) => NpcDifficultyIds.At(NpcDifficulty, AscensionLevel(format));
    public bool ReachedLegendOne(string format)
    {
        var ladder = LadderFor(format);
        // The mark outlives a season reset, so a month's end never takes the choice away.
        return LadderStateOf(data, format)?.LegendOne == true || ladder.LegendReached && LegendNumberAt(ladder.Rating, RankedMatches(data, format).Count) == 1;
    }
    internal bool JustAscended(string format) => JustAscended(data, format);
    public bool CanAscend(string format) => LadderFormats.Contains(format) && data.Pending == null && data.PendingRewardPresentationId == null
        && ReachedLegendOne(format);

    public void Ascend(string format)
    {
        if (!CanAscend(format)) throw new InvalidOperationException("This ladder cannot ascend now.");
        var next = Snapshot();
        var fresh = LadderRules.Fresh();
        var state = StoreLadder(next, format, fresh);
        state.LegendOne = false;
        next.Ascensions.Add(new LocalLadderAscension { Format = format, MatchCount = RankedMatches(next, format).Count,
            Utc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture) });
        Commit(next);
        Backup("ascend");
    }

    private static LocalLadderState StoreLadder(LocalProfileData next, string format, LadderPosition position)
    {
        var state = LadderStateOf(next, format) ?? new LocalLadderState();
        state.StarIndex = position.StarIndex; state.BestStarIndex = position.BestStarIndex; state.Multiplier = position.Multiplier;
        state.StreakWins = position.StreakWins; state.PlacementGames = position.PlacementGames; state.HiddenRating = position.Rating;
        state.LegendReached = position.LegendReached;
        if (format == ClassicFormat) { next.ClassicLadderState = state; next.ClassicLadderRuleVersion = LadderRules.RuleVersion; }
        else if (format == WildFormat) { next.WildLadderState = state; next.WildLadderRuleVersion = LadderRules.RuleVersion; }
        else if (format == ClassicTgtFormat) { next.ClassicTgtLadderState = state; next.ClassicTgtLadderRuleVersion = LadderRules.RuleVersion; }
        else { next.LadderState = state; next.LadderRuleVersion = LadderRules.RuleVersion; }
        return state;
    }

    private static void ValidateAscensions(LocalProfileData profile)
    {
        if (profile.Ascensions == null || profile.Ascensions.Any(row => row == null || !LadderFormats.Contains(row.Format) || !ValidDate(row.Utc, true)))
            throw new InvalidOperationException("Invalid ladder ascension.");
        foreach (var rows in profile.Ascensions.GroupBy(row => row.Format)) {
            int count = RankedMatches(profile, rows.Key).Count, last = -1;
            foreach (var row in rows) {
                if (row.MatchCount <= last || row.MatchCount > count) throw new InvalidOperationException("Invalid ladder ascension.");
                last = row.MatchCount;
            }
        }
    }

    public bool LadderArrivedByWin => ArrivedByWin(StandardFormat);
    public bool ArrivedByWin(bool classic) => ArrivedByWin(classic ? ClassicFormat : StandardFormat);
    public bool ArrivedByWin(string format) => ArrivedByWin(RankedMatches(data, format), LadderFor(format).StarIndex);
    // Whether a win brought the ladder to stars; a season reset or an ascension since the last move did not.
    internal static bool ArrivedByWin(IEnumerable<LocalMatchRecord> ranked, int stars)
    {
        var last = ranked.Select(match => match.Ladder)
            .LastOrDefault(r => r != null && r.LadderRuleVersion >= LadderRules.RuleVersion && r.StarsGained != 0);
        return last != null && last.StarsGained > 0 && last.StarsAfter == stars;
    }
    public LocalLadderReceipt LadderReceipt(string matchId) => Copy(data.Matches.SingleOrDefault(match => match.Id == matchId)?.Ladder);

    private static LadderPosition LadderOf(LocalProfileData profile) => FormatLadder(profile, StandardFormat);
    private static LadderPosition FormatLadder(LocalProfileData profile, bool classic) => FormatLadder(profile, classic ? ClassicFormat : StandardFormat);
    private static LadderPosition FormatLadder(LocalProfileData profile, string format)
    {
        var state = LadderStateOf(profile, format);
        int version = LadderRuleVersionOf(profile, format);
        if (version == LadderRules.RuleVersion)
            return LadderRules.Validate(new LadderPosition {
                StarIndex = state.StarIndex, BestStarIndex = state.BestStarIndex, Multiplier = state.Multiplier,
                StreakWins = state.StreakWins, PlacementGames = state.PlacementGames, Rating = state.HiddenRating.Value,
                LegendReached = state.LegendReached
            });
        return LegacySeed(RankedMatches(profile, format));
    }

    private static LocalLadderState LadderStateOf(LocalProfileData profile, string format) => format == ClassicFormat ? profile.ClassicLadderState
        : format == WildFormat ? profile.WildLadderState : format == ClassicTgtFormat ? profile.ClassicTgtLadderState : profile.LadderState;
    private static int LadderRuleVersionOf(LocalProfileData profile, string format) => format == ClassicFormat ? profile.ClassicLadderRuleVersion
        : format == WildFormat ? profile.WildLadderRuleVersion : format == ClassicTgtFormat ? profile.ClassicTgtLadderRuleVersion : profile.LadderRuleVersion;
    private static LocalLadderCalibration LadderCalibrationOf(LocalProfileData profile, string format) => format == ClassicFormat ? profile.ClassicLadderCalibration
        : format == WildFormat ? profile.WildLadderCalibration : format == ClassicTgtFormat ? profile.ClassicTgtLadderCalibration : profile.LadderCalibration;

    // #37: the ladder reads ranked matches only. A Casual record never carries a ladder receipt and never moves stars,
    // hidden rating, calibration, Legend number or the NPC field's drift epoch.
    internal static List<LocalMatchRecord> RankedMatches(LocalProfileData profile, bool classic = false) =>
        RankedMatches(profile, classic ? ClassicFormat : StandardFormat);
    internal static List<LocalMatchRecord> RankedMatches(LocalProfileData profile, string format) =>
        profile.Matches.Where(match => format == ClassicFormat ? match.Mode == CasualRules.ClassicRanked
            : format == WildFormat ? match.Mode == CasualRules.WildRanked
            : format == ClassicTgtFormat ? match.Mode == CasualRules.ClassicTgtRanked : match.Mode == null).ToList();
    internal int RankedMatchCount => data.Matches.Count(match => match.Mode == null);
    public IReadOnlyList<LocalMatchRecord> RankedHistory => RankedMatches(data).Select(Copy).ToArray();
    public IReadOnlyList<LocalMatchRecord> CasualHistory => data.Matches.Where(match => CasualRules.IsStandardCasual(match.Mode)).Select(Copy).ToArray();
    // Hidden Casual matchmaking rating: the stored one, else the seed the first Casual settlement will store.
    public double CasualRating => data.CasualRating ?? CasualRules.Seed(EffectiveLadder(data).Rating);

    public bool PrefersCasual => CasualRules.IsCasual(data.PlayMode);
    // Remembers the native picker's mode for the next launch; a no-op when unchanged (no commit per picker open).
    public void SetPreferredPlayMode(bool casual)
    {
        SetPreferredPlayMode(casual, PreferredFormat);
    }

    public bool IsClassicPreferred => CasualRules.IsClassic(data.PlayMode);
    // Which Classic era the Classic play mode last used; the native picker shows that era's ladder.
    public bool IsClassicTgtPreferred => CasualRules.IsClassicTgt(data.PlayMode);
    public string PreferredFormat => IsClassicTgtPreferred ? ClassicTgtFormat : IsClassicPreferred ? ClassicFormat
        : IsWildPreferred ? WildFormat : StandardFormat;
    public bool IsWildPreferred => CasualRules.IsWild(data.PlayMode);
    // classic: keeps the Classic era last played (Launch or The Grand Tournament).
    public void SetPreferredPlayMode(bool casual, bool classic) => SetPreferredPlayMode(casual,
        !classic ? StandardFormat : IsClassicTgtPreferred ? ClassicTgtFormat : ClassicFormat);
    public void SetPreferredPlayMode(bool casual, string format)
    {
        bool classicTgt = format == ClassicTgtFormat;
        bool classic = format == ClassicFormat;
        bool wild = format == WildFormat;
        // A fallback session can play Standard without overwriting the format remembered on a compatible client.
        if ((classic || classicTgt || IsClassicPreferred) && !FairPackRules.IsKnown(FairPackRules.Classic)) return;
        if ((wild || IsWildPreferred) && !FairPackRules.IsKnown(FairPackRules.Wild)) return;
        string mode = classicTgt ? (casual ? CasualRules.ClassicTgtMode : CasualRules.ClassicTgtRanked)
            : classic ? (casual ? CasualRules.ClassicMode : CasualRules.ClassicRanked)
            : wild ? (casual ? CasualRules.WildMode : CasualRules.WildRanked)
            : casual ? CasualRules.Mode : null;
        if (mode == data.PlayMode) return;
        var next = Snapshot();
        next.PlayMode = mode;
        Commit(next);
    }

    private LocalCasualReceipt SettleCasual(LocalProfileData next, string mode, string result, double? opponentRating)
    {
        bool classic = mode == CasualRules.ClassicMode;
        bool wild = mode == CasualRules.WildMode;
        bool classicTgt = mode == CasualRules.ClassicTgtMode;
        double before = classic ? next.ClassicCasualRating ?? LadderRules.StartRating
            : wild ? next.WildCasualRating ?? LadderRules.StartRating
            : classicTgt ? next.ClassicTgtCasualRating ?? LadderRules.StartRating
            : next.CasualRating ?? CasualRules.Seed(EffectiveLadder(next).Rating);
        double opponent = opponentRating ?? before;
        double after = CasualRules.Apply(before, result, opponent);
        if (classic) next.ClassicCasualRating = after;
        else if (wild) next.WildCasualRating = after;
        else if (classicTgt) next.ClassicTgtCasualRating = after;
        else next.CasualRating = after;
        return new LocalCasualReceipt { RatingBefore = before, RatingAfter = after, OpponentRating = opponent };
    }

    private static double RateRegularArenaMatch(double before, LocalMatchRecord match) =>
        CasualRules.Apply(before, match.Result, match.NpcRating ?? ArenaRules.RegularStartingRating);

    private static double RateUndergroundArenaMatch(double before, LocalMatchRecord match) =>
        CasualRules.Apply(before, match.Result, match.NpcRating ?? ArenaRules.UndergroundStartingRating);

    // Casual receipts chain: each step starts where the previous one ended and follows CasualRules; the stored rating is
    // the last step's. The first step's seed is not replayed (it read the ladder at that time), only range-checked: accepted
    // (review 2026-10-28), the hidden Casual rating only picks opponents and pays nothing.
    private static void ValidateCasual(LocalProfileData profile)
    {
        if (profile.CasualRating.HasValue && !CasualRules.ValidRating(profile.CasualRating.Value))
            throw new InvalidOperationException("Invalid Casual rating.");
        if (profile.PlayMode != null && !CasualRules.IsSideRanked(profile.PlayMode) && !CasualRules.IsCasual(profile.PlayMode))
            throw new InvalidOperationException("Unknown play mode.");
        double? standardLast = null, classicLast = null, wildLast = null, classicTgtLast = null;
        double regularArenaRating = ArenaRules.RegularStartingRating;
        double undergroundArenaRating = ArenaRules.UndergroundStartingRating;
        int regularArenaWins = 0;
        foreach (var match in profile.Matches.Concat(profile.Pending == null ? Enumerable.Empty<LocalMatchRecord>() : new[] { profile.Pending }))
        {
            if (match.Mode != null && !CasualRules.IsSideRanked(match.Mode) && !CasualRules.IsCasual(match.Mode) && !ArenaRules.IsArena(match.Mode))
                throw new InvalidOperationException("Unknown match mode.");
            bool settled = match != profile.Pending;
            // Arena (#6): a run's match has neither a ladder nor a Casual receipt and must name its run; no other mode may.
            if (ArenaRules.IsArena(match.Mode)) {
                if (!Enum.IsDefined(typeof(ArenaMode), match.ArenaMode))
                    throw new InvalidOperationException("Unknown Arena match mode.");
                var rules = DraftRules.For(match.ArenaMode);
                bool regular = match.ArenaMode == ArenaMode.Regular;
                bool underground = match.ArenaMode == ArenaMode.Underground;
                bool tracksOrphans = regular || match.ArenaMode == ArenaMode.Classic;
                var run = profile.FindArenaRun(match.ArenaRunId);
                if (match.Casual != null || match.Ladder != null || (match.TierRewards != null && match.TierRewards.Count != 0)
                    || match.RivalGold != 0 || match.Gold != 0 || match.BonusGold != 0 || match.PackReward
                    || !Guid.TryParseExact(match.ArenaRunId ?? "", "D", out _) || match.Deck != ArenaRules.DeckKey(match.ArenaRunId)
                    || match.ArenaWins < 0 || match.ArenaWins > rules.MaxWins
                    || match.ArenaLosses < 0 || match.ArenaLosses > rules.MaxLosses
                    || match.ArenaWins == rules.MaxWins && match.ArenaLosses == rules.MaxLosses
                    || (!settled || match.ArenaOrphaned) && (match.ArenaWins != 0 || match.ArenaLosses != 0)
                    || match.ArenaOrphaned && (!settled || !tracksOrphans)
                    || settled && (tracksOrphans || underground) && !match.ArenaOrphaned &&
                        (match.Result == "Won" && match.ArenaWins == 0
                        || ArenaRun.IsLoss(match.Result) && match.ArenaLosses == 0)
                    || underground && !settled && run?.Phase != ArenaPhase.Ready
                    || match.ArenaPlayableRedraftCardId != null && (!underground || !ValidAchievementCardId(match.ArenaPlayableRedraftCardId)
                        || settled && match.ArenaLosses == 0)
                    || (match.Packs != null && match.Packs.Count != 0) || (settled && match.DustReward != 0)
                    || run != null && run.Mode != match.ArenaMode)
                    throw new InvalidOperationException("Invalid Arena match record.");
                // Legacy records predate the Regular rating. Orphan matches never advanced a run.
                if (settled && regular && !match.ArenaOrphaned) {
                    regularArenaRating = RateRegularArenaMatch(regularArenaRating, match);
                    if (match.Result == "Won") regularArenaWins++;
                }
                if (settled && underground) undergroundArenaRating = RateUndergroundArenaMatch(undergroundArenaRating, match);
                continue;
            }
            if (match.ArenaRunId != null || match.ArenaOrphaned || match.ArenaPlayableRedraftCardId != null)
                throw new InvalidOperationException("Arena fields on a non-Arena match.");
            if (!CasualRules.IsCasual(match.Mode) || !settled) {
                if (match.Casual != null) throw new InvalidOperationException("Casual receipt on a ranked or pending match.");
                continue;
            }
            bool classic = match.Mode == CasualRules.ClassicMode;
            bool wild = match.Mode == CasualRules.WildMode;
            bool classicTgt = match.Mode == CasualRules.ClassicTgtMode;
            double? last = classic ? classicLast ?? LadderRules.StartRating : wild ? wildLast ?? LadderRules.StartRating
                : classicTgt ? classicTgtLast ?? LadderRules.StartRating : standardLast;
            var r = match.Casual;
            if (r == null || match.Ladder != null || (match.TierRewards != null && match.TierRewards.Count != 0)
                || !CasualRules.ValidRating(r.RatingBefore) || !CasualRules.ValidRating(r.RatingAfter)
                || double.IsNaN(r.OpponentRating) || double.IsInfinity(r.OpponentRating)
                || (last.HasValue && Math.Abs(last.Value - r.RatingBefore) > RatingTolerance)
                || Math.Abs(CasualRules.Apply(r.RatingBefore, match.Result, r.OpponentRating) - r.RatingAfter) > RatingTolerance)
                throw new InvalidOperationException("Invalid Casual receipt.");
            if (classic) classicLast = r.RatingAfter;
            else if (wild) wildLast = r.RatingAfter;
            else if (classicTgt) classicTgtLast = r.RatingAfter;
            else standardLast = r.RatingAfter;
        }
        bool Matches(double? stored, double? expected) => stored.HasValue == expected.HasValue &&
            (!stored.HasValue || (CasualRules.ValidRating(stored.Value) && Math.Abs(stored.Value - expected.Value) <= RatingTolerance));
        if (!Matches(profile.CasualRating, standardLast) || !Matches(profile.ClassicCasualRating, classicLast) || !Matches(profile.WildCasualRating, wildLast)
            || !Matches(profile.ClassicTgtCasualRating, classicTgtLast))
            throw new InvalidOperationException("Casual rating does not match the last Casual receipt.");
        if (profile.RegularArenaLifetimeWins != regularArenaWins || !CasualRules.ValidRating(profile.RegularArenaRating)
            || Math.Abs(profile.RegularArenaRating - regularArenaRating) > RatingTolerance)
            throw new InvalidOperationException("Regular Arena rating or lifetime wins do not match settled history.");
        if (!Matches(profile.UndergroundArenaRating, undergroundArenaRating))
            throw new InvalidOperationException("Underground Arena rating does not match settled history.");
    }

    private static LadderPosition CheatLegendOne(double rating) => LadderRules.Validate(new LadderPosition {
        StarIndex = LadderRules.LegendIndex, BestStarIndex = LadderRules.LegendIndex, Multiplier = 1,
        PlacementGames = LadderRules.PlacementLength, Rating = rating, LegendReached = true
    });

    internal static double LegendOneCreationRating()
    {
        try { return NpcLegendTopRating?.Invoke(0) ?? 1900d; }
        catch (Exception) { return 1900d; }
    }

    private LadderPosition EffectiveLadder(LocalProfileData profile) => profileOptions.StartLegendOne
        && profile.LadderRuleVersion == 0 && !profile.Matches.Any(match => match.Mode == null) ? CheatLegendOne(profileOptions.LegendRating) : LadderOf(profile);

    // The reservation's position, derived from history alone so the first ladder receipt can be checked against it:
    // star index = the legacy fold; best = the fold at V10 migration (matches without receipts), then its running
    // maximum over the shop's folded rule-1 receipts, exactly as MigrateV9 and ApplyMatchReceipt store them.
    private static LadderPosition LegacySeed(IEnumerable<LocalMatchRecord> matches)
    {
        int stars = 0, best = 0;
        var history = new List<LadderOutcome>();
        foreach (var match in matches)
        {
            stars = NextStars(stars, match.Result);
            best = match.Ladder == null ? stars : Math.Max(best, stars);
            history.Add(LadderRules.Outcome(match.Result));
        }
        return LadderRules.Seed(stars, best, history);
    }

    internal double? ClassicPlacementRating => PreviousPlacementRating(data, ClassicLadder, ClassicFormat);
    internal double? WildPlacementRating => PreviousPlacementRating(data, WildLadder, WildFormat);
    internal double? ClassicTgtPlacementRating => PreviousPlacementRating(data, ClassicTgtLadder, ClassicTgtFormat);
    internal double? PlacementRating => PreviousPlacementRating(data, Ladder, StandardFormat);

    private static double? PreviousPlacementRating(LocalProfileData profile, LadderPosition before, string format = StandardFormat) =>
        before.PlacementGames < LadderRules.PlacementLength
            && !JustAscended(profile, format) ? RankedMatches(profile, format).LastOrDefault()?.Ladder?.PlacementRatingAfter
            : null;
    // The newest ranked match belongs to the climb before the ascension.
    private static bool JustAscended(LocalProfileData profile, string format)
    {
        var last = profile.Ascensions.LastOrDefault(row => row.Format == format);
        return last != null && last.MatchCount == RankedMatches(profile, format).Count;
    }

    private static LocalPlacementOpponent Copy(LocalPlacementOpponent placement) => placement == null ? null :
        new LocalPlacementOpponent { NpcId = placement.NpcId, DeckId = placement.DeckId, Rating = placement.Rating };

    // Applies one settled match to the snapshot's ladder state; call before the match joins the snapshot's history.
    private LocalLadderReceipt SettleLadder(LocalProfileData next, LocalMatchRecord match, string result, double? opponentRating)
    {
        string format = LadderFormat(match.Mode);
        var before = format == StandardFormat ? EffectiveLadder(next) : FormatLadder(next, format);
        double? placementRating = PreviousPlacementRating(next, before, format);
        // A legacy opponent has no rating. Each Elo calculation treats it as equally rated to the player.
        if (opponentRating == null && placementRating.HasValue && match.PlacementOpponent == null)
            match.PlacementOpponent = new LocalPlacementOpponent { Rating = placementRating.Value };
        opponentRating = LadderOpponentRating(match, before.StarIndex, before.Rating, opponentRating);
        double? legendK = before.LegendReached ? LadderRules.LegendStep(before, LadderRules.Outcome(result), opponentRating ?? before.Rating,
            GrindTiers.Find(match.GrindTier).Ladder) : (double?)null;
        var step = LadderRules.Apply(before, LadderRules.Outcome(result), opponentRating ?? before.Rating, GrindTiers.Find(match.GrindTier).Ladder,
            placementRating, match.PlacementOpponent?.Rating, legendK ?? LadderRules.SettledK);
        var after = step.After;
        int? legendBefore = null, legendAfter = null;
        if (after.LegendReached)
        {
            var history = RankedMatches(next, format);
            if (before.LegendReached)
            {
                legendBefore = history.LastOrDefault()?.Ladder?.LegendNumberAfter;
                if (result != "Abandoned") legendBefore = legendBefore ?? LegendNumberAt(before.Rating, history.Count);
            }
            legendAfter = result == "Abandoned" ? legendBefore
                : LegendNumberAt(after.Rating, history.Count + 1) ?? legendBefore;
            // Keep the result monotonic on wins even when the NPC field advances to a new epoch.
            if (step.Outcome == LadderOutcome.Win && legendBefore.HasValue && legendAfter > legendBefore)
                legendAfter = legendBefore;
        }
        StoreLadder(next, format, after);
        return new LocalLadderReceipt {
            LadderRuleVersion = LadderRules.RuleVersion, Outcome = step.Outcome.ToString(),
            StarsBefore = before.StarIndex, StarsAfter = after.StarIndex, BestBefore = before.BestStarIndex, BestAfter = after.BestStarIndex,
            StarsGained = step.StarsGained, MultiplierBefore = before.Multiplier, MultiplierAfter = after.Multiplier,
            StreakBefore = before.StreakWins, StreakAfter = after.StreakWins,
            PlacementBefore = before.PlacementGames, PlacementAfter = after.PlacementGames,
            RatingBefore = before.Rating, RatingAfter = after.Rating, OpponentRating = step.OpponentRating,
            LegendNumberBefore = legendBefore, LegendNumberAfter = legendAfter,
            PlacementRatingAfter = step.PlacementRatingAfter, LegendK = legendK,
            StreakBonus = step.StreakBonus, StoppedAtDiamondFive = step.StoppedAtDiamondFive, LegendReached = step.LegendReachedNow,
            FloorsReached = FloorIds(step.FloorsReached)
        };
    }

    private static int LegacyPrefix(LocalProfileData profile) => RankedMatches(profile)
        .TakeWhile(match => match.Ladder == null || match.Ladder.LadderRuleVersion < LadderRules.RuleVersion).Count();

    private static bool TryCalibrateLadder(LocalProfileData profile)
    {
        if (profile.LadderCalibration != null || profile.Pending != null || profile.Ascensions.Any(row => row.Format == StandardFormat)
            || profile.Seasons.Any(season => season.Resets.Any(row => row.Format == StandardFormat))) return false;
        int legacy = LegacyPrefix(profile);
        if (legacy == 0 || LegacySeed(RankedMatches(profile).Take(legacy)).PlacementGames != LadderRules.PlacementLength) return false;
        var position = LadderOf(profile);
        position.Rating = LadderRules.StartRating;
        position.PlacementGames = 0;
        var state = profile.LadderState ?? new LocalLadderState();
        state.StarIndex = position.StarIndex; state.BestStarIndex = position.BestStarIndex; state.Multiplier = position.Multiplier;
        state.StreakWins = position.StreakWins; state.PlacementGames = position.PlacementGames; state.HiddenRating = position.Rating;
        state.LegendReached = position.LegendReached;
        profile.LadderState = state;
        profile.LadderRuleVersion = LadderRules.RuleVersion;
        profile.LadderCalibration = new LocalLadderCalibration { Version = 1, MatchCount = RankedMatches(profile).Count };
        return true;
    }

    // Replay the frozen old seed/receipts, with one derived difficulty transition at the persisted boundary.
    private static void ValidateLadder(LocalProfileData profile, double legendRating = 0)
    {
        try {
            ValidateCasual(profile);
            ValidateAscensions(profile);
            ValidateSeasons(profile);
            ValidateLadderCore(profile, legendRating, StandardFormat);
            ValidateLadderCore(profile, 0, ClassicFormat);
            ValidateLadderCore(profile, 0, WildFormat);
            ValidateLadderCore(profile, 0, ClassicTgtFormat);
        }
        catch (ArgumentException error) { throw new InvalidOperationException("Invalid ladder state: " + error.Message); }
    }

    private static void ValidateLadderCore(LocalProfileData profile, double legendRating, string format)
    {
        bool classic = format == ClassicFormat;
        bool wild = format == WildFormat;
        bool classicTgt = format == ClassicTgtFormat;
        bool sideFormat = classic || wild || classicTgt;
        if (profile.Pending?.Ladder != null) throw new InvalidOperationException("Pending match with a ladder receipt.");
        string pendingFormat = CasualRules.IsSideRanked(profile.Pending?.Mode) ? LadderFormat(profile.Pending.Mode) : StandardFormat;
        if (profile.Pending?.PlacementOpponent != null && pendingFormat == format && FormatLadder(profile, format).PlacementGames >= LadderRules.PlacementLength)
            throw new InvalidOperationException("Pending placement opponent outside placement.");
        var matches = RankedMatches(profile, format);
        if (sideFormat) ValidateSideMilestones(profile, matches, format);
        var marker = LadderCalibrationOf(profile, format);
        int version = LadderRuleVersionOf(profile, format);
        var state = LadderStateOf(profile, format);
        int legacy = sideFormat ? 0 : LegacyPrefix(profile);
        if (sideFormat && version == 0 && state != null) throw new InvalidOperationException("Unexpected " + format + " ladder state.");
        var expected = legendRating > 0 && legacy == 0 ? CheatLegendOne(legendRating) : LegacySeed(matches.Take(legacy));
        if (marker != null && (marker.Version != 1 || marker.MatchCount < legacy || marker.MatchCount > matches.Count
            || legacy == 0 || expected.PlacementGames != LadderRules.PlacementLength))
            throw new InvalidOperationException("Invalid ladder calibration.");
        // Profile rule version 0 = V10 reservation (receipts, if any, are the folded legacy rule 1).
        if (version != 0 && version != LadderRules.RuleVersion)
            throw new InvalidOperationException("Unknown ladder rule version.");
        if (version == 0)
        {
            if (marker != null || legacy != matches.Count)
                throw new InvalidOperationException("Ladder receipt/calibration without ladder state.");
            FormatLadder(profile, format);
            return;
        }
        if (state?.HiddenRating == null)
            throw new InvalidOperationException("Missing ladder state.");
        var position = FormatLadder(profile, format);
        var restarts = LadderRestarts(profile, format);
        if (restarts.Any(row => row.MatchCount < legacy)) throw new InvalidOperationException("Invalid ladder restart.");
        if (matches.Count == 0 && marker == null && restarts.Count == 0 && !state.LegendOne && Same(position, LadderRules.Fresh())) return;
        double? placementRating = null;
        // Whether this climb was at Legend, before or after season resets; best = the season's best rank so far.
        bool legend = expected.LegendReached;
        int restart = 0, best = SeasonBest(matches.Take(legacy), expected.BestStarIndex);
        for (int i = legacy; i <= matches.Count; i++)
        {
            if (marker != null && marker.MatchCount == i) {
                expected.Rating = LadderRules.StartRating;
                expected.PlacementGames = 0;
                placementRating = null;
            }
            for (; restart < restarts.Count && restarts[restart].MatchCount == i; restart++) {
                var row = restarts[restart];
                if (row.Season != null) {
                    if (row.Season.BestStarIndex != best) throw new InvalidOperationException("Season reset does not match the season's best rank.");
                    expected = SeasonRules.Reset(expected, best, row.Months);
                    best = expected.BestStarIndex;
                    continue;
                }
                if (!legend) throw new InvalidOperationException("A ladder can only ascend from Legend.");
                expected = LadderRules.Fresh();
                placementRating = null;
                legend = false;
            }
            if (i == matches.Count) break;
            var match = matches[i];
            var r = match.Ladder;
            if (r == null || r.LadderRuleVersion != LadderRules.RuleVersion || r.Outcome != LadderRules.Outcome(match.Result).ToString()
                || r.FloorsReached == null || r.StarsGained != r.StarsAfter - r.StarsBefore
                || r.RatingBefore == null || r.RatingAfter == null || r.OpponentRating == null
                || r.LegendNumberBefore.HasValue && (r.LegendNumberBefore <= 0 || r.StarsBefore != LadderRules.LegendIndex)
                || r.LegendNumberAfter.HasValue && (r.LegendNumberAfter <= 0 || r.StarsAfter != LadderRules.LegendIndex)
                || double.IsNaN(r.OpponentRating.Value) || double.IsInfinity(r.OpponentRating.Value)
                || (r.LegendK.HasValue && r.StarsBefore != LadderRules.LegendIndex)
                || !Same(expected, ReceiptPosition(r, before: true), i == legacy && marker?.MatchCount != i ? RatingTolerance : 0))
                throw new InvalidOperationException("Invalid ladder receipt.");
            var placement = match.PlacementOpponent;
            if (placement != null && expected.PlacementGames >= LadderRules.PlacementLength)
                throw new InvalidOperationException("Placement opponent outside placement.");
            if (placement != null && placement.NpcId == null && (placement.Rating != placementRating || r.OpponentRating != r.RatingBefore))
                throw new InvalidOperationException("Invalid unrated placement opponent.");
            var replay = LadderRules.Apply(ReceiptPosition(r, before: true), LadderRules.Outcome(match.Result), r.OpponentRating.Value,
                GrindTiers.Find(match.GrindTier).Ladder, placementRating, placement?.Rating, r.LegendK ?? LadderRules.SettledK);
            if (replay.PlacementRatingAfter.HasValue != r.PlacementRatingAfter.HasValue
                || r.PlacementRatingAfter.HasValue && !(Math.Abs(replay.PlacementRatingAfter.Value - r.PlacementRatingAfter.Value) <= RatingTolerance))
                throw new InvalidOperationException("Invalid placement rating.");
            placementRating = r.PlacementRatingAfter;
            if (!Same(replay.After, ReceiptPosition(r, before: false), RatingTolerance) || replay.StarsGained != r.StarsGained || replay.StreakBonus != r.StreakBonus
                || replay.StoppedAtDiamondFive != r.StoppedAtDiamondFive || replay.LegendReachedNow != r.LegendReached
                || !FloorIds(replay.FloorsReached).SequenceEqual(r.FloorsReached))
                throw new InvalidOperationException("Ladder receipt does not follow the rules.");
            expected = ReceiptPosition(r, before: false);
            legend |= expected.LegendReached;
            best = Math.Max(best, expected.BestStarIndex);
        }
        if (state.LegendOne && !legend) throw new InvalidOperationException("Legend #1 outside Legend.");
        if ((legacy == matches.Count && marker == null && restarts.Count == 0) || !Same(position, expected))
            throw new InvalidOperationException("Ladder state does not match the last receipt/calibration.");
    }

    private static LadderPosition ReceiptPosition(LocalLadderReceipt r, bool before) => LadderRules.Validate(new LadderPosition {
        StarIndex = before ? r.StarsBefore : r.StarsAfter, BestStarIndex = before ? r.BestBefore : r.BestAfter,
        Multiplier = before ? r.MultiplierBefore : r.MultiplierAfter, StreakWins = before ? r.StreakBefore : r.StreakAfter,
        PlacementGames = before ? r.PlacementBefore : r.PlacementAfter, Rating = (before ? r.RatingBefore : r.RatingAfter).Value,
        LegendReached = (before ? r.StarsBefore : r.StarsAfter) == LadderRules.LegendIndex
    });

    // Field copy: History copies every receipt, and an XmlSerializer round trip per match is slow on Mono.
    private static LocalLadderReceipt Copy(LocalLadderReceipt r) => r == null ? null : new LocalLadderReceipt {
        StarsBefore = r.StarsBefore, StarsAfter = r.StarsAfter, MultiplierBefore = r.MultiplierBefore, MultiplierAfter = r.MultiplierAfter,
        StreakBefore = r.StreakBefore, StreakAfter = r.StreakAfter, RatingBefore = r.RatingBefore, RatingAfter = r.RatingAfter,
        StarsGained = r.StarsGained, FloorsReached = r.FloorsReached?.ToList(), LegendReached = r.LegendReached, LadderRuleVersion = r.LadderRuleVersion,
        LegendNumberBefore = r.LegendNumberBefore, LegendNumberAfter = r.LegendNumberAfter,
        Outcome = r.Outcome, BestBefore = r.BestBefore, BestAfter = r.BestAfter, PlacementBefore = r.PlacementBefore, PlacementAfter = r.PlacementAfter,
        OpponentRating = r.OpponentRating, PlacementRatingAfter = r.PlacementRatingAfter, StreakBonus = r.StreakBonus, StoppedAtDiamondFive = r.StoppedAtDiamondFive,
        LegendK = r.LegendK
    };

    private static List<string> FloorIds(IEnumerable<int> floors) => floors.Select(floor => floor.ToString(CultureInfo.InvariantCulture)).ToList();

    // Replays recompute Elo with Math.Pow; allow a last-digit rounding flip across runtimes, never a rule difference.
    private const double RatingTolerance = 0.002;
    private static bool Same(LadderPosition a, LadderPosition b, double tolerance = 0) =>
        a.StarIndex == b.StarIndex && a.BestStarIndex == b.BestStarIndex && a.Multiplier == b.Multiplier && a.StreakWins == b.StreakWins
        && a.PlacementGames == b.PlacementGames && Math.Abs(a.Rating - b.Rating) <= tolerance && a.LegendReached == b.LegendReached;

}
