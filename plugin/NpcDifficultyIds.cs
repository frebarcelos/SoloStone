using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

// NPC difficulty ids and copy (owner 2026-11-15), dependency-free so the save code and every suite that links LocalProfile can
// read them; the tuning lives in Npc/World/NpcDifficulty.cs. A save stores the id (LocalProfileData.NpcDifficulty, absent = Hard,
// every save made before the setting); each match stamps the level it was played on (LocalMatchRecord.NpcDifficulty).
public static class NpcDifficultyIds
{
    public const string Easy = "easy", Medium = "medium", Hard = "hard", Extreme = "extreme";
    // Display order. Extreme is shown, locked ("coming later").
    public static readonly IReadOnlyList<string> All = Array.AsReadOnly(new[] { Easy, Medium, Hard, Extreme });
    public const string Default = Hard;          // saves without the field
    public const string NewSaveDefault = Medium;  // the Create save form's starting choice

    public static bool IsKnown(string id) => id != null && All.Contains(id);
    public static bool IsLocked(string id) => id == Extreme;
    public static bool IsSelectable(string id) => IsKnown(id) && !IsLocked(id);
    // null = Default; an unknown id throws (a save naming one is refused, never silently changed).
    public static string Resolve(string id)
    {
        if (id == null) return Default;
        if (!IsKnown(id)) throw new InvalidOperationException("Unknown NPC difficulty: " + id);
        return id;
    }

    // Ascension: a ladder's level raises the save's difficulty by steps of AscensionStars on that ladder only. A match played
    // on a raised ladder records both, for example "medium@3"; the save's own setting stays plain. The ascension count has
    // no limit, but the opponents stop getting stronger at MaxAscension.
    public const int MaxAscension = 10, AscensionStars = 5;
    private const char AscensionMark = '@';

    public static string At(string id, int ascension) => ascension <= 0 ? Resolve(id)
        : Resolve(id) + AscensionMark + Math.Min(ascension, MaxAscension).ToString(CultureInfo.InvariantCulture);

    // Splits a match's difficulty into the setting and the ascension level (0 when plain). False when it is neither.
    public static bool TryParse(string id, out string setting, out int ascension)
    {
        setting = id; ascension = 0;
        int mark = id == null ? -1 : id.IndexOf(AscensionMark);
        if (mark < 0) return IsKnown(id);
        setting = id.Substring(0, mark);
        return IsKnown(setting) && int.TryParse(id.Substring(mark + 1), NumberStyles.None, CultureInfo.InvariantCulture, out ascension)
            && ascension >= 1 && ascension <= MaxAscension && id == At(setting, ascension);
    }

    // What a match may record: Easy or Medium (plain Hard is never written), or any selectable setting with an ascension level.
    public static bool IsMatchStamp(string id) => TryParse(id, out string setting, out int ascension) && IsSelectable(setting)
        && (ascension > 0 || setting != Hard);

    public static string Name(string id)
    {
        switch (Resolve(id))
        {
            case Easy: return "Easy";
            case Medium: return "Medium";
            case Hard: return "Hard";
            default: return "Extreme";
        }
    }

    // One line per row on the save and Options pages.
    public static string Summary(string id)
    {
        switch (Resolve(id))
        {
            case Easy: return "Relaxed: softer decks and beginner NPCs";
            case Medium: return "Balanced: a step below the full ladder";
            case Hard: return "The full ladder: strong decks, sharp NPCs";
            default: return "Coming later";
        }
    }
}
