# Classic through The League of Explorers: how the era admits its cards

For anyone who changes which cards the Classic era through The League of Explorers plays, or who adds a format whose card
pool the client does not know. The client knows only today's formats. Before it will show, add, count or play a card in
a format, it checks the card at several separate gates. Each gate below cost one round of live testing to find. If a
card pool changes and one gate is missed, the card misbehaves in a way that is easy to mistake for another bug.

How to test the era: [TESTING.md](TESTING.md#classic-through-the-league-of-explorers).

Standard's Year of the Kraken uses the same machinery and most of the same gates: [KRAKEN-STANDARD.md](KRAKEN-STANDARD.md).

The era first ended with The Grand Tournament (cards as of 24 August 2015). The League of Explorers joined it on
2026-12-23, and every card now plays as it did on 12 November 2015: the only change in between is Warsong Commander's
nerf (3.2.0.10604, 20 October 2015), so the Grim Patron one-turn kill is gone. The code keeps the TGT names
(`TgtEraCatalog`, `ClassicEra.GrandTournament`, `classic-tgt` modes and decks); the pool policy is `classic-tgt-v2`.

## One list decides

The era's card pool has one source, and every gate asks it. Do not write card ids or card sets into a gate.

| Layer | Where | What it decides |
| --- | --- | --- |
| Engine | `TgtEraCatalog` ([TgtEra.cs](../engine/SabberStoneCore/src/Loader/TgtEra.cs)) | The expansion sets (`ExpansionSets`) and which of their collectible cards the era plays |
| Engine | `TgtEraRules` ([TgtEraRules.cs](../engine/SabberStoneCore/src/CardSets/TgtEraRules.cs)) | Cards left out (`Excluded`, each with its reason), November 2015 stats, text, tribes and scripted effects |
| Engine | `Cards.IsFormatLegal(card, FT_CLASSIC, ClassicEra.GrandTournament)` | Era legality, built from the two above |
| Plugin | `LocalDecks.ClassicTgtExpansionCards`, `LocalDecks.IsClassicTgtExpansionCard(id)` ([LocalDecks.cs](../plugin/LocalDecks.cs)) | The era's non-Classic cards, from engine legality |
| Plugin | `NativeUIProbe.IsClassicTgtDeck(deck)`, `NativeUIProbe.EditingClassicTgt` ([NativeClassicEra.cs](../plugin/NativeClassicEra.cs)) | Whether a client deck, or the deck being edited, is an era deck |
| Plugin | `NativeUIProbe.ClassicTgtSets` | The client card sets the collection filter shows: VANILLA, FP1 (Naxxramas), PE1 (GvG), BRM, TGT, LOE |

To change the era's cards, change the engine. The plugin follows. The only plugin edit is `ClassicTgtSets`, and only when a
whole set comes in or goes out.

## The client's gates

A Classic deck stays `FT_CLASSIC` for the client, so every gate believes an era card is a Wild card that has no place in
it. Each patch admits a card only when `IsClassicTgtExpansionCard(id)` holds **and** the deck is an era deck. Launch
Classic decks and every other format are left alone. Unless noted, the patches are in
[NativeClassicEra.cs](../plugin/NativeClassicEra.cs) and are installed in `InitializeWildFormat`
([NativeFormatWild.cs](../plugin/NativeFormatWild.cs)).

| # | Client gate | Symptom when it is missed | Patch | Log line |
| --- | --- | --- | --- | --- |
| 1 | `CollectionPageManager.UpdateFiltersForDeck`: the collection's card-set filter for the edited deck | Era cards do not appear in the editor | `FilterClassicDeck` ([NativeClassicFormatUi.cs](../plugin/NativeClassicFormatUi.cs)) | `NATIVE_CLASSIC_ERA deck=… era=tgt filter=…` |
| 2 | `CollectionManagerDisplay.ShowSetFilterCards`: the set tray's Classic item puts back `[VANILLA]` after gate 1 | Era cards are still missing, though gate 1 logged `era=tgt` | `ClassicTgtSetFilter` ([NativeClassicFormatUi.cs](../plugin/NativeClassicFormatUi.cs)) | none |
| 3 | `Filter` of `DeckRule_IsInFormat`, `DeckRule_IsInAnySubset`, `DeckRule_IsInCardset` | Era cards are still missing after gates 1 and 2 | `ClassicTgtDeckRule` | `admitted <id> past <rule>` |
| 4 | `RankMgr.IsCardLockedInCurrentLeague`: the league lock | Cards show a red **Banned** ("Banido") ribbon and cannot be added | `ClassicTgtLeagueLock` | `unlocked <id> past the league lock` |
| 5 | `CanAddToDeck` of the same three rules | The editor refuses to add the card, with a "not in card set" reason | `ClassicTgtCanAdd` | (gate 3's line) |
| 6 | `IsDeckValid` of the same three rules | The finished deck is invalid in the deck picker | `ClassicTgtDeckValid` | none |
| 7 | `CollectionDeck.IsEntityDefValid`: refuses **every** Wild card in a deck that is not Wild, before it asks any rule | Deck list tiles are red, "Replace cards" ("Substitua cards") shows, the deck counts short (9/30 with 11 cards) | `ClassicTgtEntityValid`: checks the card again against `FT_WILD`, so ownership and copy limits still apply | `valid <id> in era deck <id>` |
| 8 | `GameUtils.IsCardValidForFormat(FT_CLASSIC, card)` | Card treated as out of format in format-aware views | `ClassicTgtCardValid`, called from `LocalCardValidForFormat` | none |
| 9 | `GameUtils.IsCardGameplayEventActive` | Card treated as not playable | `CorePlayable` ([NativeUIProbe.cs](../plugin/NativeUIProbe.cs)) | none |

Gates 3, 5 and 6 are three checks on the same rule objects: filtering, adding and deck validation. Whenever one of them is
patched, patch all three. Gate 7 runs before any rule, so passing the rules does not get a card past it.

Log lines start with `NATIVE_CLASSIC_ERA` in `BepInEx/LogOutput.log` under the installed client. Each
`admitted`/`unlocked`/`valid` line is written once per session, so its absence means that gate never let a card through.

## Cards reprinted in Core

Thirteen era cards are reprinted in today's Core set (Muster for Battle is `GVG_061`, and its reprint is `CORE_GVG_061`).
The era plays only the original printing. A player who owns only the Core copy, for instance from a class level reward,
would otherwise find the card missing from the era collection.

`LocalProfile.AddEraPrintings` counts each owned Core copy as a copy of its era printing, up to the playset. It runs
inside `OwnedCollection`, so the collection, deck ownership and the client all see these copies. They are worked out on
every read and never stored. Crafting commits against the stored collection, so a disenchant of such a copy is refused.
The pairs come from `LocalProfile.ClassicReprints`, filtered by `IsClassicTgtExpansionCard`. Do not list card ids.

This is the one exception, approved by the owner on 2026-12-23, to the rule that the collection is only the stored ledger
plus Core grants, with no virtual ownership (2026-10-30, written for Fabled and sideboard cards). Collection checks ask
`LocalProfile.IsEraPrinting` to recognise these copies; do not copy the rule into a test.

## Discover in the era

Discover came with The League of Explorers and played by its 2015 rules (hearthstone.wiki.gg, Discover):

- class cards are four times as likely as neutral ones (the engine's shared `DiscoverTask.GetChoices` already does this);
- a Discover card can offer itself, as before the hotfix of 13 August 2020 (`DiscoverTask` skips its source exclusion
  in the era);
- Sir Finley Mrrgglton offers the nine basic Hero Powers, never Demon Claws or Ghoul Charge.

The pool is the era pool, every collectible card of the era's sets as the era plays it.

## 2015 display

While an era deck is edited or an era match is played (`ClassicTgtDisplayContext`), the collection shows the era's values:

- cost, attack, health, durability and tribe come from `TryClassicTgtTag`, called first in `PreviewTagInt`;
- text comes from `TryClassicTgtText`, called from `ClientBridge.LocalRawCardText`.

A card whose November 2015 text differs needs its own Brazilian Portuguese line in `ClassicTgtPortuguese`. Otherwise ptBR
shows today's text. The era display check in `tests/native-match/ClassicTgtProfileProof.cs` covers this.

## Gates not yet live-tested

Gate 4 is lifted only while an era deck is being edited. The client also asks the league lock in places with no edited
deck: `DeckPickerTrayDisplay` (missing and invalid cards), `CraftingManager.CanCraftCardRightNow` and
`DeckMaker.GetNumCopiesToSuggestAdding`. If an era card shows as locked in the deck picker or in crafting, widen the
`ClassicTgtLeagueLock` condition there. Do not drop the era-deck check.

## Finding a new gate

1. Read the log for the `NATIVE_CLASSIC_ERA` lines above to see which gates the card already passed.
2. Search your own client's `Assembly-CSharp.dll` (in the ignored `references/` folder) for the string or method behind
   the symptom. Examples: the ribbon's text key `GLUE_COLLECTION_LOCK_CARD_BANNED` led to gate 4. The red tile led to
   `CollectionDeck.IsValidSlot`, then to gate 7.
3. Add a postfix that changes the result only for `IsClassicTgtExpansionCard(id)` in an era deck. Keep every other check
   the gate makes, and write a log line once.
4. Add the gate to the table above.

Never commit client code or decompiled output. Only the method names and the behavior described here belong in the
repository.
