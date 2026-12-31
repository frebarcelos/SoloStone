using System;
using System.Collections.Generic;
using System.Linq;
using PegasusShared;

// The Classic era through The League of Explorers (LocalProfile.ClassicTgtFormat, named for the set it first ended with)
// inside the client's one Classic format. A Classic deck carries its era: the player picks it when the deck is created, and
// while an era deck is edited the client's Classic format queries also admit the era's Naxxramas, GvG, Blackrock, TGT and
// League of Explorers cards.
internal static partial class NativeUIProbe
{
    // Client sets of the era's expansions (37.2: FP1 Naxxramas, PE1 Goblins vs Gnomes, BRM, TGT, LOE) beside Classic itself.
    internal static readonly List<TAG_CARD_SET> ClassicTgtSets = new List<TAG_CARD_SET> {
        TAG_CARD_SET.VANILLA, TAG_CARD_SET.FP1, TAG_CARD_SET.PE1, TAG_CARD_SET.BRM, TAG_CARD_SET.TGT, TAG_CARD_SET.LOE };

    // Standard is the Year of the Kraken (LocalProfile.KrakenFormat): the client's Standard format admits the Classic set's
    // printings and the Blackrock Mountain, TGT, League of Explorers, Old Gods, Karazhan and Gadgetzan cards. Every deck the
    // client shows as Standard is a Kraken deck (a deck of today's Standard shows as Wild: NativeUIProbe.ClientFormat).
    internal static readonly List<TAG_CARD_SET> KrakenSets = new List<TAG_CARD_SET> {
        TAG_CARD_SET.VANILLA, TAG_CARD_SET.BRM, TAG_CARD_SET.TGT, TAG_CARD_SET.LOE, TAG_CARD_SET.OG, TAG_CARD_SET.KARA, TAG_CARD_SET.GANGS };
    internal static bool KrakenActive => active && LocalDecks.KrakenEnabled;
    internal static bool IsKrakenDeck(CollectionDeck deck) => KrakenActive && deck != null && deck.FormatType == FormatType.FT_STANDARD;
    internal static bool EditingKraken => KrakenActive && IsKrakenDeck(CollectionManager.Get()?.GetEditedDeck());
    // Where the client's Standard means the Year of the Kraken: the collection, the deck picker and a match. The hub, the
    // shop and pack opening keep today's Standard and Wild labels (the packs still sell today's sets).
    internal static bool KrakenContext
    {
        get
        {
            if (!KrakenActive) return false;
            var mode = SceneMgr.Get()?.GetMode();
            return mode == SceneMgr.Mode.COLLECTIONMANAGER || mode == SceneMgr.Mode.TOURNAMENT || mode == SceneMgr.Mode.GAMEPLAY;
        }
    }
    // A collectible card's Standard answer in the Kraken context: Standard when the era plays it, else Wild. Null leaves it.
    internal static bool? KrakenCardIsWild(EntityDef def)
    {
        if (def == null || !KrakenContext) return null;
        string id = def.GetCardId();
        if (LocalDecks.IsLegalKrakenCard(id)) return false;
        return NativeUIProjection.NativeCardIsWild(active, id) != null || def.GetCardSet() == TAG_CARD_SET.VANILLA ? true : (bool?)null;
    }

    internal static bool IsClassicTgtDeck(CollectionDeck deck) =>
        active && deck != null && deck.FormatType == FormatType.FT_CLASSIC && decks.TryGetValue(deck.ID, out LocalDeck local) && local.IsClassicTgt;

    // The deck the collection is editing is a deck of the era.
    internal static bool EditingClassicTgt => active && IsClassicTgtDeck(CollectionManager.Get()?.GetEditedDeck());

    // GameUtils.IsCardValidForFormat(FT_CLASSIC, card) for an era expansion card: valid only while an era deck is edited.
    internal static bool? ClassicTgtCardValid(FormatType format, EntityDef def)
    {
        if (!active || format != FormatType.FT_CLASSIC || def == null || !LocalDecks.IsClassicTgtExpansionCard(def.GetCardId())) return null;
        return EditingClassicTgt;
    }

