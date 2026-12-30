using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.RandomPools;
using SabberStoneCore.Tasks.PlayerTasks;

// Custom formats (#221): persistence, card legality, the custom opponent pool, the restricted engine pools and full
// NPC-vs-NPC matches under a custom format. Run alone with --custom-formats.
internal static class CustomFormatSuite
{
    private static object Parse(string text) => MiniJSON.Json.Deserialize(text);

    internal static void Run()
    {
        try
        {
            Store();
            Persistence();
            Sets();
            Legality();
            StartRule();
            EnginePools();
            Opponents();
            Menu();
            Matches();
        }
        finally
        {
            LocalDecks.ActiveWildRestriction = null;
            NpcWorldRuntime.Uninstall();
        }
        Console.WriteLine("custom-format suite passed");
    }

    private static int SetOf(string id) => (int)Cards.FromId(id).Set;
    private static int[] AllSets => CustomFormatSets.Available.Select(s => s.SetId).ToArray();
    private static int NewestSet => OfflinePoolManifest.RestrictedToSets(AllSets).NewestSetId;

    private static void Store()
    {
        var store = new CustomFormatStore();
        var a = store.Create("Classic & Naxx!", new[] { 3, 12, 3 });
        Program.Require(a.Id == "classic-naxx" && a.Name == "Classic & Naxx!" && a.SetIds.SequenceEqual(new[] { 3, 12 })
            && a.Balance == CustomFormatDefinition.CurrentBalance, "create normalizes id, name, sets and balance");
        var b = store.Create("Classic & Naxx", new[] { 3 });
        Program.Require(b.Id == "classic-naxx-2", "a second format with the same name gets its own id");
        store.SetActive(a.Id);
        var edited = store.Update(a.Id, name: "Old school", setIds: new[] { 3 });
        Program.Require(store.Active == edited && edited.Name == "Old school" && edited.SetIds.SequenceEqual(new[] { 3 }), "edit keeps the id and the active choice");
        Program.Require(store.Delete(a.Id) && store.ActiveId == null && store.Formats.Count == 1, "deleting the active format clears the active choice");
        Program.Require(!store.Delete("missing"), "deleting an unknown format is a no-op");
        Throws<InvalidOperationException>(() => store.SetActive("missing"), "an unknown format cannot be active");
        Throws<InvalidDataException>(() => store.Create("Empty", new int[0]), "a format needs a set");
        Throws<InvalidDataException>(() => store.Create("Balanced", new[] { 3 }, "2014-patch"), "an unknown balance version is refused");
        Throws<InvalidDataException>(() => store.Create(new string('x', 61), new[] { 3 }), "a name over 60 characters is refused");
    }

