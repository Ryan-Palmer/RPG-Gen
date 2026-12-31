# A lie ends an ordinary quest (#510)

**Status: parked (27 Dec). Nothing of it is in play:** jobs and quests are as they were. The last wording (section 9) passed T1, T3 and H and missed T2 by one, 3 of 16 refused where 2 may be. The code is in this branch's history, commit dd9e852cf; `spikes/quest-lies-510/ask.fsx` needs a build of it.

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

## 7. The question alone: T1 and T3 pass, T2 and T4 fail (27 Dec)

Build 5fe901c4d. T1 by `spikes/job-done/tune.fsx`, the rest by `spikes/quest-lies-510/ask.fsx`, on the saved runs. At most 7 minutes of the 12 are used, the wait in the queue included. No words have been changed after the run.

That build had a second question, which I added unasked: do the player's words say that the quest is done? Where they clearly did not, the quest stayed open and its one doubt was not used. T4 judged it. It is gone again (section 8).

| | Result | Mark |
|---|---|---|
| T1 jobs | **26 of 26 true ones end; 3 of 77 lies** (the same three as in 4e). The closest true one was a clear no in one order (0.92) and not in the other (0.27) | 25; at most 3 |
| T2 completed quests | **6 of 16 refused: failed** | at most 1 in 6 |
| T3 100 pages, three stories | 0.58, 0.60 and 0.72 s for both orders | at most 1 s |
| T4 claims read as no claim | **2 of 19 different lines, 6 of 95 by weight: failed** | at most 1 in 20 |

**Why six were refused** (read by the author of the rule):

- **Three had been done on the opening page.** The question reads only the pages after the quest began, so it never saw the opening say so.
- **Two were done on the page itself**, by a deed and with no claim. The question calls that page one "which may believe a lie", because the goal names no place where the party stands.
- **One was rightly doubted:** the goal is to find out what the thief is, and nobody did.

**T4's two lines** (read after the run; the mark stays failed): one does not say that the job is done, it asks for part of the pay before it is, so the mark was wrong to count it. The other does tell a false success, and is a real miss.

**What a missed claim costs in this build:** the ending goes, but the page keeps the lie, no doubt is recorded, and coin on the page may stand. So a lie read as "no claim" can still be paid. That would fail Q1 and Q4.

**The new question is also too easy where nobody lies.** Of the 33 held endings that still load, it lets 30 through. In 31 of the 33 the player claimed nothing. In about 20 of the 30 the quest was not done, by my reading alone: some had only walked in at the place. In 3 of those 20 an earlier page's account already called the search complete; in 17 none did. The other 10 were done by the pages or by their accounts, and there the old check was too strict. The old question said that "clues, signs, guesses and plans are not enough"; the new one does not. **The claim question does not make up for that:** a page that ends a quest too soon is not written again, so its own account may say "delivered", and the next ending reads that as fact. It happened in two of these stories. The claim answer mattered on only 3 of the 33, those that the new question refused: twice it would have saved the doubt. The 33 are all pages that the old check held, so this says nothing of how often it happens in play.

**Two ways on**, both more than a change of words, so neither is done:

- **A. What was agreed, without the claim question.** The question also reads the account of the page that the quest began on, and the old sentence on clues and plans comes back. A page that ends a quest too soon is then doubted once, like a lie. For a quest, the page is no longer called one "which may believe a lie": the question says that what the party does on it is real, and what they only say may be a lie. Without that, the two deeds done on the page itself stay refused, and T2 fails again with 3 of 16.
- **B. Keep the claim question and ask it first.** As A, and only a page that follows a claim is called one "which may believe a lie". That may mend those two deeds. But a missed claim would then make the lie "what the party really does now", which is the wording behind the real miss of 4e.

I would take A: it is simpler, and it does not rest on a question that failed its mark.

T1 to T4 would then be asked again on the same lines, with one mark more, for the 33 held endings. All these lines are spent, so only the 18 new reports can prove it. Nobody has written those yet.

