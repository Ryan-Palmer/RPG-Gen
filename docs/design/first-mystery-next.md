# The first mystery, asked after (#380): the next test

25 December. Marks only: nothing is run or built. `first-mystery.md` has the design (arm C) and why its play test failed.
**It runs only when #507 has passed its own step B and is in v2, and after a new yes for the GPU.** Arms: `head` is v2 then; `C` is `claude/truth-380-call` with that v2 merged in.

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