    private static void Persistence()
    {
        var store = new CustomFormatStore();
        var f = store.Create("Wild sem a \"nova\" expansão", new[] { SetOf("EX1_279"), SetOf("GVG_001") });
        store.SetActive(f.Id);
        string json = store.ToJson();
        var back = CustomFormatStore.Parse(json, Parse);
        Program.Require(back.ActiveId == f.Id && back.Formats.Count == 1 && back.Formats[0].Name == f.Name
            && back.Formats[0].SetIds.SequenceEqual(f.SetIds) && back.ToJson() == json, "JSON round trip is exact: " + json);
        Program.Require(f.SetIds.All(id => json.Contains("\"" + CustomFormatSets.Name(id) + "\"")), "sets are written by name: " + json);

        string dir = Path.Combine(Path.GetTempPath(), "solostone-custom-formats-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, CustomFormatStore.FileName);
            Program.Require(CustomFormatStore.Load(path, Parse).Formats.Count == 0, "a missing file is an empty store");
            store.Save(path);
            store.Update(f.Id, name: "Renamed");
            store.Save(path);   // the replace path
            var loaded = CustomFormatStore.Load(path, Parse);
            Program.Require(loaded.Active?.Name == "Renamed" && !File.Exists(path + ".tmp"), "save replaces the file and leaves no temp file");

            NpcWorldRuntime.Uninstall();
            string line = CustomFormats.Initialize(dir, Parse);
            Program.Require(CustomFormats.Problem == null && LocalDecks.ActiveWildRestriction?.Id == f.Id && File.Exists(Path.Combine(dir, CustomFormats.SetsFileName)),
                "startup applies the saved active format and writes the set list: " + line);
            CustomFormats.Activate(null);
            Program.Require(LocalDecks.ActiveWildRestriction == null && CustomFormatStore.Load(path, Parse).ActiveId == null, "clearing the active format is saved and applied");

            File.WriteAllText(path, "{ \"schemaVersion\": 1, \"active\": \"x\", \"formats\": [ { \"id\": \"x\", \"name\": \"X\", \"sets\": [\"NOT_A_SET\"] } ] }");
            line = CustomFormats.Initialize(dir, Parse);
            Program.Require(CustomFormats.Problem != null && line.Contains("NOT_A_SET") && LocalDecks.ActiveWildRestriction == null,
                "a bad file leaves Wild as usual and says why: " + line);
            File.Delete(path);
            CustomFormats.Initialize(dir, Parse);
            Program.Require(File.Exists(path) && CustomFormatStore.Load(path, Parse).Formats.Count == 0, "a missing file is created empty");
        }
        finally { CustomFormats.Use(null); try { Directory.Delete(dir, true); } catch (IOException) { } }

        foreach (var bad in new[] {
            "[]", "{ \"formats\": [] }", "{ \"schemaVersion\": 2, \"formats\": [] }",
            "{ \"schemaVersion\": 1, \"active\": \"nope\", \"formats\": [] }",
            "{ \"schemaVersion\": 1, \"formats\": [ { \"id\": \"a\", \"name\": \"A\", \"sets\": [3] }, { \"id\": \"a\", \"name\": \"B\", \"sets\": [3] } ] }",
            "{ \"schemaVersion\": 1, \"formats\": [ { \"id\": \"Bad Id\", \"name\": \"A\", \"sets\": [3] } ] }",
            "{ \"schemaVersion\": 1, \"formats\": [ { \"id\": \"a\", \"name\": \"A\", \"sets\": [] } ] }",
            "{ \"schemaVersion\": 1, \"formats\": [ { \"id\": \"a\", \"name\": \"A\", \"sets\": [-3] } ] }",
            "{ \"schemaVersion\": 1, \"formats\": [ { \"id\": \"a\", \"name\": \"A\", \"balance\": \"2014\", \"sets\": [3] } ] }" })
            Throws<InvalidDataException>(() => CustomFormatStore.Parse(bad, Parse), "malformed file refused: " + bad);
    }

    private static void Sets()
    {
        var sets = CustomFormatSets.Available;
        Program.Require(sets.Count >= 10 && sets.All(s => s.SupportedCards > 0), "custom formats offer the supported Wild sets: " + sets.Count);
        foreach (var set in sets)
        {
            if (set.Name != null) Program.Require(CustomFormatSets.Resolve(set.Name) == set.SetId && CustomFormatSets.Resolve(set.Name.ToLowerInvariant()) == set.SetId,
                "set name resolves both ways: " + set.Name);
            Program.Require(CustomFormatSets.Resolve(set.SetId.ToString()) == set.SetId, "set number resolves: " + set.SetId);
        }
        Program.Require(CustomFormatSets.Resolve("NOT_A_SET") == null && CustomFormatSets.Resolve("0") == null && CustomFormatSets.Resolve("") == null, "unknown set tokens");
        Program.Require(!CustomFormatSets.IsAvailable((int)CardSet.VANILLA) && !CustomFormatSets.IsAvailable((int)CardSet.TEST_TEMPORARY),
            "Classic printings and test sets are not Wild sets");
        var withVanilla = new CustomFormatDefinition("v", "V", new[] { (int)CardSet.EXPERT1, (int)CardSet.VANILLA });
        Throws<InvalidOperationException>(() => CustomFormats.Check(withVanilla), "a set with no supported card is refused");
        Console.WriteLine("custom formats: " + sets.Count + " card sets, " + sets.Sum(s => s.SupportedCards) + " supported collectible cards");
    }

