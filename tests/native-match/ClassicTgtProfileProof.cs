using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

// The Classic era through The League of Explorers in the save: a Classic deck that carries the era (ClassicTgtFormat), its
// own match modes, ladder, Casual rating and milestones, and the match it starts.
internal static partial class Program
{
    // The era's ladder ascends alone, pays its floors once across two climbs, and reopens.
    private static void AscendEra(string copy, string source, ProfileOptions options, string deck, string opponent)
    {
        File.Copy(source, copy);
        var number = LocalProfile.NpcLegendNumber;
        LocalProfile.NpcLegendNumber = (_, __) => 1;
        try {
            for (int climb = 1; climb <= 2; climb++)
                using (var p = new LocalProfile(copy, options)) {
                    int paid = 0, before = ReadProfile(copy).ClassicTgtLadderState.FloorsRewarded.Count;
                    while (!p.ClassicTgtLadder.LegendReached) {
                        var m = p.Begin(deck, opponent, 5, null, null, null, CasualRules.ClassicTgtRanked);
                        paid += p.Settle(m.Id, "Won", 10, false).TierRewards.Count;
                        p.AcknowledgeRewardPresentation(m.Id);
                    }
                    Check(climb == 1 ? before + paid == 10 : paid == 0, "era floors are paid once across climbs");
                    int standard = p.Ladder.StarIndex, classic = p.ClassicLadder.StarIndex;
                    p.Ascend(LocalProfile.ClassicTgtFormat);
                    Check(p.AscensionLevel(LocalProfile.ClassicTgtFormat) == climb && p.ClassicTgtLadder.StarIndex == 0
                        && p.Ladder.StarIndex == standard && p.ClassicLadder.StarIndex == classic
                        && p.AscensionLevel(LocalProfile.ClassicFormat) == 0, "the era ladder ascends alone");
                }
            using (var p = new LocalProfile(copy, options))
                Check(p.AscensionLevel(LocalProfile.ClassicTgtFormat) == 2, "an ascended era ladder reopens");
        }
        finally { LocalProfile.NpcLegendNumber = number; }
    }

    // First Legend on the era ladder pays its card back once, saves from before seasons get it at their first season, and a
    // month's end resets and pays this ladder in Classic packs.
    private static void EraSeason(string source, string directory, ProfileOptions options, string deck, string opponent)
    {
        const int Back = 42;
        string path = Path.Combine(directory, "classic-tgt-season.xml");
        var data = ReadProfile(source);
        var legend = data.Matches.SelectMany(m => m.TierRewards ?? new List<LocalTierReward>()).Single(r => r.MilestoneId == "classic-tgt-legend");
        Check(legend.Grants.Count == 4 && legend.Grants[3].Kind == LocalTierGrantKind.CardBack && legend.Grants[3].Ref == "42"
            && data.OwnedCardBacks.Contains(Back), "first era Legend pays the ladder's card back");
        legend.Grants.RemoveAt(3); data.OwnedCardBacks.Remove(Back); data.Version = 26;
        using (var stream = File.Create(path)) new System.Xml.Serialization.XmlSerializer(typeof(LocalProfileData)).Serialize(stream, data);
        using (var p = new LocalProfile(path, options)) {
            Check(!p.OwnedCardBacks.Contains(Back) && p.StartSeason(new DateTime(2026, 12, 30)) && p.OwnedCardBacks.Contains(Back),
                "a save from before seasons gets the card back at its first season");
            Check(p.PendingSeason.TierRewards.Last().MilestoneId == "classic-tgt-legend-back", "and is told");
            LocalMatchRecord m;
            do {
                m = p.Begin(deck, opponent, 5, null, null, null, CasualRules.ClassicTgtRanked);
                m = p.Settle(m.Id, "Won", 10, false);
                p.AcknowledgeRewardPresentation(m.Id);
            } while (!p.ClassicTgtLadder.LegendReached);
            Check(m.TierRewards.Single().MilestoneId == "season-back:2026-12", "Legend on a side ladder pays the month's card back");
            int ClassicPacks() => ReadProfile(path).UnopenedPacks.Where(row => row.PackType == FairPackRules.Classic).Sum(row => row.Count);
            int packs = ClassicPacks();
            Check(p.StartSeason(new DateTime(2027, 1, 1)) && p.ClassicTgtLadder.StarIndex == 39 && ClassicPacks() == packs + 3,
                "the era ladder resets and pays Classic packs");
            Check(p.PendingSeason.Id == "2026-12", "the unseen first season is still owed");
        }
        using (var p = new LocalProfile(path, options)) Check(p.ClassicTgtLadder.StarIndex == 39 && p.CurrentSeason == "2027-01", "the era season reopens");
    }