    // Postfix of the client's format, set and subset deck rules: an era expansion card passes them in an era deck.
    private static readonly HashSet<string> classicTgtRulesLogged = new HashSet<string>(StringComparer.Ordinal);
    private static void ClassicTgtDeckRule(DeckRule __instance, EntityDef __0, CollectionDeck __1, ref bool __result)
    {
        try
        {
            if (__result || !active || __0 == null) return;
            bool kraken = IsKrakenDeck(__1) && LocalDecks.IsLegalKrakenCard(__0.GetCardId());
            if (!kraken && (!LocalDecks.IsClassicTgtExpansionCard(__0.GetCardId()) || !IsClassicTgtDeck(__1))) return;
            __result = true;
            string rule = __instance.GetType().Name;
            if (classicTgtRulesLogged.Add(rule)) log.LogInfo("NATIVE_CLASSIC_ERA admitted " + __0.GetCardId() + " past " + rule);
        }
        catch (Exception error) { log.LogWarning("NATIVE_CLASSIC_ERA deck rule unchanged: " + error.Message); }
    }

    // Postfix of the same rules' CanAddToDeck: the editor adds an era expansion card to an era deck.
    private static void ClassicTgtCanAdd(DeckRule __instance, EntityDef __0, CollectionDeck __3, ref RuleInvalidReason __5, ref bool __result)
    {
        bool admitted = __result;
        ClassicTgtDeckRule(__instance, __0, __3, ref admitted);
        if (admitted == __result) return;
        __result = true;
        __5 = null;
    }

    // Postfix of the same rules' IsDeckValid: an era deck is valid when every card the rule rejected is one the era admits.
    private static readonly Dictionary<Type, System.Reflection.MethodInfo> classicTgtFilters = new Dictionary<Type, System.Reflection.MethodInfo>();
    private static void ClassicTgtDeckValid(DeckRule __instance, CollectionDeck __0, List<DeckRule.RuleType> __1, ref RuleInvalidReason __2, ref bool __result)
    {
        try
        {
            if (__result || !IsClassicTgtDeck(__0) && !IsKrakenDeck(__0)) return;
            Type type = __instance.GetType();
            if (!classicTgtFilters.TryGetValue(type, out var filter))
                classicTgtFilters[type] = filter = HarmonyLib.AccessTools.Method(type, "Filter", new[] { typeof(EntityDef), typeof(CollectionDeck), typeof(List<DeckRule.RuleType>) });
            if (filter == null) return;
            var defs = DefLoader.Get();
            foreach (var slot in __0.GetSlots())
            {
                EntityDef def = defs?.GetEntityDef(slot.CardID);
                if (def == null || !(bool)filter.Invoke(__instance, new object[] { def, __0, __1 })) return;
            }
            __result = true;
            __2 = null;
        }
        catch (Exception error) { log.LogWarning("NATIVE_CLASSIC_ERA deck validity unchanged: " + error.Message); }
    }

    // Postfix of CollectionDeck.IsEntityDefValid, which refuses every Wild card outside a Wild deck before it asks the deck
    // rules (the red tile and the short card count). For an era expansion card in an era deck it asks again against Wild,
    // so ownership, copies and the other checks still apply.
    [ThreadStatic] private static bool classicTgtRevalidating;
    private static void ClassicTgtEntityValid(CollectionDeck __instance, EntityDef __0, CollectionDeckSlot __1, bool __2, bool __3, bool __4,
        FormatType? __5, ref bool __result)
    {
        if (__result || classicTgtRevalidating || __0 == null) return;
        FormatType format = __5 ?? __instance.FormatType;
        bool kraken = format == FormatType.FT_STANDARD && IsKrakenDeck(__instance) && LocalDecks.IsLegalKrakenCard(__0.GetCardId());
        if (!kraken && (format != FormatType.FT_CLASSIC || !LocalDecks.IsClassicTgtExpansionCard(__0.GetCardId()) || !IsClassicTgtDeck(__instance))) return;
        classicTgtRevalidating = true;
        try
        {
            // A Kraken deck's Classic printing is checked as the Classic card it is; its expansion cards as Wild cards.
            __result = __instance.IsEntityDefValid(__0, __1, __2, __3, __4,
                kraken && __0.GetCardSet() == TAG_CARD_SET.VANILLA ? FormatType.FT_CLASSIC : FormatType.FT_WILD);
            if (__result && classicTgtRulesLogged.Add("entity")) log.LogInfo("NATIVE_CLASSIC_ERA valid " + __0.GetCardId() + " in era deck " + __instance.ID);
        }
        catch (Exception error) { log.LogWarning("NATIVE_CLASSIC_ERA card validity unchanged: " + error.Message); }
        finally { classicTgtRevalidating = false; }
    }

