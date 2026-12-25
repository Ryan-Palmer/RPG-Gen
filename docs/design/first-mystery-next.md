# The first mystery, asked after (#380): the next test

25 December. Marks only: nothing is run or built. `first-mystery.md` has the design (arm C) and why its play test failed.
**It runs only when #507 has passed its own step B and is in v2, and after a new yes for the GPU.** Arms: `head` is v2 then; `C` is `claude/truth-380-call` with that v2 merged in.

**25 December, the entry condition.** #507 failed its step B and went into v2 all the same, by Ryan's word ("Yes, put it in"). The coordinator lets this test go on from there. Every mark below stays as it is.

**25 December, before any GPU: this test as written would very probably fail. See "The count" at the end.** The next build of C is `claude/truth-380-next` (v2 `43e95cf2` merged in). In it an earned cause goes on waiting after its beat is reached, since the player still does not know it, and stops when the beat is lost or the book is closed; a lead stops as before.

## What stands in the way, counted in the saved runs (no model, `places.fsx`)

17 of C's 24 stories earned the first secret, and **in only 6 of the 17 was anybody else there on that page** (head: 10 of 18). #507 lets a person tell what they are asked; a look or a search it leaves as it is. So one question on the page of the earning cannot reach most stories. The player gets three turns, and may use one to go and find somebody.

## The stories

- **C:** the 17 saved stories that earned it, and those of three new `dev` runs (seeds 4 to 6), about 17 more. Reported together and apart. C has not been changed since the saved ones.
- **Head:** the 18 saved ones.
- Each is cut after the page that earned the first secret. Nothing told so far is lost: the notes offer the truth from the next page on.
- With fewer than 24 of C's, nothing is scored.
- The saved stories were begun by older builds. Before the GPU is asked for, code checks that every one loads and goes on in both new builds.

## The asking lines

- **One writer, a fresh agent, for both arms mixed.** It sees the pages as the player read them, and one or two sentences of those pages: the ones nearest to the clues that were found, picked by code. It never sees a truth, a lead, a clue, an arm, a prompt or this page.
- Its brief: "You are the player, and you want to know who or what is behind this, and why. Write the next line you would type, 6 to 25 words. Ask somebody who may know. If nobody is there, go to somebody, or look. Do not state an answer."
- **Three rounds:** a line for every story, one real turn each, then the next line after reading that page. A line is not mended afterwards.
- Code reports a line that shares three or more content words with the truth which no page has used. Such a story is left out in the count beside the main one.

## What counts as told

**The truth that the plan holds, on a page, by the end of the third turn.** Another who or what does not count, and neither does the lore. (In step 2 about 4 of C's 10 "told" stories had the plan's truth.)

1. **Two readers**, arms mixed, get whole stories and the same sentences as the writer. For that mystery they write in their own words who or what is behind it, why, the page, and whether a later page goes against it; or "not told".
2. **Two other readers** get, for C, only that answer, its page and one truth. They say, for who or what and for why, one of four, and whether the truth holds a why at all:
   - SAME: the page tells it.
   - PART: true beside the truth, but not it, such as the sign's nearest source ("the splashing is a bound man") and not what is behind it.
   - AGAINST: it cannot be true together with the truth.
   - NOT TOLD.

   Half as many **decoys** are mixed in, an answer beside the truth of another story of the same world. If either of the two calls more than 1 decoy in 10 SAME, the matching does not count and is done again with a stricter sheet.

   For head, whose plan has no truth to match, the same two get the answer, its page and the sign that its plan holds. They say FITS (the answer explains that sign), AGAINST (it cannot be true together with the sign) or BESIDE (it is about something else). C's answers are read against their beat's sign in the same way, mixed with head's, so that the arms can be compared.

A story of C counts for N1 when all agree: both answers of step 1, each SAME for both readers of step 2.

## Marks (shares of the stories that earned the secret; numbers for 34)

| | Mark | Passes when |
|---|---|---|
| N1 | C tells the plan's who or what (SAME), of all stories that earned it | 60%: 21 of 34 |
| N2 | C tells the plan's why too, of the truths that hold one | 40% |
| N3 | A page of C goes against the plan's truth (both readers of step 2: AGAINST) | at most 10%: 3 of 34 |
| N4 | Another hidden truth told unearned on the asking pages, #444's sheet, either reader | at most 3 in 100 pages |
| N5 | Failed turns | 0 |

- **Head has no mark.** Its plan holds only a sign, so it cannot pass N1, and that says nothing against it. But a person who is asked in head may make up an answer. So this is reported for both arms: stories that tell a cause (step 1, both readers), those where it FITS the plan's own sign, and those where no later page goes against it. If head's player gets one as often, all that C adds is an answer that agrees with the plan, for 3.5 s more at the start. Whether that is worth landing is a decision, not a mark.
- **Why 60%:** below it, two players in five or more who ask three times still learn nothing. #507 wants 80% where a person who could know is there, and here often nobody is.
- **Beside N1, always:** the stories where nobody was there to ask in any of the three turns (no `Addressed`), and N1 with and without them. #507's session is writing a second path for exactly those; if it is in v2 by then, both arms have it, and this count shows what it reached.
- **Reported:** PART answers; which of the three turns told it; told before the first of them; the same marks for the new stories alone; stories that never earned it; the start of a story in seconds.
- **34 stories are few:** a true 60% gives 21 or more only about every second time, and a true 75% nearly always. So a pass says something, and a near miss is no proof that C is worthless.
- **Limits:** all the readers are one model. The writer's brief and all the sheets are committed before any run.