    private static void Legality()
    {
        LocalDecks.ActiveWildRestriction = null;
        var wildCards = Cards.All.Where(c => c.Collectible).Select(c => c.Id).ToArray();
        Program.Require(wildCards.All(id => LocalDecks.IsLegalInWildFormat(id) == LocalDecks.IsLegalWildCard(id)), "no active format: Wild legality is unchanged");

        int expert = (int)CardSet.EXPERT1, gvg = SetOf("GVG_001");
        var format = new WildFormatRestriction("old", "Old", new[] { expert, gvg });
        LocalDecks.ActiveWildRestriction = format;
        try
        {
            Program.Require(LocalDecks.IsLegalInWildFormat("GVG_001") && !LocalDecks.IsLegalWildCard("GVG_054") == !LocalDecks.IsLegalInWildFormat("GVG_054"),
                "an allowed set keeps Wild's own admission (an unadmitted card stays out)");
            Program.Require(SetOf("CORE_CS2_029") == CustomFormatSets.Resolve("CORE_MODERN") && !LocalDecks.IsLegalInWildFormat("CORE_CS2_029"),
                "a Core reprint belongs to its Core set, not its original set");
            Program.Require(!LocalDecks.IsLegalInWildFormat("VAN_CS2_029") && !LocalDecks.IsLegalInWildFormat("not-a-card") && !LocalDecks.IsLegalInWildFormat(null),
                "Classic printings and unknown ids are never legal");
            Program.Require(wildCards.Where(LocalDecks.IsLegalInWildFormat).All(id => LocalDecks.IsLegalWildCard(id) && format.AllowsSet(SetOf(id))),
                "the format is Wild restricted to its sets, nothing more");
            Program.Require(LocalDecks.IsLegalWildCard("CORE_CS2_029"), "the restriction leaves the unrestricted Wild rule alone");
            var good = new LocalDeck("Old", "HERO_08", Enumerable.Repeat("GVG_001", 2).ToArray(), wild: true);
            var bad = new LocalDeck("Old", "HERO_08", new[] { "GVG_001", "CORE_CS2_029" }, wild: true);
            Program.Require(format.FirstViolation(good) == null && format.FirstViolation(bad) == "CORE_CS2_029", "deck check names the first refused card");
            Program.Require(format.FirstViolation(new[] { "GVG_001" }, new[] { new[] { "CORE_CS2_029" } }) == "CORE_CS2_029", "sideboard cards are checked too");
        }
        finally { LocalDecks.ActiveWildRestriction = null; }
    }

    // The rule LocalLadder applies before staging a Wild match while a format is active.
    private static void StartRule()
    {
        var format = new WildFormatRestriction("old", "Old school", new[] { SetOf("EX1_279"), SetOf("GVG_001") });
        var legal = new LocalDeck("Legal", "HERO_08", Enumerable.Repeat("GVG_001", 2).ToArray(), wild: true);
        var outside = new LocalDeck("Outside", "HERO_08", new[] { "GVG_001", "CORE_CS2_029" }, wild: true);
        Program.Require(CustomFormats.StartRefusal(null, outside, false, false, null) == null, "no format, no refusal");
        Program.Require(CustomFormats.StartRefusal(format, legal, true, true, null) == null, "a legal deck with opponents starts");
        Program.Require(CustomFormats.StartRefusal(format, legal, false, true, null)?.Contains("Wild Casual only") == true, "ranked Wild and rematches are refused");
        string bad = CustomFormats.StartRefusal(format, outside, true, true, null);
        Program.Require(bad != null && bad.Contains("not legal") && bad.Contains("CORE_CS2_029"), "the refused card is named: " + bad);
        string none = CustomFormats.StartRefusal(format, legal, true, false, "0 of 51 Wild opponent decks fit this format");
        Program.Require(none != null && none.Contains("No AI opponent") && none.Contains("0 of 51"), "no opponent: refused with the reason, never a fallback: " + none);
        Program.Require(CustomFormats.StartRefusal(format, null, true, true, null) != null, "an unresolved deck is refused");
    }

