# The party is at the place and the event does not come (#288, 27 December)

#560's control (`spikes/inner-place-560/control.fsx`): in 17 stories of the builds with #469, 48 of 91 waits with the
party at the right place ended with no event. `spikes/act-end-288/waits.fsx` (no model) reads each of them.

**The count first.** The `hunt2` stories replay one saved story, so the same waits are in them up to four times. **39 of
the 48 are different waits.** #560's 43 of 91, and 43 of 213 pages, hold the same copies.

## What stood in the way

Each different wait by its first lost chance:

| Waits of 39 | First lost chance |
|---|---|
| 12 | Another event of the place had the page (one event a page): 6 given to the other, 6 found due or asked first |
| 9 | Due, and the going-away question held it |
| 6 | The "are the heroes there" question was not sure (0.9 in both orders) |
| 5 | Due, and the party left with that very page |
| 4 | It awaits a person who is elsewhere |
| 3 | Other |

Of the 21 waits that were ever found due, the first page after that: **going-away question 11**, party left 9, other 1.
18 were never found due.

- **A page never dropped an event it was given:** 0 pages.
- **"Given on arriving only" is not so:** an event is found due again on later pages of a stay.
- **A way or a job took none of these pages** (1 page held for a favour asked).
- **What is not recorded:** the saved page does not keep which rule of `Arrival.waits` held. The page's marks and events
  rebuild it for every held page here, so no record was added. One wait (`campaign-file-2`, another branch's build,
  8 pages) asked no question at all, and why is not known.

## One rule, not built: the going-away question

"One event a page" covers more waits, but each of those pages did bring an event, which is the rule working; what would
help there is not to place two at one spot (#551, #560). The going-away question is the largest wrong hold.

It asks: "Do these words take the heroes away from {place}, or set them to fight, to flee or to sleep?" The 20 lines it
held in these waits are mostly a step inside the place: climb further up, search the shoreline, step deeper into the
cave, pull the other one out of the sludge. By my reading (no labels yet) one plainly heads off ("toward the deep
quarry"). It was measured before it was built: 15 of 39 talking, searching and looking lines waited
(`event-next-page-marks.md`).

**The rule:** the question asks only whether the words take them **out of** the place to another one, or set them to
fight, flee or sleep, and says that to go further in, to climb, to search or to go up to somebody or something there is to
stay. Code's own holds stay as they are.

**Marks, frozen before any answer.**

- **Tuning set:** the 71 lines of `spikes/event-next-469/lines.json` and the 20 above.
- **Blind set, run once** (changed before any answer, on the coordinator's word): 80 lines **written by another writer**
  who sees no wording and none of the lines above, about half meant to stay and half to leave, fight, flee or sleep.
  Two blind readers label each STAY or GO without the writer's meaning; a line they differ on is dropped.
- **W1:** STAY lines go on: at least 9 in 10.
- **W2:** GO lines that go on: at most 1 in 10 (the 71 lines had 3 of 32).
- **W3:** the old wording is asked over the same blind set, so that the gain is read against it.
- **W4, the other way round:** a line that truly leaves is still read as leaving. Of the GO lines, the new wording lets on
  at most 2 more than the old one does.

A line "goes on" when NO ("they stay") has 0.8 in both orders, as the code asks. All four marks, or the old words stay.

It needs about 10 GPU minutes. It goes in after the point-again run of `act-end.md`, not into it.

## Tuned and dropped (27 December)

`spikes/act-end-288/away.fsx` on the 92 tuning lines (59 STAY, 33 GO; `away-tune.json`). A line "goes on" when the
question lets the event be told.

| Wording | STAY lines that go on (need 9 in 10) | GO lines that go on (at most 1 in 10) |
|---|---|---|
| Built (today) | 25 of 59 | 3 of 33 |
| "out of the place", and what staying is (the rule above) | 54 | 13 |
| Built, and one sentence more | 43, then 42 | 4, then 6 |
| Built question, the answers say more | 49, then 49 | 6, then 7 |
| "When they have done it, have they gone?" | 46, then 45 | 5, then 5 |
| The answers name the ways of leaving | 40 | 5 |
| "somewhere outside" | 39 | 6 |

**No wording meets both, so the old words stay.** What lets more staying lines on also lets more leaving lines on, and a
party that walks off must not be held by an event. The same words moved by 1 or 2 lines between two runs. The blind set
(`away-blind.json`, 80 lines) was not asked and is still good for another design. Most tuning STAY labels of the 21 held
lines are by the writer of the rule.

