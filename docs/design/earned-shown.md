# A proof: an earned truth that the party finds, with nobody there to tell it

**Stopped on 25 December: the model cannot write proofs. 0 of 40, then 10 of 40 with the one rewording; 32 needed (last section). Not in v2's code.**

25 December, on paper: no code, no GPU. Next try for #380 (coordinator's yes). It replaces the half page written for #507; that one was tied to #507's step B, which failed. #507 is in v2 all the same, by Ryan's word.

## Why

Saved runs since 23 December, no model (`spikes/earned-507/lone.fsx`): **179 truths were earned with nobody there who could talk.**

| In the next pages, before anybody is met | |
|---|---|
| Within 2 pages a look that no roll failed | 58 of 163 |
| Within 8 pages | 44 of 80, and 39 of them still at the place of the earning |
| 8 pages, no such look, and nobody met | 30 of 80 |

So the most that a proof can reach is about 55%. The rest stays untold, and may: big things can be missed. These are scripted players; a slow explorer looks more.

## What is there without #507's step B

Already in v2: `Notebook.waiting`, the told question behind the page, the lore that waits, the question to a person. **New: only the look.** Nothing below needs the part of #507 that failed.

## How

1. **Written behind the page**, in hidden time, when a truth has been earned, waits, and nobody there can talk. One call. It picks, then writes at most two sentences:
   - **where it is:** a closed list from code: this place, and the things in it that are not the party's.
   - **what it is:** `Thing` (the thing itself, or what is left of it), `Writing` (its words, quoted) or `Act` (it happens in sight, done by a creature or a thing). No voice behind a door: whoever speaks there could be asked.
