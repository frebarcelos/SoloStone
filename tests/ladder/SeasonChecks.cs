using System.Xml.Serialization;

// Monthly ranked seasons (docs/SEASONS.md) on the Standard ladder; the Classic era's side is in ClassicTgtProfileProof.
internal static class SeasonChecks
{
    static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    static LocalProfileData Read(string path) { using var s = File.OpenRead(path); return (LocalProfileData)new XmlSerializer(typeof(LocalProfileData)).Deserialize(s)!; }
    static void Write(string path, LocalProfileData p) { using var s = File.Create(path); new XmlSerializer(typeof(LocalProfileData)).Serialize(s, p); }
    static int Packs(LocalProfileData data) => data.UnopenedPacks.Where(row => row.PackType == FairPackRules.Standard).Sum(row => row.Count);
    const string Format = LocalProfile.StandardFormat;
    static DateTime Month(int year, int month) => new DateTime(year, month, 3);

    static LocalMatchRecord Play(LocalProfile p, string result)
    {
        var m = p.Begin("mage", "priest", p.History.Count, "npc.n.a", "priest", 1450);
        var settled = p.Settle(m.Id, result, 10, false);
        p.AcknowledgeRewardPresentation(m.Id);
        return settled;
    }

    internal static void Run(string root)
    {
        Rules();
        string path = Path.Combine(root, "season.xml");
        using (var p = new LocalProfile(path))
        {
            Check(p.CurrentSeason == null && p.StartSeason(Month(2026, 12)) && p.CurrentSeason == "2026-12" && p.PendingSeason == null,
                "a new save's first season has nothing to say");
            Check(!p.StartSeason(Month(2026, 12)) && !p.StartSeason(Month(2025, 1)), "the same month or an earlier clock starts nothing");
            Check(p.StartSeason(Month(2027, 1)) && p.PendingSeason == null && Read(path).Seasons[1].Resets.Count == 0, "an unplayed ladder is not reset");
            var pending = p.Begin("mage", "priest", 1);
            Check(!p.StartSeason(Month(2027, 2)), "no season starts under a match");
            p.Settle(pending.Id, "Won", 10, false); p.AcknowledgeRewardPresentation(pending.Id);
            LocalMatchRecord match;
            do match = Play(p, "Won"); while (p.Stars < 150);
            int back = SeasonRules.MonthBack("2027-01");
            var paid = match.TierRewards.Last();
            Check(paid.MilestoneId == "season-back:2027-01" && paid.Grants.Single().Ref == back.ToString() && p.OwnsCardBack(back),
                "reaching Legend pays the month's card back");
            Check(Play(p, "Won").TierRewards.Count == 0, "the month's card back is paid once");
        }
        string legend = Path.Combine(root, "season-legend.xml");
        File.Copy(path, legend);

        var old = Read(path);
        using (var p = new LocalProfile(path))
        {
            double rating = p.Ladder.Rating;
            Check(p.StartSeason(Month(2027, 2)), "the next month starts a season");
            Check(p.Stars == 39 && p.Ladder.BestStarIndex == 39 && LadderRules.RankName(p.Stars) == "Silver 7" && !p.Ladder.LegendReached
                && p.Ladder.Rating == rating && p.Ladder.PlacementGames == 10 && p.Ladder.StreakWins == 0
                && p.Ladder.Multiplier == LadderRules.Multiplier(LadderRules.StartMultiplier(rating), 39, 39), "Legend restarts at Silver 7 with its rating's multiplier");
            Check(!p.LadderArrivedByWin, "the reset rank is not one a win reached");
            var data = Read(path);
            Check(data.GoldBalance == old.GoldBalance + 300 && Packs(data) == Packs(old) + 3
                && data.LadderState.FloorsRewarded.SequenceEqual(old.LadderState.FloorsRewarded), "the Legend chest: 300 gold and 3 Standard packs");
            var season = p.PendingSeason;
            var plans = LocalTierRewardPlan.Build(season.TierRewards, null, id => true);
            Check(plans.Count == 2 && plans[0].Header == "February 2027 season" && plans[0].Tiles.Count == 0
                && plans[0].Captions.SequenceEqual(new[] { "Standard restarts at Silver 7", "Reach Legend on any ladder this month for the "
                    + SeasonRules.BackName(SeasonRules.MonthBack("2027-02")) + " card back" })
                && plans[1].Header == "Standard chest, January 2027" && plans[1].Tiles.Single().Count == 3 && plans[1].Captions.Single() == "300 Gold",
                "the notice and the chest: " + string.Join(" | ", plans.Select(x => x.Header + ": " + string.Join(", ", x.Captions))));
            Check(LocalRewardPresentation.TierRewardText(season.TierRewards).Contains("Standard restarts at Silver 7"), "the plain-text fallback says it too");
            var catchUp = new LocalTierRewardCatchUp();
            var shown = new List<LocalResultsReceipt>();
            for (int i = 0; i < 3; i++) catchUp.Update(p, true, (receipt, done) => { shown.Add(receipt); done(); }, e => throw e);
            Check(shown.Count == 1 && p.PendingSeason == null && !p.AcknowledgeSeason("2027-02"), "the season is shown once");
        }
        using (var p = new LocalProfile(path))
        {
            Check(p.Stars == 39 && p.PendingSeason == null, "a reset ladder reopens");
            Play(p, "Lost");
            var won = Play(p, "Won");
            Check(won.TierRewards.Count == 0, "a rank milestone is not paid twice");
            int best = p.Ladder.BestStarIndex;
            Check(p.StartSeason(Month(2027, 3)) && p.Stars == best * 25 / 95, "the second reset starts from the season's best rank");
            int stars = p.Stars; long gold = Read(path).GoldBalance; int packs = Packs(Read(path));
            Check(p.StartSeason(Month(2027, 6)) && p.Stars == SeasonRules.StartIndex(stars, 3) && Read(path).GoldBalance == gold && Packs(Read(path)) == packs,
                "three idle months reset three times and pay no chest");
            var skipped = p.PendingSeason;
            Check(skipped.Id == "2027-03" && p.AcknowledgeSeason("2027-03") && p.PendingSeason.Id == "2027-06", "unseen seasons are shown oldest first");
        }
        using (var p = new LocalProfile(path)) Play(p, "Won");
        using (new LocalProfile(path)) { }

        string climbed = Path.Combine(root, "season-ascend.xml");
        File.Copy(legend, climbed);
        Ascension(climbed, root);

        Broken(path, data => data.Seasons[2].Resets[0].BestStarIndex = 149, "a reset from another rank");
        Broken(path, data => data.Seasons[2].Resets[0].MatchCount--, "a reset at another match");
        Broken(path, data => data.Seasons.RemoveAt(2), "a missing season");
        Broken(path, data => data.Seasons[1].Id = "2027-13", "an impossible month");
        Broken(path, data => data.Seasons[3].TierRewards.Clear(), null);
        Broken(path, data => data.OwnedCardBacks.Add(49), "a card back without a receipt");

        // V26 had no seasons: the save upgrades with a backup, and the month it opens in is its first season.
        string v26 = Path.Combine(root, "season-v26.xml");
        var before = Read(legend);
        var last = before.Matches.First(m => m.TierRewards?.Any(r => SeasonRules.IsBackId(r.MilestoneId)) == true);
        before.OwnedCardBacks.Remove(int.Parse(last.TierRewards.Last().Grants.Single().Ref));
        last.TierRewards.RemoveAt(last.TierRewards.Count - 1);
        before.Seasons.Clear(); before.Version = 26; Write(v26, before);
        byte[] bytes = File.ReadAllBytes(v26);
        using (var p = new LocalProfile(v26))
        {
            Check(p.Stars == 150 && p.StartSeason(Month(2026, 12)) && p.Stars == 150, "the first season resets nothing");
            var notice = p.PendingSeason;
            Check(notice.TierRewards.Single().MilestoneId == "season:2026-12" && notice.TierRewards[0].Notes.Count == 2, "a played save is told about seasons");
            Check(Play(p, "Lost").TierRewards.Single().MilestoneId == "season-back:2026-12", "a player already at Legend earns the month's back by playing there");
            Check(p.StartSeason(Month(2027, 1)) && p.Stars == 39, "the first reset");
        }
        Check(Read(v26).Version == LocalProfile.SaveVersion && bytes.SequenceEqual(File.ReadAllBytes(v26 + ".v26.bak")), "V26 upgrades with a byte-exact backup");
        using (new LocalProfile(v26)) { }
        Console.WriteLine("PASS ranked seasons: resets, idle months, chests, card back of the month, notices, ascension, reload, refusals, V26 upgrade");
    }

