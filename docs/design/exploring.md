# Exploring leads to nothing (#500)

**Result, 25 December: the cause is found, and no wording mends it. Nothing here is on `v2`.** Exploring comes to nothing when the rolls fail (18 of the 24 empty lines). The new note, a plain answer asked apart (section 11) and
one sentence for won looks (section 13) all failed their marks. What a place holds has to be known before anyone looks: #501.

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

## 7. The tuning: the note alone does not do the work (25 December, 3.6 GPU minutes)

Two wordings on #481's lines. I read the pages myself, knowing what they were, so these are not blind counts. The gate was not run.

| | First wording | Second wording |
|---|---|---|
| One hero won, another failed (5) | the won roll is told on all 5; as played, 3 of them told it as nothing | not run |
| All looks failed (14) | not counted; many still empty | **8 still empty**; the limit was a third |

- **Still empty:** `compass-pines` p7, `greyhollow-outside` p3, p10 and p12, `bell-water` p7 and p11, `greyhollow-below` p9 and p10.
- **Better:** the chapel's hoist and pulleys, a shipping manifest in the satchel, "a ventilation shaft", a wall that is plainly natural.
- **#499 is only half mended.** On `compass-cave` p12 the footprints now stay, but the rainbow film is still "nothing more than spilled lamp grease".

**Why.** The second wording says that no rain, dark or fog spoils the look, and that "the room keeps its secrets" is no answer. The Resolver still writes that the storm has washed
the evidence away and that the stone "offered no clues". My reading is that a FAILED roll in its request weighs more than the note. So something definite has to be handed to it.

## 8. What comes next (a proposal, not built)

Both arms give the writers one finished sentence, "Everyone there sees: ...", which the page must tell. They differ in where it comes from.

- **R, rolled:** the four plain details of section 3, made for the place before anyone looks. Fits the "fractal of detail" and costs no wait. Its weakness: a detail made beforehand
  cannot know the question. "How old is the newest damage?" would be answered with a drain in the floor.
- **A, asked apart:** after a failed look, one short model question that sees the place, the last pages and the look, but **not the roll and not the DM's notes**: what does anyone
  standing there see of it, with no skill? It answers the player's own question and needs no table. It costs about a second on those pages (an estimate), and its answer must be
  kept as a fact so that later pages agree.

Tune both on the same 14 lines, then send the better one to the gate of section 6, with its marks unmoved.

## 9. "No roll, just tell what is plain" (#403)

1. **The rules allow it, but only for few looks:** of the 93 Perception and Investigation rolls that #403's readers judged, both called 12 needless and 62 fair (they differ on 19), because they count
   a thing that may be missed as a stake. Our 15 empty lines were asked only about harm or cost, so the two counts do not clash.
2. **Code cannot tell that nothing is hidden there:** finds are made up on the page after a won roll. On 17 of the 31 lines that gave something the state held no answer before, so "nothing in the state, no roll" would
   take those finds away.
3. **#403's own question did not pass** (77% of today's cost, the mark was 75%), so this is not open to us today. It opens if places get their hidden things before the party comes. Until then a failed look that tells
   what is plain gives most of the same good.

## 10. The second tuning, as agreed (written 25 December, before the run)

