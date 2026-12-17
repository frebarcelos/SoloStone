# Custom formats

A custom format allows only the card sets you choose (issue #221). For example, older decks can stay competitive when
newer expansions are left out. You play it as **Wild Casual** against AI opponents. Standard, Wild, Classic and ranked
Wild do not change.

This first version has no in-game menu. You set formats up in a small JSON file.

## Set up a format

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

To create, edit or delete a format, change the file and restart the game. A file SoloStone cannot use leaves Wild as
usual and logs the reason (`custom formats file not used ...`) in the BepInEx log. That happens with malformed JSON, an
unknown set, a set with no supported cards, or an unknown balance.

A set counts by the card's **own** set. A Core reprint such as `CORE_CS2_029` belongs to `CORE_MODERN`, not to the set it
was first printed in. Allow `CORE_MODERN` if you want the Core cards.

Code can also manage formats: `CustomFormats.Store` has `Create`, `Update`, `Delete` and `SetActive`, followed by
`CustomFormats.SaveAndApply()` or `CustomFormats.Activate(id)`. A future menu can use these.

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

- No in-game menu: formats are edited in the JSON file, and changes need a restart.
- About 20 modern sets have no name in the engine. Use their numbers. `custom-formats.sets.txt` lists sample card ids so
  you can tell which set is which.
- Wild support is uneven. Some recent sets have only a few supported cards: `custom-formats.sets.txt` shows the count.
- Match history shows custom matches as Wild Casual. The format's name is not stored on the match record.
- Opponents come from the Wild catalog only. Standard opponent decks are not considered yet, even when a format allows
  all their sets.
- The client-side parts (collection filter, deck editor and import, start refusal message) were written against the
  client hooks but have not been checked in a live client.

## Tests

```
dotnet run -c Release --project tests/npc-world/NpcWorldTests.csproj -- --custom-formats      # the suite alone
dotnet run -c Release --project tests/npc-world/NpcWorldTests.csproj -- --custom-format-sets  # the set list
```

The suite is part of `npc-world` (`python3 tests/run.py --suite npc-world`). It covers:

- the store: create, edit, delete, the active format, malformed files, and a JSON and file round trip;
- set names and numbers;
- card and deck legality, sideboards included;
- the match-start rule;
- the restricted engine pools: random cards, class pools, Discover, the Past pool, snapshots and clones;
- the custom opponent pool and Casual matchmaking;
- full NPC-against-NPC matches under custom formats, checking that no card the format removed from the random pool is
  generated.
