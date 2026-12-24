# Where long stories lose the thread (#368)

Sections 1 to 3 were written on 23 Dec, before any story was read for this ticket.

## 1. Stories

`spikes/long-read-368/stories.txt`: 27 saved eval stories (R01 to R27) of 24 to 60 turn pages, built 18 to 22 Dec: five
soak stories and ten `long` stories of 22 Dec, three 45-page stories and nine 60-page stories of 18 Dec. None is a
story of Ryan's. `spikes/long-read-368/digest.fsx` writes each one out for the readers (no model): the pages, the log,
what the storyteller is shown for each page, and the world after each page. What is shown is built by today's code, not
by the build that played the story.

## 2. The counting rule

A **contradiction** is a statement on a page that cannot be true together with

- **P**: what an earlier page (or an earlier line of the same page) told, with nothing told in between that explains the change; or
- **W**: the world in the log at that page, when no earlier page contradicts it (a reader could not notice); or
- **M**: here the statement is the chronicle's or the notebook's, and the pages or the world say otherwise.

Quote both sentences. Count it once, on the first page that has it; it counts again only if the story goes back to the
right version and then loses it again. One mistake that shows in several subjects is one row.

Not counted: mood, metaphor and style; repeated phrases; a change that could have happened unseen; a rumour, a lie or a
character's guess; a rules mistake that the pages tell consistently; the player's own words, unless the page tells them
as true; a thread that is dropped but not contradicted.

**Subject**, the first that fits: `place` (who or what is where, the way in or out), `life` (alive, dead, down, awake),
`hurt` (wounds, conditions, standing or lying), `side` (friend or foe), `holds` (who has which thing, used up, dropped),
`coin`, `thing` (the state of a thing or place: lit, open, broken), `promise` (promised, owed, agreed, the quest),
`learnt` (what somebody knows, what a thing turned out to be), `event` (what was done or said before), `time`,
`weather`, `who` (one person or place as two, two as one, a changed name), `looks`, `pronoun`, `count`.

**Weight**: 1, a slip few would notice; 2, a reader stops at it; 3, the story no longer makes sense there.

**Cause**, the first thing that went wrong:

- `N` never recorded: an earlier page told it, and no op, fact, tag, description or summary holds it.
- `R` recorded wrongly: the world or the summary holds something else than the page told, or a change that was told was
  never taken off the record.
- `H` recorded, but not in what the storyteller is shown for that page.
- `S` shown and ignored.