    // Legend #1 stays an open choice after the month ends; ascending before or after a reset replays in order.
    static void Ascension(string path, string root)
    {
        int number = 40;
        LocalProfile.NpcLegendNumber = (rating, index) => number;
        try
        {
            string later = Path.Combine(root, "season-ascend-later.xml");
            using (var p = new LocalProfile(path)) { number = 1; Play(p, "Won"); number = 40; }
            File.Copy(path, later);
            using (var p = new LocalProfile(path))
            {
                p.Ascend(Format);
                Check(p.StartSeason(Month(2027, 2)) && p.Stars == 39 && !p.CanAscend(Format), "an ascension does not lower the season's best rank");
                Play(p, "Won");
            }
            using (new LocalProfile(path)) { }
            using (var p = new LocalProfile(later))
            {
                Check(p.StartSeason(Month(2027, 2)) && p.CanAscend(Format), "the choice to ascend outlives the month");
            }
            using (var p = new LocalProfile(later))
            {
                p.Ascend(Format);
                Check(p.Stars == 0 && p.AscensionLevel(Format) == 1 && !p.CanAscend(Format), "ascending after the reset");
                Check(p.StartSeason(Month(2027, 3)) && p.Stars == 10, "an idle month after it");
            }
            using (var p = new LocalProfile(later)) { Play(p, "Won"); Check(p.StartSeason(Month(2027, 4)), "and a played one"); }
            using (new LocalProfile(later)) { }
        }
        finally { LocalProfile.NpcLegendNumber = null; }
    }