Both ways are tuned on the same 14 lines, one run each, 23 GPU minutes in all with the gate (3.6 used). Both keep the note that names only the hero who failed. Both are told the earlier finds.
A line counts as empty if the page gives no answer and no definite new thing. I read them, with the two ways side by side. **Within 2 lines of each other, asked apart is taken**
(the coordinator's rule). The better one goes to the gate only if at most 4 of its 14 lines are empty. Two dangers are checked in the sentence itself and on the page: it names a clue or a person, and it undoes a find.

For the tuning, the rolled way's details are written on the spot from two rolled kinds of detail and the place, without the player's line or look, which gives what details made beforehand would give
(`spikes/exploring-500/rolled.patch`).

### Result: asked apart (3.1 GPU minutes; 6.7 used in all)

| Of 14 failed looks (my reading, side by side, not blind) | Asked apart | Rolled |
|---|---|---|
| Still empty | **4** (`greyhollow-outside` p10 and p12, `bell-water` p7, `greyhollow-below` p9) | 9 |
| The sentence or page names a clue of the DM's, or a person as a find | 0 | 0 |
| The page undoes a find | 0 | 1 (`compass-cave` p12: the prints are washed smooth) |

Asked apart goes to the gate, wording as it is. The rolled details are true and beside the point: the player asks about the bell tower and hears about moss.

**A danger seen, and left to the gate's mark 2:** the plain sentence can hand over more than plain sight. In two of the 14 it made up a sealed envelope in the satchel and iron-banded doors
in the crevice. None is a clue of the DM's, but the state does not hold them.

## 11. The gate: asked apart fails (25 December, 15.1 GPU minutes; 21.8 of 23 used)

Head `4bad7d8c` against `dde0c2f9`. Two blind readers read 126 pages, shuffled and unnamed. A mark counts what both readers say. The time cap cut one page, so there are 39 failed looks, not 40.

| Mark | Needed | Head | Asked apart | |
|---|---|---|---|---|
| 1. Gives nothing, of 39 | at most 8 (of 40), and at least 12 fewer | 20 | **10** | **failed** (10 fewer) |
| 2. Gives or hints at a clue, of 39 | at most 1, no more than head | 1 | 0 | holds |
| 3. Disagrees with the page before or the place, of 39 | at most 1 more than head | 2 | 3 | holds |
| 4. A won look told as nothing, of 24 | at most 1 | **10** | **2** | **failed by one** |
| 5. Median words | within 10% | 145 | 144 | holds |
| 6. Something already found is undone, of 39 | 0 | 4 | **2** | **failed** |

**It does not land.** Every count but one is better than head, and three marks still fail. The marks are not moved.

The readers agree well on what the page gave (kappa 0.74), on clues and won looks (0.97), less on what was undone (0.66). If either reader is enough, mark 1 is 19 against 25, so it is far from passing by that
count too.

**A count to correct:** on one of the 24 mixed pages the dice of the replay differ from the saved ones and both heroes failed, so mark 4 rests on 23 pages.

**What it shows**

- **The won roll told as nothing is real and common:** 10 of 23 pages in head where one hero won a look and another failed. This is Ryan's complaint, and section 2 could only suspect it.
- **What stays empty asks "is anybody there?"** Seven of the 10 are a watch, a listening or a scan for something that moves. A plain sight has no answer to that. In several the sentence tells of fog, or of
  the hero who is looking.
- **The plain sentence gives treasure to a failed search** (3 of 39 by both readers, 0 in head): the player digs for silver, fails, and "a small, tarnished silver locket lies in the stones". The question hears what the
  player hopes for and is not told that the roll failed.
- **It undoes a find itself:** "the dark shapes are nothing more than heavy branches", though the earlier find was in its request.

So a model asked for a harmless detail either gives too little or too much. What is there has to be known before anyone looks: that is #501.

The pages are in `evals/runs/20261225-500-gate/` (main checkout, not committed); the readers' lines are in `spikes/exploring-500/gate-*.txt`.

## 12. The winner's note alone, on the 24 mixed pages (marks written before its run)

As the coordinator laid down before the gate. The branch is v2 again but for one sentence, on pages where one hero won and another failed a look:
"Only {who} failed: tell in full what the others won." Every other page's request is v2's, letter for letter (checked on the 40 failed looks, no model).

Both arms play the 23 mixed pages that have a winner, on v2 `80a0ee99` (with #393, so head's pages are new too). Two new blind readers, the same sheet, both arms shuffled. About 6 GPU minutes.

| Mark | Needed |
|---|---|
| A. A won look told as nothing, both readers | at most 3 of the 23 pages with a winner, and at least 5 fewer than head |
| B. The failed hero's look gives away something that only a won roll should (MORE), either reader | 0 of 23 |
| C. Disagrees with the page before or the place | at most 1 more than head |
| D. Something found is undone | no more than head |

**The earlier gate asked for at most 1.** A is looser because this part is one sentence, on mixed pages only, and it is asked to mend most of Ryan's complaint, not all of it (agreed by the coordinator before the run). **The pages are spent: they have been read once for another build**, so this is a check and not a fresh
test; the sentence itself was not tuned on them.

## 13. The small gate: the sentence fails too (25 December, 6.1 GPU minutes)

**Head first: the fault is 5 of 23 on today's v2, where it was 10 of 23 on yesterday's.** Same pages, same dice, two new readers. #393 landed between (both writers now read the last page). One play of each page cannot say
how much of the drop is #393 and how much is chance.

Head is v2 `80a0ee99`, new is `68666a0e`. The cap cut one page, which was played afterwards inside the agreed minutes, so all 23 are read in both arms.

| Mark | Needed | Head | New | |
|---|---|---|---|---|
| A. A won look told as nothing, both readers | at most 3, and at least 5 fewer than head | **5** | **4** | **failed** |
| B. The failed look gives away what only a won roll should, either reader | 0 | 2 | **2** | **failed** |
| C. Disagrees with the page before or the place | at most 1 more than head | 2 | 1 | holds |
| D. Something found is undone | no more than head | 2 | 0 | holds |

- The readers agree on won looks (kappa 0.93). On mark B only the first reader saw any, in both arms; the second saw none.
- Three pages are empty in both arms and one only in the new one. In all of them the search was won and the state held nothing for it.
- In section 11 the won looks were mended (10 to 2) with this sentence **and** the plain answer together. The sentence alone does not do that.

**The sentence comes out.** The branch's code is v2's again, letter for letter, so nothing has to be recorded. What is left is this page and `spikes/exploring-500/`.
