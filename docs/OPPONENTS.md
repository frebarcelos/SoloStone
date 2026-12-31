# Opponents

Every computer opponent has a name, a deck, a skill tier and a personality. Skill decides how well it plays; personality
decides how. This page is for people who play and for people who tune the opponents.

## Before the match

The Finding Opponent wheel stops on the name of your opponent. The line at the bottom, where the client shows its tip of
the day, tells you their style, for example "Showboat. Every big turn is a highlight reel." A notable opponent shows its own
line instead of the style's. A boss of a run mode has no such introduction.

If the client's screen changes and the text cannot be found, the wheel shows its usual "worthy opponent" text and the match
starts as before (`NativeMatchmaking.NameOpponent`).

## Mistakes

The AI searches every turn the same way at every tier. Below the top tier it then sometimes takes a slightly worse line, and
plays that line to the end. A mistake is only made when the search shows that it costs less than the tier's limit,
and a win on the spot in one or two actions is never missed.

| Mistake | What you see |
|---|---|
| `tradeTarget` | Attacks a reasonable minion, but not the best one |
| `faceBias` | Hits your hero when a trade was better |
| `holdTooLong` | Keeps a card that should have been played |
| `misorder` | Does the right things in the wrong order, for example attacks before the buff |
| `ignoreAoeRisk` | Fills the board without thinking of your answer (rolled per turn) |
| `greedyMulligan` | Keeps an expensive card in the opening hand (rolled per match) |
| `lethalMiss` | Misses a win that needs three or more actions (rolled once per turn) |

The chances and limits per tier are in [skills-v1.json](../data/npc/skills-v1.json). They fall with every tier; the top tier
makes none. Every tier but the top two also picks at random among moves the search scores almost alike.

### Each style errs in its own way

A personality can weigh those chances (`mistakes` in [personalities-v1.json](../data/npc/personalities-v1.json)):

| Style | Errs more by | Errs less by |
|---|---|---|
| Confident pro | (the tier's own mix) | |
| Patient veteran | Holding cards, missing long wins | Going face, filling the board |
| Cocky gambler | Going face, filling the board, greedy opening hands | Holding cards |
| Salty grinder | Holding cards, missing long wins | Going face, filling the board |
| Showboat | Going face, wrong order, filling the board, greedy opening hands | Holding cards |
| Silent tryhard | | Holding cards, wrong order, greedy opening hands |
| Friendly newbie | Wrong order, wrong trades, greedy opening hands | Going face |
| Thoughtful brewer | Holding cards, greedy opening hands | Going face, wrong order |
| Speedrunner | Wrong order, filling the board, missing long wins | Holding cards |
| Chaotic meme lord | Wrong order, going face, greedy opening hands | Wrong trades |

Weights run from 0.25 to 3. The first four mistakes in the list above are rolled per decision, and their summed chance is
kept (`SkillProfile.Leaning`): a style changes which mistakes an opponent makes and hardly how many, so opponents of one
tier stay close in strength. A tier never gains a mistake that it does not make.

NPC difficulty and Ascension scale the chances first ([ASCENSION.md](ASCENSION.md)); the style leans the result.

Measured on 2026-12-30 with Kraken decks at the casual tier, 160 games each against the same AI without a style (seats
swapped, about +/-7.7 points). The other styles were not measured.

| Seat | Wins | Holds per game | Face per game | Wrong order per game |
|---|---|---|---|---|
| No style | | 0.22 | 0.12 | 0.11 |
| Cocky gambler | 49.4% | 0.06 | 0.19 | 0.12 |
| Patient veteran | 51.9% | 0.49 | 0.03 | 0.09 |
| Speedrunner | 50.6% | 0.07 | 0.11 | 0.23 |
| No style, without `misorder` | 50.6% | 0.21 | 0.13 | 0 |

To measure a change, play one seat with `@<personality>` in the deck gauntlet ([TESTING.md](TESTING.md#classic-npc-deck-gauntlet)).
