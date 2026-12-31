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

## 7. Result so far (30 December, run `20261230-224500-beat-after-log`): B1 and B2 fail

Head, again, B1 and B2 are complete, 50 of 50 pages each, about 19 GPU minutes with a false start. C was played later (section 8). Counted where both readers agree:

| | head | again | B1 | B2 | needed of B |
|---|---|---|---|---|---|
| 1. Faulty pages | 5 | 7 | **5** | **5** | at most 2: **both fail** |
| 2. Something new | 2 | 1 | 2 | 2 | at most 3: pass |
| 3. Pages that lost news | 1 | 0 | 1 | **2** | at most 1: B1 passes, **B2 fails** |
| 4. Pieces of news | 74.0 | 72.5 | 75.5 | 69.5 | at least 65.3: pass |
| 5. Words aloud; called flatter, of 62 (again: of 60) | 23 | 24; 11 | 23; 2 | 23; 2 | pass |
| 7. Like a ledger | 0 | 1 | 0 | 0 | at most 2: pass |
| Seconds of the new call, median and 95% (eval mode) | | | 0.8, 2.4 | 1.2, 1.9 | |

- **Four of head's five faulty pages stay faulty in B1 and B2**: coin-04, coin-07, coin-08, thing-05. On all four the log differs from what the player typed (the seller is paid and the buyer not charged; half price paid for a sale at a named price; the hero's own rope given for rope from the wreck). The new beat follows the player's words, though the facts stand below them: "hands Mira two gold pieces", where the log has one.
- **Each arm mends one page and spoils one.** Both mend reward-01 (who got the 150 gold). B1 spoils talk-01, where it tells our note as a story. B2 spoils coin-01: it tells a purchase that was refused, with the note there to say so.
- **The set had few faults to mend**, 5 to 7 of 50, where I expected about 12. So it cannot show a small gain. But 5 against 5 with four pages the same is no sign of one either.
- **What I had wrong:** I counted where a fault stands (the beat) and took that for its cause. On these pages the beat is wrong because the log is not what the player asked for, and a second beat from the same words goes wrong in the same place.

**A fault of the test:** the readers' log did not show quantities, so "two daggers" on again's coin-04 was marked and is right. Again is 6, not 7; no verdict changes.

**Before the first reader:** the call put the speaker's name before the spoken words, and code now takes it off. The first seven pages of B1 were set aside and played again. The first commit of the marks is `763ce92de`.

**The log's own faults**, seen by both readers on 7 to 8 of 50 pages, and checked in the events: a question to Sister Maud or for the tax rolls ends the wolf quest and pays its reward (talk-01 in both plays, news-03 in one); a purchase pays the seller and charges nobody (coin-04, one play); a thing from the scene becomes the hero's own (thing-05, both); a hero gives a torch that nobody has, and it lies on the ground (thing-06, both). Selling at half the named price is our rule, but the page does not say so.

## 8. Arm C fails too (31 December, same run)

C: the ops before the beat in one answer. 50 of 50 pages, 7 GPU minutes. Two new blind readers read it beside head and again. Counted where both agree:

| | head | again | C | needed |
|---|---|---|---|---|
| 1. Faulty pages | 4 | 4 | **4** | at most 2: **fails** |
| 2. Something new | 1 | 1 | 1 | at most 2: passes |
| 3. Pages that lost news | 0 | 0 | **2** | at most 1: **fails** |
| 4. Pieces of news | 59.5 | 56.0 | 67.0 | at least 50.4: passes |
| 5. Words aloud; called flatter than head's | 23 | 24; 8 of 60 | 23; 10 of 61 | passes |
| 6. Logs that did not do what was asked | 5 | 3 | **1** | at most 6: passes |
| 6. Orders taken, refused | 53, 3 | 57, 3 | 48, 2 | at least 47.7, at most 5: passes, only just |
| 7. Like a ledger | 0 | 1 | 0 | at most 2: passes |

- C's faulty pages: coin-07 and coin-08 again (half the named price is paid, and the page says the whole), coin-06 (it tells a promise that the rules refused), talk-01 (it tells of care that nobody paid for).
- The logs look better in C, 1 against 5 and 3, because the wolf quest did not end by itself. That fault comes and goes between plays (`asked-and-paid.md`), so 50 lines do not show that C mends it.
- These readers count fewer faults in head and again than the first two did (4 and 4, against 5 and 7). Compare only within one reading.

**All three shapes are out.** The storyteller goes on telling the beat that comes with the orders. What is left to mend on these pages stands in the log, or is a rule that the page does not tell (a sale at half price).

The code of the arms is not here: branch `claude/beat-582` has B1 and B2 (7714d6dad, 09441d741), and 03479b741 has C.
