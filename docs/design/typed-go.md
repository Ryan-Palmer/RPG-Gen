# A way was told, the player types that they go, and the party stays (#288)

29 December. No model. Base `f20a89a905` (#365 in). Nothing is built.

## Today's code

`PartyMove.setOutFor` moves **0 of the 55**. It acts only by the roadside, or for a place in another
land. Within one land, typed words get no press.

## The 55 were not all goings

From `spikes/act-end-288/typed.fsx` (runs of 27 to 29 December, stories of 20 pages and more):

| The words | Turns of 55 |
|---|---|
| no going (they look, listen or turn toward it) | 12 |
| one hero goes, the other does something else (#574) | 17 |
| the whole party goes | 26 |

Of whole-party goings typed, 30 moved somewhere and 26 did not. So the fault is about half of the
time, not 55 of 85.

The 26:

- All were planned as a check. None asked for a move, and the rules refused none.
- 15 lost a roll. **11 won every roll and still stayed.**
- Rolls: Perception 14, Investigation 13, Stealth 11, Survival 8, others 6.
- 23 say the going only, or the going and why. 3 also do something else first.

## A code rule, no model

The words are a sentence that begins with a verb of going to the place, or with the party (or one
hero, when no other is named) and then that verb. The longest place name wins. A question is not a
going.

Scored by `goes.fsx` on every distinct typed line after a told way (`goes-labels.tsv`):

| Rule | whole party goes (57) | stays (62) | one hero (62) |
|---|---|---|---|
| with an act allowed before the going ("... and follow") | 45 | 0 moved | 0 moved |
| **the going comes first (recommended)** | 38 | 0 moved | 0 moved |

In both, 14 of the moves are to a far place.

**How much to trust this.** I wrote the rule after I read the lines, and one judge labelled them.
I changed the label of one line, repeated many times, from "goes" to "stays" after the rule first
ran (to drive livestock to a gate). The check on unseen lines is small: on the older runs, with any
known place, the first rule fired on 10 distinct lines and all 10 were goings. On invented lines it
also fires on "we search the stall and follow the man with our eyes to X". The second rule does not.
The players in all these runs are bots, who echo the clue's words.

## Design

- Beside `setOutFor`: in the same land, when a way to a place was told (`WayClue.told`) and the words
  pass the second rule, set `Toward`. The press then does what the map's button does. No question, no
  prompt change, no Resolver change.
- What that costs: for a near place with nothing against it, **no check is rolled**, so "we creep
  quietly to X" arrives with no Stealth roll, as the button does now. A second act after the going
  ("... to ask about the bell") is told or lost by the page, as for the button. For a far place the
  journey's own page replaces the turn.
- A line with another act before the going stays as now.

## What remains

- 7 of 57 whole-party lines: an act first, then the going.
- The 17 one-hero lines: #574. The rule does not touch them.
- A place named by its last word only ("the woods"): 29 turns, 24 did not move. A sample was mostly
  not goings. Not in the 55, and not counted as goings.
- Lines that follow the clue's thing and name no place ("we follow the tracks"): on the page after a
  told way, 5 of 121 such pages, 4 of them without a move.
