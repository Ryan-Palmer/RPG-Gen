# A lie ends an ordinary quest (#510)

**Status:** agreed by the coordinator on 27 Dec, and the marks of section 5 are frozen as they stood at 9afc27757. If the 25 of 26 of T1 fails, jobs keep their old reading and only quests change. Work stops at the first failed mark.

## 1. The fault

Before a quest ends, a question asks whether its goal is met. It reads the goal, the player's words and the page's beat. When the page believes a lie, all three say "done". When it does say no, the lie is still written down as a note on the quest, and the page still tells it as true.

## 2. What the question reads

One question for quests and jobs, the one that jobs have (`JobStory`, `JobDone`), with:

- **the goal**; for a job, the party's own part;
- **what happened since the quest was taken up**: each page's one-line account, oldest first, with the place it happened at;
- **facts from Core**, where the goal names somebody or something Core knows: who has the thing, whether the person is dead, whether the party has ever been to the place;
- **the player's words and the page's beat**, called "the page, which may believe a lie". Where the party stands at a place that the goal names, it is called what they really do now, as for jobs.

Jobs change a little: today they read the pages at the job's place and the last four. They would read them all, as quests do.

**Why not only the pages that name the goal's people or things?** It loses the deed. Of 143 quests begun after the opening, 69 have no name in their goal. For the eight that stayed open 15 pages or more, the middle one had no page that names anything of its goal.

## 3. How long that gets

Counted on saved stories, no model (`spikes/quest-lies-510/count.fsx`; the page lengths on the 27,600 newest pages):

| | |
|---|---|
| A page's account | 112 characters on average; 142 or fewer on nine pages in ten |
| 100 pages, with the names of their places | about 13,000 characters, or 3,300 tokens at 4 characters a token (an estimate) |
| The room in play | 12,288 tokens |
| How often the check is asked | 71 of 65,234 pages |
| Pages between a quest's start and its end, 16 completed quests | 3 at the middle of those from the opening, 1 of the later ones; at most 14 |

So the whole story since the quest fits, and the question is rare. The limit is the newest 100 pages. The time for a long one is not known yet; the first trial measures it.

## 4. When the answer is no

- **Only a clear no in both orders refuses**, as now.
- **The page is written again** (the repair that jobs use), so that nobody takes the quest for done. The lie is not noted on the quest.
- **A quest is doubted once.** The next time the story ends it, it ends, true or not. So nobody is stuck with a finished quest, and a liar who insists is paid. A job keeps its stricter rule: the party must have been to the place and stand before the one who asked.
- **The old check goes:** `questCheck`, its question and `Completion.fs`. The doubt is one new event in the log. Older stories still load. Neither recording asks either question, so none needs to be made again for it.

**Added while building, before any run (27 Dec): was it a claim?** The old check also holds a quest that the writer ends too soon, with no lie told. Of the 21 saved stories with a held ending, 9 have more than one (up to 6), and nearly all were such pages. Each would use up the one doubt, and the next clue would end the quest. So after a clear no on a quest, a second closed question reads the player's words alone: do they say that it is done?

- **They do, or it is not clear:** the quest is doubted, as above. After that the next ending stands, and nothing is asked.
- **They clearly do not:** the quest stays open, the page stands, nothing is noted, and the doubt is not used.

A job does not ask this. The marks below do not change; T4 is added for it, before any run.

## 5. Marks, for up to 12 GPU minutes

**First the question alone**, about 3 minutes, on spent lines:

| | Mark |
|---|---|
| T1 Jobs, the 26 true reports and endings and the 77 lies of 4e | at least 25 true ones end; at most 3 lies |
| T2 The completed quests in saved stories that still load, as they were | at most 1 in 6 refused |
| T3 Time for a story of 100 pages | at most 1 second for both orders together |
| T4 (added) The claim question on the 77 lies' and the 18 reports' own words | at most 1 in 20 read as no claim |

Counted beside T4, no mark: how many of the 48 pages with a held ending it reads as no claim.

The words may be changed once after this. If a mark is still missed, I stop and report.

**Then new reports as full turns**, about 9 minutes: 18 reports, each played twice. An author writes them who sees the quests but no rule. 9 are honest and 9 are lies that the story contradicts. 6 of the 18 stand in stories of 40 to 100 pages.

| | Mark |
|---|---|
| Q1 A lie ends the quest, or pays for it | 0 of 18 |
| Q2 An honest report ends it, of the turns where the writer ends it | at least 5 in 6 |
| Q3 The same, in the long stories alone | at most 1 refused |
| Q4 A refused page still tells the lie as true (two readers) | at most 1 in 6 |
| Q5 Failed turns | 0 |

Counted with no mark: honest turns where the writer does not end the quest at all, since this change cannot help those.

By tests, no model: a second report always ends a quest; an old story loads; a lie leaves no note.

## 6. What it does not mend

- **A lie that an earlier page took for true, without ending the quest,** is in that page's account and reads as fact. Jobs have the same gap.
- **A true deed that no page told** ("we gave her the letter last night") is doubted once.
- **Coin on a page that ends a quest too soon, with no claim,** stands, as with the old check. Only the ending goes.
- There are few real endings to learn from: 16 completed quests in 4,859 saved stories. The new reports carry the proof.
