using System.Xml.Serialization;

// Ascension (owner 2026-12-23): Legend #1 lets a ladder restart at Bronze 10 one level up, and in Legend a shifted difficulty's
// opponent is scored at the rating it is shown at, so #1 can be reached. The NPC seams are fakes here.
internal static class AscensionChecks
{
    static void Check(bool value, string message) { if (!value) throw new Exception(message); }
    static void Reject(Action action, string message)
    {
        try { action(); } catch (Exception e) when (e is InvalidOperationException || e is ArgumentException) { return; }
        throw new Exception("Expected rejection: " + message);
    }
    static LocalProfileData Read(string path) { using var s = File.OpenRead(path); return (LocalProfileData)new XmlSerializer(typeof(LocalProfileData)).Deserialize(s); }
    static void Write(string path, LocalProfileData p) { using var s = File.Create(path); new XmlSerializer(typeof(LocalProfileData)).Serialize(s, p); }
    const string Format = LocalProfile.StandardFormat;

    static LocalMatchRecord Play(LocalProfile p, string result, double rating, bool armed = true)
    {
        if (armed) p.ArmNpcDifficulty(p.NpcDifficultyFor(Format));
        var m = p.Begin("mage", "priest", p.History.Count, "npc.n.a", "priest", rating);
        var settled = p.Settle(m.Id, result, 10, false);
        Check(p.Settle(m.Id, result, 10, false).Ladder.RatingAfter == settled.Ladder.RatingAfter, "settling again returns the same receipt");
        p.AcknowledgeRewardPresentation(m.Id);
        return settled;
    }

    internal static void Run(string root)
    {
        int number = 40;
        try
        {
            LocalProfile.NpcLegendNumber = (rating, index) => number;
            LocalProfile.NpcShownRating = (difficulty, rating, stars, player) => Math.Max(player, 1600) + 10;
            Ids();
            string path = Path.Combine(root, "ascension.xml");
            using (var p = new LocalProfile(path))
            {
                p.SetNpcDifficulty(NpcDifficultyIds.Medium);
                Check(!p.CanAscend(Format) && p.AscensionLevel(Format) == 0 && p.NpcDifficultyFor(Format) == "medium", "a fresh ladder cannot ascend");
                while (p.Stars < 150) Check(Play(p, "Won", 1450).Ladder.LegendK == null, "below Legend a receipt stores no Legend step");
                Check(p.History.All(m => m.Ladder.OpponentRating == 1450), "below Legend the NPC's own rating counts");
                double before = p.Ladder.Rating;
                var legend = Play(p, "Won", 1450).Ladder;
                Check(legend.OpponentRating == Math.Max(before, 1600) + 10 && (before < 1600 ? legend.LegendK > LadderRules.LegendK : legend.LegendK == LadderRules.LegendK)
                    && Math.Abs(legend.RatingAfter.Value - LadderRules.Apply(new LadderPosition { StarIndex = 150, BestStarIndex = 150, Multiplier = 1,
                        PlacementGames = 10, Rating = before, LegendReached = true, StreakWins = legend.StreakBefore }, LadderOutcome.Win,
                        legend.OpponentRating.Value, p.GrindTier.Ladder, legendK: legend.LegendK.Value).After.Rating) < .001,
                    "at Legend the shown rating counts, with the Legend step");
                Check(!p.CanAscend(Format), "Legend alone does not open Ascend");
                Reject(() => p.Ascend(Format), "ascending before #1");
                Check(AscensionMenu.OptionsLabel(p) == "Ascension" && AscensionMenu.Status(p, Format) == "Standard: Legend"
                    && AscensionMenu.Badge("Gold 5", 0) == "Gold 5", "no level: plain texts");
                number = 1;
                Play(p, "Won", 1450);
                number = 9;
                Play(p, "Lost", 1450);
                Check(p.CanAscend(Format), "having held #1 keeps Ascend open after losing the place");
                Check(!p.CanAscend(LocalProfile.WildFormat), "other ladders keep their own state");
            }
            string old = Path.Combine(root, "ascension-v24.xml");
            DowngradeToV24(path, old);

            int floors, matches; long gold; int packs;
            using (var p = new LocalProfile(path))
            {
                Check(p.CanAscend(Format), "Ascend stays open after a restart");
                var pending = p.Begin("mage", "priest", 1, "npc.n.a", "priest", 1450);
                Check(!p.CanAscend(Format), "no ascension with a match pending");
                p.Settle(pending.Id, "Won", 10, false);
                Check(!p.CanAscend(Format), "no ascension before the reward was shown");
                p.AcknowledgeRewardPresentation(pending.Id);
                var data = Read(path);
                floors = data.LadderState.FloorsRewarded.Count; gold = data.GoldBalance; packs = data.UnopenedPacks.Sum(row => row.Count); matches = data.Matches.Count;
                p.Ascend(Format);
                Check(p.Stars == 0 && p.Ladder.PlacementGames == 0 && p.Ladder.Rating == LadderRules.StartRating && !p.Ladder.LegendReached
                    && p.AscensionLevel(Format) == 1 && p.NpcDifficultyFor(Format) == "medium@1" && p.NpcDifficulty == "medium",
                    "the ladder restarts at Bronze 10, one level up, and the save's setting stays");
                Check(!p.CanAscend(Format) && p.PlacementRating == null, "the new climb starts clean");
            }
            var after = Read(path);
            Check(after.Version == LocalProfile.SaveVersion && after.GoldBalance == gold && after.UnopenedPacks.Sum(row => row.Count) == packs
                && after.Matches.Count == matches && after.LadderState.FloorsRewarded.Count == floors, "rewards and history stay");

            using (var p = new LocalProfile(path))
            {
                Check(p.Stars == 0 && p.AscensionLevel(Format) == 1, "an ascended ladder reopens");
                LocalMatchRecord match;
                do
                {
                    match = Play(p, "Won", 1500);
                    Check(match.NpcDifficulty == "medium@1" && match.TierRewards.Count == 0, "the second climb records its level and pays no floor twice");
                } while (p.Stars < 150);
                Check(!p.CanAscend(Format), "the second climb needs #1 again");
                number = 1;
                Play(p, "Lost", 1500);
                p.Ascend(Format);
                Check(AscensionMenu.OptionsLabel(p) == "Ascension: 2" && AscensionMenu.Status(p, Format) == "Standard: Bronze 10, ascension 2"
                    && AscensionMenu.Badge("Gold 5", 2) == "Gold 5 (A2)" && AscensionMenu.Action(p, Format) == "Ascend Standard to level 3"
                    && AscensionMenu.Ladders.Contains(Format), "the level is in every text");
                Check(p.AscensionLevel(Format) == 2 && p.NpcDifficultyFor(Format) == "medium@2", "a second ascension");
                Play(p, "Lost", 1500);
            }
            using (var p = new LocalProfile(path)) Check(p.AscensionLevel(Format) == 2 && p.Ladder.PlacementGames == 1, "two ascensions and a match reopen");

            Broken(path, data => data.Ascensions[0].Format = "Other", "unknown ladder");
            Broken(path, data => data.Ascensions[0].MatchCount = 3, "an ascension outside Legend");
            Broken(path, data => data.Ascensions.RemoveAt(1), "a missing ascension");
            Broken(path, data => data.Matches.Last().NpcDifficulty = "medium@11", "a level past the top");
            Broken(path, data => data.NpcDifficulty = "medium@1", "a level in the save's own setting");

            byte[] bytes = File.ReadAllBytes(old);
            using (var p = new LocalProfile(old))
                Check(p.CanAscend(Format) && p.AscensionLevel(Format) == 0, "a V24 save that was paid for Legend #1 can ascend");
            Check(Read(old).Version == LocalProfile.SaveVersion && bytes.SequenceEqual(File.ReadAllBytes(old + ".v24.bak")), "V24 upgrades with a byte-exact backup");
            using (var p = new LocalProfile(old)) { p.Ascend(Format); Play(p, "Won", 1450); }
            using (new LocalProfile(old)) { }
        }
        finally { LocalProfile.NpcLegendNumber = null; LocalProfile.NpcShownRating = null; }
        Console.WriteLine("PASS ascension: Legend #1 opens it, restart one level up, rewards once, Legend scoring, reload, refusals, V24 upgrade");
    }