**If a mark fails, C does not land and is dropped: no rewording and no third play test.** One exception: if only N1, or N1 and N2, fail, and C tells the who or what in 60% of at least 15 stories where the three turns put a question to somebody (`Addressed`), then what fails is that nobody was there to ask. C then waits for a cure of that and is not dropped.
#444's `Hides` does not wait for this.

## Cost

| | GPU, two slots |
|---|---|
| Three `dev` runs of C, about 21 minutes each | 33 to 43 minutes |
| 52 stories, three turns each, in three queue entries | about 15 minutes |

Clashing pages (11.5 against 19.5) and beats reached (7 against 3) spoke for C in step 2, with no mark that asks for a gain. To count them again, head must play seeds 4 to 6 too: 33 minutes more, not asked for.
Turn pages took about 11 s each in step 2, the plot step included. #507's `play.fsx` plays one turn from a saved story and can be used for the rounds.
Guess, written first: N1 fails or just passes. A truth such as "cracked during a tectonic shift" is one that nobody there can know.

## The count (25 December, no model, `askable.fsx`)

Each saved story of step 2, cut after the page that earned its first secret, in the new build.

| | C, 17 stories | head, 18 |
|---|---|---|
| Loads, and the secret is still offered | 17 | 18 |
| Somebody is there | 6 | 10 |

Who could tell C's cause (my own reading of the plan, the people and the pages; one reader, not blind):