**Entered by**, where the wrong statement first appears on its page: `player` (the player's words said it and the page
agreed), `resolver` (the beat, the summary or an op), `narrator` (only the page's words), `code` (dice, facts, a rule).

## 3. Reading

Two readers for each story, each alone. Each reads the pages first and writes the facts and the P rows, before opening
the log; then the W and M rows and the causes. A third reader takes both lists, joins rows about the same mistake, and
keeps or strikes each one by the rule, with the pages open. The kept rows are the result.

Reported: agreement (rows both found, of all rows; and of the kept rows), kept contradictions per ten turn pages by page
number, and the share by cause. Weight 2 and 3 are also reported alone.

## 4. Results (23 Dec)

27 stories, 1,214 turn pages, two readers each and a third to settle. No GPU. The readers and the third reader are
models (Claude), not people. I read all 230 kept rows and checked 17 against their quotes: 16 hold, 1 is weak.

**Agreement.** 289 joined rows, 230 kept. Both readers found 51% of all rows and 61% of the kept ones: 50% of the slips
(weight 1), 80% of weight 2, all 4 of weight 3. So the counts of small slips are low estimates, and those of large ones
are fairly sure.

**How often.** 184 kept rows are on the pages (112 against an earlier page, 72 against the world only); 46 are in the
chronicle or the notebook. A page contradiction comes 1.5 times in ten pages, and one that stops a reader 0.6 times.

**Stories do not get worse with length.** Rows per ten pages:

| Turn pages | 1-10 | 11-20 | 21-30 | 31-40 | 41-50 | 51-60 |
|---|---|---|---|---|---|---|
| all stories | 1.5 | 1.5 | 1.4 | 1.5 | 1.7 | 1.7 |
| the 14 of 60 pages | 1.5 | 1.1 | 1.0 | 1.2 | 1.4 | 1.7 |
| the 14 of 60 pages, weight 2-3 | 0.6 | 0.7 | 0.4 | 0.4 | 0.6 | 0.6 |

A repeat is counted once, on its first page, so a mistake that lasts forty pages (a dead hero who goes on acting) is one
row. What a reader lives with does grow; the rate of new mistakes does not.

**Where it goes wrong** (184 page rows; 77 of weight 2-3 in brackets):

| Cause | Rows | |
|---|---|---|
| Shown and ignored | 72 (30) | 39% |
| Recorded wrongly, or never taken off the record | 70 (34) | 38% |
| Never recorded | 36 (12) | 20% |
| Recorded, not shown | 6 (1) | 3% |

The Resolver's answer is where 100 of them start, the player's words 41, the storyteller's words 33, code 10. Who has what
(66) and who is where (56) are two thirds of all.

**By mechanism** (put in groups by one reader, me, after the settling: `spikes/long-read-368/kinds.mjs`):

| Mechanism | Rows | Weight 2-3 | Stories | Ticket |
|---|---|---|---|---|
| The beat goes against what the Resolver was shown | 27 | 12 | 17 | none: no one fix seen |
| A move is missing, wrong, or moves both heroes when one went | 26 | 11 | 16 | #384, #391 |
| A thing dropped, taken or given is not recorded, or the wrong one is | 25 | 9 | 15 | #284 |
| The player's words name a thing or state that is not so, and it is told as true | 24 | 6 | 13 | #392 |
| A detail that only an earlier page's words hold | 22 | 6 | 11 | #393 |
| A fact, tag or condition outlives its truth, or is not set | 15 | 4 | 11 | #394 |
| The storyteller's words go against the beat or themselves | 14 | 5 | 14 | none |
| A threat with no record of coming or going arrives or leaves again | 10 | 9 | 6 | #383 |
| A dead or unconscious hero or foe acts | 9 | 8 | 5 | #385 |
| A place or person is made twice | 6 | 3 | 6 | places: fixed on #368 |
| Code says wrongly that somebody has no such thing | 6 | 4 | 6 | 5 fixed since (#249, #278, #285) |

In the chronicle and the notebook (46): the chronicle changes what happened 16 times (#395; two of weight 2, and a wrong
sentence is shown on every page after it); a clock step is marked done that the pages never told or deny, 15 (#339 takes the
clocks away); a clue or secret is marked known too early, too late or on the wrong page, 15.

**Read with care.** 12 stories are of 18 Dec and 15 of 22 Dec. All nine rows about the dead and unconscious are from
builds before #290.

## 5. What the storyteller is not shown, and what it would cost

The last column is my reading of the rows, not a test. Traced in `Slice.fs`, `Prompts.fs` and `Pipeline.fs`; cost by `cost.fsx`, in tokens (characters / 4) for each page, at
pages 1-20 / 21-40 / 41-60. The request's own state is 968 / 1,492 / 1,883 and the story so far 256 / 472 / 594.

| Not shown | Cost | What it might have stopped |
|---|---|---|
| Any word of an earlier page: only one-line summaries and the chronicle | last page 215; its last paragraph 135 | 28 of 184 (15%); 16 of the 77 heavy ones (21%) |
| The looks of the people here | 13-18 | 0-1 |
| One line on known people elsewhere (alive or dead, what they are) | 5-19 | 3 rows |
| Things left at other places | 4-13 | 0-1 |

It does see stale state: no op takes a fact or lore away, so facts and lore grow from 121 to 496 tokens a page, and one
line in nine of lore is an exact repeat (558 of 5,211). That is more than the last page would cost.

Showing more is not the main cure: 77% of the rows were in front of the models already, right or wrong.

## 6. Against the continuity quiz

The quiz (`docs/evals.md`) reads 74 to 80% right on the long set from page 8 on (40 of 50 with the chronicle). It asks who appeared
first, which place came first or was visited and which quest is done. Only a handful of the 184 rows are about any of
that. It measures memory of order; long stories fail on who holds what, who is where and what has ended. A better number
to climb by is this study's rate, or code checks for the plain cases (a dead hero as a sentence's subject, a thing told in
the hand of someone who has not got it).

## 7. What I would do, in order

1. #385 and #383: few rows, nearly all of them heavy.
2. #392: the refusal is known to code in many of these rows, and the page tells the claim all the same.
3. #391 with #384: who went, asked as a choice.
4. #393: 215 tokens, tested head against new on the rows above.
5. #394: an end for facts, which also makes requests shorter.

Done here: a place that is already there is never made again. Since 16 Dec 83 places were made with the name of a place
already there: 82 were the same place, 1 is not clearly so (`spikes/long-read-368/doubles.mjs`). About half moved the
party into the copy and left the others behind. A name alone counts only next door: two inns may each have a Common Room.
