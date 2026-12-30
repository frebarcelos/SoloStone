using System;
using HarmonyLib;
using PegasusShared;

// #87 Classic is Wild. Offline the client has no set-rotation timings (GameUtils.IsSetRotated reads server events), so it
// classes every set Standard and lets Basic/Classic cards into Standard decks. These hooks give the client the engine's
// Standard rule (NativeUIProjection.NativeCardIsWild / NativeSetIsRotated): the native collection filters, deck rules
// (DeckRule_IsInFormat, DeckRule_IsNotRotated), CollectionDeck.IsEntityDefValid and the crafting Wild notice then behave as
// on retail. Every client format query for one card or set funnels into the five methods patched here (37.0.0.254477).
internal static partial class NativeUIProbe
{
    internal static void InitializeWildFormat(Harmony harmony)
    {
        Hook(harmony, typeof(GameUtils), "IsSetRotated", nameof(LocalSetRotated), new[] { typeof(TAG_CARD_SET), typeof(DateTime) });
        Hook(harmony, typeof(GameUtils), "IsCardRotated", nameof(LocalCardRotated), new[] { typeof(EntityDef), typeof(DateTime) });
        Hook(harmony, typeof(GameUtils), "IsWildCard", nameof(LocalWildCard), new[] { typeof(EntityDef) });
        Hook(harmony, typeof(GameUtils), "IsStandardCard", nameof(LocalStandardCard), new[] { typeof(EntityDef) });
        Hook(harmony, typeof(GameUtils), "IsCardValidForFormat", nameof(LocalCardValidForFormat), new[] { typeof(FormatType), typeof(EntityDef) });
        // A deck of the era through The Grand Tournament admits the era's expansion cards past the client's Classic deck
        // rules (format, set and card subset), which know only the Classic set.
        foreach (var rule in new[] { typeof(DeckRule_IsInFormat), typeof(DeckRule_IsInAnySubset), typeof(DeckRule_IsInCardset) })
        {
            harmony.Patch(Required(rule, "Filter", new[] { typeof(EntityDef), typeof(CollectionDeck), typeof(System.Collections.Generic.List<DeckRule.RuleType>) }),
                postfix: new HarmonyMethod(typeof(NativeUIProbe), nameof(ClassicTgtDeckRule)));
            harmony.Patch(Required(rule, "CanAddToDeck", new[] { typeof(EntityDef), typeof(TAG_PREMIUM), typeof(int), typeof(CollectionDeck),
                    typeof(System.Collections.Generic.List<DeckRule.RuleType>), typeof(RuleInvalidReason).MakeByRefType() }),
                postfix: new HarmonyMethod(typeof(NativeUIProbe), nameof(ClassicTgtCanAdd)));
            harmony.Patch(Required(rule, "IsDeckValid", new[] { typeof(CollectionDeck),
                    typeof(System.Collections.Generic.List<DeckRule.RuleType>), typeof(RuleInvalidReason).MakeByRefType() }),
                postfix: new HarmonyMethod(typeof(NativeUIProbe), nameof(ClassicTgtDeckValid)));
        }
        harmony.Patch(Required(typeof(CollectionDeck), "IsEntityDefValid", new[] { typeof(EntityDef), typeof(CollectionDeckSlot),
                typeof(bool), typeof(bool), typeof(bool), typeof(FormatType?) }),
            postfix: new HarmonyMethod(typeof(NativeUIProbe), nameof(ClassicTgtEntityValid)));
        // The league lock draws the "Banned" ribbon and refuses the tile; an era deck's expansion cards pass it.
        harmony.Patch(Required(typeof(RankMgr), "IsCardLockedInCurrentLeague", new[] { typeof(EntityDef) }),
            postfix: new HarmonyMethod(typeof(NativeUIProbe), nameof(ClassicTgtLeagueLock)));
        harmony.Patch(Required(typeof(EntityBase), "GetCardSet", Type.EmptyTypes),
            postfix: new HarmonyMethod(typeof(NativeUIProbe), nameof(LocalFallbackCardSet)));
    }

