# Acts that could end at their place: the counts

24 December 2026. Code on saved stories, two readers on 40 pages; no GPU, nothing built. Script and data:
`spikes/act-endings/` (`count.fsx`; `per-act.tsv` has one line for each act). **The players are bots.** They do not hunt
clues, so "never came" says little by itself; "did anything point there" is the better guide.

**In short: the button is not the gap. The place is.** In most acts the turning point is where the story starts, was never
made, or nothing told the party of it.

## The counts

991 different saved stories with an arc and 8 or more turn pages (act 1 only; later acts add 3).

| | Acts | Of 991 |
|---|---|---|
| Ended as saved (today) | 3 | 0% |
| **A.** Core had the party at the place at least once: the button would show | 544 | 55% |
| ... at a place that is **not where the act began** | 128 | 13% |
| **B.** The map would offer the place | 393 | 40% |
| ... not where the act began | 133 | 13% |
| ... as a journey at least once | **3** | 0% |
| A or B, not where the act began | 186 | 19% |
| C (out): opened by clues | 11 | 1% |

- **410 of A's 544 show on the act's first turn page.** The turning point's place is where the act began in 438 of the 745
  acts where it was made (59%). A button there would offer to end the act before it starts.
- In the 83 stories of 20 pages or more: 3 ended today; A away from the start 8 of 86, B 15.
- **B does not give what I said it would.** The pages that end where code put the party (47 of 48) are journey pages, and
  almost none of these trips is a journey. They are walks of a few steps: ordinary turns, with the same fault as A.

## Do the words have the party there when the button shows?

40 first-button pages, half each way. Both readers agreed on 39.

| The place | Both: there | Both: not there |
|---|---|---|
| Where the act began | 18 of 20 | 1 |
| Away from it | 8 of 20 | **12** |

Away from the start the button would show too early on 6 pages in 10. Over all of A's buttons that is about 1 in 5. A
wrong button costs nothing if it waits for the press, but the player sees it.

## Did anything point the party to the place?

The 541 acts whose place is not where they began, or was never made. "Names it" is a match on the place's name, so a
clue that only describes the place is not counted.

| | All 541 | Party came (128) | Never came (413) |
|---|---|---|---|
| The arc's own words name it (a lead or a route) | 50% | 51% | 50% |
| A clue naming it was laid | 17% | 28% | 13% |
| ... and found | 9% | 22% | 5% |
| A page written elsewhere named it | 18% | 18% | 17% |
| **Nothing found or read pointed there** | **76%** | 66% | **79%** |
| Any clue found at all | 94% | 95% | 94% |

The bots do find clues (94%). The clues do not name the turning point's place.

## Acts that neither A nor B could ever end

368 of 991 (37%), as saved.

| Why | Acts |
|---|---|
| The place was never made, so there is no way to it | 231 |
| Next door, but the players were never told of the way (109), or were in a fight (12) | 121 |
| The turning point names no place | 15 |

No made place lacked a way, or was never next door. These stories are from builds that did not make the place when the
act began; #335's build did, and it is not on `v2`.

## What this asks for, before the button

1. **Draft the turning point away from where the act begins,** and make its place when the act begins.
2. **A clue that names that place,** laid where the party can find it. This meets the self-healing clues (#337's ticket):
   the same rule must hold when the one who gives it is gone.
3. Then the button as "you are there", or an arrival that the words agree with.
