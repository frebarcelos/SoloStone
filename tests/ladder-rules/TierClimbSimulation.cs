using System.Globalization;
using static LadderRules;

// Grind tier climb model (docs/design/2026-10-31-grind-tiers.md): the world climb of WorldClimbSimulation under a LadderPace,
// continued in Legend until the player first holds Legend #1 (1 + field NPCs above the hidden rating). Same synthetic world,
// matchmaker and Elo win model; reports games, which tools/grind_pace.py turns into hours with the minutes-per-game figure.
static class TierClimbSimulation
{
    const int MaximumGames = 4000;
    // Design-doc ladder figures: Legend for the ladder's reference player, Legend #1 for a player who beats the top of the field.
    public const double ReferenceStrength = WorldClimbSimulation.ReferenceStrength, TopStrength = 1900;
    // Legend games searched for #1 after arrival; a player who has not found it by then is counted stuck.
    public static int LegendBudget = 1500;

    public sealed record Result(int[] ToLegend, int[] ToLegendOne, int StuckLegend, int StuckLegendOne);

    public static Result Run(double strength, int climbs, LadderPace pace, int seed = 20261031)
    {
        WorldClimbSimulation.Invariant();
        var world = SyntheticNpcWorld.World();
        var matchmaker = new LadderMatchmaker(world, null, SyntheticNpcWorld.StubProfile);
        var toLegend = new int[climbs]; var toOne = new int[climbs];
        int stuckLegend = 0, stuckOne = 0, depth = matchmaker.Rules.HistoryDepth;
        for (int c = 0; c < climbs; c++)
        {
            long profileSeed = StableSeed.Derive(seed, c);
            var random = new Random(seed + c);
            var pos = Fresh();
            var history = new List<PastEncounter>();
            toLegend[c] = toOne[c] = MaximumGames;
            for (int game = 0; game < MaximumGames; game++)
            {
                int? number = pos.LegendReached ? matchmaker.Legend.LegendNumber(pos.Rating, game) : null;
                if (pos.LegendReached && toLegend[c] == MaximumGames) toLegend[c] = game;
                if (number == 1) { toOne[c] = game; break; }
                if (pos.LegendReached && game - toLegend[c] >= LegendBudget) break;
                var request = new MatchRequest(profileSeed, game, pos.StarIndex, pos.Rating, number, history.Skip(Math.Max(0, history.Count - depth)));
                var encounter = matchmaker.Next(request);
                bool win = random.NextDouble() < Expected(strength, encounter.Rating);
                var outcome = win ? LadderOutcome.Win : LadderOutcome.Loss;
                pos = Apply(pos, outcome, encounter.Rating, pace, legendK: LegendStep(pos, outcome, encounter.Rating, pace)).After;
                history.Add(new PastEncounter(encounter.Npc.Id, encounter.Deck.Id, encounter.Deck.Tags.Archetype, win ? "Won" : "Lost"));
            }
            if (toLegend[c] == MaximumGames) stuckLegend++;
            if (toOne[c] == MaximumGames) stuckOne++;
        }
        return new Result(toLegend, toOne, stuckLegend, stuckOne);
    }

