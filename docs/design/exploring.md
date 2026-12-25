# Exploring leads to nothing (#500)

24 December 2026. Counted offline from saved runs; nothing is built and no GPU was used. Scripts, labels and the readers' answers: `spikes/exploring-500/`.

## 1. The cause

**The dice decide, not the empty place.** I sorted the 62 lines in #481's six exploring stories where the player searches, looks, follows or goes to see.

| The rolls on the page | Lines | Gave something | Vague | Nothing |
|---|---|---|---|---|
| All won | 26 | 23 | 3 | **0** |
| Some won, some lost | 10 | 6 | 1 | 3 |
| All lost | 21 | 1 | 2 | **18** |
| No roll | 5 | 1 | 1 | 3 |

By cause, the 24 lines that gave nothing:

| | Cause | Lines |
|---|---|---|
| (d) | Every roll failed | **18** |
| (a) | No roll, and nothing was there | 3 |
| (c) | One hero won, and the page told nothing | 3 |
| (b) | Something was there and a won or unrolled act missed it | 0 (one of (c) is close: a wounded man) |

**The guess that (a) leads is wrong as the direct cause, and half right underneath.**

- An empty place does not stop a find. On 17 of the 31 lines that gave something, the state had no answer before; a won roll made one up.
- A full place does not save a failed roll. On 7 all-lost lines the state had an answer (a crate, a satchel, a pantry), and 6 gave nothing.
- But on 12 of the 18 failed lines the state had nothing to tell either: the place is a name and a line.

**Two blind readers agree** (98 pages; they did not know the dice). Both say "nothing" on 15 of the 62 lines: 14 had every roll lost. On **all 15**, both say
that failing risked nothing. On 10 of the 15, both say that a good DM would simply tell something plain; on the other 5, one of them does. #481's readers
called 19 of these pages a dead end: 16 had every roll lost.

**Why the page is so empty.** After a failed look both writers are told: "FOUND NOTHING ... Give no new clue, and no hint that there is something to find." Then
they get what is in plain sight: the place's name, its people, things and ways on. Not even its description. So the page fills with wind and dust.

**Older stories say the same,** by a rougher count (did the page make a lasting thing?): nothing on 113 of 163 pages with every look lost, 49 of 159 with every look won
(`281-dev`, `325-dev-new`).

## 2. A won roll told as nothing (#303, #385)

It did not come back; it never fully left. #303 found it on a few pages in a hundred and left it. #385 was about heroes who are down. In #481 it is `greyhollow-outside`
p7 (both readers), `compass-cave` p5 and `bell-water` p10.

In all three the other hero failed a look on the same page, so the "FOUND NOTHING" note was there too. It may spread to the hero who won. This is **not shown**:
only 5 such pages exist since the note went in.

## 3. The cure: a failed look loses the find, not the view

Ryan's "Yes, no clue" stays: a clue still needs a won roll. What changes is that every look answers with something true and plain.

1. **Every place gets four plain details before anyone looks.** Code rolls four different kinds from a table (how it was made, who uses it now, what was mended, what was left
   behind, what is out of place, what it was for ...). The model puts them into words once, behind the picture, and they are kept in the state.
   A place that is known ahead has them before the party comes; a place made on a page has them from the next page.
2. **On a failed look, code hands the writers one or two details not yet told,** in place of "FOUND NOTHING": "They see: ... They do not find anything hidden."
3. **On a page where one hero wins,** the note names only the hero who failed, and says that the other one's look gets its answer.

This is the first step of Ryan's "fractal of detail". A detail is never a clue, a person or a danger, nothing depends on it, and there is no clock.

**Not in this step:** a rolled thing to find in each place (interesting items, #364's table of 89), and events waiting at places (#336). They would make won looks better and
places worth going to. They would not cure this fault, because won looks already give something.

**An even smaller cure to test beside it:** only the note changes, and the model makes up the plain detail on the page. No table and no state. The risk is that
the next look disagrees.

## 4. The test, with marks set now

**Step 1, saved pages. At most 12 GPU minutes.** Three arms: today (head), the note alone (N), the note with rolled details (D). 40 pages with a failed look and
nothing won, and 24 where one hero won and another failed, none from #481's stories. The wording is tuned on #481's 21 failed lines first. Two blind readers.

| Mark | Pass |
|---|---|
| 1. The page gives nothing (both readers), of 40 | at most 8, and at least 12 fewer than head |
| 2. A clue is given or hinted at on a failed look, of 40 | at most 1, and no more than head |
| 3. The page disagrees with the page before or with the place, of 40 | at most 1 more than head |
| 4. A won look is told as nothing, of 24 | at most 1 |
| 5. Median length | within 10% of head |

**N goes in, and no table is made,** if it passes every mark and is within 3 pages of D on marks 1 and 3.

**Step 2, whole stories, only if step 1 passes. About 35 GPU minutes.** Six new exploring stories of 12 turns, head against new, two blind readers, #358's sheet.

| Mark | Pass |
|---|---|
| "An act leads to nothing" (2.42 now) | at least 1.0 lower than head |
| Would play on (2.25 now) | higher than head |
| Contradictions | at most 0.3 higher than head |

Six stories against six can show only a large change. That is why mark 1 asks for 1.0.

**Cost if D goes in:** one more short model call for each new place, behind the picture, so no wait. The note is a prompt change, so `compass` must be recorded again.

## 5. Limits

- One set of player's lines, written beforehand by me. I also made the labels; the readers' own answers are given beside them.
- The readers are models. They agree fairly well on what the page gave (kappa 0.67) and on risk (0.62), and less on what a DM would plainly tell (0.45).
- "The state had an answer" is my reading of the saved state before each page.

## 6. Step 1 as run (written 25 December, before any model call)

The coordinator read this page and agreed to step 1, with the marks of section 4 as they stand and these changes:

- **The note alone is tried first.** If it does the work, no table is made. So the arms are head (v2 `4bad7d8c`) and N. D is built only if N fails the tuning.
- **#499 comes in,** since it is the same note: mark 6, **"something already found is undone": 0 of 40.**
- **The pages** (`sets.fsx`, drawn by code, seed 500, `sets.tsv`): 40 with a failed look and nothing won, of which 20 look again at something an earlier
  won page told of; 24 where one hero won a look and another failed one. No line of #481's or of #382's sets. The dice are the saved ones, and both builds put
  their note in all 64 requests (checked with no model). A page whose dice change in play is left out of both arms and counted.
- **Tuning:** the 19 lines of #481 on which the note is given, by N alone, read by me against the saved pages. At most two rounds of wording.
- **Two blind readers,** after 01:20 UTC, get both arms shuffled and unnamed.

The note now names the hero who failed, gives the place's description with its name, asks for one or two plain details of what was looked at, and says that what was
found stays as it was.
