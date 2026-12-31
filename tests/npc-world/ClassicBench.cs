using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.PlayerTasks;

// One worker plays its assigned games sequentially. Engine and inference caches are process-local.
internal static class ClassicBench
{
    private static void AuditPass(Game game, DeckStyle style, string key, StreamWriter trace)
    {
        var seat = game.CurrentPlayer;
        var fair = FairBotState.Create(game, seat.PlayerId, 17, style,
            new FairOptions { TrackOwnDeck = true, RemoveOpponentSecrets = true, MaterializeOwnDeckTriggers = true });
        var result = LethalSolver.Find(fair, 12000);
        if (result.Outcome != LethalOutcome.Found || result.Line.Count == 0 || result.Line[0].Type == PlayerTaskType.END_TURN) return;
        var pass = game.CloneExact();
        if (pass.Process(EndTurnTask.Any(pass.CurrentPlayer)) && pass.ControllerById(seat.Id).PlayState == PlayState.WON) return;
        var replay = game.CloneExact();
        foreach (var action in result.Line) {
            var task = replay.CurrentPlayer.Options().FirstOrDefault(t => action.Equals(BotAction.From(t)));
            if (task == null || !replay.Process(task)) return;
            if (replay.State == State.COMPLETE) break;
        }
        if (replay.ControllerById(seat.Id).PlayState == PlayState.WON)
            trace.WriteLine(key + "\tconfirmed-pass-lethal\t" + game.Turn + "\t" + seat.PlayerId + "\t" + string.Join(" ", result.Line));
    }

    // Optional brains file: a JSON object of named brains, each shaped like a skill tier's `budget.brain`. A schedule row's
    // optional sixth and seventh fields name the brain of the first and second seat; `base` (or no field) is the tier's own,
    // and `-<fix>[~<fix>...]` is the tier's own with those AI fixes off. `@<personality>` is the tier's own brain with the
    // mistakes that personality leans to (SkillProfile.Leaning), as a live encounter plays.
    private static Dictionary<string, BrainOptions> Brains(string path)
    {
        var brains = new Dictionary<string, BrainOptions>(StringComparer.Ordinal);
        if (path == null) return brains;
        foreach (var pair in NpcWorldJson.Object(NpcWorldJson.Parse(File.ReadAllText(path))))
            brains.Add(pair.Key, SkillCatalog.ParseBrain(new Dictionary<string, object> { ["brain"] = pair.Value }));
        return brains;
    }