    // Postfix of RankMgr.IsCardLockedInCurrentLeague: the client's league lock (the "Banned" ribbon, and a tile that
    // cannot be added) knows only today's formats, so an era expansion card is never locked while an era deck is edited.
    private static void ClassicTgtLeagueLock(EntityDef __0, ref bool __result)
    {
        try
        {
            if (!__result || !active || __0 == null) return;
            bool kraken = EditingKraken && LocalDecks.IsLegalKrakenCard(__0.GetCardId());
            if (!kraken && (!LocalDecks.IsClassicTgtExpansionCard(__0.GetCardId()) || !EditingClassicTgt)) return;
            __result = false;
            if (classicTgtRulesLogged.Add("league")) log.LogInfo("NATIVE_CLASSIC_ERA unlocked " + __0.GetCardId() + " past the league lock");
        }
        catch (Exception error) { log.LogWarning("NATIVE_CLASSIC_ERA league lock unchanged: " + error.Message); }
    }

    internal static string ClassicEraHeader => LocalUiText.Get("classic-era.header", "Classic era");
    internal static string ClassicEraBody => LocalUiText.Get("classic-era.body",
        "Launch: the Classic set as it was in 2014.\nThrough The League of Explorers: Classic with Naxxramas, Goblins vs Gnomes, Blackrock Mountain, The Grand Tournament and The League of Explorers, every card as it played in November 2015.\nThe deck keeps its era. Each era has its own ladder.");
    internal static string ClassicEraLaunch => LocalUiText.Get("classic-era.launch", "LAUNCH");
    internal static string ClassicEraTgt => LocalUiText.Get("classic-era.tgt", "THROUGH LOE");

    // Asks once per new Classic deck. Confirm is the era through The League of Explorers; Cancel (and Escape) is Launch.
    private static void AskClassicEra(Action<bool> choose)
    {
        var dialogs = DialogManager.Get();
        if (dialogs == null) { choose(false); return; }
        dialogs.ShowPopup(new AlertPopup.PopupInfo {
            m_headerText = ClassicEraHeader, m_text = ClassicEraBody, m_showAlertIcon = false,
            m_responseDisplay = AlertPopup.ResponseDisplay.CONFIRM_CANCEL,
            m_confirmText = ClassicEraTgt, m_cancelText = ClassicEraLaunch, m_keyboardEscIsCancel = true,
            m_responseCallback = (response, _) => {
                try { choose(response == AlertPopup.Response.CONFIRM); }
                catch (Exception error) { log.LogError("NATIVE_DECK Classic era create failed: " + error); }
            }
        });
    }
    // 2015 display. While an era deck is edited or an era match is played, the cards whose cost, stats, tribe or text
    // changed after November 2015 show their era version: the engine's era variant gives the numbers, tribes and English,
    // and the rewritten effects have their own Brazilian Portuguese text here (written for SoloStone).
    private static readonly Dictionary<string, string> ClassicTgtPortuguese = new Dictionary<string, string>(StringComparer.Ordinal) {
        ["AT_019"] = "<b>Último Suspiro:</b> Evoque um Corcel Medonho.",
        ["AT_046"] = "<b>Grito de Guerra:</b> Evoque QUALQUER Totem aleatório.",
        ["AT_051"] = "Cause $4-$5 de dano a todos os lacaios. <b>Sobrecarga:</b> (5)",
        ["GVG_072"] = "Sempre que um personagem for curado, cause 1 de dano a um inimigo aleatório.",
        ["LOE_006"] = "<b>Grito de Guerra:</b> <b>Descubra</b> uma carta com <b>Último Suspiro</b>.",
        ["LOE_073"] = "<b>Grito de Guerra:</b> Se você controlar uma Fera, ganhe <b>Provocar</b>.",
        ["VAN_EX1_084"] = "Seus lacaios com <b>Investida</b> têm +1 de Ataque.",
    };

