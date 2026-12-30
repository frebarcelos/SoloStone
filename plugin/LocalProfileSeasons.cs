using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

// Monthly ranked seasons (docs/SEASONS.md). A season is a calendar month on the player's computer, "2026-12".
public sealed class LocalSeason
{
    public string Id; public string Utc;
    public List<LocalSeasonReset> Resets = new List<LocalSeasonReset>();
    // The season's opening notice, the last season's chests and the card backs owed when it began.
    public List<LocalTierReward> TierRewards = new List<LocalTierReward>();
    public bool Acknowledged;
}
// One ladder sent back when the season began, after MatchCount of its ranked matches and Ascensions of its ascensions.
// BestStarIndex is its best rank of the season that ended; the new rank follows from it.
public sealed class LocalSeasonReset { public string Format; public int MatchCount; public int Ascensions; public int BestStarIndex; }

public static class SeasonRules
{
    // 2015: back to rank 25, with one star for each rank reached above it: 25 of the 95 stars of that climb.
    private const int ResetStars = 25, ResetClimb = 95;
    // By best rank of the season: Bronze, Silver, Gold, Platinum, Diamond, Legend (owner 2026-12-30).
    private static readonly int[] ChestGold = { 50, 75, 100, 150, 200, 300 }, ChestPacks = { 0, 1, 1, 2, 2, 3 };
    private const string NoticePrefix = "season:", ChestPrefix = "season-chest:", BackPrefix = "season-back:", LegendBackSuffix = "-legend-back";
    // Old ranked-season card backs the shop does not sell (LocalShop.ReservedCardBacks); ids from the Hearthstone wiki's list.
    private static readonly int[] MonthBacks = { 16, 17, 22, 30, 35 };
    private static readonly Dictionary<int, string> BackNames = new Dictionary<int, string> {
        { 16, "Maraad" }, { 17, "Lunar New Year" }, { 22, "Cupcake" }, { 30, "Darkspear" }, { 35, "Highmaul" },
        { 28, "Darnassus" }, { 42, "Thrall" }, { 49, "Zul'Drak" } };

    public static string Id(DateTime local) => local.ToString("yyyy-MM", CultureInfo.InvariantCulture);
    public static bool ValidId(string id) => id != null && id.Length == 7
        && DateTime.TryParseExact(id, "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);
    // Months since year 0: how many seasons lie between two ids, and the place in the card back rotation.
    public static int Month(string id) => int.Parse(id.Substring(0, 4), CultureInfo.InvariantCulture) * 12
        + int.Parse(id.Substring(5), CultureInfo.InvariantCulture) - 1;
    public static string MonthName(string id) => DateTime.ParseExact(id, "yyyy-MM", CultureInfo.InvariantCulture)
        .ToString("MMMM yyyy", CultureInfo.InvariantCulture);

    // A month without games resets again from where the player stood.
    public static int StartIndex(int bestStarIndex, int months)
    {
        int index = bestStarIndex;
        for (; months > 0 && index > 0; months--) index = index * ResetStars / ResetClimb;
        return index;
    }
    // Rating and placement stay, and the rating sets the star multiplier of the new season.
    public static LadderPosition Reset(LadderPosition before, int bestStarIndex, int months)
    {
        int index = StartIndex(bestStarIndex, months);
        return LadderRules.Validate(new LadderPosition { StarIndex = index, BestStarIndex = index, Rating = before.Rating,
            PlacementGames = before.PlacementGames,
            Multiplier = LadderRules.Multiplier(LadderRules.StartMultiplier(before.Rating), index, index) });
    }

    public static int Gold(int bestStarIndex) => ChestGold[bestStarIndex / 30];
    public static int Packs(int bestStarIndex) => ChestPacks[bestStarIndex / 30];
    public static int MonthBack(string id) => MonthBacks[Month(id) % MonthBacks.Length];
    // Standard's first Legend pays the Legend back of its milestone.
    public static int? FirstLegendBack(string format) => format == LocalProfile.ClassicFormat ? 28 : format == LocalProfile.WildFormat ? 49
        : format == LocalProfile.ClassicTgtFormat ? 42 : (int?)null;
    public static bool IsCardBack(int id) => BackNames.ContainsKey(id);
    public static string BackName(int id) => BackNames.TryGetValue(id, out string name) ? name : null;

    public static string NoticeId(string season) => NoticePrefix + season;
    public static string ChestId(string season, string format) => ChestPrefix + season + ":" + format;
    public static string BackId(string season) => BackPrefix + season;
    public static bool IsBackId(string milestoneId) => milestoneId != null && milestoneId.StartsWith(BackPrefix, StringComparison.Ordinal);

    public static string LadderName(string format) => format == LocalProfile.WildFormat ? "Wild" : format == LocalProfile.ClassicFormat ? "Classic"
        : format == LocalProfile.ClassicTgtFormat ? "Grand Tournament" : "Standard";

    // The full title of a season reward, or null for a rank milestone (which was "reached").
    public static string Title(string milestoneId)
    {
        if (milestoneId == null) return null;
        string After(string prefix) => milestoneId.StartsWith(prefix, StringComparison.Ordinal) && milestoneId.Length >= prefix.Length + 7
            && ValidId(milestoneId.Substring(prefix.Length, 7)) ? milestoneId.Substring(prefix.Length, 7) : null;
        string season = After(NoticePrefix);
        if (season != null) return MonthName(season) + " season";
        season = After(ChestPrefix);
        if (season != null) return LadderName(milestoneId.Substring(milestoneId.LastIndexOf(':') + 1)) + " chest, " + MonthName(season);
        season = After(BackPrefix);
        if (season != null) return "Legend in " + MonthName(season);
        if (!milestoneId.EndsWith(LegendBackSuffix, StringComparison.Ordinal)) return null;
        return LocalLadderMilestones.DisplayName(milestoneId.Substring(0, milestoneId.Length - "-back".Length)) + " card back";
    }
}

public sealed partial class LocalProfile
{
    public string CurrentSeason => data.Seasons.LastOrDefault()?.Id;
    // The oldest season whose opening rewards were not shown yet, with the lines its notice says.
    public LocalSeason PendingSeason
    {
        get
        {
            int index = data.Seasons.FindIndex(row => !row.Acknowledged);
            if (index < 0) return null;
            var season = Copy(data.Seasons[index]);
            var notice = season.TierRewards.FirstOrDefault(row => row.MilestoneId == SeasonRules.NoticeId(season.Id));
            if (notice == null) return season;
            if (index == 0) notice.Notes.Add("Ranks restart every month from now on, and each ladder you play pays a chest.");
            else
            {
                int months = SeasonRules.Month(season.Id) - SeasonRules.Month(data.Seasons[index - 1].Id);
                foreach (var reset in season.Resets)
                    notice.Notes.Add(SeasonRules.LadderName(reset.Format) + " restarts at "
                        + LadderRules.RankName(SeasonRules.StartIndex(reset.BestStarIndex, months)));
            }
            int back = SeasonRules.MonthBack(season.Id);
            if (!data.OwnedCardBacks.Contains(back))
                notice.Notes.Add("Reach Legend on any ladder this month for the " + SeasonRules.BackName(back) + " card back");
            return season;
        }
    }