2. **It fits and is new.** Code refuses words that name a hero, that share five words in a row with a clue of this truth, found or not, or that name a person who is not there. Then two closed questions, each in both orders: would a reader who sees only this know the truth? Could it be here, by what the last page says? A no: one more try, then none, and the truth goes on waiting. A clue points to the truth and may not state it; a proof must state it. That is why #486's fault (8 of its 13 bad clues gave the secret away) does no harm here.
3. **It is found by a look only.** After the dice: a Perception or Investigation check that succeeded, or a look that needed no roll (one closed question). **A failed look finds nothing** (#382), and that page's note also leaves out the list of earned truths, which v2 leaves in today.
4. **The page shows it.** The note then holds the proof and not the truth. No hero thinks or concludes. Code adds a `Writing`'s words if the page dropped them. The told question reads the page. Not told: it stays, for one more look.
5. **It heals itself.** It belongs to the truth and not to the place. The player has not seen it, so when the party leaves, or its thing is destroyed, it is dropped and written anew where they are, at most three times a truth. If they meet somebody first, that person can tell it, as now.

Nothing comes to the player, no page points at it, and the interface shows nothing (the DM screen keeps it behind the spoiler toggle).

## With #469 C (`event-one-thing.md`): one mechanism, two sources

Both have a truth of the notebook that is earned, waits, and comes out inside a page that answers the player. The ways out are one list, and code picks at most one for a page:

| Way out | A cause (#380) | A lead (#469) |
|---|---|---|
| A person is asked | #507, in v2 | the same |
| A look that did not fail | a proof | the lead itself: it is one plain sentence and needs no proof |
| Untold for three pages, then a quiet page: "somebody or something here lets it out" | **no** | yes |

The last row differs on purpose. Without its lead an act stands still. A cause may be missed.

**My proposal: I build the ways out** (`Truths.fs`, the note, the look, and #469's quiet line in its own words). **Session 7b1623e6 keeps the event and makes the lead an earned truth.** Its marks E do not need my part; its marks L do. The quiet line does not depend on the proof, so it is built even if step P fails.

## Marks, set now, before any code

**Step P, the proofs alone.** 40 lone truths from saved runs, 15 of them #380's causes, with their last page. Two blind readers see that page and the proof, and write who or what it is, and why. Two others match this with the truth, with decoys among them.

| | Mark | Needed |
|---|---|---|
| P1 | The proof gives the truth, all four; no proof counts as a miss | 32 of 40 |
| P2 | It says what somebody thinks, or goes against the page or the truth, either reader | at most 1 |
| P3 | It only says a clue of this truth again, either reader | at most 2 |
| P4 | `Writing` | at most 20 |

**Step S, in play.** 40 other lone places, a line that looks and a line that does something else, head and new: 160 pages.

| | Mark | Needed |
|---|---|---|
| S1 | Told on the looking pages with no failed roll, both readers (25 such pages, or it is not scored) | 80%, and 30 points over head |
| S2 | The page says what a hero concludes, either reader | at most 2 |
| S3 | A page with a failed look tells it | 0 |
| S4 | The other 40 pages tell it | at most head + 3 |
| S5 | Another hidden thing told; a page against the page before; failed turns | at most head + 2; head + 2; 0 |

One rewording, after P only. A miss after that ends it. Then, on a new yes, #380's own play test with the same marks N1 to N5.

**GPU:** P about 5 minutes (10 with the rewording), S about 20.

## Odds (guesses, written first)

- **P1: a little better than even.** Of 40 lone truths I sorted myself, 22 can be seen as a thing or an act ("the bell has been hollowed out"), 13 need a writing ("the inspector takes bribes"), and 5 are hard to show at all ("the warmth is the life-force of a trapped entity"). Those 5 leave room for three more misses.
- **S, if P passes:** about 6 in 10. S1 needs every step to work: the look seen, the proof kept by the page, no thinking.
- **Both: about 1 in 3.** Then #380's main mark is about even, against 1 in 10 today.

**Doubts.** The proof is one more text call for each lone truth. An `Act` may start a scene of its own; it is told to end in sight, not to come nearer. Letters that explain everything are a cheap trick: P4 only bounds them.

## Step P, frozen before the run (25 December)

Yes to build and run it (coordinator): 5 GPU minutes, 10 with the one rewording. Not in play: the plot step does not call it.

- **Built:** `Core/Proofs.fs` (what code refuses), `ProofPrompts.fs`, `ProofStep.fs`, `Schema.proof`, five tests. Three changes to the plan above: the writer may answer that nothing there can show it, and then it is not asked again; a `Thing` or an `Act` may not copy five words of the truth, or it would state it and not show it; only an `Act` is refused for a person who is not there, as a letter may name who wrote it.
- **The starts:** `spikes/earned-shown/a.json` (40) for the run and `b.json` (40) for the rewording only, so a rewording is never tested on the truths that it was written from. 261 lone truths; the 40 that I sorted for the odds are out (3 of them are the smoke test); one of each group that says nearly the same (`freeze.fsx`). 148 were left.
- **Fewer of #380's causes than I wrote:** 15 exist in all and 12 were left, so 6 in each set and not 15. They are reported apart, and too few to say much.
- **Readers:** finds, one on Opus and one on Sonnet. The same pages **without** a find, two others, as a floor: the page alone may give the truth. Then one on each model matches all four answers with the truth, 20 decoys among them. Briefs and card maker: `reader-*.md`, `sheets.fsx`.
- **Counting:** P1 needs SAME from both matchers for both readers' answers. No proof is a miss. P2 and P3 count a proof that any reader marks. The floor has no mark; it is reported beside P1.
- **The matchers:** each may call at most 2 of the 20 decoys SAME. One who calls more is replaced once.
- P1 to P4 stand as set above.

## For step S: a look must not become a find (the coordinator's question, 25 December)

Counted on the saved runs since 23 December, no model (`spikes/earned-shown/looks.fsx`). The rule is played over the saved pages as if every waiting truth had a proof, so these are the most finds there can be.

| Looks outside a fight that no roll failed | 4,222 |
|---|---|
| Somebody is there who can talk: no proof is offered | 1,531 |
| Nobody there, **a proof to be found** | 269 |
| Nobody there, **nothing to be found** | 2,422 |

So one look in 16 finds a proof at most, and nine in ten of those made alone find nothing. (Another 3,269 looks failed.) But after a truth is earned alone, the *next* good look always finds it, whatever it was aimed at.

Changes to step S, before it is asked for:

- **S1 counts only places where a proof waits.** It says nothing about other looks.
- **S6, new: the looks with nothing to find stay plain.** By a test: with no proof waiting, the request to the storyteller is word for word today's. On 20 such looking pages in the new build, readers mark any page that settles a hidden truth: at most head's count + 1.
- **The look must be aimed at it.** The closed question asks whether the player's words look at, search or read the place or thing that holds the proof, not only whether they look. Ten more lines look at something else while a proof waits (S7): told on at most 2 of 10.

## Step P, first wording: missed (25 December)

**P1: 0 of 40, 32 needed.** Smoke 0 of 3. No proof got past the check, so no reader was asked. 1.4 GPU minutes. Data: `spikes/earned-shown/step-p/`.

73 tries: 65 refused as "a reader would not know the whole truth from it"; in 8 the writer said that nothing there can show it, and yet wrote something. I read all of them, and the refusals are mostly right. The faults:

1. **It writes one more sign.** Glows, pulses and liquids that "match the rhythm": 'violet light flickers in time with the vibration' for "the runes are seals holding something back".
2. **It shows the thing without the point.** A bell in the sludge, for "the bell was taken to pay a debt". Who, whose and what for are missing.
3. **It hardly ever takes a writing** (2 of 73), also where the truth is a plan, a debt or a name, which no thing can show. My words told it to avoid them.
4. Two or three that would do were marked as nowhere ("a suit of plate armor strides upward", with no head).

**The one rewording**, for set B: say things by their plain names; show who or what and what for together; a plan, a name or a past deed needs a writing; one example of a sign and a proof, from a world that is in no set; and the check asks for the heart of the truth, as the matchers' brief does. Same marks, P4 too. **My odds that it reaches 32: about 1 in 20.** It is run because it was agreed, and costs 2 minutes.

## Step P, the one rewording: missed, and proofs stop here (25 December)

**P1: at most 10 of 40, 32 needed.** 10 truths got a proof past the check; the other 30 count as misses whatever a reader says, so no reader was asked. P2 and P3 were not judged. P4 (`Writing`, at most 20): 9 of the 10. #380's causes: 2 of 6. 1.8 GPU minutes, 3.2 in all with the first wording and the smoke test.

75 tries (`step-p/b.jsonl`): 62 refused because a reader would not know the truth, 2 stated it, 1 repeated a clue, 10 kept.

**Is the check too strict?** Partly, by my own reading, not blind: about ten refused ones would do ("a scavenger sits on the ledge, dropping a tin cup into the pit to hear the bottom"). Even with all of those it is about 20 of 40.

**Why it fails:**

- A writing is what works, and it explains too much: a brass plate on a sentry that says how all sentries are powered. That is the cheap trick that P4 was there to stop.
- Seen things stay signs, also when told to be plain. Of 52 things and acts that it tried, one was kept; of 23 writings, nine.
- Many of the plotter's truths are hard to show at all ("feeding on the echoes of loud noises"). A proof made afterwards cannot mend a truth that was not made to be shown.

**So:** no step S, and no look that finds a proof. v2 stays as it is: a person tells an earned truth when asked, and one that nobody can tell waits. #469's quiet page, where a lead may come out unasked, does not rest on a proof. It waits for #469 C: its told checks failed the same day, and by the decision after that the event is given once and its lead still waits as an earned truth. Nothing of it is built. The writer, its check and tests are on the branch `claude/earned-shown-380` only; `write.fsx` needs that branch.