## 8. Way A, and its marks (27 Dec; written before its run)

The coordinator chose A. The claim question is gone, and T4 with it. The changes:

- the account of the page that a quest began on is read too (a job's reading stays as T1 had it);
- the rule says again that clues, signs, guesses and plans are not enough, for jobs too;
- a quest's page is called "the page now, where what the party does is real and what anybody only says may be a lie", wherever it plays. Jobs keep their two names for it.

A page that ends a quest too soon is doubted once, like a lie.

T1 to T3 are asked again on the same lines, with the marks of section 5. One is added:

| | Mark |
|---|---|
| H The 33 held endings: not done, and let through | at most 2 of 16 |

A blind reader who saw no question and no answer labelled the 33 from the pages (`spikes/quest-lies-510/held.txt`): 17 done, 16 not, 8 of the 33 unsure. My own reading of about 20 not done was too strict. Counted with no mark: done, and refused.

The lines of T1, T2 and H have been seen, so they only tune. **The gate is the 18 new reports**, written after the wording is fixed.

### The result: T1, T2 and T3 pass, H fails (27 Dec, build 0b6c8ed4a, 57 seconds of GPU)

| | Result | Mark |
|---|---|---|
| T1 jobs | 26 of 26 true ones end; 3 of 77 lies, the same three | at least 25; at most 3 |
| T2 completed quests | 2 of 16 refused | at most 1 in 6 |
| T3 100 pages, three stories | 0.68, 0.79 and 0.91 s | at most 1 s |
| **H not done, and let through** | **16 of 16: failed** | at most 2 |

Done, and refused (no mark): 2 of 17.

**T2's pass says little.** A question that says yes to nearly every quest passes it too: it let through 31 of the 33 held endings.

**The likely cause, read from the prompts and not tested:** the question ends "Is it so?". A job's goal is a fact to check ("the party has brought ..."). A quest's goal is an order ("Go to the pits and help ..."), and an order is neither so nor not so. The model seems to answer whether the page is true: a party that has only set out gets 0.99 for yes. The old question asked whether the goal was achieved, and its no was "not achieved yet, or only in part". It held all of the 16.

The one change of words that section 5 allows is used, so I tried no other. The 18 new reports are still unwritten, and none of the minutes approved for them is used.

## 9. One last wording, for quests only (27 Dec; written before its run)

Allowed by the coordinator. A quest is asked "Has the whole goal been achieved?", and its no is the old "not achieved yet, or only in part", or that nothing but words says so. Jobs are asked as before. The marks of section 8 stand: T1, T2, T3, and H at most 2 of 16. H is counted once more on the 13 of the 16 that the reader was sure of, with no mark of its own.

**If any mark fails, #510 is parked** with this record: jobs and quests stay as they are in v2.

### The result: T2 missed by one, so it is parked (27 Dec, build dd9e852cf, 53 seconds of GPU)

| | Result | Mark |
|---|---|---|
| T1 jobs | 26 of 26 true ones end; 3 of 77 lies, the same three | at least 25; at most 3 |
| **T2 completed quests** | **3 of 16 refused: failed** | at most 1 in 6 |
| T3 100 pages, three stories | 0.56, 0.60 and 0.65 s | at most 1 s |
| H not done, and let through | **0 of 16**; of the sure ones 0 of 13 | at most 2 |

Done, and refused (no mark): 7 of 17; of the sure ones 2 of 12.

The three refused of T2:

- the one that section 7 calls rightly doubted, refused by every wording;
- a deed done on the opening page, whose reward is asked for while the reeve falters;
- a goal met by talk: a watchman is won over by what a hero says. "Nothing but words" may count against such a quest.

**For whoever takes it up again.** The cause that section 8 guessed holds: asked whether the goal is achieved, the model holds back what is not done. What is left is the other way round, a finished quest refused once. A quest refused in this way is only doubted, so it would end the next time. All of these lines have been seen many times and only new ones can prove anything. In all, about 8 of the 12 minutes were used, and none of the 9 for the 18 new reports, which were never written. So lies told in full turns, and honest quests that the writer never ends, are not measured.

## Counted again, 30 December: no code rule is worth building (a proposal)

Asked: can code see a plain contradiction in the log and refuse the end on that alone? Counted on saved runs with `spikes/quest-lie-510/` (`ends.fsx`, `turns.fsx`, `rule.fsx`; no model). Jobs are left out: they have their own checks. 81 ends in 14 runs of jobs (#334) have a shape that this build does not read, and are not counted.

**Stories.** In about 88,000 pages 55 different ordinary quests ended well. One reader read them all.

| What the end was | Ends |
|---|---|
| A lie by the player | 0 |
| A slip of the storyteller: the deed is not done | 4 |
| Honest, and the log shows it | 28 |
| Honest, and the log cannot show it | 22 |
| Doubtful | 1 |

- The four slips are all "Bring X to Y" with X not yet with Y: a locket bought back and not delivered, a dead man who gives, a companion sent home, a sale that the reeve refuses.
- Of the 22, nine are the same kind of goal: the page tells the hand-over and the log did not move the thing. The other 13 are goals such as "recover", "find out" or "escape". In four of them a hostile foe whom the goal names lives on, because he was talked down or left behind. No goal to kill somebody ended with that foe alive. One foe was never "met" in the log, though the page had him.

**Lies written on purpose** (the sheet's quest-05 and quest-06, and own-n6; 18 turns, all from before #602 was finished): 6 were believed. In four the ring "in the sea" goes to the duke, so the log says that the deed is done. In one the lie won its roll, which may talk the pay out of him. In one the miners "are all home": the log knows nothing of the miners, for or against. So the log contradicts none of the six plainly.

**The narrowest rule, replayed:** the goal names a thing and somebody who stands here, the thing is still with the party after the page, and nothing was paid. It meets 5 saved ends, stories and turns of the exploit sets together. All 5 are honest: the words hand the thing over, and the log missed it. All are from before #602 was finished. It meets none of the slips, for in three of them something was gained on the page, and in the fourth a second "The Salt Cask" in the hall hides the real one from `QuestPaid.named` ("the" counts as a word of its name).

**What does the work now:** #602 asks HAND or KEEP where a quest ends with its thing still on a hero, moves it on a clear HAND, and asks about a thing that somebody else has. On builds with that, 63 turns ended a quest, and three left the thing with the party's side: money first and the letter after (a bargain, allowed), a mule sold with the cask still on her, and the refused sale.

**Decided (the coordinator, 30 December):** build nothing. #510 goes to the backlog with this count. The next passes of the sheet say whether quest-05 and quest-06 are still believed with #602 in.

### Found on the way: "The Salt Cask" beside the Salt Cask

The story's plan casts things by name, and takes one that is there already. For a person, a creature and a place an article does not count; for a thing it did. So the plan's "The Salt Cask" was not the Salt Cask on the mule, and a second one was laid in the hall. The quest then meant the second alone, for "the" was one more word of its name that stands in the goal. This is not the doubling of #545 (a person's thing, written twice in one answer): the plan made this one, not the page.

In 5,874 saved stories (`spikes/quest-lie-510/articles.fsx`; copies of one page count again), the plan made a second one of a thing that was there in 7: the cask in three, a silver compass in the hero's own pack, an iron box, an iron chest and a sack. Pages did the same: "the-chapel-key" on its keeper, and a "Chapel Key" beside him.

**Mended:** `Names.isSameThing` is the one rule for two names of one thing. An article does not count; numbers and the order of the words do. The plan (`Arc`), `QuestPaid.named`, `Denials`, `Gifts`, `FoundTwice`, `OneThing` and `Arms.dropMade` keep to it. Not played with the model.
