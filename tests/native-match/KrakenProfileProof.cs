using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

// Standard is the Year of the Kraken in the save: a Standard deck (KrakenFormat) of Classic printings and the year's
// expansion cards, played on the Standard ladder by the engine's Classic rules in ClassicEra.Kraken.
internal static partial class Program
{
    private static void KrakenProfileProof(string directory)
    {
        var kraken = SabberStoneCore.Config.ClassicEra.Kraken;
        Check(LocalDecks.KrakenEnabled && LocalDecks.KrakenExpansionCards.Value.Length == 518
            && LocalDecks.KrakenExpansionCards.Value.All(c => c.Collectible && !c.Id.StartsWith("VAN_", StringComparison.Ordinal)),
            "Standard adds the collectible Blackrock, TGT, League of Explorers, Old Gods, Karazhan and Gadgetzan cards (all but one)");
        Check(LocalDecks.IsLegalKrakenCard("VAN_EX1_116") && LocalDecks.IsLegalKrakenCard("OG_134") && LocalDecks.IsLegalKrakenCard("CFM_637")
            && LocalDecks.IsKrakenExpansionCard("BRM_002") && !LocalDecks.IsLegalKrakenCard("FP1_001") && !LocalDecks.IsLegalKrakenCard("GVG_087")
            && !LocalDecks.IsLegalKrakenCard("UNG_015") && !LocalDecks.IsLegalKrakenCard("CS2_120") && !LocalDecks.IsLegalKrakenCard("LOE_118"),
            "Kraken legality: Classic printings and the year's sets; no Naxxramas, GvG, later sets, Core printings or Excavated Evil's left-out card");
        // The 2017 display reads the engine's era version.
        Check(Cards.ForClassicEra(Cards.FromId("CFM_325"), kraken).Health == 1 && Cards.FromId("CFM_325").Health != 1
            && Cards.ForClassicEra(Cards.FromId("OG_116"), kraken).Text.Contains("$9")
            && Cards.ForClassicEra(LocalDecks.StoredCard("VAN_EX1_571"), kraken).Cost == 5
            && ReferenceEquals(Cards.ForClassicEra(Cards.FromId("CS2_120"), kraken), Cards.FromId("CS2_120")),
            "Kraken display: Small-Time Buccaneer 1/1, Spreading Madness 9, Force of Nature (5); unchanged cards stay");
        Check(LocalDecks.KrakenStarters.Count == 9 && LocalDecks.KrakenStarters.All(d => d.IsKraken && !d.IsClassic && d.Build().Count == 30),
            "nine Standard starters");

        string path = Path.Combine(directory, "kraken.xml");
        var options = new ProfileOptions { AllCards = true, InfiniteDust = true };
        using (var created = new LocalProfile(path, options)) created.PersistNewProfile(options);
        var starter = LocalDecks.KrakenStarters.Single(d => d.Hero == "HERO_08");
        var opponent = LocalDecks.KrakenStarters.Single(d => d.Hero == "HERO_01");
        var pairs = starter.CardIds.Distinct().ToArray();
        var cards = pairs.Skip(2).SelectMany(id => new[] { id, id }).Concat(new[] { "KAR_009", "KAR_009", "CFM_066", "CFM_066" }).ToArray();
        Check(cards.Length == 30, "Kraken test deck has 30 cards");
        long deckId;
        using (var p = new LocalProfile(path, options)) {
            Check(cards.Distinct().All(id => p.OwnedCount(id) >= 2), "the full-collection sandbox owns the Kraken cards");
            var draft = p.CreateDraft("Kraken Mage", starter.Hero, LocalProfile.KrakenFormat);
            deckId = draft.Id;
            p.SaveDraft(draft.Id, draft.Name, draft.Hero, cards, draft.SortOrder);
            Check(p.GetDraft(deckId).Format == LocalProfile.KrakenFormat && p.IsDeckComplete(deckId) && p.WildCards(deckId).Count == 0,
                "complete Kraken deck");
            void Refuses(string what, Action action) {
                try { action(); } catch (InvalidOperationException) { return; } catch (ArgumentException) { return; }
                throw new Exception("accepted: " + what);
            }
            Refuses("a Naxxramas card", () => p.SaveDraft(deckId, "Kraken Mage", starter.Hero, new[] { "FP1_001" }, 1));
            Refuses("a card after Gadgetzan", () => p.SaveDraft(deckId, "Kraken Mage", starter.Hero, new[] { "UNG_015" }, 1));
            Refuses("a Core printing", () => p.SaveDraft(deckId, "Kraken Mage", starter.Hero, new[] { "CS2_120" }, 1));
            Refuses("a Demon Hunter Standard deck", () => p.CreateDraft("bad", "HERO_10", LocalProfile.KrakenFormat));
            Refuses("sideboards in a Standard deck", () => p.SaveDraft(deckId, "Kraken Mage", starter.Hero, cards, 1,
                new[] { new LocalSideboard { Source = cards[0] } }));
            Check(p.GetDraft(deckId).Cards.SequenceEqual(cards), "refused saves leave the Kraken deck unchanged");

            var saved = p.GetDraft(deckId);
            var snapshot = LocalProfile.PlayableDeck(saved.Name, saved.Hero, saved.Cards, saved.Sideboards, saved.Format);
            Check(snapshot.IsKraken && !snapshot.IsClassic && !snapshot.IsWild, "the saved deck resolves as a Kraken deck");
            NativeUIProjection.ValidateStart(p, "custom:" + deckId, snapshot, true);
            var match = new NativeMatch((_, __) => { }, snapshot, opponent.Id, 23);
            match.Start();
            Check(match.IsKraken && !match.IsClassic && match.Game.FormatType == FormatType.FT_CLASSIC && match.Game.ClassicEra == kraken,
                "a Kraken deck starts an engine Classic match in the Kraken era against a Kraken opponent");
            Refuses("a Kraken deck against a Classic opponent", () => new NativeMatch((_, __) => { }, snapshot,
                LocalDecks.ClassicStarters.First().Id, 23).Start());

            string key = "custom:" + deckId;
            Refuses("a Kraken deck in a Classic mode", () => p.Begin(key, opponent.Id, 1, null, null, null, CasualRules.ClassicRanked));
            Refuses("a Kraken deck in a Wild mode", () => p.Begin(key, opponent.Id, 1, null, null, null, CasualRules.WildRanked));
            int classicStars = p.ClassicLadder.StarIndex;
            int i = 0;
            while (p.Stars < 15 && i++ < 60) {
                var m = p.Begin(key, opponent.Id, i, null, null, null, null);
                var r = p.Settle(m.Id, "Won", 10, false);
                Check(r.Ladder != null, "Kraken ranked receipt");
                p.AcknowledgeRewardPresentation(m.Id);
            }
            Check(p.Stars >= 15 && p.ClassicLadder.StarIndex == classicStars && p.ClassicRankedHistory.Count == 0
                && p.RankedHistoryFor(LocalProfile.StandardFormat).Count == i, "a Kraken deck climbs the Standard ladder");
            var starterMatch = p.Begin(starter.Id, opponent.Id, 99, null, null, null, CasualRules.Mode);
            p.Settle(starterMatch.Id, "Lost", 10, false);
            p.AcknowledgeRewardPresentation(starterMatch.Id);
            Check(p.CasualHistory.Count == 1, "a Standard starter plays Standard Casual");
        }
        using (var p = new LocalProfile(path, options))
            Check(p.GetDraft(deckId).Format == LocalProfile.KrakenFormat && p.IsDeckComplete(deckId), "the Kraken deck survives a reload");

        // Card mastery: Classic printings earn their own versions, and the printed card's when only that one has them.
        LocalAchievementDeckCard Played(string id) => new LocalAchievementDeckCard { BaseCardId = id, Copies = 1 };
        var mastery = new LocalProfileData { Matches = Enumerable.Range(0, 38).Select(n => new LocalMatchRecord {
            Id = "mastery-" + n, Result = "Won", Turns = 8, Mode = n % 2 == 0 ? null : CasualRules.ClassicRanked,
            AchievementContext = new LocalAchievementPendingContext { EligibleWorldMatch = true, PersonalDeck = true,
                MainDeck = new List<LocalAchievementDeckCard> { Played("VAN_EX1_298"), Played("VAN_EX1_383"), Played("VAN_CS2_029") } } }).ToList() };
        LocalCardMastery.Grant(mastery, null);
        LocalCardMastery.Validate(mastery);
        string earned = string.Join(",", mastery.MasteryGrants.Select(g => g.CardId + ":" + g.Premium));
        Check(earned == "EX1_383:1,EX1_383:3,VAN_CS2_029:1,VAN_EX1_298:1,VAN_EX1_298:2,VAN_EX1_383:1", "Classic printings' mastery: " + earned);
        Check(mastery.MasteryGrants.All(g => LocalClassRewards.IsAvailable(g.CardId)), "earned Classic versions show in the collection");

        // Every card a Classic win counts for must reach the client's collection: startup stops on an owned version it dropped.
        // Basic originals such as Swipe (CS2_012) are in no craftable or playable list.
        var printed = LocalDecks.ClassicCards.Value.Select(c => c.Id).Where(id => LocalCardMastery.PrintedCard(id) != null).ToArray();
        foreach (var match in mastery.Matches) match.AchievementContext.MainDeck = printed.Select(Played).ToList();
        LocalCardMastery.Grant(mastery, null);
        var earnedData = ReadProfile(path);
        earnedData.MasteryGrants = mastery.MasteryGrants;
        earnedData.PremiumCollection = mastery.PremiumCollection;
        string earnedPath = Path.Combine(directory, "mastery-originals.xml");
        WriteProfile(earnedPath, earnedData);
        using (var p = new LocalProfile(earnedPath, options)) {
            Check(p.OwnedCount("CS2_012", 1) > 0 && !LocalDecks.IsLegalWildCard("CS2_012"), "the original Swipe is earned and only collected");
            CheckNativeCollection(p, "Classic mastery");
        }
        using (var p = new LocalProfile(path, options))
            Check(!NativeUIProjection.IsNativeCollectible("CS2_012", p)
                && !NativeUIProjection.NativeCollectiblePool(LocalCrafting.CraftableCardIds, p.OwnedCards).Contains("CS2_012"),
                "an original nobody earned stays out of the collection");

        // V23 upgrade: today's Standard decks stay in the save (the client shows them as Wild), with a .v23.bak backup.
        var data = ReadProfile(path);
        var modern = data.CustomDecks.Single(d => d.Id == deckId);
        modern.Format = LocalProfile.StandardFormat;
        modern.CardEntries = new List<LocalDeckCard> { new LocalDeckCard { Id = "CS2_029" } };
        data.Version = 23;
        string v23 = Path.Combine(directory, "kraken-v23.xml");
        WriteProfile(v23, data);
        byte[] original = File.ReadAllBytes(v23);
        using (var p = new LocalProfile(v23, options))
            Check(p.GetDraft(deckId)?.Format == LocalProfile.StandardFormat, "a V23 deck of today's Standard keeps its cards and format");
        Check(ReadProfile(v23).Version == LocalProfile.SaveVersion
            && original.SequenceEqual(File.ReadAllBytes(v23 + ".v23.bak")), "V23 upgrades with a byte-exact backup");
        Console.WriteLine("PASS Kraken Standard profile: legality, display, starters, Kraken decks, Kraken match, mode checks, Standard ladder, reload, V23 upgrade");
    }

    private static void CheckNativeCollection(LocalProfile p, string label)
    {
        var pool = new HashSet<string>(NativeUIProjection.NativeCollectiblePool(LocalCrafting.CraftableCardIds, p.OwnedCards), StringComparer.Ordinal);
        var dropped = p.OwnedCards.Where(row => row.Count > 0 && (!pool.Contains(row.Id) || !NativeUIProjection.IsNativeCollectible(row.Id, p)))
            .Select(row => row.Id + "/" + row.Premium).ToArray();
        Check(dropped.Length == 0, label + ": the client would drop owned cards " + string.Join(",", dropped));
    }
}
