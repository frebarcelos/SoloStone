# Card mastery: Diamond and Signature cards

Winning with a card in your own deck earns its Golden version, then its Signature and its Diamond version when the card
has them. Every card that ever had a Diamond or a Signature version can earn it. Crafting, packs and the shop do not
change: packs hold the same Signature legendaries as before, and nothing sells a Diamond card.

## What counts

- A win in your own deck of at least four turns, without a concession, in Ranked or Casual of any format (Standard,
  Wild with custom formats, Classic and the Classic era) or in the Arena.
- Wins from before this version count too: what they are worth is granted when the save opens.
- The points a win gives depend on the save's pace. Golden takes 24 to 48 points by rarity, Signature 90 and Diamond 150.

## Classic printings

Classic and Standard (the Year of the Kraken) use the Classic printings of the old cards. The only one with a version of
its own is Ragnaros the Firelord, in Diamond. For the others, a win with the Classic printing also counts for the original
card when that one has a Signature or Diamond version. The version goes to the original card, which Wild decks use; the
Classic printing itself keeps Golden as its best version, because the client has no other art for it.

A few originals, such as Swipe (`CS2_012`), fit no deck format here. They join the collection once earned and are only for show.

## The lists

`everyVersion` in `data/progression/card-mastery.json` holds the Hearthstone wiki's lists of collectible cards with a
Signature (539) or a Diamond version (121). In the game, a card is offered only when the player's own client has that
version (`LocalCardPremium.ClientHasVersion`); if a later client adds it, past wins still count.

The `metas` Signature lists in the same file belong to the packs. Pack rule 2 pins them with a hash, so do not change them
to change mastery.

Some retired Core printings and one event card (Treasure Fiend, `BE_EVENT_103`) are on the lists but not in the engine. The
originals of those Core printings have the same versions; the event card cannot be earned yet.
