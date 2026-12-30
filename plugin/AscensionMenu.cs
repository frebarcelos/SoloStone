using System;
using System.Collections.Generic;
using System.Linq;

// Options > SoloStone Options > Ascension: the page's rows, rules and text, and the badge beside a rank. Client-free, so the ci
// suites test it; NativeProfileMenu only draws what this says. LocalProfile.Ascend owns the rule.
internal static class AscensionMenu
{
    internal const string OptionsId = "options.ascension", OptionsObject = "SoloStoneAscensionOption";

    internal static string LadderName(string format)
    {
        switch (format)
        {
            case LocalProfile.WildFormat: return LocalUiText.Get("ascension.ladder.wild", "Wild");
            case LocalProfile.ClassicFormat: return LocalUiText.Get("ascension.ladder.classic", "Classic");
            case LocalProfile.ClassicTgtFormat: return LocalUiText.Get("ascension.ladder.classic-tgt", "Grand Tournament");
            default: return LocalUiText.Get("ascension.ladder.standard", "Standard");
        }
    }

    // The ladders this client can play.
    internal static IReadOnlyList<string> Ladders => LocalProfile.LadderFormats.Where(format =>
        format == LocalProfile.StandardFormat || format == LocalProfile.WildFormat && LocalDecks.WildEnabled
        || format == LocalProfile.ClassicFormat && LocalDecks.ClassicStarters.Count != 0
        || format == LocalProfile.ClassicTgtFormat && LocalDecks.ClassicTgtEnabled).ToArray();

    internal static string OptionsLabel(LocalProfile profile)
    {
        int best = Ladders.Select(profile.AscensionLevel).DefaultIfEmpty(0).Max();
        return best == 0 ? LocalUiText.Get("ascension.options", "Ascension") : LocalUiText.Format("ascension.options.level", "Ascension: {0}", best);
    }

    // "Classic: Legend, ascension 2".
    internal static string Status(LocalProfile profile, string format)
    {
        string rank = LadderRules.RankName(profile.LadderFor(format).StarIndex);
        int level = profile.AscensionLevel(format);
        return level == 0 ? LocalUiText.Format("ascension.status", "{0}: {1}", LadderName(format), rank)
            : LocalUiText.Format("ascension.status.level", "{0}: {1}, ascension {2}", LadderName(format), rank, level);
    }

    internal static string Action(LocalProfile profile, string format) =>
        LocalUiText.Format("ascension.action", "Ascend {0} to level {1}", LadderName(format), profile.AscensionLevel(format) + 1);
    internal static string Confirm(LocalProfile profile, string format) => profile.AscensionLevel(format) >= NpcDifficultyIds.MaxAscension
        ? LocalUiText.Format("ascension.confirm.max", "{0} returns to Bronze 10. Opponents are already at their strongest. You keep every reward. This cannot be undone.", LadderName(format))
        : LocalUiText.Format("ascension.confirm", "{0} returns to Bronze 10 and its opponents play stronger. You keep every reward. This cannot be undone.", LadderName(format));
    internal static string Note => LocalUiText.Get("ascension.note", "Reach Legend #1 on a ladder to unlock its next ascension.");

    // The badge: "Gold 5 (A2)".
    internal static string Badge(string rank, int level) => level <= 0 || string.IsNullOrEmpty(rank) ? rank
        : LocalUiText.Format("ascension.badge", "{0} (A{1})", rank, level);
}