    private static void EnginePools()
    {
        var allowed = AllSets.Where(id => id != NewestSet).ToArray();
        var restricted = OfflinePoolManifest.RestrictedToSets(allowed);
        Program.Require(ReferenceEquals(restricted, OfflinePoolManifest.RestrictedToSets(allowed.Reverse())), "one manifest per set list");
        Program.Require(restricted.AllowedSetIds.SequenceEqual(allowed.OrderBy(i => i)) && restricted.PolicyVersion.StartsWith(OfflinePoolManifest.CustomSetsPolicyPrefix),
            "the policy version names the sets: " + restricted.PolicyVersion);
        Program.Require(restricted.Standard.All(m => allowed.Contains(SetOf(m.CardId))) && restricted.Standard.Count > 0, "Standard-scoped members keep only allowed sets");

        Game NewGame(IReadOnlyList<int> sets, GenerationFormat format = GenerationFormat.Wild)
        {
            var game = new Game(new GameConfig { FormatType = FormatType.FT_WILD, PoolFormat = format, AllowedCardSets = sets,
                Player1HeroClass = CardClass.MAGE, Player2HeroClass = CardClass.WARRIOR, FillDecks = true, FillDecksPredictably = true,
                Shuffle = false, RandomSeed = 7, Logging = false, History = false });
            game.StartGame();
            return game;
        }
        var plain = NewGame(null);
        Program.Require(plain.OfflinePools.AllowedSetIds == null && !plain.OfflinePools.PolicyVersion.StartsWith(OfflinePoolManifest.CustomSetsPolicyPrefix),
            "no custom format: the installed manifest");
        var game2 = NewGame(allowed);
        Program.Require(ReferenceEquals(game2.OfflinePools, restricted), "a custom-format game pins the restricted manifest");
        var pool = MatchRandomPool.For(game2);
        var full = MatchRandomPool.For(plain);
        Program.Require(pool.All.Count > 0 && pool.All.All(c => allowed.Contains((int)c.Set)), "random-card pool keeps only allowed sets (Standard and Wild extras)");
        Program.Require(full.All.Any(c => !allowed.Contains((int)c.Set)) && pool.All.Count < full.All.Count, "the unrestricted Wild pool is larger");
        Program.Require(Enum.GetValues(typeof(CardClass)).Cast<CardClass>().Where(c => c >= CardClass.DEATHKNIGHT && c <= CardClass.WARRIOR && c != CardClass.DREAM && c != CardClass.NEUTRAL)
            .All(c => pool.ClassAndNeutral(c).All(card => allowed.Contains((int)card.Set))), "class pools (Discover) keep only allowed sets");
        var discover = OfflineCardPools.Candidates(game2, CardClass.MAGE, OfflinePoolFilter.Discover(type: CardType.MINION), 0);
        Program.Require(discover.Count > 0 && discover.All(c => allowed.Contains((int)c.Set)), "Discover candidates keep only allowed sets");
        var past = OfflineCardPools.Candidates(game2, CardClass.MAGE, OfflinePoolFilter.Random(type: CardType.MINION, scope: PoolScope.Past), 0);
        var pastFull = OfflineCardPools.Candidates(plain, CardClass.MAGE, OfflinePoolFilter.Random(type: CardType.MINION, scope: PoolScope.Past), 0);
        Program.Require(past.Select(c => c.Id).SequenceEqual(pastFull.Select(c => c.Id)), "an explicit 'from the past' pool is unchanged");

        // Snapshot and rewind keep the restriction with no new serialized field: the header's policy names the sets.
        var bytes = game2.SaveSnapshot();
        var loaded = Game.LoadSnapshot(bytes);
        Program.Require(ReferenceEquals(loaded.OfflinePools, restricted) && MatchRandomPool.For(loaded).All.All(c => allowed.Contains((int)c.Set)),
            "snapshot round trip keeps the custom-format pool");
        Program.Require(ReferenceEquals(game2.Clone().OfflinePools, restricted), "clones keep the custom-format pool");
        Throws<InvalidOperationException>(() => new Game(new GameConfig { FormatType = FormatType.FT_CLASSIC, PoolFormat = GenerationFormat.Classic,
            AllowedCardSets = allowed, FillDecks = true, Logging = false }).StartGame(), "Classic refuses a custom set list");
        Throws<ArgumentException>(() => OfflinePoolManifest.RestrictedToSets(new int[0]), "an empty set list is refused");
    }

    private static NpcDeckLibrary InstallWorld()
    {
        NpcWorldRuntime.Uninstall();
        var catalogs = new NpcWorldCatalogs(NpcDeckLibrary.Parse(Program.Data("decks-v1.json")), SkillCatalog.Parse(Program.Data("skills-v1.json")),
            PersonalityCatalog.Parse(Program.Data("personalities-v1.json")), NpcNotables.Parse(Program.Data("notables-v1.json")),
            NpcNameTables.Parse(Program.Data("names-v1.json")), NpcCosmeticPool.Parse(Program.Data("cosmetics-v1.json")));
        var world = NpcWorld.Generate(catalogs);
        NpcWorldRuntime.Install(world, new LadderMatchmaker(world));
        var wild = NpcDeckLibrary.Parse(Program.Data("wild-decks-v1.json"));
        NpcWorldRuntime.InstallWild(wild);
        return wild;
    }

    // Formats used below: the full Wild set list, Wild without its newest expansion, and a two-set format.
    private static IEnumerable<(string Name, int[] Sets)> SampleFormats() => new[] {
        ("all-wild", AllSets),
        ("wild-minus-newest", AllSets.Where(id => id != NewestSet).ToArray()),
        ("pre-2020-with-core", AllSets.Where(id => id <= (int)CardSet.DRAGONS || id == CustomFormatSets.Resolve("CORE_MODERN")).ToArray()),
        ("pre-2020", AllSets.Where(id => id <= (int)CardSet.DRAGONS).ToArray()),
        ("classic-and-gvg", new[] { (int)CardSet.EXPERT1, SetOf("GVG_001") }) };