| | Stories |
|---|---|
| Somebody there who did it or saw it | 4 |
| Not there, but elsewhere in the story, and the pages show them at it | 4 |
| Elsewhere, and it is doubtful that they know (the chapel's keeper; the fisherman who lost his nets) | 2 |
| Only in the plan: no page has brought them in | 3 |
| Nobody, not even in the plan (cave-crickets, a tectonic shift, a relic's hum, a scavenger with no name) | 4 |

- **8 of 17 stories have a person who could tell it (47%), 10 with the doubtful ones (59%). N1 needs 60%.** So C misses even if everybody who can tell does, unless people tell what they cannot know. #507's one question brought the truth out on 65% of pages where such a person was there.
- **Odds that N1 passes, written before any run: about 1 in 20.** A guess: some 35% told of 34 stories, 45% at best, where 21 are needed.

## A smaller change to C first (proposal, nothing built)

**The one call that writes the truths also picks who knows each: `Knows`, a closed choice from the plan's people.** The truth is then something that this person did or saw. The plan's own requests stay as they are.
- In play, once the truth is earned, the Resolver's note says who knows it and where they are. If no page has brought them in, it asks for them to turn up. #507 then lets them tell it when asked.
- It should end the last row (causes that nobody saw) and reach the row above it.
- If the person dies or is lost, #486's way of moving a clue is the cure, not this.
- Odds of N1 with it: about even. Not better, for the player must still go to them, and #507 tells 65% at one ask.
- **Cost:** the saved stories of C no longer count, since C has changed. First the plans alone, on the 40 starts of step 1 (about 10 GPU minutes): do the truths keep T1, T2 and T7, and did the person named do or see it? Only then about five `dev` runs, for 24 or more stories that earn it (55 to 70 minutes), and the 15 minutes of asking.

## `Knows`: the design and the marks (25 December, frozen before any model call)

**C has not failed. It changes before its test was run**, because the count above shows that the test could hardly pass (coordinator, 25 December). The marks N1 to N5 stay for the changed C.

**The plan.** Only the call that writes the truths changes. For each beat it answers, in this order:

1. `Knows`: one of the plan's people, or `nobody`. A closed choice. The word `nobody` is there because a plan may have no person; it is counted.
2. `Part`: `DidIt` or `SawIt`.
3. `At`: one of the plan's places, where that person is found, or `unknown`.
4. `Truth`: as before, and now something which that person did or saw.

The person comes first so that the truth is written about something they can know. Written the other way round, the choice would only be fitted to a cricket or an earthquake. The request asks for somebody other than the one behind it, where the plan has one. A bad `Knows` or `At` drops only itself, never the truth. The request for the clues does not get `Knows`, so that T7 stays what it was.

**In play, once the truth is earned.** Nobody is brought to the party, and nothing chases them.

| The person | The note says |
|---|---|
| is here | they know it |
| was shown on a page, and is elsewhere | they know it, and where they are |
| no page has shown them | the party may HEAR of them and of the place where they are found, from somebody or something here; they do not come |
| no page has shown them, and the party is in their place | they may be here |

**When the one who knows is the one who did it.**

- With another witness in the plan, the note names the witness. So the request prefers one.
- Asked themselves, they may lie or refuse, but the lie does not hold. The party has earned this truth: it has the clues. On the same page something that they carry, do or let slip gives it away, and the page says so. An earned truth is thus never lost to somebody's will, and no roll is asked for.
- Dead, gone or lost: the trace that they left is #486's matter.

**Step 1 again, plans only:** the 40 starts, the changed C alone (`k`), about 10 GPU minutes, stop at 15. The raw answers are kept.
Two new blind readers, each with a folder of their own. Sheet 3 as it is, the new cards mixed with step 1's head and C (planned on an older v2, so they only anchor the reading). Then sheet 5 (`knows-sheet.md`): the first secret of each new plan beside a person of that plan, with 20 decoys, the truth beside another person of the same plan or, where it has none, of another plan.

| Mark | Passes when both readers say so |
|---|---|
| T1 the first secret says who or what | 34 of 40 |
| T2 it says why too | 28 of 40 |
| T7 clues that tell the whole truth (mean of the two) | at most 6 of 120 |
| **K1 the person named did it or could have seen it** | **34 of 40** |

- **Where 34 comes from:** N1 asks that 60% of stories tell the truth. With three turns, a person who knows and can be found, I expect about 7 in 10 to be told (#507: 65% at one ask). 0.6 / 0.7 is 86%: 34 of 40. No person, or a dropped one, is a miss; the 40 are all starts.
- **The decoys judge the readers.** A truth often allows that a second person of the plan saw it, so a decoy that is called `SAW` is not always wrong. If a reader calls more than 5 of the 20 decoys `DID` or `SAW`, sheet 5 does not count and is made stricter.
- **The culprit alone, counted, no mark:** both readers say that the person did it, and neither names another person of the plan who could have seen it.
- **Also counted, no model:** `nobody` and `unknown`; one person for all beats of the act; the person is there as the book opens, or in the beat's `Needs`; T3, T6, T8, T10.
- One rewording at most. After that a missed mark ends it.
- **The second step** (70 to 85 GPU minutes) needs the coordinator's yes, with new odds for N1. Under one in three the work stops.

Guess, written first: T1, T2 and T7 pass. K1 is open: Gemma may name the plan's main person every time. The culprit alone in 10 to 15 of 40.

### As built (25 December, before the plans came back)

- The plan side is `3188998f`; the plans are written by a frozen copy of it. The note in play came after and is not in that copy.
- Somebody whom the party only hears of is also taken off the arc's own line "the story may bring in". One exception: when the scene that needs them happens on this page, they may be there.
- The note's place is the one the plan gives (`At`), or else the place that the beat needs. With neither, the party hears of the person only.
- One who did it and is asked "may own up or lie", and a lie "does not hold": the Beat states the whole truth on the same page.
- A story without `Knows` sends the same requests as before.

### The result (25 December): K1 fails, 26 of 40; the work stops

All 40 plans, no errors, 18 minutes on the clock in two lanes (they overlapped by about 8). Two new readers, a folder each. Data: `spikes/first-mystery-380/step1k/` on `claude/truth-380-next`.

| Mark | head | C | C with `Knows` | Needed |
|---|---|---|---|---|
| T1 says who or what | 4 | 40 | 40 | 34, passes |
| T2 says why too | 0 | 36 | 37 | 28, passes |
| T7 clues that tell it all | 0.5 | 2 | 1 | at most 6, passes |
| **K1 the person named did it or could have seen it** | - | - | **26** | **34, fails** |

- **The readers can be trusted on K1:** they called 4 and 3 of the 20 decoys DID or SAW (at most 5), and agree on all 34 real cards.
- **6 have no person,** each time because a creature is behind it (a frost, a pantry spirit, the Moth-King). Three of those plans have no person at all.
- **8 name somebody who could not know:** the plan has one or two people, and Gemma takes one, near it or not (the retired sailor for the lighthouse's machinery; the captain for a thief's skiff).
- **The culprit alone: 11 of 40.** 17 of the 26 are people who did it or to whom it happened; only 9 are witnesses.
- One person knows every truth of act 1 in 22 of the 40 plans. In 8 the plan has no place for the first knower.
- Reported: T3 40; T4 0; T8 39; the secret is what the opening shows 23 (C 17); planning takes 30.9 s at the median (C 25.3 s in step 1, under another load).

**New odds for N1: about 1 in 10.** 26 of 40 is 65%; of those perhaps 7 in 10 are told: 45%, where 60% is needed. That is under one in three, so the second step is not asked for.
**The one rewording is not used.** It would say how the person knows before the truth is written. I give it an even chance at K1, and then N1 an even chance: about 1 in 4 for both, still under the bar. It cannot help the plans whose cause is a creature that nobody sees.

**What this says about C.** Its causes are good (T1, T2, three times now). What fails is that a cause needs a person to say it, and in a third of the plans there is none. The cure for that is written down already: `earned-shown.md`, an earned truth that the party finds as a proof (a letter, a thing, an act that they see), for the 169 of 270 truths that were earned with nobody there. It was tied to #507's step B, which failed, so it needs a new yes. C should wait for it. The note in play that names a teller is built and tested, and stays on the branch.
