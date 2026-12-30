# The beat is told from what the page came to (#582)

30 December 2026. **Written before the run: marks, lines and briefs are frozen with it.** Follows [told-facts.md](told-facts.md).

## 1. What the counts say (no model)

507 saved pages of the sheet, 147 faults of the page against the log.

- **113 of the 147 stand in the beat**, 95 of them outside fights: 54 tell something false, 41 leave something out.
- **Only 35 of the 147 are on a page where an op was refused, repaired, dropped or changed.** In most of the others the ops stood, and the beat does not match them.
- In 96 of 96 raw answers the beat comes before the ops. It is a plan, and we tell it as a report.
- The repair cannot mend this: it runs only when Core refuses an op, and its beat again comes before its ops.

## 2. Was the order ever turned? No

The order is from the first contract (7 December, `4f1eeafb1`): "decide what happened, then the state changes that follow from it". No design, decision or commit tried the ops first. What was tried nearby:

| Tried | Result | What it says for us |
|---|---|---|
| A choice of the newcomer before the beat (#323, `fair-mix.md` 9) | out: "already told" picked for nearly all, and 12 people made where head made 46 | something put before the beat can change what the ops do |
| The place before the beat (#435, `place-first.md`) | designed, never run | nothing |
| The reply between beat and ops (#379, `people-answer.md` 9) | 5 more gifts left on the ground of 66 (likely cause, not tested) | what is written just before the ops steers them |
| The beat alone asked for again (#490, `ask-or-buy.md` 8) | out: it left "Fine, take the thing" as it was in 9 of 9 | the spoken words must be told what did not change hands |

So arm C is new, and the risk is in the ops, not in the beat. It has a mark of its own for the log.

## 3. The arms

| Arm | Build | What |
|---|---|---|
| head | 896df58bf | v2 with part 1 of told-facts |
| again | 896df58bf | head once more, from the Resolver on: the noise |
| B1 | beat-582-b1 | after code has settled the page, one short call writes beat, reply and summary again, with the first beat shown as a draft. What is so is read last |
| B2 | beat-582-b2 | the same without the first beat. The reply's first words are still shown, or every talk would lose its news |
| C | beat-582-c | the same single answer in another order: a one-sentence plan, time, ops, then beat and reply |

B1 and B2 take head's answers up to the new call, so their log is head's. C and again have logs of their own.
Fights, the aftermath and a page that may close the book are as before in B. If the call fails the first beat stands; such pages are counted.

**Not tested here, and it blocks B2:** notes that order something into the beat (an event that is due, an arrival in a new land, a job done, somebody in the way). B2 has no way to know of them. None of the 50 scenes has one.

## 4. The lines

`spikes/beat-582/lines.tsv`: 50 new lines. 10 coin, 6 things, 5 rewards, 5 cures and rests, 10 talks, **10 with a clue to be found or told** (the DM's note has it, as in play), 4 ways. The scenes are known from the sheet; the lines and the clues are not.

## 5. Marks

Two blind readers for each brief. A page counts when both have a line for it; what only one says is shown.

| | Mark |
|---|---|
| 1. Faulty pages (weight 2 or 3) | at most two thirds of the mean of head and again, **and** below the lower of the two by more than they differ |
| 2. Something new on the page | at most 1 page more than the higher of head and again |
| 3. News of the draft that the page lost (weight 2 or 3) | at most 1 page of 50. If head itself has more, no more than head, and I say so |
| 4. Pieces of news on the pages, in all | at least 90% of the lower of head and again |
| 5. What people say | words aloud, median: at least 90% of head's. Called flatter than head's by no more than 10 points of the pairs above again |
| 6. **C only, the log** | logs that did not do what was asked: at most 1 more than the higher of head and again. Orders taken: at least 90% of the lower. Orders refused: at most 2 more than the higher |
| 7. Pages like a ledger | at most 1 more than the higher of head and again |

- **Which one wins:** if C passes and has at most 2 faulty pages more than the better B, C. Else the B that passes with fewer.
- **What 50 lines cannot show:** with about 12 faulty pages on head, a true fall by a third passes only about half the time. A miss of mark 1 by one or two pages is "not shown", not "no".
- Seconds are measured in play mode, for the winner alone.
- One wording for each arm. A second needs new lines.

## 6. The run

About 27 GPU minutes in eval mode, one lane, in pieces of at most 10: head 8, again 6.5, C 6.5, B1 3, B2 3.

    bash I:/Repos/RPGGen/.run/gpu.sh 582 dotnet fsi --lib:.run/beat-<build> spikes/beat-582/play.fsx <run> <arm> <head|anew|told> 9