    private static bool LocalSetRotated(TAG_CARD_SET __0, ref bool __result)
    {
        bool? rotated = NativeUIProjection.NativeSetIsRotated(active, (int)__0);
        // Where Standard is the Year of the Kraken, only the era's sets are Standard sets.
        if ((rotated.HasValue || __0 == TAG_CARD_SET.VANILLA) && KrakenContext) { __result = !KrakenSets.Contains(__0); return false; }
        if (!rotated.HasValue) return true;
        __result = rotated.Value; return false;
    }

    private static bool LocalCardRotated(EntityDef __0, ref bool __result)
    {
        if (KrakenCardIsWild(__0) is bool kraken) { __result = kraken; return false; }
        return AnswerWild(__0, wild => wild, ref __result);
    }
    private static bool LocalWildCard(EntityDef __0, ref bool __result)
    {
        if (KrakenCardIsWild(__0) is bool kraken) { __result = kraken && !ClassicPrinting(__0); return false; }
        if (ClassicPrinting(__0)) { __result = false; return false; }
        return AnswerWild(__0, wild => wild, ref __result);
    }

    private static bool ClassicPrinting(EntityDef def) => active && def != null && def.GetCardSet() == TAG_CARD_SET.VANILLA;
    private static bool LocalStandardCard(EntityDef __0, ref bool __result)
    {
        if (KrakenCardIsWild(__0) is bool kraken) { __result = !kraken; return false; }
        if (ClassicPrinting(__0)) { __result = false; return false; }
        return AnswerWild(__0, wild => !wild, ref __result);
    }

    private static bool LocalCardValidForFormat(FormatType __0, EntityDef __1, ref bool __result)
    {
        bool? era = ClassicTgtCardValid(__0, __1);
        if (era.HasValue) { __result = era.Value; return false; }
        // Standard is the Year of the Kraken: its cards, Classic printings included, and nothing else.
        if (__0 == FormatType.FT_STANDARD && KrakenActive && __1 != null)
        {
            __result = LocalDecks.IsLegalKrakenCard(__1.GetCardId());
            return false;
        }
        if (ClassicPrinting(__1))
        {
            __result = __0 == FormatType.FT_CLASSIC && LocalDecks.IsLegalClassicCard(__1.GetCardId());
            return false;
        }
        if (__0 == FormatType.FT_STANDARD) return AnswerWild(__1, wild => !wild, ref __result);
        if (__0 == FormatType.FT_WILD)
        {
            if (!active || __1 == null) return true;
            // An active custom format (#221) narrows Wild to its card sets in the collection and the deck editor.
            __result = LocalDecks.IsLegalInWildFormat(__1.GetCardId());
            return false;
        }
        return true;
    }

    private static bool AnswerWild(EntityDef def, Func<bool, bool> answer, ref bool result)
    {
        bool? wild = NativeUIProjection.NativeCardIsWild(active, def?.GetCardId());
        if (!wild.HasValue) return true;
        result = answer(wild.Value); return false;
    }

    // Postfix: an INVALID answer is replaced, so a card with a real set (and every non-SoloStone card) is untouched —
    // except #517: an owned admitted grant of an unreleased meta set (M.O.T.H.E.R. in BE) presents as EVENT, so its set
    // never exposes the unreleased expansion. Both answers ride the client's own set-resolution method, as a timed
    // CardSetTiming row would online.
    private static void LocalFallbackCardSet(EntityBase __instance, ref TAG_CARD_SET __result)
    {
        if (__result != TAG_CARD_SET.INVALID)
        {
            int? grant = NativeUIProjection.NativeGrantOnlyCardSet(active, Profile, __instance?.GetCardId(), (int)__result);
            if (grant.HasValue) __result = (TAG_CARD_SET)grant.Value;
            return;
        }
        if (!active) return;
        int? set = NativeUIProjection.NativeFallbackSet(active, __instance?.GetCardId());
        if (set.HasValue) __result = (TAG_CARD_SET)set.Value;
    }
}
