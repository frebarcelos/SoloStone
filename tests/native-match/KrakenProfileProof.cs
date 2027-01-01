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
            && Cards.ForClassicEra(Cards.FromId("VAN_EX1_571"), kraken).Cost == 6
            && ReferenceEquals(Cards.ForClassicEra(Cards.FromId("CS2_120"), kraken), Cards.FromId("CS2_120")),
            "Kraken display: Small-Time Buccaneer 1/1, Spreading Madness 9, Force of Nature (6); unchanged cards stay");
        // No 2016 nerf of a Classic card is in, so its printing's own text is right. Only Warsong Commander (October 2015) differs.
        Check(LocalDecks.ClassicCards.Value.Where(c => Cards.ForClassicEra(c, kraken).Text != c.Text).Select(c => c.Id)
            .SequenceEqual(new[] { "VAN_EX1_084" }), "Kraken keeps the 2014 text of Classic cards except Warsong Commander");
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
            // The first Legend win keeps a copy of the winning deck, Classic printings included; the result must save.
            while (!p.Ladder.LegendReached && i++ < 260) {
                var m = p.Begin(key, opponent.Id, i, null, null, null, null);
                p.Settle(m.Id, "Won", 3, false);
                p.AcknowledgeRewardPresentation(m.Id);
            }
            var after = p.Begin(key, opponent.Id, 999, null, null, null, null);
            p.Settle(after.Id, "Lost", 10, false);
            p.AcknowledgeRewardPresentation(after.Id);
        }
        using (var p = new LocalProfile(path, options)) {
            Check(p.GetDraft(deckId).Format == LocalProfile.KrakenFormat && p.IsDeckComplete(deckId), "the Kraken deck survives a reload");
            var legend = p.FeatsSnapshot().LegendDeck;
            Check(p.Ladder.LegendReached && legend != null && !legend.Legacy && legend.DeckName == "Kraken Mage" && legend.Cards.SequenceEqual(cards),
                "a Kraken deck reaches Standard Legend and its deck copy survives a reload");
        }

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
        // This version numbers its saves from 101; 29 to 100 belong to the original project and hold other fields.
        Check(LocalProfile.SaveVersion > 100, "saves use this version's own numbers");
        foreach (int version in new[] { 28, 29, 35, 100 }) {
            data.Version = version;
            string numbered = Path.Combine(directory, "kraken-v" + version + ".xml");
            WriteProfile(numbered, data);
            byte[] kept = File.ReadAllBytes(numbered);
            if (version == 28) {
                using (var p = new LocalProfile(numbered, options)) Check(p.GetDraft(deckId) != null, "a V28 save keeps its decks");
                Check(ReadProfile(numbered).Version == LocalProfile.SaveVersion
                    && kept.SequenceEqual(File.ReadAllBytes(numbered + ".v28.bak")), "V28 upgrades with a byte-exact backup");
                continue;
            }
            Refused("a save numbered " + version, () => { using var p = new LocalProfile(numbered, options); });
            Check(kept.SequenceEqual(File.ReadAllBytes(numbered)), "a refused save is left as it was");
        }
        KrakenBonusCards(directory, starter, opponent);
        KrakenDeckCodes(directory, options);
        KrakenShopDecks(directory);
        KrakenClassRewards(directory);
        KrakenArena(directory);
        KrakenPacks(directory);
        Console.WriteLine("PASS Kraken Standard profile: legality, display, starters, Kraken decks, Kraken match, mode checks, Standard ladder, reload, V23 upgrade");
    }

    // A pasted code of Year of the Kraken cards makes a Standard deck, whatever printing it names.
    private static void Refused(string what, Action action)
    {
        try { action(); } catch (InvalidOperationException) { return; }
        throw new Exception("accepted: " + what);
    }

    // The random card a win sometimes adds is one the Standard pack holds, and the save reads it back.
    private static void KrakenBonusCards(string directory, LocalDeck starter, LocalDeck opponent)
    {
        string path = Path.Combine(directory, "kraken-bonus.xml");
        var pool = FairPackRules.Eligible(FairPackRules.Standard, FairPackRules.RuleVersion, FairPackRules.CurrentPoolVersion(FairPackRules.Standard))
            .Select(c => c.Id).ToHashSet(StringComparer.Ordinal);
        string[] given;
        using (var p = new LocalProfile(path)) {
            for (int seed = 0; seed < 90; seed++) {
                var m = p.Begin(starter.Id, opponent.Id, seed, null, null, null, CasualRules.Mode);
                p.Settle(m.Id, "Won", 10, false);
                p.AcknowledgeRewardPresentation(m.Id);
            }
            given = p.History.Where(m => m.BonusCardId != null).Select(m => m.BonusCardId).ToArray();
            Check(given.Length >= 3 && given.All(id => pool.Contains(id) && LocalDecks.IsLegalKrakenCard(id) && p.OwnedCount(id) > 0),
                "bonus cards of Standard wins come from the Year of the Kraken pack: " + string.Join(",", given));
        }
        using (var p = new LocalProfile(path))
            Check(p.History.Where(m => m.BonusCardId != null).Select(m => m.BonusCardId).SequenceEqual(given), "bonus cards survive a reload");
    }

    private static void KrakenDeckCodes(string directory, ProfileOptions options)
    {
        string path = Path.Combine(directory, "kraken-codes.xml");
        using (var created = new LocalProfile(path, options)) created.PersistNewProfile(options);
        // A 2017 Freeze Mage: the Legacy printings of its Classic cards, and cards of the year's sets.
        var code = new[] { "CS2_029", "CS2_024", "CS2_026", "CS2_028", "EX1_277", "EX1_289", "EX1_295", "EX1_015", "NEW1_021", "CS2_023", "EX1_096", "LOE_002", "CS2_031" }
            .Select(id => (id, 2)).Concat(new[] { ("EX1_561", 1), ("EX1_012", 1), ("BRM_028", 1), ("CFM_621", 1) }).ToArray();
        Check(NativeDeckCodeImport.IsKrakenCode("HERO_08", code, false) && !NativeDeckCodeImport.IsKrakenCode("HERO_08", code, true),
            "a 2017 code is a Standard deck, and a Wild deck for a player on the Wild tab");
        var plan = NativeDeckCodeImport.Plan("HERO_08", "Freeze Mage", null, code, null, wild: true, kraken: true);
        Check(plan.IsKraken && !plan.IsWild && plan.Cards.Count == 30 && plan.Dropped == 0
            && plan.Cards.Contains("VAN_CS2_029") && plan.Cards.Contains("LOE_002") && !plan.Cards.Contains("CS2_029"),
            "its Classic cards import as their Classic printings: " + plan.Dropped + " dropped");
        using (var p = new LocalProfile(path, options)) {
            var saved = p.CreateDraftFromCode(plan.Name, plan.Hero, plan.Cards, plan.Sideboards, LocalProfile.KrakenFormat);
            Check(saved.Format == LocalProfile.KrakenFormat && p.IsDeckComplete(saved.Id), "the code creates a complete Standard deck");
        }
        using (var p = new LocalProfile(path, options)) Check(p.CustomDecks.Single().Format == LocalProfile.KrakenFormat, "the imported deck survives a reload");

        Check(LocalDecks.KrakenPrinting("CORE_CS2_029") == "VAN_CS2_029" && LocalDecks.KrakenPrinting("OG_134") == "OG_134"
            && LocalDecks.KrakenPrinting("FP1_001") == null && LocalDecks.KrakenPrinting("UNG_015") == null && LocalDecks.KrakenPrinting(null) == null,
            "Kraken printings of a code's cards");
        foreach (string outsider in new[] { "FP1_001", "UNG_015", "CATA_485" })
            Check(!NativeDeckCodeImport.IsKrakenCode("HERO_08", code.Append((outsider, 1)), false), "a card outside the year keeps the code Wild: " + outsider);
        Check(!NativeDeckCodeImport.IsKrakenCode("HERO_10", code, false) && !NativeDeckCodeImport.IsKrakenCode("HERO_08", new (string, int)[0], false),
            "a Demon Hunter or empty code is no Standard deck");
        // A deck shared from this version holds VAN_ cards, which only Standard takes: it stays Standard on the Wild tab, less what does not fit.
        var shared = LocalDecks.KrakenStarters.Single(d => d.Hero == "HERO_01").CardIds.GroupBy(id => id).Select(g => (g.Key, g.Count())).ToArray();
        Check(NativeDeckCodeImport.IsKrakenCode("HERO_01", shared.Append(("FP1_001", 1)), true), "a code holding Classic printings is a Standard deck");
        var mixed = NativeDeckCodeImport.Plan("HERO_01", null, "New deck", shared.Append(("FP1_001", 1)), null, kraken: true);
        Check(mixed.IsKraken && mixed.Cards.Count == 30 && mixed.Unusable == 1, "a card outside the year is left out and counted");
        // Two printings of one card share its copy limit.
        var twice = NativeDeckCodeImport.Plan("HERO_08", null, "New deck", new[] { ("CS2_029", 2), ("CORE_CS2_029", 2) }, null, kraken: true);
        Check(twice.Cards.SequenceEqual(new[] { "VAN_CS2_029", "VAN_CS2_029" }) && twice.OverLimit == 2, "printings of one card share its copies");
        Console.WriteLine("PASS Kraken deck codes: printings, format choice, saved deck");
    }

    // The shop's Standard decks are the Year of the Kraken's; decks of today's Standard are found with the Wild ones.
    private static void KrakenShopDecks(string directory)
    {
        var recipes = LocalShop.Default.Recipes.Where(r => LocalShop.ShownInStandard(r.Format)).ToArray();
        Check(recipes.Length == 18 && recipes.All(r => r.IsKraken) && LocalShop.Default.Recipes.Count(r => LocalShop.ShownInWild(r.Format)) == 129
            && LocalShop.Default.Library.Validate().Count == 0, "18 Standard shop decks; 72 of today's Standard and 57 Wild ones on the Wild tab");
        string path = Path.Combine(directory, "kraken-shop.xml");
        using (var p = new LocalProfile(path)) {
            p.CommitChange(next => { next.GoldBalance = 1000000; return true; });
            foreach (var recipe in recipes) {
                string product = "deck-" + recipe.Id;
                int price = p.PurchasePrice(product), gold = p.Gold;
                var receipt = p.Purchase(product, 1, price, product);
                var bought = p.GetDraft(receipt.Granted.DeckId.Value);
                Check(price > 100 && p.Gold == gold - price && bought.Format == LocalProfile.KrakenFormat && bought.SourceRecipeId == recipe.Id
                    && p.IsDeckComplete(bought.Id) && receipt.Granted.Cards.All(c => LocalDecks.IsLegalKrakenCard(c.CardId)),
                    "bought " + recipe.Id + " for " + price);
                p.DeleteDraft(bought.Id);
                var again = p.SaveDeckFromRecipe(recipe.Id, new LocalCustomDeck { Name = bought.Name, Hero = bought.Hero, Cards = bought.Cards.ToList() });
                Check(again.Format == LocalProfile.KrakenFormat && p.IsDeckComplete(again.Id), "its recipe builds the Standard deck again");
                var deck = LocalProfile.PlayableDeck(again.Name, again.Hero, again.Cards, again.Sideboards, again.Format);
                NativeUIProjection.ValidateStart(p, "custom:" + again.Id, deck, true);
                p.DeleteDraft(again.Id);
            }
        }
        using (var p = new LocalProfile(path)) Check(recipes.All(r => p.OwnedRecipes.Contains(r.Id)), "the bought Standard decks survive a reload");
        Console.WriteLine("PASS Kraken shop decks: tabs, prices, purchase, recipe, start checks");
    }

    // Class levels 11 to 60 of the nine classes pay Golden cards their Standard plays.
    private static void KrakenClassRewards(string directory)
    {
        var rewards = LocalClassRewards.ActiveRewards.ToArray();
        foreach (string hero in LocalCoreProgression.Heroes) {
            var rows = rewards.Where(row => row.Hero == hero).OrderBy(row => row.Level).ToArray();
            bool kraken = LocalDecks.ClassicHeroes.Contains(hero);
            Check(rows.Select(row => row.Level).SequenceEqual(Enumerable.Range(11, 50)) && rows.Select(row => row.CardId).Distinct().Count() == 50
                && rows.All(row => kraken ? LocalDecks.IsLegalKrakenCard(row.CardId) && row.Premium == 1 && LocalClassRewards.IsAvailable(row.CardId)
                    && LocalDecks.StoredCard(row.CardId).Class == LocalDecks.HeroClass(hero) && row.Copies == LocalCrafting.Playset(row.CardId)
                    : row.Meta != LocalClassRewards.KrakenMeta)
                && (!kraken || LocalDecks.StoredCard(rows.Last().CardId).Rarity == Rarity.LEGENDARY), "fifty class rewards for " + hero);
            if (kraken) Console.WriteLine(hero + " Basic fillers: " + rows.Count(row => LocalDecks.StoredCard(row.CardId).Rarity == Rarity.FREE)
                + ", Legendary: " + rows.Count(row => row.Copies == 1) + ", first " + rows[0].CardId + ", last " + rows.Last().CardId);
        }
        // A save that claimed levels 11 to 15 of today's schedule keeps them; level 16 on pays the new one, once.
        string path = Path.Combine(directory, "kraken-rewards.xml");
        using (var p = new LocalProfile(path)) p.CommitChange(next => { next.GoldBalance = 1; return true; });
        var data = ReadProfile(path);
        foreach (var row in LocalClassRewards.Rewards.Where(row => row.Meta == LocalClassRewards.ActiveMeta && row.Hero == "HERO_08" && row.Level <= 15)) {
            data.ClassRewardGrants.Add(new LocalClassRewardGrant { Hero = row.Hero, Level = row.Level, CardId = row.CardId, Premium = row.Premium, Copies = row.Copies, ScheduleVersion = 1 });
            data.PremiumCollection.Add(new LocalCardCount { Id = row.CardId, Premium = row.Premium, Count = row.Copies, Acquired = row.Copies });
        }
        data.ClassXp.Single(row => row.Hero == "HERO_08").Xp = LocalCoreProgression.LevelThresholds[20 - 1];
        WriteProfile(path, data);
        var expected = rewards.Where(row => row.Hero == "HERO_08" && row.Level > 15 && row.Level <= 20).ToArray();
        for (int pass = 0; pass < 2; pass++) {
            using (var p = new LocalProfile(path)) {
                if (pass == 0) {
                    var match = p.Begin(LocalDecks.KrakenStarters.Single(d => d.Hero == "HERO_08").Id, LocalDecks.KrakenStarters.First().Id, 5, null, null, null, null);
                    p.Settle(match.Id, "Won", 10, false);
                    p.AcknowledgeRewardPresentation(match.Id);
                }
                Check(expected.Length == 5 && expected.All(row => p.OwnedCount(row.CardId, 1) == row.Copies), "levels 16 to 20 pay Golden Standard cards");
                CheckNativeCollection(p, "class rewards");
            }
            var grants = ReadProfile(path).ClassRewardGrants.Where(row => row.Hero == "HERO_08").OrderBy(row => row.Level).ToArray();
            Check(grants.Select(row => row.Level).SequenceEqual(Enumerable.Range(11, 10)) && grants.Take(5).All(row => !LocalDecks.IsLegalKrakenCard(row.CardId))
                && grants.Skip(5).Select(row => row.CardId).SequenceEqual(expected.Select(row => row.CardId)), "claimed levels keep their cards and pay once");
        }
        Console.WriteLine("PASS Kraken class rewards: schedule, claimed levels, grants, reload");
    }

    // The Regular Arena drafts the Year of the Kraken; Underground and a run already begun keep today's cards.
    private static void KrakenArena(string directory)
    {
        var rules = DraftRules.For(ArenaMode.Regular, DraftRules.NewRunVersion(ArenaMode.Regular));
        var ids = rules.Pool.Select(c => c.Id).ToHashSet(StringComparer.Ordinal);
        Check(rules.Version == DraftRules.KrakenVersion && rules.EntryGold == 150 && rules.MaxWins == 5 && rules.MaxLosses == 2 && rules.MaxSlot == 30
            && rules.LegendaryPackageSize == 0 && rules.SynergyEarlyChance == 0 && rules.Heroes.SequenceEqual(LocalDecks.ClassicHeroes)
            && DraftRules.NewRunVersion(ArenaMode.Underground) == DraftRules.CurrentVersion && DraftRules.NewRunVersion(ArenaMode.Classic) == DraftRules.CurrentVersion,
            "a new Regular run drafts by the Kraken table; Underground and Classic keep theirs");
        Check(ids.Count > 800 && ids.All(LocalDecks.IsLegalKrakenCard) && ids.Contains("VAN_CS2_029") && ids.Contains("OG_134") && ids.Contains("LOE_023")
            && !ids.Contains("OG_280") && !ids.Contains("OG_281") && !ids.Contains("LOE_011") && !ids.Contains("CFM_621"),
            "the draft pool: the year's cards without C'Thun's and without cards that ask for a deck of single copies");
        var root = EmbeddedJson.Object(EmbeddedJson.Object(EmbeddedJson.Read(typeof(DraftRules).Assembly.GetManifestResourceStream("SoloStone.Arena.arena-rules-v1.json")))["kraken"]);
        var tiers = new[] { "strongPicks", "weakPicks" }.SelectMany(key => EmbeddedJson.Array(root[key]).Cast<string>()).ToArray();
        Check(tiers.Distinct().Count() == tiers.Length && tiers.All(LocalDecks.IsLegalKrakenCard), "the drafter's card opinions name Kraken cards, once each: "
            + string.Join(",", tiers.Where(id => !LocalDecks.IsLegalKrakenCard(id))));
        for (int seed = 0; seed < 60; seed++) {
            string hero = rules.HeroOffers(seed)[0];
            var deck = new List<string>();
            for (int slot = 1; slot <= 30; slot++) {
                var offers = rules.Offers(seed, slot, hero, deck);
                var cards = offers.Select(Cards.FromId).ToArray();
                Check(offers.Distinct().Count() == 3 && cards.All(c => ids.Contains(c.Id) && LocalDecks.IsAllowedInDeck(c, LocalDecks.HeroClass(hero)))
                    && (slot % 10 != 0 && slot != 1 || cards.All(c => c.Rarity > Rarity.FREE)) && offers.SequenceEqual(rules.Offers(seed, slot, hero, deck)),
                    "three legal cards of one rarity, Rare or better at picks 1, 10, 20 and 30: " + seed + "/" + slot);
                deck.Add(offers[slot % 3]);
            }
        }
        string json = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "data", "npc", "arena-kraken-decks-v1.json"));
        Check(json.Replace("\r\n", "\n") == KrakenArenaDeckGenerator.Json(),
            "data/npc/arena-kraken-decks-v1.json is stale: regenerate with NativeMatchTests --gen-arena-kraken-decks data/npc/arena-kraken-decks-v1.json");

        // A V27 run of today's sets, begun before this Arena, drafts and plays on by its own rules.
        string path = Path.Combine(directory, "kraken-arena.xml");
        using (var p = new LocalProfile(path)) p.CommitChange(next => {
            next.GoldBalance = 1000;
            var old = DraftRules.For(ArenaMode.Regular);
            next.SetArenaRun(ArenaMode.Regular, new ArenaRun { RunId = Guid.NewGuid().ToString("D"), Mode = ArenaMode.Regular, Seed = 5, RulesVersion = old.Version,
                GrindTier = next.GrindTier, Phase = ArenaPhase.ChoosingHero, HeroOffers = old.HeroOffers(5).ToList(), EntryGold = 150, EntryRequestId = "before-kraken" });
            next.ArenaEntryRequestIds.Add("before-kraken");
            return true;
        });
        var data = ReadProfile(path); data.Version = 27; WriteProfile(path, data);
        byte[] v27 = File.ReadAllBytes(path);
        ArenaService Regular(LocalProfile p) => new ArenaService(p, () => true);
        void Ok(ArenaView view) => Check(view.Error == null, "Kraken Arena: " + view.Error);
        void Play(LocalProfile p, string result) {
            var run = p.GetArenaRun(ArenaMode.Regular);
            string key = ArenaRules.DeckKey(run.RunId);
            var deck = LocalDecks.ArenaDeckFor(key, run.Hero, run.Deck, kraken: run.IsKraken);
            Check(deck.IsKraken == run.IsKraken && !deck.IsClassic && deck.Build().Count == 30, "the drafted deck builds for its match");
            var context = p.AchievementContextFor(deck, true, "npc.g.0001", 1300, "Gold", ArenaService.PremiumEntries(run), null, true);
            var match = p.BeginLaunch(key, "npc-arena-kraken-0001", 11, "npc.g.0001", "npc-arena-kraken-0001", 1300, context, ArenaRules.Mode, _ => { });
            var settled = p.Settle(match.Id, result, 8, false);
            Check(settled.ArenaMode == ArenaMode.Regular && p.AcknowledgeRewardPresentation(match.Id), "an Arena match settles into the Regular run");
        }
        using (var p = new LocalProfile(path)) {
            var service = Regular(p);
            Check(!service.View().Kraken && !p.HasKrakenArenaRun && service.View().Title == "Regular Arena" && service.View().MaxSlot == 27, "a run in progress keeps today's draft");
            Ok(service.Choose(0, 0));
            for (int slot = 1; slot <= 27; slot++) Ok(service.Choose(slot, 0));
            Check(service.View().Deck.Count == 30 && !service.View().Deck.Any(id => id.StartsWith("VAN_", StringComparison.Ordinal)), "and today's cards");
            Play(p, "Lost"); Play(p, "Lost");
            Ok(service.AcknowledgeReward(service.View().RunId));
        }
        Check(ReadProfile(path).Version == LocalProfile.SaveVersion && v27.SequenceEqual(File.ReadAllBytes(path + ".v27.bak")), "V27 upgrades with a byte-exact backup");
        using (var p = new LocalProfile(path)) {
            var service = Regular(p);
            Check(service.View().Kraken && service.View().Title == "Kraken Arena", "the entry screen announces the Kraken Arena");
            long gold = p.Gold;
            Ok(service.Begin("kraken-arena"));
            Check(p.Gold == gold - 150 && p.HasKrakenArenaRun && service.View().MaxSlot == 30, "entry costs 150 gold");
            Ok(service.Choose(0, 1));
            for (int slot = 1; slot <= 12; slot++) Ok(service.Choose(slot, slot % 3));
        }
        using (var p = new LocalProfile(path)) {
            var service = Regular(p);
            Check(service.View().Kraken && service.View().Slot == 13 && service.View().Offers.All(ids.Contains), "a half-made draft survives a restart");
            for (int slot = 13; slot <= 30; slot++) Ok(service.Choose(slot, slot % 3));
            Check(service.View().Phase == ArenaPhase.Ready && service.View().Deck.All(ids.Contains), "thirty Kraken cards");
            Play(p, "Won"); Play(p, "Lost");
        }
        using (var p = new LocalProfile(path)) {
            var service = Regular(p);
            Check(service.View().Wins == 1 && service.View().Losses == 1, "the record survives a restart");
            // The draft is random, so an achievement can unlock during these wins and pay a pack of its own.
            int RunPacks() => p.PackInventory.Sum(row => row.Count) - ReadProfile(path).Achievements.Grants.Sum(row => row.StandardPacks);
            int packs = RunPacks();
            for (int i = 0; i < 4; i++) Play(p, "Won");
            var view = service.View();
            Check(view.Phase == ArenaPhase.RewardPending && view.Wins == 5 && view.Reward.PackTypes.Count == 3 && RunPacks() == packs + 3
                && view.Reward.PackTypes.All(type => type == FairPackRules.Standard || FairPackRules.IsKrakenSet(type)), "five wins pay the Regular reward in the year's packs: " + view.Phase + " " + view.Wins + " wins, "
                + string.Join(",", view.Reward?.PackTypes ?? new List<string>()) + ", inventory +" + (RunPacks() - packs));
            Check(p.RegularArenaLifetimeWins == 5, "Kraken wins count for the Regular Arena");
        }
        using (var p = new LocalProfile(path)) {
            Ok(Regular(p).AcknowledgeReward(p.GetArenaRun(ArenaMode.Regular).RunId));
            Check(p.GetArenaRun(ArenaMode.Regular) == null && !p.HasKrakenArenaRun, "the chest closes the run");
        }
        Console.WriteLine("PASS Kraken Arena: rules, pool, offers, opponents' file, run in progress, V27 upgrade, draft, matches, reward");
    }

    // Standard packs hold the Year of the Kraken, and its three sets that had packs have their own.
    private static void KrakenPacks(string directory)
    {
        string path = Path.Combine(directory, "kraken-packs.xml");
        string[] sets = { FairPackRules.GrandTournament, FairPackRules.OldGods, FairPackRules.Gadgetzan };
        var products = new Dictionary<string, (string Type, int Booster)> { ["pack-standard"] = (FairPackRules.Standard, 713),
            ["pack-grand-tournament"] = (FairPackRules.GrandTournament, 10), ["pack-old-gods"] = (FairPackRules.OldGods, 11),
            ["pack-gadgetzan"] = (FairPackRules.Gadgetzan, 19) };
        Check(LocalShop.Default.Products.Where(LocalShop.IsStandardPack).Select(p => p.Id).ToHashSet().SetEquals(products.Keys),
            "Standard sells its mixed pack and the era's three packs; today's expansions are Wild packs");
        using (var p = new LocalProfile(path)) {
            p.CommitChange(next => { next.GoldBalance = 100000; return true; });
            Check(p.PackCounters.All(row => !sets.Contains(row.PackType)), "a new save needs no counters for the era's packs");
            foreach (var product in products) p.Purchase(product.Key, 41, 4100, product.Key);
            var stacks = NativeUIProjection.ProjectedPackStacks(p.PackInventory.Select(row => (row.PackType, row.Count)).ToArray(), null, 0, false);
            Check(products.Values.All(row => stacks.Single(s => s.boosterId == row.Booster).count == 41
                && NativeUIProjection.PackTypeForBooster(row.Booster) == row.Type), "each pack shows as its own native booster");
        }
        foreach (var product in products.Values) {
            var era = LocalDecks.KrakenExpansionCards.Value.Where(c => product.Type == FairPackRules.Standard || c.Set.ToString() == product.Type)
                .Select(c => c.Id).ToHashSet();
            string[] drawn;
            using (var p = new LocalProfile(path)) {
                var pack = p.BeginNativePack(product.Type);
                Check(pack.PoolVersion == 1 && pack.Cards.Count == 5 && pack.Cards.All(c => era.Contains(c.Id)) && p.RevealsKrakenPack,
                    "a pack draws five cards of its sets: " + product.Type);
                CheckNativeCollection(p, product.Type + " pack");
            }
            using (var p = new LocalProfile(path)) {
                Check(p.PackRevealPending && p.LastPack.PackType == product.Type, "a pending reveal survives a restart: " + product.Type);
                p.CompleteNativePackReveal(p.PackSequence, p.LastPack.Cards.Select(c => c.Key));
                Check(!p.RevealsKrakenPack, "an opened pack is no longer revealing");
                drawn = p.BeginNativePacks(product.Type, 40).SelectMany(pack => pack.Cards).Select(c => c.Id).ToArray();
            }
            using (var p = new LocalProfile(path)) {
                Check(p.PendingPacks.Count == 40 && drawn.All(era.Contains) && drawn.Any(id => Cards.FromId(id).Rarity == Rarity.LEGENDARY),
                    "a pending mass opening survives a restart: " + product.Type);
                p.CompleteNativePackReveal(p.PackSequence, p.PendingPacks.SelectMany(pack => pack.Cards).Select(c => c.Key));
            }
        }

        // Repeats: once a set's rarity is complete its pack repeats cards, although the Wild pool holds them too and is not complete.
        string extras = Path.Combine(directory, "kraken-extras.xml");
        var data = ReadProfile(path);
        var tgt = FairPackRules.Eligible(FairPackRules.GrandTournament, FairPackRules.RuleVersion);
        foreach (var card in tgt) {
            int playset = LocalEconomy.PlayableCap(card);
            data.Collection.RemoveAll(row => row.Id == card.Id); data.PremiumCollection.RemoveAll(row => row.Id == card.Id);
            data.Collection.Add(new LocalCardCount { Id = card.Id, Count = playset, Acquired = playset });
        }
        data.UnopenedPacks.Single(row => row.PackType == FairPackRules.GrandTournament).Count = 5;
        WriteProfile(extras, data);
        using (var p = new LocalProfile(extras)) for (int i = 0; i < 5; i++) p.OpenPack(FairPackRules.GrandTournament);
        using (var p = new LocalProfile(extras)) Check(p.OwnedCards.Any(row => row.Id.StartsWith("AT_", StringComparison.Ordinal)
            && row.Premium == 0 && row.Count > LocalEconomy.PlayableCap(Cards.FromId(row.Id))), "repeats of a complete set load again");
        data = ReadProfile(extras);
        string one = tgt.First(c => c.Rarity == Rarity.COMMON).Id;
        data.Collection.Single(row => row.Id == one).Count = 1; data.Collection.Single(row => row.Id == one).Acquired = 1;
        foreach (var row in data.Collection.Where(row => tgt.Any(c => c.Id == row.Id && c.Rarity == Rarity.COMMON) && row.Id != one)) row.Count = 3;
        WriteProfile(extras, data);
        bool refused = false;
        try { using var p = new LocalProfile(extras); } catch (InvalidOperationException) { refused = true; }
        Check(refused, "repeats of an incomplete set and rarity stay invalid");

        // V25: a Standard pack opened as today's Standard, still being revealed, keeps its cards; the ones left in the bag open as Kraken.
        string old = Path.Combine(directory, "kraken-v25.xml");
        using (var p = new LocalProfile(old)) p.CommitChange(next => { next.GoldBalance = 100; return true; });
        data = ReadProfile(old);
        var progress = data.PackCounters.Single(row => row.PackType == FairPackRules.Standard);
        var acquired = data.Collection.Concat(data.PremiumCollection).GroupBy(row => row.Id).ToDictionary(g => g.Key, g => g.Sum(row => row.Acquired));
        var draw = FairPackRules.Generate(FairPackRules.Standard, FairPackRules.RuleVersion, (ulong)data.PackSeed, data.PackSequence, progress.Counters,
            id => acquired.TryGetValue(id, out int count) ? count : 0);
        data.LastPack = new LocalPackResult { PackType = FairPackRules.Standard, PackRuleVersion = FairPackRules.RuleVersion, CountersBefore = progress.Counters.Copy(),
            Cards = draw.CardIds.Select((id, slot) => new LocalPackCard { Id = id, Premium = draw.Premiums[slot] }).ToList() };
        foreach (var group in data.LastPack.Cards.GroupBy(c => (c.Id, c.Premium))) {
            var into = group.Key.Premium == 0 ? data.Collection : data.PremiumCollection;
            var row = into.SingleOrDefault(c => c.Id == group.Key.Id && c.Premium == group.Key.Premium);
            if (row == null) into.Add(row = new LocalCardCount { Id = group.Key.Id, Premium = group.Key.Premium });
            foreach (var card in group) card.AcquiredBefore = row.Acquired;
            row.Count += group.Count(); row.Acquired += group.Count();
        }
        progress.Counters = draw.After.Copy();
        data.PackSequence++; data.PackRevealPending = true; data.Version = 25;
        data.UnopenedPacks.RemoveAll(row => row.PackType == FairPackRules.Standard);
        data.UnopenedPacks.Add(new LocalPackCount { PackType = FairPackRules.Standard, Count = 1 });
        WriteProfile(old, data);
        byte[] original = File.ReadAllBytes(old);
        using (var p = new LocalProfile(old)) {
            Check(p.PackRevealPending && !p.RevealsKrakenPack && p.LastPack.PoolVersion == 0
                && p.LastPack.Cards.Select(c => c.Id).SequenceEqual(draw.CardIds), "a V25 pack being revealed keeps its cards");
            p.CompleteNativePackReveal(p.PackSequence, p.LastPack.Cards.Select(c => c.Key));
            var next = p.OpenPack(FairPackRules.Standard);
            Check(next.PoolVersion == 1 && next.CountersBefore.PacksOpened == draw.After.PacksOpened && next.Cards.All(c => LocalDecks.IsKrakenExpansionCard(c.Id)),
                "a Standard pack already in the bag opens as the Year of the Kraken, with the same pity");
        }
        Check(ReadProfile(old).Version == LocalProfile.SaveVersion && original.SequenceEqual(File.ReadAllBytes(old + ".v25.bak")), "V25 upgrades with a byte-exact backup");

        // A pack reward is one of the three packs, or the Standard pack for the adventures' missing cards.
        var rewards = Enumerable.Range(0, 400).Select(i => LocalProfile.RewardPackSet(new LocalProfileData(), new LocalMatchRecord { Id = Guid.NewGuid().ToString(), Seed = i }))
            .Distinct().ToArray();
        Check(rewards.ToHashSet().SetEquals(sets.Append(FairPackRules.Standard)), "pack rewards come from the era: " + string.Join(",", rewards));
        Console.WriteLine("PASS Kraken packs: shop, native boosters, draws, restarts, mass opening, repeats, V25 upgrade, rewards");
    }

    private static void CheckNativeCollection(LocalProfile p, string label)
    {
        var pool = new HashSet<string>(NativeUIProjection.NativeCollectiblePool(LocalCrafting.CraftableCardIds, p.OwnedCards), StringComparer.Ordinal);
        var dropped = p.OwnedCards.Where(row => row.Count > 0 && (!pool.Contains(row.Id) || !NativeUIProjection.IsNativeCollectible(row.Id, p)))
            .Select(row => row.Id + "/" + row.Premium).ToArray();
        Check(dropped.Length == 0, label + ": the client would drop owned cards " + string.Join(",", dropped));
    }
}
