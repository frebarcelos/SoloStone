# Monthly ranked seasons

Each calendar month on the player's computer is a ranked season. On the first launch in a new month, every ladder the
player has ever played goes back, the month's chests are paid, and a notice on the main screen shows both. Casual and
Arena never change.

## The reset

As in 2015, when a player got one star for each rank above 25: the new position is the season's best star index times
25/95, rounded down.

| Best rank of the season | New start |
| --- | --- |
| Legend | Silver 7 |
| Diamond 5 | Silver 9 |
| Gold 10 | Bronze 5 |

- The hidden rating stays, so opponents stay as strong as the player, and it sets the star multiplier of the new climb.
- A month without games resets again from where the player stood, also when several months were skipped.
- A clock moved back changes nothing. A clock moved forward starts that month's season, and the next one starts only when
  a later month begins.
- Nothing resets while the game is open: a season starts at launch, after an interrupted match was settled.

## Rewards

- **Season chest**, for each ladder played that month, by its best rank: Bronze 50 gold; Silver 75 gold and 1 pack; Gold
  100 and 1; Platinum 150 and 2; Diamond 200 and 2; Legend 300 and 3. Standard pays Standard packs, Wild pays Wild packs
  and both Classic ladders pay Classic packs.
- **Card back of the month**: Maraad, Lunar New Year, Cupcake, Darkspear and Highmaul, in turn. Paid by the first ranked
  match of the month that ends at Legend, on any ladder. After five months the turn starts again, and an owned card back
  pays nothing.
- **First Legend of each ladder**, once: Classic pays Darnassus, Wild Zul'Drak, the Grand Tournament ladder Thrall.
  Standard keeps the Legend card back of its rank reward. A save that reached Legend earlier gets them at its first season.
- Rank rewards (Silver 10 up to Legend) stay paid once per save.

The shop sells none of these card backs (`LocalShop.ReservedCardBacks`). Their ids come from the Hearthstone wiki's card
back list.

## With Ascension

A ladder that held Legend #1 may still ascend after the month ends ([ASCENSION.md](ASCENSION.md)). Ascending does not
lower the month's best rank for the chest or for the next reset.

## In the save

Save V27 adds the list of seasons. Each one stores its month, the ladders it sent back (after which match, after how many
ascensions, and from which best rank), what it paid, and whether the player saw it. Loading replays every reset together
with the matches. The month in which a V26 save is first opened is its first season and resets nothing; that save's
history so far counts toward it. Loading makes a `.v26.bak` copy first. Version 0.8.6 and older cannot open a V27 save.

The rules are in `plugin/LocalProfileSeasons.cs`, tested by the `ladder` and `classic-profile-client` suites.
