using System;
using System.Runtime.CompilerServices;
using HarmonyLib;
using PegasusShared;

// The ascension badge: the client's own rank name with the player's ascension level of that ladder after it, "Gold 5 (A2)".
internal static class NativeAscensionBadge
{
    // Opponents' medals, so the player's level is never written beside an NPC's rank.
    private static readonly ConditionalWeakTable<TranslatedMedalInfo, object> opponents = new ConditionalWeakTable<TranslatedMedalInfo, object>();

    internal static void Initialize(Harmony harmony)
    {
        var rankName = AccessTools.Method(typeof(TranslatedMedalInfo), nameof(TranslatedMedalInfo.GetRankName), Type.EmptyTypes)
            ?? throw new MissingMethodException("TranslatedMedalInfo", nameof(TranslatedMedalInfo.GetRankName));
        harmony.Patch(rankName, postfix: new HarmonyMethod(typeof(NativeAscensionBadge), nameof(Add)));
    }

    internal static void MarkOpponent(TranslatedMedalInfo medal) => opponents.GetOrCreateValue(medal);

    private static void Add(TranslatedMedalInfo __instance, ref string __result)
    {
        var profile = LocalLadder.Profile;
        if (profile == null || __instance == null || opponents.TryGetValue(__instance, out _)) return;
        // The client has one Classic medal: it shows the Classic era last played (NativeUIProbe.PublishMedal).
        string format = __instance.format == FormatType.FT_CLASSIC
            ? (profile.IsClassicTgtPreferred && LocalDecks.ClassicTgtEnabled ? LocalProfile.ClassicTgtFormat : LocalProfile.ClassicFormat)
            : __instance.format == FormatType.FT_WILD ? LocalProfile.WildFormat : LocalProfile.StandardFormat;
        __result = AscensionMenu.Badge(__result, profile.AscensionLevel(format));
    }
}