    private static void ClassicTgtProfileProof(string directory)
    {
        Check(LocalDecks.ClassicTgtEnabled && LocalDecks.ClassicTgtExpansionCards.Value.Length > 300
            && LocalDecks.ClassicTgtExpansionCards.Value.All(c => c.Collectible && !c.Id.StartsWith("VAN_", StringComparison.Ordinal)),
            "the era adds the collectible Naxxramas, GvG, Blackrock, TGT and League of Explorers cards");
        Check(LocalDecks.IsClassicTgtExpansionCard("GVG_087") && LocalDecks.IsLegalClassicTgtCard("GVG_087")
            && !LocalDecks.IsLegalClassicCard("GVG_087"), "era legality: an expansion card is legal only in the era");
        Check(LocalDecks.IsLegalClassicTgtCard("VAN_EX1_116"), "era legality: Classic cards stay legal");
        // The 2015 display (NativeClassicEra) reads the engine's era version: its text, cost and tribe.
        var tgt = SabberStoneCore.Config.ClassicEra.GrandTournament;
        var thunder = Cards.FromId("AT_051");
        var auctioneer = LocalDecks.StoredCard("VAN_EX1_095");
        Check(Cards.ForClassicEra(thunder, tgt).Text.Contains("(5)") && !thunder.Text.Contains("(5)")
            && ReferenceEquals(Cards.ForClassicEra(thunder, SabberStoneCore.Config.ClassicEra.Launch), thunder)
            && Cards.ForClassicEra(auctioneer, tgt).Cost == 6
            && Cards.ForClassicEra(LocalDecks.StoredCard("VAN_EX1_006"), tgt)[SabberStoneCore.Enums.GameTag.CARDRACE] == (int)SabberStoneCore.Enums.Race.MECHANICAL
            && ReferenceEquals(Cards.ForClassicEra(Cards.FromId("CS2_120"), tgt), Cards.FromId("CS2_120")),
            "era display: 2015 text (Elemental Destruction), cost (Gadgetzan Auctioneer) and tribe (Alarm-o-Bot); unchanged cards stay");
        Check(LocalDecks.IsLegalClassicTgtCard("LOE_011") && !LocalDecks.IsLegalClassicTgtCard("OG_280")
            && !LocalDecks.IsLegalClassicTgtCard("CS2_120"),
            "era legality: The League of Explorers, nothing after it, no Core printings");
        var unadmitted = LocalDecks.ClassicTgtExpansionCards.Value.Where(c => !LocalDecks.IsAdmittedWildCard(c.Id)).ToArray();
        Check(unadmitted.Length > 0 && unadmitted.All(c => LocalCrafting.GetIneligibility(c.Id) == CraftIneligibility.None
            || c.Rarity == Rarity.FREE), "era cards outside the Wild catalog are craftable");

        // A Core reprint the player owns also owns its era printing (CORE_GVG_061 -> GVG_061), up to the playset, derived
        // and never stored, so it cannot be disenchanted; a Launch Classic reprint gains nothing.
        Check(LocalProfile.ClassicReprints.TryGetValue("GVG_061", out string musterCore) && musterCore == "CORE_GVG_061",
            "Muster for Battle maps to its Core reprint");
        Dictionary<string, int> Era(params (string Id, int Count)[] rows) {
            var owned = rows.ToDictionary(row => row.Id, row => row.Count, StringComparer.Ordinal);
            LocalProfile.AddEraPrintings(owned); return owned;
        }
        Check(Era(("CORE_GVG_061", 2))["GVG_061"] == 2 && Era(("CORE_GVG_061", 1))["GVG_061"] == 1
            && Era(("CORE_GVG_061", 1), ("GVG_061", 2))["GVG_061"] == 2 && !Era(("CORE_GVG_061", 0)).ContainsKey("GVG_061"),
            "era printing counts the Core copies, up to the playset, never fewer than its own");
        Check(LocalProfile.ClassicReprints.TryGetValue("CS2_024", out string frostbolt) && !Era((frostbolt, 2)).ContainsKey("CS2_024"),
            "a Launch Classic reprint gains no era copy");
        string corePath = Path.Combine(directory, "classic-tgt-core.xml");
        var coreOptions = new ProfileOptions();
        using (var created = new LocalProfile(corePath, coreOptions)) created.PersistNewProfile(coreOptions);
        using (var p = new LocalProfile(corePath, coreOptions)) {
            p.CommitChange(next => { next.CoreGrants.RemoveAll(row => row.Id == "CORE_GVG_061");
                next.CoreGrants.Add(new LocalCardCount { Id = "CORE_GVG_061", Count = 2 }); return true; });
            Check(p.OwnedCount("GVG_061") == 2 && p.StoredOwnedCount("GVG_061", 0) == 0, "the Core copies own the era printing, unstored");
            var refusedDisenchant = new LocalCraftingLedger(p).CommitBatch("GVG_061", CraftDirection.Disenchant, 1, 2);
            Check(!refusedDisenchant.Ok && p.OwnedCount("GVG_061") == 2 && p.StoredOwnedCount("GVG_061", 0) == 0,
                "a derived era copy cannot be disenchanted");
        }

        string path = Path.Combine(directory, "classic-tgt.xml");
        var options = new ProfileOptions { AllCards = true, InfiniteDust = true };
        using (var created = new LocalProfile(path, options)) created.PersistNewProfile(options);
        var starter = LocalDecks.ClassicStarters.Single(d => d.Hero == "HERO_08");
        var opponent = LocalDecks.ClassicStarters.Single(d => d.Hero == "HERO_01");
        // The Mage starter with two pairs swapped for era cards: Zombie Chow and a neutral common outside the Wild catalog.
        string extra = unadmitted.Where(c => c.Class == CardClass.NEUTRAL && c.Rarity == Rarity.COMMON && c.Type == CardType.MINION)
            .Select(c => c.Id).OrderBy(id => id, StringComparer.Ordinal).FirstOrDefault() ?? "GVG_082";
        var pairs = starter.CardIds.Distinct().ToArray();
        var eraCards = pairs.Skip(2).SelectMany(id => new[] { id, id })
            .Concat(new[] { "FP1_001", "FP1_001", extra, extra }).ToArray();
        Check(eraCards.Length == 30, "era test deck has 30 cards");
        long eraId, classicId;
        using (var p = new LocalProfile(path, options)) {
            Check(eraCards.Distinct().All(id => p.OwnedCount(id) >= 2), "the full-collection sandbox owns the era cards");
            var draft = p.CreateDraft("Era Mage", starter.Hero, LocalProfile.ClassicTgtFormat);
            eraId = draft.Id;
            p.SaveDraft(draft.Id, draft.Name, draft.Hero, eraCards, draft.SortOrder);
            Check(p.GetDraft(eraId).Format == LocalProfile.ClassicTgtFormat && p.IsDeckComplete(eraId), "complete TGT-era deck");
            var classic = p.CreateDraft("Launch Mage", starter.Hero, LocalProfile.ClassicFormat);
            classicId = classic.Id;
            p.SaveDraft(classic.Id, classic.Name, classic.Hero, starter.CardIds, classic.SortOrder);
            void Refuses(string what, Action action) {
                try { action(); } catch (InvalidOperationException) { return; } catch (ArgumentException) { return; }
                throw new Exception("accepted: " + what);
            }
            Refuses("an era card in a Launch Classic deck", () => p.SaveDraft(classicId, "Launch Mage", starter.Hero, eraCards, 1));
            Refuses("a card after The League of Explorers", () => p.SaveDraft(eraId, "Era Mage", starter.Hero, new[] { "OG_280" }, 1));
            Refuses("a Core printing in an era deck", () => p.SaveDraft(eraId, "Era Mage", starter.Hero, new[] { "CS2_120" }, 1));
            Refuses("a Demon Hunter era deck", () => p.CreateDraft("bad", "HERO_10", LocalProfile.ClassicTgtFormat));
            Refuses("sideboards in an era deck", () => p.SaveDraft(eraId, "Era Mage", starter.Hero, eraCards, 1,
                new[] { new LocalSideboard { Source = eraCards[0] } }));
            Check(p.GetDraft(eraId).Cards.SequenceEqual(eraCards), "refused saves leave the era deck unchanged");

            var saved = p.GetDraft(eraId);
            var snapshot = LocalProfile.PlayableDeck(saved.Name, saved.Hero, saved.Cards, saved.Sideboards, saved.Format);
            Check(snapshot.IsClassic && snapshot.IsClassicTgt, "the saved era deck resolves as a Classic deck of the era");
            NativeUIProjection.ValidateStart(p, "custom:" + eraId, snapshot, true);
            var match = new NativeMatch((_, __) => { }, snapshot, opponent.Id, 23);
            match.Start();
            Check(match.IsClassicTgt && match.Game.FormatType == FormatType.FT_CLASSIC
                && match.Game.ClassicEra == SabberStoneCore.Config.ClassicEra.GrandTournament,
                "an era deck starts a Classic match in the TGT era against a Classic opponent");
            var launch = new NativeMatch((_, __) => { }, starter, opponent.Id, 23);
            launch.Start();
            Check(!launch.IsClassicTgt && launch.Game.ClassicEra == SabberStoneCore.Config.ClassicEra.Launch, "a Launch Classic deck keeps the Launch era");

            string eraKey = "custom:" + eraId;
            Refuses("an era deck in a Launch Classic mode", () => p.Begin(eraKey, opponent.Id, 1, null, null, null, CasualRules.ClassicRanked));
            Refuses("a Launch Classic deck in an era mode", () => p.Begin(starter.Id, opponent.Id, 1, null, null, null, CasualRules.ClassicTgtRanked));
            int classicStars = p.ClassicLadder.StarIndex;
            int i = 0;
            while (p.ClassicTgtLadder.BestStarIndex < 15 && i++ < 60) {
                var m = p.Begin(eraKey, opponent.Id, i, null, null, null, CasualRules.ClassicTgtRanked);
                var r = p.Settle(m.Id, "Won", 10, false);
                Check(r.Ladder != null && r.TierRewards.All(t => t.MilestoneId.StartsWith("classic-tgt-", StringComparison.Ordinal)
                    && t.Grants.Any(g => g.Kind == LocalTierGrantKind.Pack && g.Ref == FairPackRules.Classic)), "era ranked receipt and milestones");
                p.AcknowledgeRewardPresentation(m.Id);
            }
            Check(p.ClassicTgtLadder.BestStarIndex >= 15 && p.ClassicLadder.StarIndex == classicStars && p.ClassicRankedHistory.Count == 0
                && p.ClassicTgtRankedHistory.Count == i && p.RankedHistoryFor(LocalProfile.ClassicTgtFormat).Count == i,
                "the era ladder moves alone");
            var casual = p.Begin(eraKey, opponent.Id, 99, null, null, null, CasualRules.ClassicTgtMode);
            p.Settle(casual.Id, "Lost", 10, false);
            p.AcknowledgeRewardPresentation(casual.Id);
            Check(p.ClassicTgtCasualHistory.Count == 1 && p.ClassicCasualHistory.Count == 0 && p.ClassicTgtCasualRating < LadderRules.StartRating
                && !p.ClassicCasualRating.Equals(p.ClassicTgtCasualRating), "the era keeps its own Casual rating");
            p.SetPreferredPlayMode(false, LocalProfile.ClassicTgtFormat);
            Check(p.IsClassicPreferred && p.IsClassicTgtPreferred && p.PreferredFormat == LocalProfile.ClassicTgtFormat, "era play preference");
            p.SetPreferredPlayMode(true);
            Check(p.PrefersCasual && p.IsClassicTgtPreferred, "switching to Casual keeps the era");
            p.SetPreferredPlayMode(false, true);
            Check(p.IsClassicTgtPreferred && !p.PrefersCasual, "choosing Classic keeps the era last played");
            p.SetPreferredPlayMode(false, LocalProfile.ClassicFormat);
            Check(p.IsClassicPreferred && !p.IsClassicTgtPreferred, "Launch Classic preference");
        }
        using (var p = new LocalProfile(path, options)) {
            Check(p.GetDraft(eraId).Format == LocalProfile.ClassicTgtFormat && p.IsDeckComplete(eraId)
                && p.ClassicTgtRankedHistory.Count > 0 && p.ClassicTgtCasualHistory.Count == 1,
                "the era deck, ladder and history survive a reload");
        }
        AscendEra(Path.Combine(directory, "classic-tgt-ascension.xml"), path, options, "custom:" + eraId, LocalDecks.ClassicStarters.First().Id);
        EraSeason(Path.Combine(directory, "classic-tgt-ascension.xml"), directory, options, "custom:" + eraId, LocalDecks.ClassicStarters.First().Id);
        // Tamper: an era milestone moved onto the Launch Classic ladder is refused on load.
        var xml = System.Xml.Linq.XDocument.Load(path);
        var floors = xml.Root.Element("ClassicTgtLadderState")?.Element("FloorsRewarded");
        Check(floors != null && floors.Elements().Any(), "the era ladder stores its rewarded floors");
        xml.Root.Element("ClassicTgtLadderState").Element("FloorsRewarded").Elements().First().Remove();
        string tampered = Path.Combine(directory, "classic-tgt-tampered.xml");
        xml.Save(tampered);
        bool refused = false;
        try { using (new LocalProfile(tampered, options)) { } } catch (InvalidOperationException) { refused = true; }
        Check(refused, "era milestone history must match its receipts");
        Console.WriteLine("PASS Classic TGT era profile: legality, crafting, era decks, era match, ladder/Casual/milestone isolation, preference, reload, tamper");
    }
}