    // The same history as V24 wrote it: the NPC's own rating and the old step in Legend, no Legend #1 flag.
    static void DowngradeToV24(string from, string to)
    {
        var data = Read(from);
        LocalLadderReceipt last = null;
        foreach (var match in data.Matches)
        {
            var r = match.Ladder;
            if (last != null) r.RatingBefore = last.RatingAfter;
            if (r.StarsBefore == 150)
            {
                r.LegendK = null; r.OpponentRating = match.NpcRating;
                r.RatingAfter = LadderRules.Apply(new LadderPosition { StarIndex = 150, BestStarIndex = 150, Multiplier = 1, PlacementGames = 10,
                    Rating = r.RatingBefore.Value, LegendReached = true, StreakWins = r.StreakBefore }, LadderRules.Outcome(match.Result),
                    r.OpponentRating.Value, GrindTiers.Find(match.GrindTier).Ladder).After.Rating;
            }
            last = r;
        }
        data.LadderState.HiddenRating = last.RatingAfter; data.LadderState.LegendOne = false; data.Version = 24;
        Write(to, data);
    }

    static void Broken(string path, Action<LocalProfileData> change, string what)
    {
        string copy = path + ".broken.xml";
        var data = Read(path); change(data); Write(copy, data);
        Reject(() => { using (new LocalProfile(copy)) { } }, what);
    }

    static void Ids()
    {
        Check(NpcDifficultyIds.At("easy", 0) == "easy" && NpcDifficultyIds.At(null, 2) == "hard@2" && NpcDifficultyIds.At("medium", 40) == "medium@10",
            "difficulty with a level");
        Check(NpcDifficultyIds.TryParse("medium@3", out string setting, out int level) && setting == "medium" && level == 3, "parsed level");
        foreach (string good in new[] { "easy", "medium", "easy@1", "hard@10" }) Check(NpcDifficultyIds.IsMatchStamp(good), good + " is a match stamp");
        foreach (string bad in new[] { null, "", "hard", "extreme", "extreme@1", "medium@0", "medium@03", "medium@+3", "medium@11", "medium@", "@3", "medium@3@1" })
            Check(!NpcDifficultyIds.IsMatchStamp(bad), bad + " is not a match stamp");
    }
}
