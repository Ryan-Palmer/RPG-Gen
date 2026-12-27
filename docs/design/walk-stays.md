# The page has them there, the log does not (#552)

27 December. Found by the second bug hunt (`bug-hunt-2-27dec.md`). **Result: the cause is known, one question was measured, and it missed its harm mark (7 wrong moves, 3 allowed). Nothing is in play. The code is at `b8cb58e77`.**

## 1. The cause, page by page

I read again the walks of the hunt's count that did not move the party: 47 pages since 20 December, those with a lost roll or a refusal too (`spikes/walk-stays-552/list.fsx`). For each: what the storyteller asked for, what the rules refused, what code dropped.

| Asked by the ticket | Pages |
|---|---|
| A move was written, and the rules refused it or a counter shows it dropped | **0** |
| No move among the ops that the page keeps | **47** |
| The place is not known to the log | 0: every one is on the map |

One rule takes a move out and leaves no mark: when somebody stops the party at a job, it stays there (`JobVisit.stopped`, #334). I looked for it on the arrival pages below (`stopped.fsx`): it was at work on **one, quarry 8**. There the repair was told that Istoldry stops them, and its beat walked them away all the same. Whether that answer had a move, the saved page cannot tell. On the 12 others nothing took a move out: the storyteller tells the arrival in its beat and forgets the op. No code sees it: #182's questions are asked only when an answer shows a move that does not land.

By my reading the beat has the whole party there on 13 of the 47:

| Pages | Where to |
|---|---|
| quarry 8, 9, 14, 15; wall 2, 7; `511-stories2` compass 4; `hunt-typed-3` compass 18 | next door |
| quarry 12; `406-dev` bell 7; `393-play` bell 7; `380-head-s3` bell 7 | two steps away, past one place |
| act2 27 | next door, the place told only by its slope |

The hunt had 12. It left out quarry 9 (a refusal on the page) and compass 18 (a talk that was lost, not the walk). In three (quarry 8, 14, 15) the line names a person and not the place.

**A lost roll does not tell it.** On wall 7 one hero slips and both reach the bottom. On quarry 10 one hero slips and neither gets up. Only the beat knows.

## 2. Not again

- #435 asked the player's **line** where it goes, before the page: failed three times. #348 the same for roads.
- #384 (`page-place.md`) asked the finished **page** where they are, with no word of where they were going: a page seldom names its place.
- #544 moved nothing.

New here: the line gives the place, by its name, and the **beat** is asked one thing about it: have they come there? The beat names the place far more often, because the line did. And it is asked before the ops are applied, so jobs, events and people see the right place on the same page.

## 3. The rule

After the storyteller's answer, when it has no move, no new place entered and no fight:

1. **Code** looks for a known place near by that the line names, or where a known person stands whom it names. The match is on names alone, never on words for walking. At most two places. Not in a fight, on a press of the map's button, with captors, when a danger strikes, when somebody stops the party at a job, or when a member is down or held.
2. **One closed question**, YES or NO in both orders: "When this ends, is the whole party at X?" It takes 0.8 of YES in both.
3. **On a sure yes** code puts the move before the other ops, so that what the page tells is told there. Only an op that needs somebody at the old place (a promise, a joining) stays before it.

Anything else is as today. In the saved runs since 20 December 542 of 17,221 turn pages (3 in 100) would be asked.

## 4. The sets

Saved beats, not new ones, by the rule of section 3 (`spikes/walk-stays-552/sets.fsx`, at most three pages of one line, `heldout` left out). `evals/arrivals/`, brief in `reader.md`.

| | From | Items | There | Not there | Unsure |
|---|---|---|---|---|---|
| tune | runs since 20 December; I have read some of them | 296 | 37 | 226 | 33 |
| gate | runs before 20 December, unread by me; two blind readers | 175 | 18 | 141 | 16 |

The readers of the gate agree on 167 of 175; the 8 others are unsure. They are one model. The lines of the test stories come back in both sets. **So do 39 of the gate's beats**, which I saw only after the run: some runs since 20 December play older stories again (`395c-fresh` and others). Section 7 counts without them too.

## 5. Marks, written before any answer

The wording and the limit are set on the tuning set. Then the gate, once.

| | Mark on the gate | Needed |
|---|---|---|
| 1. Harm | of the 141 not there, moved | at most 3 |
| 2. Help | of the 18 there, moved | at least 11 |
| 3. Time | both orders, p95, when one other run may be going | at most 1 s |

The unsure ones are told and not marked. If 1 or 2 is missed it does not land, and there is no second gate.

## 6. The tuning rounds, and what is frozen

Four wordings on the tuning set, 4.9 GPU minutes.

| Run | What it asks | There | Not there |
|---|---|---|---|
| `20261227-200655-552-tune1` | YES or NO; "in it or right at it, and act there" | 11 of 37 | 5 of 226 |
| `20261227-200856-552-tune2` | "in it, at its edge or at its door" | 25 of 37 | 16 of 226 |
| `20261227-201140-552-tune3` | the same, and the heroes are named | 32 of 37 | 23 of 226 |
| `20261227-201351-552-tune4` | four answers: both there, one there, on the way, not there | 32 of 36 | 14 of 163 |

All at 0.8. The last asked only the 226 items that name the place, since those that name a person gave 1 wrong yes in 189 answers.

- **The names were the hole.** "The pair steps into the narrow passage" had 0.00: a pair is not "the whole party" to a reader who does not know that there are two.
- **What is left wrong** is a walk that ends just short of the place ("as they approach the landing, they spot two figures by the pier"), and one hero at a thing beside them that the map counts as a place ("The Crate"). Neither takes the party somewhere it is not going, but both count as harm.

**Frozen for the gate:** the wording of the last round, 0.98 for "both there" in both orders (30 of 36 there, 8 of 163 not there), and one more rule in code: no question when a living hero has no act on the page, since then one goes alone (`*-alone.txt`; found on the tuning set). The marks of section 5 stay. On the tuning set's rate about 4 of the gate's 141 would be moved, so mark 1 can well be missed.

## 7. The gate: mark 1 missed, so it does not land

Run `20261227-201712-552-gate`, 175 items, once. The gate is spent. All runs together: 5.6 GPU minutes of 6.

| | Needed | Came out | |
|---|---|---|---|
| 1. Not there, moved | at most 3 of 141 | **7** | **missed** |
| 2. There, moved | at least 11 of 18 | 13 | met |
| 3. Time, p95 | at most 1 s | 0.29 s | met |

Without the 39 beats that were in the tuning set too: 6 of 116 not there, 8 of 12 there. The mark is missed either way. Of the 16 unsure ones 3 were moved. No limit helps: at 0.98 the seven stand at 0.99 to 1.00.

**The seven, read afterwards by me:**

| | Items |
|---|---|
| The walk ends in sight of the place, and it is where they are going | g15, g69 |
| Next to it, not in it: at the edge of the canal, at the mouth of the stairs, by the stall | g96, g82, g33 |
| They have not set out | g46 |
| Both heroes lie down, and slide off the steps. Play would not have asked (section 3), the set did | g45 |

So in play it would be 6, still twice what is allowed. By the same reading only g46 puts them somewhere they are not close to. That is a softer view found after the answers, and it does not change the mark.

**Nor would it have mended all of the ticket.** Of the 13 pages of section 1 it moves 5: quarry 9, wall 2, wall 7, `511-stories2` compass 4 and `hunt-typed-3` compass 18. Act2 27 stands at 0.93. The three whose line names only a person were not among the tuning items. Such lines did badly: 63 of the tuning set were rightly left alone, but the one true arrival was missed there, and 2 of 3 on the gate. The four that lie two steps away are not asked at all, since the map does not count them as near (`Road.isNear`).

## 8. What this leaves

- **Known now:** the storyteller forgets the op, on 12 of the 13 arrival pages. Naming the heroes in a question about "the whole party" matters a good deal (11 of 37 to 32 of 37, with the wider words).
- **Quarry 8 is another fault,** seen once: somebody stops the party, the log keeps it there, and the page walks it away. A sentence from code, as for the button ("They do not get to X"), could mend it with no model. Not counted, not built.
- **Still true:** the map's button moves them for sure.
- **Not tried, my advice for a next step:** let the storyteller itself say where the page ends, as a closed field in its answer that it must fill in: here, on the way, or one of the places near by. Today a move is an op that it may leave out, and a missing op looks the same as "they stay". `on-the-way-cause.md` weighed a choice on a move that is already written; this one is asked when none is. It changes the schema, so both cassettes, and it can shift other answers (#137). It needs its own marks, a new set (both sets here are read), and more than 6 GPU minutes.

**Repeat it:** build `b8cb58e77`, then `RPGGen.Eval arrivals [--set gate] [--named]`. `spikes/walk-stays-552/`: `list.fsx` (the 47 pages), `trigger.fsx` (how often it would be asked), `sets.fsx`, `alone.fsx`, `stopped.fsx`.