    internal static void Run(string schedule, string recipes, string log, bool audit, string brainsPath = null)
    {
        var brains = Brains(brainsPath);
        if (LocalDecks.ClassicCards.Value.Length == 0)
            throw new InvalidOperationException("Set SOLOSTONE_CLASSIC_MATCH_CACHE to the installed Classic catalog before benchmarking.");
        var library = NpcDeckLibrary.Parse(Program.Data("classic-decks-v1.json"));
        var decks = library.Decks.ToDictionary(d => d.Id);
        // The era through The Grand Tournament's lists (npc-classic-tgt-*) play their games in that era.
        foreach (var era in NpcDeckLibrary.Parse(Program.Data("classic-tgt-decks-v1.json")).Decks) decks.Add(era.Id, era);
        // The Year of the Kraken Standard lists (npc-kraken-*) play their games in the Kraken era.
        foreach (var kraken in NpcDeckLibrary.Parse(Program.Data("kraken-decks-v1.json")).Decks) decks.Add(kraken.Id, kraken);
        // Its Arena's drafts (npc-arena-kraken-*) play too, but no pilot expects a drafted list in a constructed game.
        foreach (var draft in ArenaDeckCatalog.Parse(Program.Data("arena-kraken-decks-v1.json")).Decks) decks.Add(draft.Id, draft);
        foreach (var line in File.ReadLines(recipes)) {
            var fields = line.Split('\t');
            var adapted = NpcDeckLibrary.BudgetRecipe(decks[fields[0]], fields[1].Split(' '));
            decks.Add(adapted.Id, adapted);
        }
        var starters = LocalDecks.ClassicStarters.Select(d => new PopulationDeck(d.Id, LocalDecks.HeroClass(d.Hero), d.CardIds)).ToArray();
        var population = decks.Values.Where(d => !d.IsClassicTgt && !d.IsKraken).Select(d => new PopulationDeck(d.Id, LocalDecks.HeroClass(d.Hero), d.ExpandedCardIds()))
            .Concat(starters).ToArray();
        var eraPopulation = decks.Values.Where(d => d.IsClassicTgt).Select(d => new PopulationDeck(d.Id, LocalDecks.HeroClass(d.Hero), d.ExpandedCardIds()))
            .Concat(starters).ToArray();
        var krakenPopulation = decks.Values.Where(d => d.IsKraken && d.Admission != ArenaDeckCatalog.Admission).Select(d => new PopulationDeck(d.Id, LocalDecks.HeroClass(d.Hero), d.ExpandedCardIds()))
            .Concat(LocalDecks.KrakenStarters.Select(d => new PopulationDeck(d.Id, LocalDecks.HeroClass(d.Hero), d.CardIds))).ToArray();
        var personalities = PersonalityCatalog.Parse(Program.Data("personalities-v1.json"));
        var tiers = SkillCatalog.Parse(Program.Data("skills-v1.json")).Tiers.ToDictionary(s => s.Id);
        using (var trace = new StreamWriter(log + ".actions"))
        using (var output = new StreamWriter(log)) {
            output.AutoFlush = true;
            foreach (var line in File.ReadLines(schedule)) {
                var fields = line.Split('\t');
                int turn = 0, moves = 0, fallbacks = 0;
                var diagnostics = new List<string>();
                string result;
                SkilledPilot[] seatPilots = null;
                try {
                    var pair = new[] { decks[fields[1]], decks[fields[2]] };
                    int seed = int.Parse(fields[3]);
                    var skill = tiers[fields[4]];
                    var lists = pair.Select(d => NpcDeckLibrary.ToLocalDeck(d, d.Name).Build()).ToArray();
                    bool kraken = pair.Any(d => d.IsKraken), tgt = !kraken && pair.Any(d => d.IsClassicTgt);
                    if (kraken && !pair.All(d => d.IsKraken)) throw new InvalidOperationException("a Kraken deck plays only another Kraken deck");
                    NpcWorldHooks.ClassicPopulation = kraken ? (Func<IReadOnlyList<PopulationDeck>>)(() => krakenPopulation)
                        : tgt ? (Func<IReadOnlyList<PopulationDeck>>)(() => eraPopulation) : () => population;
                    var game = new Game(new GameConfig { FormatType = FormatType.FT_CLASSIC, PoolFormat = GenerationFormat.Classic,
                        Player1HeroClass = LocalDecks.HeroClass(pair[0].Hero), Player2HeroClass = LocalDecks.HeroClass(pair[1].Hero),
                        Player1Deck = lists[0], Player2Deck = lists[1], StartPlayer = 1, Shuffle = true, RandomSeed = seed,
                        SkipMulligan = false, History = true, Logging = false, EnableCorpses = false,
                        DraftedDecks = pair.All(d => d.Admission == ArenaDeckCatalog.Admission),
                        ClassicEra = kraken ? ClassicEra.Kraken : tgt ? ClassicEra.GrandTournament : ClassicEra.Launch });
                    var plans = pair.Select(AutoDeckPlan.Derive).ToArray();
                    var seatBrains = new[] { 5, 6 }.Select(n => fields.Length > n && fields[n].Length > 0 ? fields[n] : "base").ToArray();
                    // A seat brain `-<fix>[~<fix>...]` plays the tier's own brain with those AI fixes switched off.
                    var profiles = pair.Select((d, i) => new NpcProfile(d.Id, 1, d.Name, d.Id, null, 0, NpcCatalog.All[0].Personality,
                        seatBrains[i] == "base" || seatBrains[i][0] == '-' || seatBrains[i][0] == '@' ? skill.Budget
                            : skill.Budget.WithBrain(brains[seatBrains[i]]), d.EffectivePlanId,
                        fixes: new AiFixes(seatBrains[i].StartsWith("-", StringComparison.Ordinal) ? seatBrains[i].Substring(1).Split('~') : null)
                            .ForSoftmax(skill.Temperature))).ToArray();
                    // SkilledPilot.Wrap takes the budget from the skill, so a seat's brain rides on its own copy of the tier.
                    var seatSkills = profiles.Select(p => p.Budget == skill.Budget ? skill : new SkillProfile(skill.Id, skill.Tier, skill.RatingMin,
                        skill.RatingMax, p.Budget, skill.Temperature, skill.TopN, skill.ReplyBlendScale, skill.Mistakes, skill.SoftmaxMaxValueLoss))
                        .Select((s, i) => seatBrains[i][0] != '@' ? s : s.Leaning((personalities.Find(seatBrains[i].Substring(1))
                            ?? throw new InvalidDataException("unknown personality " + seatBrains[i])).Mistakes)).ToArray();
                    var pilots = profiles.Select((p, i) => SkilledPilot.Wrap(p, seatSkills[i], seed, plans[i])).ToArray();
                    seatPilots = pilots;
                    var indices = new int[2];
                    game.StartGame();
                    var seats = new[] { game.Player1, game.Player2 };
                    for (int i = 0; i < seats.Length; i++) {
                        var seat = seats[i];
                        var view = new MulliganView(seat.Choice.Choices.Select(id => new MulliganCard(id,
                            game.IdEntityDic[id].Card.Id, game.IdEntityDic[id].Card.Cost)), seat != game.FirstPlayer,
                            pair[i].ExpandedCardIds(), seat.Opponent.Hero.Card.Class);
                        var policy = new SkilledMulligan(plans[i], seatSkills[i], StableSeed.Derive(seed, SkilledPilot.StableHash(profiles[i].Id), 0x4D554C));
                        if (!game.Process(ChooseTask.Mulligan(seat, BotDriver.Mulligan(view, policy).ToList())))
                            throw new InvalidOperationException("mulligan rejected");
                    }
                    if (game.Step == Step.BEGIN_MULLIGAN) game.MainBegin();
                    while (game.State != State.COMPLETE && game.Turn <= 100 && moves < 1500) {
                        var seat = game.CurrentPlayer;
                        int i = seat == seats[0] ? 0 : 1;
                        turn = game.Turn;
                        var pilot = pilots[i];
                        var decision = BotDriver.Decide(game, seat.PlayerId, NpcDeckLibrary.StyleFor(pair[i].Tags.Archetype),
                            v => pilot.DecidePilot(v, new GoldenContext(turn, indices[i], unchecked(997 * turn + indices[i] * 31), profiles[i])),
                            ref indices[i], pilot.Options);
                        if (decision.Trace.FallbackReason != null) {
                            fallbacks++;
                            if (diagnostics.Count < 8) diagnostics.Add(turn + "/" + i + " " + decision.Trace.FallbackReason);
                        }
                        int playable = seat.Options().Count(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD);
                        string spell = decision.Task.Source == null ? "" : CardText.BurnDamage(decision.Task.Source.Card.Id) > 0 ? "burn"
                            : CardText.BuffOnly(decision.Task.Source.Card.Id) ? "buff" : "";
                        trace.WriteLine(string.Join("\t", fields[0], turn, i + 1, seat.BaseMana - seat.UsedMana,
                            seat.Hero.Health, seat.Opponent.Hero.Health, decision.Task.PlayerTaskType,
                            decision.Task.Source?.Card.Id, decision.Task.Target?.Card.Id, decision.Trace.Kind,
                            seat.Opponent.BoardZone.Count, seat.BoardZone.Count,
                            decision.Task.Target == null ? "" : decision.Task.Target.Controller == seat ? "own" : "enemy",
                            decision.Task.Source?.Card.Type, seat.HandZone.Count, playable, spell));
                        if (audit && decision.Task.PlayerTaskType == PlayerTaskType.END_TURN)
                            AuditPass(game, NpcDeckLibrary.StyleFor(pair[i].Tags.Archetype), fields[0], trace);
                        if (!game.Process(decision.Task)) throw new InvalidOperationException("rejected " + decision.Task);
                        moves++;
                    }
                    result = game.State != State.COMPLETE ? "unfinished" : seats[0].PlayState == PlayState.WON ? "P1"
                        : seats[1].PlayState == PlayState.WON ? "P2" : "tie";
                } catch (Exception ex) { result = "error"; diagnostics.Add(ex.ToString()); }
                // What each seat got wrong: typed mistakes by kind, then softmax deviations.
                if (seatPilots != null)
                    for (int i = 0; i < 2; i++)
                        trace.WriteLine(fields[0] + "\tmistakes\t" + (i + 1) + "\t" + (fields.Length > 5 + i ? fields[5 + i] : "base") + "\t"
                            + string.Join(" ", seatPilots[i].MistakeCounts.Where(p => p.Value > 0).Select(p => p.Key + "=" + p.Value))
                            + " softmax=" + seatPilots[i].SoftmaxDeviations);
                output.WriteLine(line + "\t" + result + "\t" + turn + "\t" + moves + "\t" + fallbacks + "\t" +
                    string.Join("; ", diagnostics).Replace('\n', ' ').Replace('\r', ' ').Replace('\t', ' '));
                trace.Flush();
            }
        }
    }
}
