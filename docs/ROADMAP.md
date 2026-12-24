# Roadmap

The work the owner has agreed to and not yet finished, with what was decided for each item. Last updated 2026-12-23.

An item leaves this page when its pull request is merged; what it changed then belongs in the docs for that area
(for example [CLASSIC-ERA.md](CLASSIC-ERA.md)). Open questions are marked **Open**.

## AI opponents

### The Coin is held until it pays (in progress, `fix/ai-coin-hold`)

On the draw the AI spent The Coin on its first turn, with one mana, in 167 of 216 era bench games, 31 of them only to
use the hero power. The evaluator priced a held card by its cost, so a 0-cost Coin was worth almost nothing held, and a
one-turn search never sees the later turn that the extra crystal would have made. The fix prices a held Coin like a card
drawn, so it is spent only when the play it enables beats that.

Done when: the same 216-game era bench shows first-turn Coin use well below the old rate with no rise in errors,
unfinished games or fallbacks, `ai` and `ai-golden` pass, and any golden decision that changes has been shown to the owner
before it is re-recorded.

### Freeze Mage can win with burn

On the era bench (2026-12-23) Freeze Mage won 1 game in 12: it spent Fireball and Frostbolt on minions (0 of 32 at the
face) and the opponent usually ended at 26 to 30 life. Its hand-written plan (`DeckPlans.ClassicPosition`, case
`Freeze`) has three faults:

- Nothing values burn held at high enemy life: the pressure term starts only at 16 life or less.
- `MageBurn` does not count Forgotten Torch (3) or Roaring Torch (6).
- The mulligan keeps Novice Engineer and Loot Hoarder, which the League of Explorers list no longer plays; it should keep
  Mad Scientist, Doomsayer, Frostbolt and Arcane Intellect.

Plan: fix the three, value held burn by the enemy life it reaches, and treat Alexstrasza as part of the finish. Measure
Freeze Mage against all 35 other era decks on both seats, before and after. A realistic target is about half its games.

### Other weak era decks

Face Warrior and Deathrattle Rogue also won 1 in 12, and Renolock 4 in 12 (Renolock plays a derived plan that never plans
Reno Jackson). Look at their pilots after Freeze Mage.

### Phase 4: varied opponents, named before the match

Vary which AI and which style the player meets, and show the opponent's name and style before the match starts.

### Phase 2: human-like mistakes

Let a lower-skill AI make the mistakes a person makes, instead of playing perfectly or randomly.

## Formats

### Standard becomes the Year of the Kraken (in progress, `feature/kraken-standard`)

The Standard button plays Standard as it was at the end of the Year of the Kraken, with Mean Streets of Gadgetzan: the
April 2016 nerfs plus Small-Time Buccaneer and Spirit Claws, without the October 2016 nerfs. The owner tested it in the
client with installer 0.8.0 (2026-12-23). The design is in [KRAKEN-STANDARD.md](KRAKEN-STANDARD.md).

Left over:

- **Packs.** The shop, pack opening, Arena and class rewards still use the modern Standard sets. Switch the Standard
  pack to the Kraken sets (decided 2026-12-23: later, not part of the first change).
- Importing a Kraken deck from a deck code.
- An AI bench of the 36 Kraken meta decks, like the era bench, to find decks the AI pilots badly.

### Classic through The League of Explorers: left over

- Cursed Blade is not in the era: the engine has no hero damage multiplier. Add one, then add the card.
- Live checks not yet done by hand: the era League of Explorers cards in the collection, the Sylvanas steal animation
  (fix `fcbb42f8`), and admission rule R7 with a real mouse drag.

### Wild: problems found while adding the League of Explorers

- Museum Curator lacks the discount it gained in 2023 (the engine has the old power).
- Dark Peddler and Cursed Blade do nothing in Wild (Dark Peddler is implemented only as the era variant).

## Legend: #1 reachable, then ascend to a harder ladder

**Asked 2026-12-23.** Reaching Legend 1 is impossible in practice today, and the owner wants a reset after it.

How it works today: the Legend number is 1 plus the NPCs of the Legend field rated above the player's hidden rating
(`NpcLegendField.LegendNumber`). Legend NPCs are rated 1600 to 1900, plus a drift of up to 60. The player's own rating
moves by Elo, and the matchmaker pairs them with NPCs near that rating. Example from a real era profile at Legend:
hidden rating 1538, every recent opponent between 1420 and 1500, so the whole Legend field ranks above. At a rating far
above its opponents a win gains 2 or 3 points while a loss costs about 30, so #1, above about 1900, is out of reach.