    static void Rules()
    {
        Check(SeasonRules.StartIndex(150, 1) == 39 && LadderRules.RankName(SeasonRules.StartIndex(135, 1)) == "Silver 9"
            && LadderRules.RankName(SeasonRules.StartIndex(60, 1)) == "Bronze 5" && SeasonRules.StartIndex(150, 2) == 10
            && SeasonRules.StartIndex(150, 100000) == 0 && SeasonRules.StartIndex(3, 1) == 0, "start ranks");
        Check(new[] { 0, 30, 60, 90, 120, 149, 150 }.Select(SeasonRules.Gold).SequenceEqual(new[] { 50, 75, 100, 150, 200, 200, 300 })
            && new[] { 29, 59, 89, 119, 135, 150 }.Select(SeasonRules.Packs).SequenceEqual(new[] { 0, 1, 1, 2, 2, 3 }), "chests by best rank");
        var year = Enumerable.Range(1, 5).Select(month => SeasonRules.MonthBack("2027-0" + month)).ToArray();
        Check(year.Distinct().Count() == 5 && year.Concat(new[] { LocalProfile.ClassicFormat, LocalProfile.WildFormat, LocalProfile.ClassicTgtFormat }
            .Select(format => SeasonRules.FirstLegendBack(format)!.Value)).All(id => LocalShop.ReservedCardBacks.Contains(id) && SeasonRules.BackName(id) != null)
            && SeasonRules.FirstLegendBack(Format) == null, "every season card back is named and never sold");
        Check(SeasonRules.Month("2027-01") - SeasonRules.Month("2026-12") == 1 && !SeasonRules.ValidId("2026-1") && !SeasonRules.ValidId("2026-13"), "months");
        Check(LocalLadderMilestones.DisplayName("classic-tgt-legend-back") == "Grand Tournament Legend card back"
            && LocalLadderMilestones.DisplayName("classic-tgt-legend") == "Grand Tournament Legend"
            && LocalLadderMilestones.DisplayName("classic-tgt-30") == "Grand Tournament Silver"
            && LocalLadderMilestones.DisplayName("season-back:2027-01") == "Legend in January 2027", "reward names");
        foreach (double rating in new[] { 600d, 1000, 1400, 1700, 2400 })
            foreach (int best in new[] { 0, 60, 135, 150 })
                SeasonRules.Reset(new LadderPosition { Rating = rating, PlacementGames = 10 }, best, 1);
    }

    // what: the refusal expected, or null when the change must still load.
    static void Broken(string path, Action<LocalProfileData> change, string? what)
    {
        string copy = path + ".broken.xml";
        var data = Read(path); change(data); Write(copy, data);
        bool refused = false;
        try { using (new LocalProfile(copy)) { } } catch (InvalidOperationException) { refused = true; }
        Check(refused == (what != null), what ?? "a season without notices still loads");
    }
}
