# Standard is the Year of the Kraken

For anyone who changes the cards, the decks or the client gates of Standard. SoloStone's Standard is not today's Standard:
it is Standard as it stood at the end of the Year of the Kraken, after Mean Streets of Gadgetzan (5 April 2017).

How to test it: [TESTING.md](TESTING.md#standard-the-year-of-the-kraken).

## Cards and balance

Standard plays Basic and Classic (their 2014 printings, the `VAN_` cards), Blackrock Mountain, The Grand Tournament,
The League of Explorers, Whispers of the Old Gods, One Night in Karazhan and Mean Streets of Gadgetzan. Naxxramas and
Goblins vs Gnomes are not in it; cards a player owns from them stay owned and play in Wild and in Classic through The
League of Explorers.

Every card plays as it did on 5 April 2017, with one choice by the owner (2026-12-31): the year's nerfs of older cards are
left out, those of April 2016 (5.0.0.12574, from Force of Nature and Knife Juggler to Blade Flurry and Molten Giant) and those
of October 2016 (Call of the Wild, Execute, Rockbiter Weapon, Abusive Sergeant, Charge, Tuskarr Totemic, Yogg-Saron and the
Murloc wording). So Classic, Basic, Blackrock Mountain, The Grand Tournament and The League of Explorers play as in Classic
through The League of Explorers, and the year's own cards take:

- the 7.1 nerfs of 28 February 2017: Small-Time Buccaneer and Spirit Claws;
- nothing later: a Whispers, Karazhan or Gadgetzan card that changed after 5 April 2017 plays its version of that day.

Cursed Blade (`LOE_118`) is left out, as in the Classic era. The engine plays it since the merge of the original project's
December 2026 work; adding it here needs a new wave in the pack pools.

The original project keeps moving older cards to today's numbers. After taking its work, compare what every historic card
prints: `dotnet run -c Release --project tests/classic-cards -- --era-snapshot <file>` before and after. A value that moved
gets its old number in `KrakenEraRules` or `TgtEraRules`.

## One list decides

| Layer | Where | What it decides |
| --- | --- | --- |
| Engine | `KrakenEraCatalog` ([KrakenEra.cs](../engine/SabberStoneCore/src/Loader/KrakenEra.cs)) | The expansion sets and which of their collectible cards Standard plays (policy `kraken-v1`) |
| Engine | `KrakenEraRules` ([KrakenEraRules.cs](../engine/SabberStoneCore/src/CardSets/KrakenEraRules.cs)) | April 2017 stats, text, tribes and scripted effects |
| Engine | `HistoricEras` | Era questions for every historic era (variants, legality, pools, Discover) |
| Plugin | `LocalDecks.KrakenExpansionCards`, `IsLegalKrakenCard`, `IsKrakenExpansionCard` ([LocalDecks.cs](../plugin/LocalDecks.cs)) | Standard's cards, from engine legality |
| Plugin | `LocalDecks.EraExpansionCards`, `IsEraExpansionCard` | Every historic era's expansion cards: what the collection holds, shows and crafts |
| Plugin | `NativeUIProbe.KrakenSets`, `IsKrakenDeck`, `KrakenContext` ([NativeClassicEra.cs](../plugin/NativeClassicEra.cs)) | The client sets Standard shows, and where the client's Standard means the Year of the Kraken |

## Decks and matches

- A Standard deck is saved with the format `Kraken` (`LocalProfile.KrakenFormat`, `LocalDeck.IsKraken`). The client
  shows it as Standard. Its match runs in the engine as `FT_CLASSIC` with `ClassicEra.Kraken`, so its Basic and
  Classic cards are the `VAN_` printings and its heroes are the nine original classes.
- A deck of today's Standard (`StandardFormat`, from a save before V24 or a shop recipe of today's cards) stays in the save. The client
  shows it as Wild (`NativeUIProbe.ClientFormat`), and it plays Wild.
- Standard ranked and Casual are the old Standard ladder, Casual rating and milestones. Only a Kraken deck plays them.
- The nine Standard starters (`LocalDecks.KrakenStarters`, ids `kraken-*`) are the Classic starters' Basic cards.
- Opponents come from `data/npc/kraken-decks-v1.json` (ids `npc-kraken-*`): four lists per class, a budget list for
  Bronze to Gold, a ladder list for Silver to Diamond, a Gadgetzan meta list for Platinum to Legend, and a Casual list.