- **#1 reachable.** At Legend, pair the player with Legend NPCs around their Legend number, above and below, so a win
  against a better-placed NPC moves them up. Tune it so that a player winning a bit over half of their games reaches #1
  in about 50 net wins (below).
- **Ascension after #1 (decided 2026-12-23).** Reaching Legend 1 on a ladder unlocks **Ascend**, the player's choice:
  they may stay at Legend as long as they like. Ascending sends that ladder back to Bronze 10 at the next ascension
  level, where its NPCs play stronger. The level is kept per ladder, is shown as a badge beside the rank (the only
  reward), and a monthly season reset never lowers it.
- **A finer AI difficulty scale.** Today the NPC's strength comes from four difficulty settings (Easy, Medium, Hard and
  a locked Extreme, `NpcDifficultyIds`) and seven skill tiers picked by rating (novice up to elite,
  `data/npc/skills-v1.json`). The owner asked for more, finer levels instead of a fixed few, so that each ascension is a
  real but modest step up: scale search budget, mistake rate and noise, and deck quality (how early top-tier meta decks
  appear) as continuous values, and let each ascension level raise them a step. **Open:** the number of steps and
  where the top lies.
- **The climb to #1:** about 50 net wins from first Legend at the Normie pace (decided 2026-12-23).

## Ranked seasons (decided 2026-12-23)

Today there is no season: each ladder is one climb that never resets, and rank rewards are paid once per profile.

