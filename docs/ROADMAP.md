# Roadmap

The work the owner has agreed to and not yet finished, with what was decided for each item. Last updated 2026-12-30.

An item leaves this page when its pull request is merged; what it changed then belongs in the docs for that area
(for example [CLASSIC-ERA.md](CLASSIC-ERA.md)). Open questions are marked **Open**.

## AI opponents

### Combo decks lose before the combo

Freeze Mage (Kraken and Classic era) wins 51 of 142 bench games and Malygos Druid 10 of 72 (2026-12-30). Freeze Mage has a
better mulligan, counts the Torches as burn and sets up Doomsayer behind Frost Nova, but four rounds of new weights did not
change its results: both decks usually die before the combo is ready. The likely cause is that the search plans one turn ahead.
Planning over several turns is a project of its own. Both Kraken decks play only in Casual.

### Other weak era decks

Face Warrior and Deathrattle Rogue also won 1 in 12, and Renolock 4 in 12 (Renolock plays a derived plan that never plans
Reno Jackson). Look at their pilots after Freeze Mage.

### Phase 4: varied opponents, named before the match

Vary which AI and which style the player meets, and show the opponent's name and style before the match starts.

### Phase 2: human-like mistakes

Let a lower-skill AI make the mistakes a person makes, instead of playing perfectly or randomly.

## Formats

### Standard becomes the Year of the Kraken (in live testing)

The Standard button plays Standard as it was at the end of the Year of the Kraken, with Mean Streets of Gadgetzan: the
April 2016 nerfs plus Small-Time Buccaneer and Spirit Claws, without the October 2016 nerfs. The owner tested it in the
client with installer 0.8.0 (2026-12-23). The design is in [KRAKEN-STANDARD.md](KRAKEN-STANDARD.md).

Left over:

- **Packs.** The shop, pack opening, Arena and class rewards still use the modern Standard sets. Switch the Standard
  pack to the Kraken sets (decided 2026-12-23: later, not part of the first change).
- Importing a Kraken deck from a deck code.

### Classic through The League of Explorers: left over

- Cursed Blade is not in the era: the engine has no hero damage multiplier. Add one, then add the card.
- Live checks not yet done by hand: the era League of Explorers cards in the collection, the Sylvanas steal animation
  (fix `fcbb42f8`), and admission rule R7 with a real mouse drag.

### Wild: problems found while adding the League of Explorers

- Museum Curator lacks the discount it gained in 2023 (the engine has the old power).
- Dark Peddler and Cursed Blade do nothing in Wild (Dark Peddler is implemented only as the era variant).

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
- **Save:** a new schema version. The current month counts as the first season; the first reset happens in the next month. The
  ladder validator replays each reset from a season record, as it replays the calibration marker today, and every
  granted card back, gold and pack still traces to a receipt. New-season, chest and card back notices use the existing
  reward display.

Card back ids come from the Hearthstone wiki's card back list, never from client data.

## Bringing in the original project's changes

The original project has moved on (165 commits on 2026-12-30). Bringing them in needs a save migration first: this version's
save schemas V23 to V25 (the Classic era, the Kraken Standard and Ascension) mean something else there, and the original is at V35. Our formats
must move above its version, with a migration that recognises the V25 saves of this version, tested on copies of real saves.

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
