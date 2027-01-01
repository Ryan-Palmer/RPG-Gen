# The log goes where the written page leaves the party (#589)

1 January 2027. Asked for after evening 9: on 91 pages played by hand the page went and the log stayed 5 times, with three rounds of rules on the words before the page already in.

## 1. What was tried before, and what is other now

`page-place.md` (25 December) asked nearly this after every page and failed: 5 of 37 put right, 5 moved wrongly, because most pages do not say where they are. #552 and `log-behind-2.md` found the same of signs read by code. So:

- **It is asked only when the player's words or the page name another place**, outside speech, or the words go to one; and once more on the page after, as long as the log has not moved.
- **It sees what the player wrote**, and the page before. Neither question of 25 December was given the player's words.
- **The choices are the log's place, at most four named ones, "on the way or elsewhere" and "not all together".** Two orders, and a move needs 0.9 in both.

Code's bars stay: a fight, captors, a danger to answer, a shut way, a road of days (`PagePlace.moves`).

## 2. Marks, written before any run

- **Tuning set:** the 103 pages of evenings 7, 8 and 9 on which it is asked, marked by me by reading (`spikes/page-place-2/tune.tsv`): 23 where the log is wrong, 74 where it is right, 6 that may be read either way. All are seen; no count on them is a measure. At most three rounds of wording.
- **Blind set:** 60 pages of other saved stories, 30 of each kind. Asked once. (First planned with my own marks; changed before the run, section 4.)

| | Tuning | Blind |
|---|---|---|
| 1. Harm: moved, though the page leaves them elsewhere | none of 74 | at most 1 of 30 |
| 2. Gain: the log is wrong and is put right | at least 15 of 23 | at least 15 of 30 |
| 3. Time for both orders, 95 in 100 | | at most 1 s |

Mark 1 or 2 failed on the tuning set after three rounds: stop, the blind set stays unread by the model. Failed on the blind set: parked, no second round.

## 3. Tuning: three rounds, all used

| Round | Change | Moved wrongly, of 74 | Put right, of 23 | 95 in 100 |
|---|---|---|---|---|
| 1 | the first wording | 3 | 19 | 0.43 s |
| 2 | no stop by a road among the choices; "nor is one behind a door that they only stand before" | 2 | 19 | 0.41 s |
| 3 | "only outside the door of a house" as an answer, in place of round 2's words | 2 | 19 | 0.45 s |

Timed in eval mode. **Mark 1 is failed as written (none of 74), mark 2 is passed.** The two wrong moves are the same in every round and at every threshold down to 0.7: evening 9, pages 4 and 11, where the heroes talk with the innkeeper at the door of the inn and the log has them on the road before it.
At most one step away, and on page 4 the player's own words went to the inn; but I had marked them as staying, before the run.

The wording kept is that of round 1, with round 2's rule for stops by the road: the same counts, and the surest answers.

The coordinator's mark (at most 1 in 30 honest stays moved) is met by 2 of 74, and the coordinator allowed the one blind run on that. My own mark stays failed.

## 4. The blind set, fixed before its run

- **Where from.** A draw from all saved runs gave almost no page where the log is wrong: I read some 70 of it and set it aside, with no model asked. The blind readers of `log-behind-2.md` had already named the place on 738 pages of 20 whole stories (31 December). `draw.fsx` takes 30 pages where all heroes are at another known place than the log, and 30 where the log is right, or they are parted or on the way; where two readers read a story both must say so. None is of evenings 7 to 9.
- **What the gate leaves out:** of the 96 pages that the readers call wrong it asks on 34. On the others neither the words nor the page names another place. So the question can mend a third of them at most, page by page.
- **Marks:** moved, of the 30 that stay: at most 1. Put right, of the 30 that are wrong: at least 15. 95 in 100 within 1 s. A move to a place at whose very door they stand counts as harm and is listed apart.
- **Wording and bar are frozen** as in section 3 (0.9 in both orders). Missed: parked, no second blind set.