- **Season = calendar month** on the player's computer. On the first launch in a new month, each ladder the player has
  played resets. A clock moved back never undoes a season; nothing checks the clock (saves are the player's own).
- **2015-style reset.** In 2015 every player went back to rank 25 and got one star per rank above 25 reached in the
  previous season, so a Legend player started at rank 16, about 26% of the climb. On SoloStone's 150-star ladder the new
  position is the previous season's best star index times 25/95, rounded down: Legend starts at Silver 7, Diamond 5 at
  Silver 9, Gold 10 at Bronze 5. The season-start star multiplier from the hidden rating stays. A month with no games
  resets again from where the player stands, as in 2015.
- **Season chest**, per ladder played that month, by the best rank of the month: gold and packs of that format.
  Proposed: Bronze 50 gold; Silver 75 and 1 pack; Gold 100 and 1; Platinum 150 and 2; Diamond 200 and 2; Legend 300
  and 3. **Open:** the owner confirms these amounts.
- **Card back of the month.** Each season has a card back from a rotation of old ranked-season backs that the shop does
  not sell (for example Maraad, Lunar, Cupcake, Darkspear, Highmaul). Reaching Legend on any ladder that month grants it.
- **A card back per ladder on its first Legend.** Standard keeps its Legend back. Proposed: Classic Darnassus, Wild
  Zul'Drak, Classic through the League of Explorers Shaman Thrall (the December 2015 season back). These leave the
  monthly rotation. Players already at Legend on those ladders get theirs on the next launch. **Open:** the owner
  confirms the three backs.
- **Rank milestones** (Silver 10 up to Legend) stay paid once per profile.
- **Save:** schema V24. The current month counts as the first season; the first reset happens in the next month. The
  ladder validator replays each reset from a season record, as it replays the calibration marker today, and every
  granted card back, gold and pack still traces to a receipt. New-season, chest and card back notices use the existing
  reward display.

Card back ids come from the Hearthstone wiki's card back list, never from client data.

## Card mastery: every Diamond and Signature version

**Decided 2026-12-23:** every card that ever had a Diamond version can be earned as Diamond through card mastery, and
likewise every card that ever had a Signature version as Signature. Example: Diamond Ragnaros the Firelord.

Today mastery offers Diamond only for 37 cards of the active meta and Signature for 265
(`data/progression/card-mastery.json`). No Classic, Wild or era card is on the lists. Mastery stays the only way to get
them: no crafting, packs or shop.

- Build the lists from the Hearthstone wiki's Diamond and Signature card lists, not from client data, and keep only
  cards whose premium art the player's client actually loads (checked at run time).
- A card earns its tiers on every format it is played in: Standard, Wild, Classic and the Classic era (whose `VAN_` and
  era cards count as the card they print).
- The Signature list also feeds pack odds and is pinned by a hash (fair-pack rule 2). Widening it for mastery must not
  change packs: keep the pack list apart, or add a new pack rule version on purpose.
- Thresholds stay as they are: 90 points for Signature and 150 for Diamond (38 wins at the Normie pace).

## Shop: everything for sale

**Asked 2026-12-23:** sell every card back, hero skin, coin, board and the rest, not a selection.

Today the shop sells a curated subset: 77 hero skins, 47 card backs and 30 coins, at three price tiers per kind
(`data/shop/cosmetics-curation-v1.json`). The client has several hundred of each. It is feasible:

- Build the list at run time from the player's own client, so no client list is committed, with product ids that stay
  stable for receipts (`cardback:<id>`, `heroskin:<card id>`).
- Keep out what is earned: the ladder card backs (Silver to Champion), the card backs of the month and per-ladder Legend
  backs above, achievement and run rewards, and anything that cannot load offline (Battlegrounds-only, encounter and
  noncollectible forms).
- Price each item by a rule per kind (for example animated or Legendary hero skins in the top tier), since hand curation
  does not scale to hundreds.
- Keep the curated items first, add browsing by class and by tier so the shop stays usable, and keep every earlier price
  valid for receipts.
- Items not yet checked in a live client stay marked `verify=true`, as today.

**Open:** whether earned items (above) are ever sold, and the price rule.

## Installing a new build over an old one

**Asked 2026-12-23.** Today a new SoloStone build cannot be installed over an existing one: setup refuses
("SoloStone is already installed"), so the player uninstalls, which deletes the offline client copy, and installs
again, which copies Hearthstone again from Battle.net. If Battle.net updated Hearthstone in between, the new copy is a
newer client than the build was made for.

The launcher already updates without touching the copy, but only from a signed GitHub release:

- Running a newer setup over an existing install offers **Update**. It applies the build with the same engine as a
  GitHub update: it swaps only SoloStone, keeps the client copy and the saves, checks the first launch and keeps
  **Roll back**. The copy changes only through **Update client copy…**.
- Builds made for the owner use the frozen client copy as the compile reference (`build.ps1 -ClientReference`), not the
  Battle.net install, so the plugin always matches the client actually played.
- Until then, Battle.net's own setting "Only update this game when I play it" keeps the original install from changing
  between reinstalls.

## Later: new hero cards built on existing cards

**Asked 2026-12-23, for the future.** Cards like Lord Jaraxxus or the Death Knight heroes replace the player's hero; the
engine already plays them. New ones can be made without new art:

- **A shell card.** Take a hero card the client already has and a player cannot otherwise get (an adventure or Tavern
  Brawl boss hero, for example). Its art, frame and hero-replacement animation come from the client at run time; nothing
  from the client is committed.
- **Our numbers.** Cost, Armor or Health and the weapon's Attack are ours, shown in the client the way the Classic era
  shows its 2015 stats.
- **Effects that already exist.** The card is assembled from engine tasks other cards use: the Battlecry of one card,
  the Hero Power of another, a passive of a third.
- **Our text,** in English and Portuguese, the way the era's 2015 texts are.
- **Only in custom formats** (#221), so Standard, Wild, Classic and the era stay true to the game.

Each card needs engine proofs and a live check with a real mouse drag (admission rule R7), because the client predicts
a dragged play. **Open:** whether the shell card's name can be replaced in the client as its text can.

A new class (a twelfth, with its own cards) is not planned: the client's class picker, collection filters and deck rules
are fixed per class. Wholly new art would have to be original and built for the client's Unity version; not planned
either.

## Later: card backs from the player's own images

**Asked 2026-12-23, for the future.** A card back in the client is not an image file: its id names a prefab in the
client's Unity asset bundles, with a material, a compressed texture and, for animated backs, particles and shaders.
SoloStone only stores the ids a player owns; the client draws them.

- The plugin runs inside the client, so it can load a PNG from a folder in the player's SoloStone data and put it on a
  plain card back's material in place of its texture. The frame, and any animation, still come from that back.
- Each image the player adds shows as a card back of their own in the collection and the deck picker, with its own
  local id that cannot collide with a client id.
- Only static images: an animated back would need Unity asset bundles built for the client's Unity version.
- Nothing of the kind ships with SoloStone unless it is original art. The repository holds no images cut from the game.
- **Open:** where the folder lives, the accepted size and aspect, and how an owned image back is saved (its own save
  field, never a client card back id, so ownership validation stays simple).

## Translation

A Portuguese (Brazil) UI string file needs every key of the English file (178 today), because the deck UI check requires
each locale to have exactly the English keys. No partial file is added.
