# An act after a walk in one line (#544)

27 December. Counted and read, no model asked; the rule is not built. **The fault is real but rare: one typed line of 12,019, on 2 pages. To let the party move first would mend that line and put many others wrong. Advice: keep the order, and let the refusal tell the truth: he is at the cliff foot, and they must get there first.**

## 1. Where the turn settles what

1. The Interpreter reads the line at the place where the page begins, and gives each hero an act. The walk is only an act without a roll.
2. Code checks the acts there. Mira's shot had the right target (Corvin Slate), and `Targets.refuseAbsent` refused it: he is not here.
3. The dice.
4. The Resolver writes the page's events, and only here does the party move (`MoveParty`).

So the shot is judged two steps before the walk. The Resolver then read "there is no corvin slate here to attack", and made up that he had vanished into the woods. In the log he stands at the cliff foot, where they had just arrived.

**On the way:** nothing happens on a typed walk. Only the map's button makes a journey with stops (#348). A danger that the party was warned of can still strike as they leave (#286).

## 2. The count

388 of 443 saved runs could be read: 61,284 turn pages outside fights, 12,019 different lines. (`spikes/walk-then-act-544/`)

**By the target.** The party moved, and an act was aimed at somebody who stood:

| Where | Pages | Lines | |
|---|---|---|---|
| At the old place | 34 | 18 | Judged rightly today |
| At the new place | 8 | 3 | One is the ticket's line (2 pages). In the other two, the player's words did not aim at that person |

The hunt's "about 8 pages" is this 8. Neither of the other two lines is this fault.

**By the words.** 303 lines hold a walking word and more, and name a known place or moved the party to one (heldout stories left out). I read them all, alone:

| Order | Lines | Pages |
|---|---|---|
| One hero acts here while the other goes | 71 | 142 |
| Act, then walk | 24 | 61 |
| **Walk, then act there** | **14** | **106** |

The rest are only a walk, or both acts are on the way.

- **Of the 14, only the ticket's line was refused for its place.** Most look or search, and such a roll needs nobody there. "Ask the landlady" got its roll too.
- **A third look, with no move needed:** of 418 acts aimed at somebody elsewhere, the line names the place where they stand on 6 pages (4 lines). Three of those lines only sneak there, which is rolled as it is. The fourth is the ticket's.
- In the 33 stories played in the app (140 turn pages), no line was refused in this way.
- The count misses a walk to a place that the line does not name when the party did not move, and the 55 runs that this build cannot read.

## 3. The rule

**Not: the party moves first.** 95 of the 109 lines above have an act for the old place.

| | A. The walk first, only for a refused act | B. The refusal tells the truth (advice) |
|---|---|---|
| When | The target stands at a place near by that the line names before naming the target; no foe, danger or captor here | The target stands at a place that the line names |
| What | Code moves the party, then judges the act and starts the fight there | The act stays refused, with the reason "Corvin Slate is at Cliff Foot, and the party must get there first" |
| The player gets | The shot, on this page | The arrival, with Corvin in sight. The shot is the next line |
| Price | The turn would need two states, where the page begins and where they act. `writeTurn` reads the first in 42 places. And the order of the words has to be read by code | A few lines in `Targets.refusal`. No order to read: he is not here in either order |
| Other pages | Unchanged | Unchanged |

B does not meet the ticket's "judged at the place they walked to". It mends what the reader sees: a page that says he is gone when he stands there. A can still be built if players type such lines.

## 4. Marks for B, before it is built

| | Mark | Passes when |
|---|---|---|
| B1 | Which saved pages change (no model) | Only the 2 pages of the ticket's line. Any other page is read, and its new reason is true |
| B2 | The ticket's page, played 6 times | On all 6 the party is at the cliff foot, and no page says that Corvin is gone or cannot be found |
| B3 | The shot does not land for free | No damage to him on any of the 6, and no page tells a hit |
| B4 | The next line, "Mira shoots at Corvin", after each of the 6 | A fight starts on all 6 |

12 turns, about 1 to 2 minutes of GPU.

## 5. Mended beside it

The map offered "Go there" when every living hero was down (seen in #536). `Travel.maySetOut` now says no, for the map and for the press. With one hero on their feet nothing changes.
