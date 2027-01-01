# A way was told, the player types that they go, and the party stays (#288)

29 December. No model. Base `f20a89a905` (#365 in). The rule is built on `claude/typed-go-288`, not
gated and not merged: see "Built".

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

## Built (`PartyMove.saysGoingTo`, `goingFor`)

The coordinator chose the stricter rule and added guards. No press for: a fight, a question, a manner
that calls for a roll (creep, sneak, quietly, cautious, low, climb, swim and such), a word that holds
back (but, first, if, not, stays and such), or the name of a foe there. A far place takes only words
that end at its name. The press hands all the words to the page, so a second act is still told; for a
near place it rolls nothing for that act either.

On the 57 labelled lines it moves **29** (38 before the guards), and 0 of the other 124.

**On unseen lines it misses the bar** (at least 7 of 10 whole-party goings). `unseen.fsx`: 78 typed
lines from older runs; marks in `unseen-marks.tsv`, committed before the one reading.

- 12 lines moved, in 9 wordings. All 9 are goings. One is arguable: one hero goes to see what "has
  been watching us", and both move.
- 13 more whole-party goings did not move: **9 of 22 wordings (41%)**, or 12 of 25 lines.
- Why: a verb the rule lacks (8: fall back, race, sprint, chase, step, break into a run), a word
  before the name ("the old ferry landing", 2), another act first (2), one not explained.
- The 38 played stories on this PC gave no line.

The first run of these marks used a build that had lost the guards. They were put back as first
written, and the marks came out the same.

To add the missing verbs now would tune the rule on the lines that test it, and no unseen lines are
left to score it again.

## The road and the camp (1 January, `PartyMove.travelsTo`)

Evening 10: "take the long road to the town, and make camp when night comes" was played as a page that walked and camped. A full night passed, and the log left them at the start. The same came of a plain "set off up the long road home to the yard".

Such a line is now the map's button, whose journey camps on the road by itself. By code, and strict: the whole party, their packs at most, a going with or without "the long road", a place more than a day's march off by its whole name, and after it only camps by the road and the going on. Any other word makes it a line like any other: "here", "tomorrow", "first", "not", a question, speech, one hero, a second act. So a camp that comes first is a night here, as before. When something bars the road (`Road.alone`), the page tells it, as before.

**Counted over 85,615 saved lines** (`spikes/road-camp/count.fsx`, no model): 2,617 speak of a camp, sleep, a rest or a night. Two of them take a road of days, both of evening 10, and both are the journey now. None of the others changes. Three lines that only take the road, which the button's rule missed, are journeys too. The plain "We go to ..." of such a place is now always the button's.

**"Where are we?"** also looks at the player's words of up to four pages since the log last moved, and, where the last line took a road of days and the log stayed, says "If the page has you on the road to X, say "We go to X"". It does so on pages 56, 76 and 86.

Not known: no model has played such a page; few players' lines were there to count.