    private static void Opponents()
    {
        var wild = InstallWorld();
        Program.Require(NpcWorldRuntime.CustomCasual == null && NpcWorldRuntime.ApplyWildRestriction(null).Contains("none"), "no format: no custom pool");
        foreach (var sample in SampleFormats())
        {
            var format = new WildFormatRestriction(sample.Name, sample.Name, sample.Sets);
            string line = NpcWorldRuntime.ApplyWildRestriction(format);
            int fit = wild.Decks.Count(d => format.FirstViolation(d.Cards.Select(c => c.Id), d.Sideboards.Select(b => b.Cards.Select(c => c.Id))) == null);
            Console.WriteLine(line);
            Program.Require(NpcWorldRuntime.CustomFormatDecks == fit, "the custom pool keeps exactly the decks that fit: " + line);
            if (sample.Name == "all-wild")
                Program.Require(fit == wild.Decks.Count && NpcWorldRuntime.CustomCasual != null, "every Wild deck fits the all-Wild format");
            if (NpcWorldRuntime.CustomCasual == null)
            {
                Program.Require(NpcWorldRuntime.CustomFormatOpponentsReason != null, "a format without opponents says why: " + line);
                string refusal = CustomFormats.StartRefusal(format, new LocalDeck("Any", "HERO_08", new string[0], wild: true), true,
                    NpcWorldRuntime.CustomCasual != null, NpcWorldRuntime.CustomFormatOpponentsReason);
                Program.Require(refusal != null && refusal.Contains("No AI opponent"), "the match start refuses with the reason: " + refusal);
                continue;
            }
            var decks = NpcWorldRuntime.CustomCasual.Catalog.Decks;
            Program.Require(decks.All(d => format.FirstViolation(d.Cards.Select(c => c.Id), d.Sideboards.Select(b => b.Cards.Select(c => c.Id))) == null),
                "every Casual deck of the custom pool fits: " + sample.Name);
            var ids = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < 40; i++)
            {
                var encounter = NpcWorldRuntime.CustomCasual.Next(new CasualRequest(9000 + i, i, 3, 1400, new PastEncounter[0]));
                var entry = NpcWorldRuntime.CustomCasual.World.Catalogs.Decks.Find(encounter.Deck.Id);
                Program.Require(entry != null && format.FirstViolation(entry.Cards.Select(c => c.Id), entry.Sideboards.Select(b => b.Cards.Select(c => c.Id))) == null,
                    "a matched opponent's deck fits the format: " + encounter.Deck.Id);
                ids.Add(encounter.Deck.Id);
            }
            Console.WriteLine("custom format " + sample.Name + ": 40 Casual matches met " + ids.Count + " distinct decks");
        }
        NpcWorldRuntime.ApplyWildRestriction(null);
        Program.Require(NpcWorldRuntime.CustomCasual == null && NpcWorldRuntime.WildCasual != null && NpcWorldRuntime.WildRanked != null,
            "clearing the format leaves the Wild queues as they were");
    }

    // The in-game menu's model: list paging, the editor draft, refusals, and edits that are saved and applied together or not at all.
    private static void Menu()
    {
        InstallWorld();
        string dir = Path.Combine(Path.GetTempPath(), "solostone-custom-format-menu-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, CustomFormatStore.FileName);
            CustomFormats.Initialize(dir, Parse);
            Program.Require(CustomFormatMenu.Formats.Count == 0 && CustomFormatMenu.Pages == 1 && CustomFormatMenu.PageRows(0).Count == 1
                && CustomFormatMenu.PageRows(0)[0] == null && CustomFormatMenu.CanAdd, "an empty store lists only Off");
            Program.Require(CustomFormatMenu.OptionsLabel() == "Custom Format: Off" && CustomFormatMenu.Status().Contains("No custom format"),
                "the Options plank and the status say Off: " + CustomFormatMenu.Status());

            var draft = new CustomFormatDraft();
            Program.Require(draft.IsNew && draft.Name == "My format" && draft.Sets.Count == 0 && draft.Refusal() == "Choose at least one card set.",
                "a new draft has a name and no sets");
            Throws<InvalidOperationException>(() => draft.Save(), "a draft without sets is not saved");
            Program.Require(CustomFormatMenu.Formats.Count == 0 && CustomFormatStore.Load(path, Parse).Formats.Count == 0, "a refused save changes nothing");
            int sets = CustomFormatSets.Available.Count;
            Program.Require(draft.Pages == (sets + CustomFormatDraft.SetsPerPage - 1) / CustomFormatDraft.SetsPerPage && draft.PageSets.Count == CustomFormatDraft.SetsPerPage
                && !draft.HasPrevious && draft.HasNext, "the set list pages by " + CustomFormatDraft.SetsPerPage);
            draft.Previous();
            Program.Require(draft.Page == 0, "Previous stops at the first page");
            for (int i = 0; i < draft.Pages + 3; i++) draft.Next();
            Program.Require(draft.Page == draft.Pages - 1 && !draft.HasNext && draft.PageSets.Count > 0
                && draft.PageSets.Count == sets - (draft.Pages - 1) * CustomFormatDraft.SetsPerPage, "Next stops at the last page");
            draft.SelectAll();
            Program.Require(draft.Sets.Count == sets, "All sets ticks every offered set");
            draft.Clear();
            int classic = (int)CardSet.EXPERT1, gvg = SetOf("GVG_001");
            draft.Set(classic, true); draft.Set(gvg, true); draft.Set(gvg, true);
            Program.Require(draft.Sets.SequenceEqual(new[] { classic, gvg }.OrderBy(x => x)) && draft.Has(gvg), "ticking a set twice keeps it once");
            Program.Require(draft.Preview().StartsWith("2 sets chosen. 0 AI decks fit: too few", StringComparison.Ordinal), "the preview warns: " + draft.Preview());
            draft.Name = "   ";
            Program.Require(draft.Refusal() == "Give the format a name.", "a blank name is refused");
            draft.Name = new string('x', CustomFormatDefinition.MaxNameLength + 1);
            Program.Require(draft.Refusal() == "The name is too long.", "a long name is refused");
            draft.Name = " Classic GvG ";
            var saved = draft.Save();
            Program.Require(saved.Name == "Classic GvG" && CustomFormatStore.Load(path, Parse).Find(saved.Id)?.SetIds.Count == 2
                && CustomFormatMenu.ActiveId == null, "Save writes the new format and does not activate it");
            Program.Require(CustomFormatMenu.Title(saved) == "Classic GvG — 2 sets", "a row names the format and its set count");

            CustomFormatMenu.Choose(saved.Id);
            Program.Require(CustomFormatMenu.ActiveId == saved.Id && LocalDecks.ActiveWildRestriction?.Id == saved.Id
                && CustomFormatStore.Load(path, Parse).ActiveId == saved.Id, "choosing a format saves and applies it");
            Program.Require(CustomFormatMenu.OptionsLabel() == "Custom Format: Classic GvG" && CustomFormatMenu.Status().Contains("No AI opponent"),
                "a format without opponents says so: " + CustomFormatMenu.Status());
            Throws<InvalidOperationException>(() => CustomFormatMenu.Choose("missing"), "an unknown format cannot be chosen");
            Program.Require(CustomFormatMenu.ActiveId == saved.Id && LocalDecks.ActiveWildRestriction?.Id == saved.Id, "a refused choice keeps the active format");

            var edit = CustomFormatDraft.Edit(saved.Id);
            Program.Require(!edit.IsNew && edit.Name == "Classic GvG" && edit.Has(classic) && edit.Has(gvg), "editing starts from the saved format");
            edit.SelectAll();
            edit.Save();
            Program.Require(CustomFormatMenu.Formats.Count == 1 && CustomFormats.Store.Active.SetIds.Count == sets && NpcWorldRuntime.CustomCasual != null
                && CustomFormatMenu.Status().Contains("applies to Wild Casual"), "an edit of the active format is applied at once: " + CustomFormatMenu.Status());

            // A set with no supported card: the whole edit is undone, in memory, on disk and in what is applied.
            string fileBefore = File.ReadAllText(path);
            var bad = CustomFormatDraft.Edit(saved.Id);
            bad.Set((int)CardSet.VANILLA, true);
            Throws<InvalidOperationException>(() => bad.Save(), "a set with no supported card is refused at save");
            Program.Require(CustomFormats.Store.Active.SetIds.Count == sets && File.ReadAllText(path) == fileBefore && NpcWorldRuntime.CustomCasual != null
                && LocalDecks.ActiveWildRestriction?.SetIds.Count == sets && CustomFormats.Problem == null, "a refused edit is rolled back");

            for (int i = 0; i < 7; i++) CustomFormats.Change(store => store.Create("Format " + i, new[] { classic }));
            Program.Require(CustomFormatMenu.Formats.Count == 8 && CustomFormatMenu.Pages == 2 && CustomFormatMenu.PageRows(1).Count == 4
                && CustomFormatMenu.ClampPage(9) == 1 && CustomFormatMenu.ManagePages == 2 && CustomFormatMenu.ManageRows(1).Count == 3,
                "Off and eight formats take two pages");
            // A format the file already held with a set no longer offered stays deletable.
            var stale = CustomFormats.Store.Copy();
            string staleId = stale.Create("Stale", new[] { (int)CardSet.VANILLA }).Id;
            CustomFormats.Use(stale);
            CustomFormatMenu.Delete(staleId);
            Program.Require(CustomFormats.Store.Find(staleId) == null, "a stale format can be deleted");

            while (CustomFormatMenu.CanAdd) CustomFormats.Change(store => store.Create("More", new[] { classic }));
            var over = new CustomFormatDraft();
            over.Set(classic, true);
            Throws<InvalidOperationException>(() => over.Save(), "the format limit holds");
            Program.Require(CustomFormatMenu.Formats.Count == CustomFormatStore.MaxFormats, "a refused add leaves the list as it was");

            CustomFormatMenu.Delete(saved.Id);
            Program.Require(CustomFormatMenu.ActiveId == null && LocalDecks.ActiveWildRestriction == null && NpcWorldRuntime.CustomCasual == null
                && CustomFormatStore.Load(path, Parse).Find(saved.Id) == null && CustomFormatMenu.OptionsLabel() == "Custom Format: Off",
                "deleting the active format turns custom formats off");
        }
        finally { CustomFormats.Use(null); try { Directory.Delete(dir, true); } catch (IOException) { } }
    }

    private static void Matches()
    {
        var wild = InstallWorld();
        var tiers = SkillCatalog.Parse(Program.Data("skills-v1.json")).Tiers.ToDictionary(s => s.Id);
        var skill = tiers.ContainsKey("skilled") ? tiers["skilled"] : tiers.Values.First();
        int games = 0;
        foreach (var sample in SampleFormats().Where(s => s.Name != "all-wild"))
        {
            var format = new WildFormatRestriction(sample.Name, sample.Name, sample.Sets);
            NpcWorldRuntime.ApplyWildRestriction(format);
            if (NpcWorldRuntime.CustomCasual == null) { Console.WriteLine("custom format " + sample.Name + ": no opponents, no matches played"); continue; }
            var decks = NpcWorldRuntime.CustomCasual.World.Catalogs.Decks.Decks.OrderBy(d => d.Id, StringComparer.Ordinal).ToArray();
            int generated = 0;
            var outside = new List<string>();
            for (int g = 0; g < 6; g++)
            {
                var pair = new[] { decks[(2 * g) % decks.Length], decks[(2 * g + 1) % decks.Length] };
                var game = Play(pair, sample.Sets, 1000 + g, skill, out string result);
                Program.Require(result == "P1" || result == "P2" || result == "tie", "custom-format match finishes g=" + g + ": " + pair[0].Id + " vs " + pair[1].Id + " -> " + result);
                Program.Require(ReferenceEquals(game.OfflinePools, OfflinePoolManifest.RestrictedToSets(sample.Sets)), "the match pinned the format's pool");
                var started = new HashSet<string>(pair.SelectMany(d => d.ExpandedCardIds().Concat(d.Sideboards.SelectMany(b => b.Cards.Select(c => c.Id)))), StringComparer.Ordinal);
                foreach (var entity in game.IdEntityDic.Values.Where(e => e.Card.Collectible && e.Card.Type != CardType.HERO && !started.Contains(e.Card.Id)))
                {
                    generated++;
                    if (!sample.Sets.Contains((int)entity.Card.Set)) outside.Add(entity.Card.Id);
                }
                games++;
            }
            // A card the format took out of the random pool never appears, unless an explicit "from the past" pool offered it.
            // Out-of-format cards that remain come from effects that name their card (Oasis Ally summons Water Elemental).
            var restrictedPool = OfflinePoolManifest.RestrictedToSets(sample.Sets);
            var removed = new HashSet<string>(WildPoolIds().Where(id => !sample.Sets.Contains(SetOf(id))), StringComparer.Ordinal);
            var pastIds = new HashSet<string>(restrictedPool.Past.Select(m => m.CardId), StringComparer.Ordinal);
            Program.Require(outside.All(id => !removed.Contains(id) || pastIds.Contains(id)),
                "no card removed from the format's random pool was generated: " + string.Join(" ", outside.Where(id => removed.Contains(id) && !pastIds.Contains(id))));
            Console.WriteLine("custom format " + sample.Name + ": 6 matches, " + generated + " cards created in play, " + outside.Count
                + " outside the format: " + string.Join(" ", outside.Distinct()));
        }
        Program.Require(games > 0, "at least one sample custom format has opponents and plays matches");
        NpcWorldRuntime.ApplyWildRestriction(null);
    }

    // The unrestricted Wild random pool of an ordinary Wild match.
    private static IEnumerable<string> WildPoolIds()
    {
        var game = new Game(new GameConfig { FormatType = FormatType.FT_WILD, PoolFormat = GenerationFormat.Wild, FillDecks = true,
            Player1HeroClass = CardClass.MAGE, Player2HeroClass = CardClass.WARRIOR, Logging = false, History = false, RandomSeed = 1 });
        game.StartGame();
        return MatchRandomPool.For(game).All.Select(c => c.Id);
    }

    // One NPC-vs-NPC match under a custom format, the ClassicBench loop on Wild rules.
    private static Game Play(NpcDeckEntry[] pair, int[] sets, int seed, SkillProfile skill, out string result)
    {
        var lists = pair.Select(d => NpcDeckLibrary.ToLocalDeck(d, d.Name)).ToArray();
        var game = new Game(new GameConfig { FormatType = FormatType.FT_WILD, PoolFormat = GenerationFormat.Wild, AllowedCardSets = sets,
            Player1HeroClass = LocalDecks.HeroClass(pair[0].Hero), Player2HeroClass = LocalDecks.HeroClass(pair[1].Hero),
            Player1Deck = lists[0].Build(), Player2Deck = lists[1].Build(),
            Player1Sideboards = lists[0].Sideboards, Player2Sideboards = lists[1].Sideboards,
            StartPlayer = 1, Shuffle = true, RandomSeed = seed, SkipMulligan = false, History = true, Logging = false, EnableCorpses = true });
        var plans = pair.Select(AutoDeckPlan.Derive).ToArray();
        var profiles = pair.Select(d => new NpcProfile(d.Id, 1, d.Name, d.Id, null, 0,
            NpcCatalog.All[0].Personality, skill.Budget, d.EffectivePlanId, fixes: new AiFixes().ForSoftmax(skill.Temperature))).ToArray();
        var pilots = profiles.Select((p, i) => SkilledPilot.Wrap(p, skill, seed, plans[i])).ToArray();
        var indices = new int[2];
        game.StartGame();
        var seats = new[] { game.Player1, game.Player2 };
        for (int i = 0; i < seats.Length; i++)
        {
            var seat = seats[i];
            var view = new MulliganView(seat.Choice.Choices.Select(id => new MulliganCard(id, game.IdEntityDic[id].Card.Id, game.IdEntityDic[id].Card.Cost)),
                seat != game.FirstPlayer, pair[i].ExpandedCardIds(), seat.Opponent.Hero.Card.Class);
            var policy = new SkilledMulligan(plans[i], skill, StableSeed.Derive(seed, SkilledPilot.StableHash(profiles[i].Id), 0x4D554C));
            if (!game.Process(ChooseTask.Mulligan(seat, BotDriver.Mulligan(view, policy).ToList()))) throw new InvalidOperationException("mulligan rejected");
        }
        if (game.Step == Step.BEGIN_MULLIGAN) game.MainBegin();
        int moves = 0;
        while (game.State != State.COMPLETE && game.Turn <= 100 && moves < 1500)
        {
            // A pending choice (Discover, Choose One) belongs to its owner, who may not be the current player.
            var seat = seats.FirstOrDefault(p => p.Choice != null) ?? game.CurrentPlayer;
            int i = seat == seats[0] ? 0 : 1;
            int turn = game.Turn;
            var pilot = pilots[i];
            // As NativeMatch: forced tasks first, then the pilot over the same legal task list.
            var tasks = seat.Options();
            var task = BotDriver.Forced(game, tasks, out _) ?? BotDriver.Decide(game, seat.PlayerId, NpcDeckLibrary.StyleFor(pair[i].Tags.Archetype),
                v => pilot.DecidePilot(v, new GoldenContext(turn, indices[i], unchecked(997 * turn + indices[i] * 31), profiles[i])),
                ref indices[i], pilot.Options, tasks: tasks).Task;
            if (!Apply(game, task)) throw new InvalidOperationException("rejected " + task);
            moves++;
        }
        result = game.State != State.COMPLETE ? "unfinished" : seats[0].PlayState == PlayState.WON ? "P1" : seats[1].PlayState == PlayState.WON ? "P2" : "tie";
        return game;
    }

    // As sim/HsSim Simulation.Process: a suspended effect takes its answer through TryAnswer, not Process.
    private static bool Apply(Game game, PlayerTask task)
    {
        if (game.Resolution.HasSuspendedEffect)
        {
            var view = game.GetPendingDecisions().Single();
            return task is ChooseTask choice && game.TryAnswer(new SabberStoneCore.Model.Decisions.DecisionAnswer(view.Id, task.Controller.Id, choice.Choices), out _);
        }
        return game.Process(task);
    }

    private static void Throws<T>(Action action, string message) where T : Exception
    {
        try { action(); }
        catch (T) { return; }
        throw new InvalidOperationException("FAIL: expected " + typeof(T).Name + ": " + message);
    }
}