    public bool AcknowledgeSeason(string id)
    {
        if (data.Seasons.All(row => row.Id != id)) throw new InvalidOperationException("Unknown season acknowledgement.");
        if (data.Seasons.Single(row => row.Id == id).Acknowledged) return false;
        var next = Snapshot();
        next.Seasons.Single(row => row.Id == id).Acknowledged = true;
        Commit(next);
        return true;
    }

    // Called once per launch, after an interrupted match was settled. The save's first season resets nothing. A clock that
    // went back changes nothing: the season stays until a later month begins.
    public bool StartSeason(DateTime local)
    {
        string id = SeasonRules.Id(local);
        var last = data.Seasons.LastOrDefault();
        if (data.Pending != null || last != null && string.CompareOrdinal(id, last.Id) <= 0) return false;
        var next = Snapshot();
        var season = new LocalSeason { Id = id, Utc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture) };
        var played = LadderFormats.Where(format => RankedMatches(next, format).Count != 0).ToArray();
        if (last != null)
        {
            int months = SeasonRules.Month(id) - SeasonRules.Month(last.Id);
            foreach (string format in played)
            {
                var matches = RankedMatches(next, format);
                var before = FormatLadder(next, format);
                var opened = LadderRestarts(next, format).LastOrDefault(row => row.Season != null);
                int from = opened?.MatchCount ?? 0, best = SeasonBest(matches.Skip(from),
                    Math.Max(before.BestStarIndex, opened == null ? 0 : SeasonRules.StartIndex(opened.Season.BestStarIndex, opened.Months)));
                bool legendOne = ReachedLegendOne(format);
                season.Resets.Add(new LocalSeasonReset { Format = format, MatchCount = matches.Count,
                    Ascensions = next.Ascensions.Count(row => row.Format == format), BestStarIndex = best });
                StoreLadder(next, format, SeasonRules.Reset(before, best, months)).LegendOne = legendOne;
                if (matches.Count == from) continue;   // not played: no chest
                var chest = new LocalTierReward { MilestoneId = SeasonRules.ChestId(last.Id, format), FirstTime = true };
                int gold = SeasonRules.Gold(best), packs = SeasonRules.Packs(best);
                next.GoldBalance = checked(next.GoldBalance + gold);
                chest.Grants.Add(new LocalTierGrant { Kind = LocalTierGrantKind.Gold, Ref = "gold", Count = gold });
                if (packs > 0) {
                    string type = format == StandardFormat ? FairPackRules.Standard : SideMilestonePack(format);
                    AddPacks(next, type, packs);
                    chest.Grants.Add(new LocalTierGrant { Kind = LocalTierGrantKind.Pack, Ref = type, Count = packs });
                }
                season.TierRewards.Add(chest);
            }
        }
        // Ladders that reached Legend before first-Legend card backs existed.
        foreach (string format in played)
        {
            string legend = SideMilestonePrefix(format) + "legend";
            if (format == StandardFormat || LadderStateOf(next, format)?.FloorsRewarded.Contains(legend) != true) continue;
            var reward = new LocalTierReward { MilestoneId = legend + "-back", FirstTime = true };
            if (GrantSeasonBack(next, reward, SeasonRules.FirstLegendBack(format).Value)) season.TierRewards.Add(reward);
        }
        if (played.Length != 0) season.TierRewards.Insert(0, new LocalTierReward { MilestoneId = SeasonRules.NoticeId(id), FirstTime = true });
        season.Acknowledged = season.TierRewards.Count == 0;
        next.Seasons.Add(season);
        Commit(next);
        Backup("season");
        return true;
    }