- Save V24 brings the `Kraken` format. A V23 save upgrades with a `.v23.bak` backup and keeps every deck.
- A Core reprint the player owns also owns its Kraken printing, as in the Classic era ([CLASSIC-ERA.md](CLASSIC-ERA.md#cards-reprinted-in-core)).

## Deck codes

A pasted code makes a Standard deck when every card in it has a printing Standard plays (`NativeDeckCodeImport.IsKrakenCode`):

- The code may name any printing. Fireball is `CS2_029` in a 2017 code and `CORE_CS2_029` today; both import as
  `VAN_CS2_029` (`LocalDecks.KrakenPrinting`).
- One card from outside the year makes it a Wild deck, as before.
- The client marks 2017 codes as Wild. On the collection's Wild tab such a code stays Wild; on the Standard tab it becomes Standard.
- A code holding Classic printings (a deck shared from this version) is always Standard, and the cards that do not fit are left out.

## Shop decks

Eighteen Standard decks are sold, two per class: the lists the Standard opponents play in `kraken-decks-v1.json`, with a
short guide each. `LocalShop.ShownInStandard` and `ShownInWild` decide the tab. The 72 decks of today's Standard moved to
the Wild tab, where they play.

## Class rewards

Class levels 11 to 60 of the nine classes pay Golden cards of their Standard: Legendary cards at the round levels, the
others from Common to Epic (`LocalClassRewards.ActiveRewards`). A level already claimed keeps its card. Death Knight and
Demon Hunter keep today's rewards.

## Packs

`data/packs/kraken-eligibility-v1.json` lists the pack cards: every collectible card of the six expansions the engine admits.

| Pack | Cards | Client booster |
| --- | --- | --- |
| Standard | All six expansions. The adventures (Blackrock Mountain, League of Explorers, Karazhan) come only from here | 713 |
| The Grand Tournament | Its set | 10 |
| Whispers of the Old Gods | Its set | 11 |
| Mean Streets of Gadgetzan | Its set | 19 |

- The Classic pack holds the Classic cards Standard also plays.
- Odds and guarantees are the same as every other pack (`FairPackRules`).
- Standard packs a player already had open as the Year of the Kraken and keep their guarantee counters. A receipt says which pool
  it drew from (`PoolVersion`: 0 today's Standard, 1 the Year of the Kraken). A card admitted later goes into a new wave.
- Today's expansions are still sold, on the shop's Wild tab, where their cards play.
- Milestones, achievements, the welcome gift and Arena pay Standard packs or one of the three set packs.
- Without the installed Classic printings there is no Kraken Standard, so Standard packs hold today's Standard and the three
  set packs are not sold.
- Save V26 brings these packs. A V25 save upgrades with a `.v25.bak` backup.
- A win sometimes adds a random card, card back or hero skin the player does not own (15% of wins of four turns or more). After
  a Standard or Classic win the card comes from the Year of the Kraken pack; after a Wild win, from today's cards.

## Arena

The Regular Arena drafts the Year of the Kraken. The home menu and the entry screen call it **Kraken Arena**. Underground
keeps today's cards, and Classic Arena keeps the 2014 ones.

- Entry, limits and rewards stay those of the Regular Arena: 150 gold, five wins or two losses, its rating and its
  achievements. Packs come from the year's sets.
- Three of the nine original classes, then 30 single picks of three cards of one rarity: 79% Common, 15% Rare, 5% Epic and
  1% Legendary. Picks 1, 10, 20 and 30 are Rare or better. Class cards weigh double.
- The pool is every Standard card except C'Thun with his followers, which the 2016 Arena left out, and cards that ask what
  the deck holds, such as Reno Jackson. The table is `kraken` in `data/arena/arena-rules-v1.json`.
- 200 opponents (`data/npc/arena-kraken-decks-v1.json`) drafted under the same rules by a bot of five skill levels. More wins
  meet better drafts. The bot reads `strongPicks` and `weakPicks` in the table, its opinion of cards whose numbers mislead;
  the player's offers never read them.
- A run stores `RulesVersion` 2017. A run begun before this Arena keeps today's cards, draft and opponents to its end; the
  next one is a Kraken run. Save V28 brings this. A V27 save upgrades with a `.v27.bak` backup.
- Without the installed Classic printings a new Regular run drafts today's Standard, as before.

## Save numbers

Up to V28 this version and the original project numbered their saves apart, with the same numbers for different contents.
From V101 on this version has numbers of its own. It opens V13 to V28 as its own saves and refuses 29 to 100, which belong to
the original project. A V28 save upgrades with a `.v28.bak` backup; versions 0.8.12 and older cannot open a V101 save.

## The client's gates

The client knows only today's Standard. Two kinds of patch make its Standard the Year of the Kraken:

1. The client's format answers (`GameUtils.IsSetRotated`, `IsCardRotated`, `IsWildCard`, `IsStandardCard`) give the
   Kraken answer inside `KrakenContext`: the collection, the deck picker and a match. In the hub, the shop and pack
   opening they keep today's answers, because today's expansions are still sold and opened there. `IsCardValidForFormat(FT_STANDARD)`
   always answers with Kraken legality.
2. The patches of the Classic era (gates 1 and 3 to 7 in [CLASSIC-ERA.md](CLASSIC-ERA.md#the-clients-gates)) also
   admit a Kraken card into a deck the client shows as Standard. A Classic printing in a Standard deck is checked
   again as a Classic card, an expansion card as a Wild card.

The collection filter for a Standard deck logs `NATIVE_CLASSIC_ERA deck=… era=kraken filter=…`.

While a Standard deck is edited, the collection shows Standard, a Kraken pack is opened, or a Standard match or Kraken Arena is played, cards show their April
2017 cost, stats, tribe and text (`KrakenDisplayContext`). The rewritten cards have their own Brazilian Portuguese text
in `KrakenPortuguese`.

## Not yet

- The client gates have not been tested live. Test the collection filter, a Standard deck with Classic printings and
  Old Gods cards, the league lock, the deck tray and a mouse-dragged play before a release.
- The Kraken Arena has not been seen in the running game.
- Deck codes, the shop decks and the class rewards have not been seen in the running game.
- The cards that class levels 1 to 10 unlock are still today's Core set; a Core reprint also owns its Kraken printing.
- The client gates are not yet checked by `native-bindings` beyond the methods they patch.