    // The climb inside Legend (owner 2026-12-23: about 50 net wins from first Legend to #1 at the Normie pace): a player who wins
    // winRate of their games whatever the opponent, scored as LocalProfile scores a match (the shown rating on a shifted
    // difficulty). Median net wins at the first #1, and how many climbs never reached it.
    public static (int NetWins, int Games, int Stuck) LegendClimb(NpcDifficultyLevel level, double winRate, LadderPace pace, double legendK,
        double startRating = 1550, int climbs = 60, int budget = 2500)
    {
        var matchmaker = new LadderMatchmaker(SyntheticNpcWorld.World(), null, SyntheticNpcWorld.StubProfile);
        var net = new List<int>(); var played = new List<int>(); int stuck = 0, depth = matchmaker.Rules.HistoryDepth;
        for (int c = 0; c < climbs; c++)
        {
            var random = new Random(9000 + c);
            var pos = Validate(new LadderPosition { StarIndex = LegendIndex, BestStarIndex = LegendIndex, Multiplier = 1,
                PlacementGames = PlacementLength, Rating = startRating, LegendReached = true });
            var history = new List<PastEncounter>();
            int wins = 0, game = 0;
            for (; game < budget; game++)
            {
                int number = matchmaker.Legend.LegendNumber(pos.Rating, game);
                if (number == 1) break;
                var e = matchmaker.Next(new MatchRequest(StableSeed.Derive(77, c), game, LegendIndex, pos.Rating, number,
                    history.Skip(Math.Max(0, history.Count - depth)), level));
                bool win = random.NextDouble() < winRate;
                if (win) wins++;
                var outcome = win ? LadderOutcome.Win : LadderOutcome.Loss;
                double shown = e.Level.DisplayRating(e.Rating, LegendIndex, pos.Rating);
                pos = Apply(pos, outcome, shown, pace, legendK: legendK == LegendK ? LegendStep(pos, outcome, shown, pace) : legendK).After;
                history.Add(new PastEncounter(e.Npc.Id, e.Deck.Id, e.Deck.Tags.Archetype, win ? "Won" : "Lost"));
            }
            if (game == budget) stuck++; else { net.Add(2 * wins - game); played.Add(game); }
        }
        return (net.Count == 0 ? -1 : Median(net.ToArray()), played.Count == 0 ? -1 : Median(played.ToArray()), stuck);
    }

    // --legend-report: net wins to #1 per difficulty, win rate and step.
    public static void LegendReport()
    {
        foreach (string id in new[] { "easy", "medium", "hard", "medium@3", "medium@10", "hard@5", "hard@10" })
            foreach (double rate in new[] { .5, .53, .56, .60 })
                Console.WriteLine($"{id,-10} {rate:0.00}  " + string.Join("  ", new[] { LegendK, SettledK }.Select(k => {
                    var r = LegendClimb(NpcDifficulties.Find(id), rate, LadderPace.Standard, k, climbs: 30);
                    return $"K{k}: net {r.NetWins} games {r.Games} stuck {r.Stuck}"; })));
    }

    public static int Median(int[] values) { var s = values.OrderBy(v => v).ToArray(); return s[s.Length / 2]; }

    // --tier-report climbs bonus:top:k ... [@strength ...]: one row per (pace, strength), median/p10/p90 games, stuck counts.
    public static void Report(int climbs, IEnumerable<LadderPace> paces, IEnumerable<double> strengths)
    {
        WorldClimbSimulation.Invariant();
        Console.WriteLine("pace(bonus:top:k)  strength  toLegend med/p10/p90  stuck  toLegend#1 med/p10/p90  stuck");
        foreach (var pace in paces)
            foreach (double strength in strengths)
            {
                var r = Run(strength, climbs, pace);
                var l = r.ToLegend.OrderBy(v => v).ToArray(); var o = r.ToLegendOne.OrderBy(v => v).ToArray();
                Console.WriteLine($"{pace.BonusStarScale}:{pace.TopStarsPerWin}:{pace.LegendKScale,-10} {strength,-8}  " +
                    $"{l[l.Length / 2]}/{l[l.Length / 10]}/{l[l.Length * 9 / 10],-14} {r.StuckLegend,5}  {o[o.Length / 2]}/{o[o.Length / 10]}/{o[o.Length * 9 / 10],-16} {r.StuckLegendOne,5}");
            }
    }

    public static LadderPace Parse(string text)
    {
        var parts = text.Split(':');
        return new LadderPace(double.Parse(parts[0], CultureInfo.InvariantCulture), int.Parse(parts[1], CultureInfo.InvariantCulture),
            double.Parse(parts[2], CultureInfo.InvariantCulture));
    }
}