    // Adds a card back the player does not own yet; an owned one adds nothing.
    private static bool GrantSeasonBack(LocalProfileData next, LocalTierReward reward, int back)
    {
        if (next.OwnedCardBacks.Contains(back)) return false;
        next.OwnedCardBacks.Add(back);
        reward.Grants.Add(new LocalTierGrant { Kind = LocalTierGrantKind.CardBack, Ref = back.ToString(CultureInfo.InvariantCulture), Count = 1 });
        return true;
    }

    // The month's card back: a ranked match that ends at Legend on any ladder. An abandoned match presents nothing, so the next pays.
    private static LocalTierReward SettleSeasonBack(LocalProfileData next, LocalMatchRecord match)
    {
        var season = next.Seasons.LastOrDefault();
        if (season == null || match.Result == "Abandoned" || match.Ladder.StarsAfter < LadderRules.LegendIndex) return null;
        var reward = new LocalTierReward { MilestoneId = SeasonRules.BackId(season.Id), FirstTime = true };
        return GrantSeasonBack(next, reward, SeasonRules.MonthBack(season.Id)) ? reward : null;
    }

    // An ascension in the season does not lower its best rank.
    private static int SeasonBest(IEnumerable<LocalMatchRecord> matches, int best) =>
        matches.Aggregate(best, (value, match) => Math.Max(value, match.Ladder?.BestAfter ?? 0));

    // A ladder's ascensions and season resets in the order they happened, for the validator's replay.
    private sealed class LadderRestart { internal int MatchCount; internal LocalSeasonReset Season; internal int Months; }
    private static List<LadderRestart> LadderRestarts(LocalProfileData profile, string format)
    {
        var ascensions = profile.Ascensions.Where(row => row.Format == format).ToArray();
        var restarts = new List<LadderRestart>();
        int ascended = 0;
        void Ascend(int until)
        {
            if (until < ascended || until > ascensions.Length) throw new InvalidOperationException("Invalid season reset.");
            for (; ascended < until; ascended++) restarts.Add(new LadderRestart { MatchCount = ascensions[ascended].MatchCount });
        }
        for (int i = 1; i < profile.Seasons.Count; i++)
        {
            var reset = profile.Seasons[i].Resets.SingleOrDefault(row => row.Format == format);
            if (reset == null) continue;
            Ascend(reset.Ascensions);
            restarts.Add(new LadderRestart { MatchCount = reset.MatchCount, Season = reset,
                Months = SeasonRules.Month(profile.Seasons[i].Id) - SeasonRules.Month(profile.Seasons[i - 1].Id) });
        }
        Ascend(ascensions.Length);
        int count = RankedMatches(profile, format).Count, last = 0;
        foreach (var row in restarts)
        {
            if (row.MatchCount < last || row.MatchCount > count || row.Season != null && row.MatchCount == 0)
                throw new InvalidOperationException("Invalid season reset.");
            last = row.MatchCount;
        }
        return restarts;
    }

    private static void ValidateSeasons(LocalProfileData profile)
    {
        string last = "";
        if (profile.Seasons == null) throw new InvalidOperationException("Invalid season list.");
        foreach (var season in profile.Seasons)
        {
            if (season == null || !SeasonRules.ValidId(season.Id) || string.CompareOrdinal(season.Id, last) <= 0 || !ValidDate(season.Utc, true)
                || season.Resets == null || last == "" && season.Resets.Count != 0
                || season.Resets.Any(row => row == null || !LadderFormats.Contains(row.Format))
                || season.Resets.Select(row => row.Format).Distinct().Count() != season.Resets.Count)
                throw new InvalidOperationException("Invalid season.");
            ValidateTierRewards(season.TierRewards);
            last = season.Id;
        }
    }

    private static LocalSeason Copy(LocalSeason season) => season == null ? null : new LocalSeason {
        Id = season.Id, Utc = season.Utc, Resets = season.Resets?.Select(Copy).ToList(),
        TierRewards = season.TierRewards?.Select(Copy).ToList(), Acknowledged = season.Acknowledged
    };
    private static LocalSeasonReset Copy(LocalSeasonReset reset) => reset == null ? null : new LocalSeasonReset {
        Format = reset.Format, MatchCount = reset.MatchCount, Ascensions = reset.Ascensions, BestStarIndex = reset.BestStarIndex
    };
}
