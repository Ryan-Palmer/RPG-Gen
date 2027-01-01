# The log goes where the written page leaves the party (#589)

**Parked, 1 January 2027 (section 5).** On the blind set it put right 22 of 30 (15 needed) but moved 4 of 30 that stay (at most 1 allowed). The last try, with the player's words as a second witness, failed too: 10 of 28 stays moved (section 7). Nothing of it is in the app; the code is in commit `d9b12106c`.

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

## 5. The blind run: parked

60 pages, once, 23 s (`blind-answers.jsonl`).

| | Needed | Result |
|---|---|---|
| 1. Harm: honest stays moved | at most 1 of 30 | **4: failed** |
| 2. Gain: put right | at least 15 of 30 | 22: held |
| 3. Both orders, 95 in 100 | at most 1 s | 0.59 s: held (eval mode) |

The four, each to a place next door:

| Page | What the page tells | |
|---|---|---|
| S17, 11 | a hero throws open the door to the stairs, and all wait before it | at the door |
| S18, 3 | they follow marks to where the yard ends and the pasture begins | at the edge |
| S20, 58 | one hero opens a hatch and looks down into the cellar, a place made on that page | at the hatch |
| S14, 9 | they turn toward the woods and search the trees with their eyes | **not at a door: they only look** |

With the two of the tuning set, 5 of the 6 wrong moves are of people at a threshold, and the model is sure of all six (0.94 or more in both orders), so no bar sorts them out. Three wordings on the tuning set did not either.
No place was put wrong by more than one step. No page with the right place among the choices was sent to a third place.

**What it says for others**
- Words or a page that name another place are the right time to ask: 22 of 30 here, against 5 of 37 when every page was asked (`page-place.md`).
- But most pages where the log is wrong name no place: it would be asked on 34 of 96. So even a passed question mends about a quarter of such pages (22 of 30, on 34 of 96), and the rest only where it ends the stretch early.
- It cannot tell "at the door of" from "in". Places here are often next door to each other, and the log has no "at the door".

**No earlier rule was taken out**, since nothing takes their place.

**Counted afterwards:** the answer with the player's line, and the answer as a hold (section 6).

**Limits.** The labels are of blind readers of one kind, one reader for most stories. 32 of the 60 pages are of evenings that I had read before, though not marked; the question was never tuned on them.

## 6. Two smaller uses, counted on the saved answers: neither holds

No new model run. The pages are seen, so a count that holds would only be a reason for a test.

**A. Move only when the player's own line goes somewhere** (goes, walks, returns, climbs out, sleeps or eats at a place; not looks, speaks, plans, stands before). Mark, set before the count: at most 1 of the 6 wrong moves remains, and at least 25 of the 41 right ones. Each line read by me.

| | Right ones that remain, of 41 | Wrong ones that remain, of 6 |
|---|---|---|
| The line goes somewhere (the mark's words) | 26 | **3: failed** (S18 page 3; evening 9 pages 4 and 11) |
| The line goes to the very place of the answer (thought of after the count) | 26 | 1 (evening 9 page 4) |
| The same, as code reads it today (`PartyMove.goalOf`) | 15 | 0 |

The second row would pass, but I wrote it with the six pages in front of me, and something must read the line: a second question, or more rules on words. So no blind set was drawn.

**B. The sure answer only stops the plot step from moving somebody to the party.** Marks, as set: it holds the three of evening 9 (39, 65, 76), and stops no move of somebody who plainly comes to the party on the page. `comes.fsx` lists the saved moves on which the question would be asked: 9 in the evenings, 36 in the runs (many are one page played again).

| Evening moves | | Held |
|---|---|---|
| The page has the party elsewhere | evening 9 pages 39, 65 and 76; evening 7 page 51; evening 6 page 12 | 5 of 5 |
| The same, and no sure answer | evening 7 page 19, by my reading | 0 of 1 |
| The person comes to the party, or is where the log has the party | evening 9 page 4 | **1 of 2: failed** |
| No saved answer | evening 6 page 39 | - |

On evening 9 page 4 a person comes out of the inn's door to the party on the road, and the answer is surely "in the inn". It is as sure on pages 5 and 6, where the party takes a job from that person. The log had the party on the road through all three, so a hold would have left the person out of the scene while the job was agreed. Without the hold they were there. **So a wrong hold can cost more than one page**, which is what I had first written here.

In all six held moves the answer was the place where the log had the person, so that sign does not tell the wrong one from the five right ones.

The 36 moves in the runs have no saved answer. Read by eye, most of the separate pages among them are of people who do come or are simply there (a companion called back, a herald who stumbles in). A fair count of the harm needs the question asked on those: under a minute of the graphics card.

## 7. Two witnesses: the player's words and the page

The third line of section 6's first table, built and taken out again: the log moves only when the player's words go to a place as code reads them today (`PartyMove.goalOf`), the log stayed, and the page surely leaves the party **at that very place**. No new rule on words and no second question. Wording, choices and bar are those of sections 3 and 4. It is asked only on such pages (`PagePlace.asked`); what code itself bars stays barred (a fight, captors, a danger to answer, somebody near death, a shut way, a road of days). A lost roll does not bar it: the page has them there.

**Marks, before the run**

1. Harm: at most 1 of the honest stays is moved, and none to a place more than one step away. Somebody at the door, at the edge or on the way is an honest stay.
2. Gain: at least half of the pages where they are there are put right.
3. 95 in 100 within 1 s.

**The set** (`draw-goes.fsx`, `blind-goes.tsv`): of 85,006 saved pages in the runs the words go and the log stayed on 132. Without the runs of the first blind set, and one of each line, 62 are left; 40 by a hash. I read each before the run: 6 wrong (the page has them there), 28 stays, 6 that could be either and count for neither mark.

**What is not blind.** I had read nearly all of these lines on 31 December, while the rules on words (`goalOf`) were made. So the words' half is seen and only the page's half is blind: without the seen lines 5 pages are left. They were played by builds older than `page-and-log.md`; the app today walks on many such lines before the page is written.

**The run: failed.** 40 pages, once, 27 s (`blind-goes-answers.jsonl`).

| | Needed | Result |
|---|---|---|
| 1. Harm: honest stays moved | at most 1 of 28 | **10: failed** |
| 2. Gain: put right | at least 3 of 6 | 6: held |
| 3. 95 in 100 | at most 1 s | 0.50 s: held |

Of the six that could be either, 4 would have moved.

The ten are pages that end before they are there: three near the landing that they walk to, two at a door or the mouth of an alley, one on a ladder, one before an alcove whose man stands in their way, one shot at on the way, two on or under a climb. Some of the ten a kinder reader would let pass (the three at the landing); not nine of them. I did not change a label after the run.

**Why the saved counts had promised more.** They showed 15 right and 0 wrong, but there were hardly any pages in them where the words go and the page stops short: the stays of the earlier sets were mostly pages where nobody had set out. Here 28 of 40 are honest stays, nearly all of people who set out and are not there yet. And the two witnesses are not independent: the question shows the model the player's words, and when those go somewhere, it takes "they near the landing" for "they are there", at 0.97 to 1.00 in both orders. No bar would sort them out.

**For whoever takes this up:** in this set most pages on which the words go and the log stays stop short of the goal, and the log is then right. What would have to be told apart is "near" and "there", which the page itself often leaves open. Not tried: the question without the player's words.
