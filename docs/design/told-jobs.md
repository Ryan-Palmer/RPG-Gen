# A job that asks to be told ends when its giver is told (1 January)

Evening 9. Page 38: "find out ... and come and tell" somebody was over as soon as it was found out, with the giver elsewhere. Page 32: another job was over on a page about something else, and no word of it stood there.

**Why.** Both times the storyteller's answer ended the job, and no rule did. The job question (`JobDone`) asks only for `JobPlace.Done`: of such a job, "the party has found out ...". Telling is in the goal and nowhere else. A job to *bring* something waits for its asker (`JobEnd.inFront`); a job to *tell* something had no such rule. Four of our kinds of job ask for it.

## The rules

1. **Which jobs.** The goal's own words say "tell", "report to" or "inform", and next the name of the one who asked. "Tell Left that the asker can pay" is none.
2. **Found out is a step.** An answer that ends such a job while its asker is not met leaves it open. The journal and the page say: "*Asker* has still to be told."
3. **Met** is: with the party, or where the answer takes the party, or brought to the party by the answer. Also, when the player's words tell them and the page has them: the log may have the party in the wrong place (evening 9, page 39).
4. **Told ends it.** Once the step is taken, the job question is not asked again. If the player's words tell the asker, who is met, code ends the job, also where the answer forgets to.
5. A dead asker stops nothing. Somebody who stands in the way stops it as before. All other jobs end as before.
6. **Any job that ends with its giver not there** is told on the page: "The job for *asker* is done: *what was to be done*."

A quest that is no job (the storyteller's own) is not in this: its question reads the whole goal.

## The mark, before the count

Over every saved story that this build can read, no model (`spikes/told-jobs/count.fsx`).

| | Mark |
|---|---|
| Evening 9, page 38 | stays open, and the page says so |
| Evening 9, page 39 | ends there |
| Jobs of this kind that would end later: read ten (or all, if fewer). One whose player has plainly told the giver afterwards, and that stays open | 0 |
| Other jobs whose end moves | 0 |
| The mechanics runs: right then, wrong now | 0 |

## The count (1 January, `spikes/told-jobs/count.fsx`)

81 jobs that were taken, in the played evenings, the saved stories, and the job stories and trials of 25 December. Seven runs of 24 and 25 December are in an older shape that this build cannot read.

| | Mark | Found |
|---|---|---|
| Evening 9, page 38 | stays open | **yes**, and the page says so |
| Evening 9, page 39 | ends there | **yes** |
| Told plainly afterwards, and still open | 0 | **0 after one change**, 1 before it |
| Other jobs whose end moves | 0 | **0 of 37** that ended |
| The mechanics runs: right then, wrong now | 0 | **0, 0, 0, 0** (before the last narrowing, which only makes code end less by itself) |

**Ten could not be read: only two would end later.** Five of the 81 jobs ask to be told. Two ended before the giver was told (evening 9, and trial 15 of 25 December), one ended as it was told, and two never ended: their player-bots did not get as far as finding out. All five were read.

**The change.** In trial 15 the player tells the giver to their face and calls them only "Madam". The first rule wanted the name, and the job would have hung for two pages. Now it is enough that the giver is in the scene and that nobody else who is there is named.

**What is left to the storyteller.** Code ends the job by itself only on a plain word of telling ("tell", "report", "explain", "inform", "describe"), and not in a question, a refusal, a condition or a promise for later. Of 12 honest reports in the old sets (of all kinds of job) 8 have no such word. There the storyteller's answer must end the job. It can: the journal reminds it, and no question is asked again. Tried and taken out: two words of what is so as telling. No saved report shows that it helps.

**Ends away from the giver:** 11 of the 37 other jobs. Each now has its sentence on the page.

**How it is built.** `Core/Rules/JobTelling.fs`: `finish` and `waiting` in `Steps/Resolve.fs`, `told` in `Pipeline.fs`. Not played with the model.