    // Standard's Year of the Kraken: the April 2017 text of its rewritten cards, in Brazilian Portuguese (written for SoloStone).
    private static readonly Dictionary<string, string> KrakenPortuguese = new Dictionary<string, string>(StringComparer.Ordinal) {
        ["VAN_CS2_233"] = "Destrua sua arma e cause o dano dela a todos os lacaios inimigos.",
        ["VAN_EX1_089"] = "<b>Grito de Guerra:</b> Dê um Cristal de Mana ao seu oponente.",
        ["VAN_EX1_571"] = "Evoque três Treants 2/2.",
        ["VAN_NEW1_008"] = "<b>Escolha Um -</b> Compre um card; ou restaure #5 de Vida.",
        ["VAN_NEW1_008a"] = "Compre um card.",
        ["VAN_NEW1_014"] = "<b>Grito de Guerra:</b> Conceda <b>Furtividade</b> a um lacaio aliado até o seu próximo turno.",
        ["OG_044"] = "Seus cards de <b>Escolha Um</b> têm os dois efeitos combinados.",
        ["OG_044a"] = "<b>Investida</b>\n<b>Provocar</b>",
        ["OG_116"] = "Cause $9 de dano dividido aleatoriamente entre TODOS os personagens.",
        ["OG_313"] = "Depois que você evocar um lacaio, conceda +1/+1 a ele.",
        ["KAR_076"] = "Cause $5 de dano. Evoque um lacaio aleatório de Custo 5.",
        ["CFM_020"] = "<b>Grito de Guerra:</b> Se o seu deck não tiver cards repetidos, seu Poder Heroico custa (0) nesta partida.",
        ["CFM_020e"] = "Seu <b>Poder Heroico</b> custa (0).",
        ["CFM_637"] = "<b>Investida</b>\nDepois que você jogar um Pirata, evoque este lacaio do seu deck.",
        ["CFM_690"] = "Cause $2 de dano. <b>Combo:</b> Evoque um <b>Golem de Jade</b>.",
    };

#if ENGINE_SOURCE
    // Card id -> its era version, for the cards each era changes; built once per era.
    private static Dictionary<string, SabberStoneCore.Model.Card> EraVariants(SabberStoneCore.Config.ClassicEra eraOf)
    {
        var variants = new Dictionary<string, SabberStoneCore.Model.Card>(StringComparer.Ordinal);
        foreach (var card in SabberStoneCore.Model.Cards.All.Concat(LocalDecks.ClassicLedger.Value.Values))
        {
            if (card == null || variants.ContainsKey(card.Id)) continue;
            var era = SabberStoneCore.Model.Cards.ForClassicEra(card, eraOf);
            if (era != null && !ReferenceEquals(era, card)) variants.Add(card.Id, era);
        }
        return variants;
    }
    private static readonly Lazy<Dictionary<string, SabberStoneCore.Model.Card>> classicTgtVariants =
        new Lazy<Dictionary<string, SabberStoneCore.Model.Card>>(() => EraVariants(SabberStoneCore.Config.ClassicEra.GrandTournament));
    private static readonly Lazy<Dictionary<string, SabberStoneCore.Model.Card>> krakenVariants =
        new Lazy<Dictionary<string, SabberStoneCore.Model.Card>>(() => EraVariants(SabberStoneCore.Config.ClassicEra.Kraken));
    private static Dictionary<string, SabberStoneCore.Model.Card> DisplayVariants =>
        KrakenDisplayContext ? krakenVariants.Value : ClassicTgtDisplayContext ? classicTgtVariants.Value : null;
    private static readonly Lazy<HashSet<int>> classicTgtTags = new Lazy<HashSet<int>>(() => new HashSet<int>(new[] {
            (int)SabberStoneCore.Enums.GameTag.COST, (int)SabberStoneCore.Enums.GameTag.ATK, (int)SabberStoneCore.Enums.GameTag.HEALTH,
            (int)SabberStoneCore.Enums.GameTag.DURABILITY, (int)SabberStoneCore.Enums.GameTag.CARDRACE }
        .Concat(SabberStoneCore.Model.Card.AdditionalRaceTags.Keys.Select(tag => (int)tag))));
#endif

