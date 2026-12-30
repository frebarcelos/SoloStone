# The complete shop

The shop sells every hero skin, card back and coin that your own client has, not only the curated selection. Playing
boards and menu themes were already all on sale; the client's other boards belong to modes SoloStone does not have.

## What is on sale

- The list is read from your client at every start: no client list is in this repository. Names are in your language.
- An item needs an id this version knows (`CosmeticsSource` in `data/shop/catalog-v1.json`), or its receipt could not be
  read back. A cosmetic added by a later Hearthstone version waits for the next SoloStone data update.
- Never sold: ladder card backs, achievement and class rewards, run rewards, and the card backs kept for the monthly
  seasons (`LocalShop.ReservedCardBacks`).
- If the client's list cannot be read, the shop shows the curated selection as before.

## Prices

Curated items keep their price. The rest follow one rule per kind, on the same three tiers:

| | First tier | Second tier | Third tier |
| --- | --- | --- | --- |
| Hero skins | 1000: the others | 1800: heroes with a special portrait frame | 2500: animated heroes |
| Card backs | 300: past ranked seasons | 500: the others | 800: pre-purchase, esports, BlizzCon, promotions and other games |
| Coins | | 400: all | |

The rule gives all 16 curated Diamond and Legendary heroes the tier they were given by hand.

## Browsing

- **Heroes** has two classes per tab, because the client has six tabs for eleven classes. **Cosmetics** has card backs,
  the past seasons' card backs, coins, pets, boards and themes.
- The client loads every tile of a tab at once, so a long list is split into pages of 60, never mixing classes. The
  tiles at the top and the end of a tab open the pages. Curated items come first, then the dearest.
- Hero skins and card backs can also be bought from the collection, as before.

## Saves

A purchase stores the product id (`heroskin-<card id>`, `cardback-<id>`, `coin-<id>`) and the price paid. A save opens
without the client's list, and every price in `PriceHistory` stays valid.

## Not checked yet

The new items' art files are all in the 37.2 client, but the tabs, the page tiles and the items themselves have not been
seen in the running game.
