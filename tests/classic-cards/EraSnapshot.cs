using System.Globalization;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;

// Writes what every card of the historical eras prints, one line per card and era, so a merge or a card data update that changes
// an old card shows in a diff: run --era-snapshot before and after. The file holds the client's Classic text: keep it out of git.
internal static class EraSnapshot
{
    internal static void Write(string path)
    {
        var sets = new Dictionary<ClassicEra, HashSet<CardSet>> {
            [ClassicEra.Launch] = new(),
            [ClassicEra.GrandTournament] = new() { CardSet.NAXX, CardSet.GVG, CardSet.BRM, CardSet.TGT, CardSet.LOE },
            [ClassicEra.Kraken] = new(KrakenEraCatalog.ExpansionSets),
        };
        var lines = new List<string>();
        foreach (var (era, expansions) in sets)
            foreach (var card in Cards.All.Where(c => c.Id.StartsWith("VAN_", StringComparison.Ordinal) || expansions.Contains(c.Set))
                         .OrderBy(c => c.Id, StringComparer.Ordinal))
            {
                var played = Cards.ForClassicEra(card, era);
                lines.Add(string.Join('\t', era, card.Id, card.Name, "playable=" + (card.Id.StartsWith("VAN_", StringComparison.Ordinal)
                        ? card.Collectible : HistoricEras.IsExpansionCard(card, era)), "implemented=" + played.Implemented,
                    string.Create(CultureInfo.InvariantCulture, $"{played.Cost}/{played.ATK}/{played.Health}"),
                    (played.Text ?? "").Replace("\r", "").Replace("\n", "\\n"),
                    string.Join(',', played.Tags.OrderBy(t => (int)t.Key).Select(t => (int)t.Key + "=" + t.Value)),
                    string.Join(',', played.PlayRequirements.OrderBy(r => (int)r.Key).Select(r => r.Key + "=" + r.Value)),
                    string.Join(',', played.Entourage ?? Array.Empty<string>())));
            }
        File.WriteAllLines(path, lines);
        Console.WriteLine($"Era snapshot: {lines.Count} lines in {path}");
    }
}