    private static int classicTgtContextFrame = -1;
    private static bool classicTgtContext;
    // Asked per tag read, so settled once a frame.
    internal static bool ClassicTgtDisplayContext
    {
        get
        {
            if (!active) return false;
            int frame = UnityEngine.Time.frameCount;
            if (frame != classicTgtContextFrame)
            {
                classicTgtContextFrame = frame;
                try { classicTgtContext = LocalDecks.ClassicTgtEnabled && (ClientBridge.OwnsClassicTgtMatch || EditingClassicTgt); }
                catch (Exception) { classicTgtContext = false; }
            }
            return classicTgtContext;
        }
    }
    private static int krakenContextFrame = -1;
    private static bool krakenContext;
    // A Kraken deck is edited, the collection shows Standard, a Kraken pack is opened, or a Standard match or Kraken Arena is played.
    internal static bool KrakenDisplayContext
    {
        get
        {
            if (!KrakenActive) return false;
            int frame = UnityEngine.Time.frameCount;
            if (frame != krakenContextFrame)
            {
                krakenContextFrame = frame;
                try { krakenContext = ClientBridge.OwnsKrakenMatch || EditingKraken
                        || SceneMgr.Get()?.GetMode() == SceneMgr.Mode.PACKOPENING && Profile.RevealsKrakenPack
                        || SceneMgr.Get()?.GetMode() == SceneMgr.Mode.DRAFT && Profile.HasKrakenArenaRun
                            && (ArenaServiceRegistry.Current as ArenaService)?.Mode == ArenaMode.Regular
                        || SceneMgr.Get()?.GetMode() == SceneMgr.Mode.COLLECTIONMANAGER && Options.GetFormatType() == FormatType.FT_STANDARD; }
                catch (Exception) { krakenContext = false; }
            }
            return krakenContext;
        }
    }

    private static int liveMatchContextFrame = -1;
    private static bool liveMatchContext;
    private static bool LiveMatchContext
    {
        get
        {
            if (!active) return false;
            int frame = UnityEngine.Time.frameCount;
            if (frame != liveMatchContextFrame)
            {
                liveMatchContextFrame = frame;
                try { liveMatchContext = ClientBridge.OwnsLiveMatch; }
                catch (Exception) { liveMatchContext = false; }
            }
            return liveMatchContext;
        }
    }

    // A printed tag of a card definition: its era value when the era changed the card, or else, in an era context or a live
    // match, the engine's printed cost, attack and health. The client colours a number by comparing the match's value with
    // its own definition, and a later client than the engine's card data prints other numbers (Kabal Courier costs 2 in
    // 37.2, 3 in the engine), so unmodified cards showed red or green numbers.
    internal static bool TryClassicTgtTag(EntityBase entity, int tag, out int value)
    {
        value = 0;
#if ENGINE_SOURCE
        if (!(entity is EntityDef definition) || !classicTgtTags.Value.Contains(tag)) return false;
        var variants = DisplayVariants;
        if (variants == null && !LiveMatchContext) return false;
        string id = definition.GetCardId();
        if (id == null) return false;
        if (variants == null || !variants.TryGetValue(id, out var era))
            return NativeUIProjection.TryGetEnginePrintedNumber(id, tag, out value);
        var engineTag = (SabberStoneCore.Enums.GameTag)tag;
        if (engineTag == SabberStoneCore.Enums.GameTag.HEALTH && era.Type == SabberStoneCore.Enums.CardType.WEAPON)
            engineTag = SabberStoneCore.Enums.GameTag.DURABILITY;
        value = era[engineTag];
        return true;
#else
        return false;
#endif
    }

    // The raw text of a card in the era context when the era changed it: our Brazilian Portuguese text, the era's English
    // in English, and also in the other languages for the rewritten effects (their current translation describes another card).
    internal static bool TryClassicTgtText(string cardId, Func<string, string> defaultVariant, out string text)
    {
        text = null;
#if ENGINE_SOURCE
        var variants = cardId == null || defaultVariant == null ? null : DisplayVariants;
        if (variants == null || !variants.TryGetValue(cardId, out var era)) return false;
        var portugueseLines = ReferenceEquals(variants, krakenVariants.Value) ? KrakenPortuguese : ClassicTgtPortuguese;
        var current = SabberStoneCore.Model.Cards.FromId(cardId);
        if (current == null || string.Equals(current.Text, era.Text, StringComparison.Ordinal)) return false;
        string locale = LocalNativeText.ClientLocale();
        string raw;
        if (locale == null) raw = era.Text;
        else if (!portugueseLines.TryGetValue(cardId, out string portuguese)) return false;
        else raw = locale == "ptBR" ? portuguese : era.Text;
        text = LocalNativeText.NormalizeRawText(defaultVariant(raw ?? ""));
        return true;
#else
        return false;
#endif
    }
}
