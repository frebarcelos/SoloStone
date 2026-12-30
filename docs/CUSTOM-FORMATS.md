# Custom formats

A custom format allows only the card sets you choose (issue #221). For example, older decks can stay competitive when
newer expansions are left out. You play it as **Wild Casual** against AI opponents. Standard, Wild, Classic and ranked
Wild do not change.

You set formats up in the game's Options, or in a small JSON file.

## The in-game menu

Open **Options**, then **SoloStone Options**, then **Custom Format: <name>**. The plank appears when Wild is installed
and the formats file could be read at startup. The menu has two pages.

**Custom Formats** lists **Off** and your formats. Tick one to make it the active format. The choice is saved and applies
from your next Wild Casual match, with no restart. The line under the list says which format applies and how many AI
opponent decks fit it, or why it cannot be played. **+ New format** opens the editor for a new format. **Manage formats**
turns the rows into edit buttons; **Done** turns them back.

The **editor** has:

- the name (tap it to type, up to 32 characters);
- one tick box per card set, with its count of supported cards, eight to a page (**Previous** and **Next**);
- **All sets** and **No sets**;
- a line with the number of sets chosen and the AI decks that would fit, so you can see before saving whether the format
  is playable;
- **Delete format**, for a format that already exists;
- **Okay** to save and **Cancel** to leave without saving. A click beside the menu does not close the editor.

Saving refuses a blank name, a format with no set, or a set with no supported cards, and says why. A refused save
changes nothing: the file, the formats and the active format stay as they were. Editing or deleting the active format
applies at once. Deleting it turns custom formats off.

The menu's rules and text are in `plugin/CustomFormatMenu.cs`, which the `npc-world` suite tests. The pages themselves are
drawn by `NativeProfileMenu` in `plugin/NativeProfileSelector.cs`, and the Options plank is
`plugin/NativeOptionsCustomFormat.cs`.

## The formats file

SoloStone reads `custom-formats.json` from the folder that holds `profiles.xml` (your `saves` folder). If the file is
missing, SoloStone writes an empty one when it starts. It also writes `custom-formats.sets.txt`, which lists the sets you
can choose. That list is regenerated at every start and is never read back.

```json
{
  "schemaVersion": 1,
  "active": "pre-2020-with-core",
  "formats": [
    {
      "id": "pre-2020-with-core",
      "name": "Wild before 2020, with Core",
      "balance": "current",
      "sets": ["EXPERT1", "HOF", "NAXX", "GVG", "BRM", "TGT", "LOE", "OG", "KARA", "GANGS", "UNGORO",
               "ICECROWN", "LOOTAPALOOZA", "GILNEAS", "BOOMSDAY", "TROLL", "DALARAN", "ULDUM", "DRAGONS", "CORE_MODERN"]
    }
  ]
}
```

| Field | Meaning |
|---|---|
| `active` | The `id` of the format that applies to Wild Casual. Use `null` for none, so Wild plays as usual. |
| `id` | 1 to 40 characters from `a`–`z`, `0`–`9` and `-`. Each id must be unique. |
| `name` | Shown in messages. 1 to 60 characters. |
| `balance` | Which version of the card rules the format uses. Only `"current"` exists (see below). |
| `sets` | The allowed card sets, by name or by number, as listed in `custom-formats.sets.txt`. A set that has no name there must be given by number. |

The menu writes this file. You can also edit it by hand and restart the game. A file SoloStone cannot use leaves Wild as
usual and logs the reason (`custom formats file not used ...`) in the BepInEx log. That happens with malformed JSON, an
unknown set, a set with no supported cards, or an unknown balance.

A set counts by the card's **own** set. A Core reprint such as `CORE_CS2_029` belongs to `CORE_MODERN`, not to the set it
was first printed in. Allow `CORE_MODERN` if you want the Core cards.

Code can also manage formats: `CustomFormats.Change(store => ...)` runs `Create`, `Update`, `Delete` or `SetActive` on
the store, then checks, saves and applies the result. If any step fails, the store goes back to what it was and the
error reaches the caller. `CustomFormats.Activate(id)` switches the active format the same way.

## What the format controls

When a format is active, every place that decides which cards Wild play may use follows it:

| Where | How |
|---|---|
| Collection and deck editor | The client's Wild format query (`NativeFormatWild`) only accepts cards from the format's sets. |
| Deck-code import | A Wild code is refused if it holds a card outside the format (`NativeDeckCodeImport.WildUsable`). |
| Match start | A Wild match must be Casual, and the deck, sideboards included, must fit the format. Otherwise the start is refused with the first card that does not fit (`CustomFormats.StartRefusal`). |
| AI opponents | Opponents come only from the Wild opponent decks whose every card fits. No deck is adapted or padded. If fewer than two classes of decks fit, the start is refused with the reason. It never falls back to an ordinary Wild or Standard opponent. |
| Random cards and Discover | The match's random-card pools are restricted to the format's sets, for both the Standard-scope pool and the admitted Wild extras. |

Saved Wild decks stay as they are. A deck that does not fit is kept and can still be edited and played in ordinary Wild.
Only starting it in the custom format is refused.

Some cards are **not** restricted, as the card text says:

- An effect that names a specific card still makes that card. For example, Oasis Ally summons Water Elemental.
- Tokens and other generated cards are not deck cards, so they never need to be in a set.
- An effect that explicitly reaches outside the format, such as "from the past", keeps its own pool.

## Opponent coverage today

The Wild opponent catalog has 51 decks. Measured by the `npc-world` suite:

| Format | Decks that fit | Result |
|---|---|---|
| Every Wild set | 51 (11 classes) | playable |
| Wild without the newest set | 50 (11 classes) | playable |
| Sets up to Descent of Dragons, plus `CORE_MODERN` | 29 (9 classes) | playable |
| Sets up to Descent of Dragons, without Core | 2 (1 class) | refused: too few opponents |
| `EXPERT1` + `GVG` | 0 | refused: no opponents |

Narrow formats need opponent decks written for them. More decks in `data/npc/wild-decks-v1.json` raise the coverage of
every format automatically.

## Design decisions

- **A layer on Wild, not a fifth client format.** The client knows only Standard, Wild, Classic and Twist. A custom
  format narrows Wild through the hooks Wild already uses. `LocalDecks.IsLegalWildCard` stays the unrestricted Wild
  rule, so saved decks, shop decks and the Wild opponent catalog are unaffected. The restricted rule is
  `LocalDecks.IsLegalInWildFormat`.
- **Casual only.** Ranked Wild, its stars and its rematches keep the full Wild rules, so a custom format never changes
  ladder progress. Custom matches are recorded as Wild Casual, and their hidden Casual rating is the Wild Casual rating.
- **The restriction travels with the match's pool manifest.** `GameConfig.AllowedCardSets` makes the engine pin
  `OfflinePoolManifest.RestrictedToSets(...)`. The manifest's policy version names its base policy and the sets
  (`custom-sets/1|<base>|<ids>`). A snapshot, rewind or clone therefore rebuilds the same pool from the header it
  already writes. No serialized field is added, so the snapshot schema fingerprint and the recorded goldens do not
  change. A match without a custom format pins exactly the manifest it pinned before.
- **Sets and balance are separate axes.** `CustomFormatDefinition.SetIds` decides which cards are legal.
  `CustomFormatDefinition.Balance` decides which rules version they play with. Only `"current"`, the engine's
  installed definitions, exists. A historical balance would need its own card definitions, selected per match like the
  pool manifest. Until then it is refused, never approximated, and the global card definitions are never changed.
- **Only supported cards.** A format's cards are the Wild-admitted collectible cards the engine implements. A set with
  no supported card cannot be chosen.

## Limitations

- Changes made to the JSON file by hand need a restart. Changes made in the menu do not.
- A deck list or collection page that is already open may still show cards under the old format until it is reopened.
- The menu has not been checked in a live client yet; see the last point.
- About 20 modern sets have no name in the engine. Use their numbers. `custom-formats.sets.txt` lists sample card ids so
  you can tell which set is which.
- Wild support is uneven. Some recent sets have only a few supported cards: `custom-formats.sets.txt` shows the count.
- Match history shows custom matches as Wild Casual. The format's name is not stored on the match record.
- Opponents come from the Wild catalog only. Standard opponent decks are not considered yet, even when a format allows
  all their sets.
- The client-side parts (the menu, collection filter, deck editor and import, start refusal message) were written
  against the client hooks but have not been compiled or checked in a live client.

## Tests

```
dotnet run -c Release --project tests/npc-world/NpcWorldTests.csproj -- --custom-formats      # the suite alone
dotnet run -c Release --project tests/npc-world/NpcWorldTests.csproj -- --custom-format-sets  # the set list
```

The suite is part of `npc-world` (`python3 tests/run.py --suite npc-world`). It covers:

- the store: create, edit, delete, the active format, malformed files, and a JSON and file round trip;
- the menu's model: list paging, the editor's set pages, tick boxes and preview, refusals, saving, the format limit,
  rollback of a refused edit, and deleting a format whose set is no longer offered;
- set names and numbers;
- card and deck legality, sideboards included;
- the match-start rule;
- the restricted engine pools: random cards, class pools, Discover, the Past pool, snapshots and clones;
- the custom opponent pool and Casual matchmaking;
- full NPC-against-NPC matches under custom formats, checking that no card the format removed from the random pool is
  generated.
