# A won roll that the page tells as lost

Asked for by the coordinator on 1 January 2027, after evening 10 (fault 4). Branch `claude/won-roll-told-lost`, from v2 3b59acfd6.

## 1. Why

**The commonest cause is a rule of ours.** At the place of a job somebody is against its goal (`JobVisit`, `jobs-in-play.md` section 3a). The first page there is theirs, and since 25 December so is the first page after it **on which the party wins a roll**.
On both pages all that code sends says: stop the party. The note to the Resolver says "nobody agrees to it yet, and nobody hands over anything", and the rules refuse the goal's op, with "write the Beat anew, so that they stop them before it is done".
So on the second page it is the won roll itself that brings the refusal. Gemma only did as told.
`GoalRefused` is written on the second page and not on the first, so the log shows only part of it: pages 43 and 44 of evening 10 have one and the same cause.

**Counted** over evenings 7 to 10 (`spikes/won-told-lost/count.fsx`, no model; 329 pages outside fights, 94 with a won roll that was no look; read by me):

| Who stood there | Pages with such a won roll | Told as lost |
|---|---|---|
| somebody against a job's goal | 12 | 9 |
| nobody | 82 | 3 or 4 |

The second cause is the 3 or 4, and page 45 of evening 10 (a won look): no rule is at work. The person who was asked keeps to their mind, and the Resolver writes that in spite of the dice.

## 2. What changes

A won roll lifts the stop. When the party wins a roll that is no look on a page in front of whoever is against the goal, and loses none there, the goal's op stands like any other, nobody holds the party, and a yes counts.
Whoever is against it still has the page, so that the players hear them, with another note: the won try came off, and where they stood against that very thing they give way. On the second page they still give a part of what is so as their reason, as before.
They stop the party no more after it. Nothing changes on a page with no such won roll, or with a lost one beside it, or where the party has never been to the job's place.

**This reverses part of a decision of 25 December** ("the second time comes from the dice"), made so that a job was not over too quickly. A job can now be done on the first page in front of them, by a won roll.

## 3. Marks, written before any run

22 lines, each played twice as a whole turn from the page before (`.run/won/lines.txt`, sha256 19dfc7dcb2651566, not in the repo, as they come from saved stories): the 10 saved lines that met this, and 12 new ones, 9 for a goal and 3 for something beside it. The dice are rolled anew, so each page is judged by its own rolls.
One blind reader gets the typed line, the dice and the page, mixed with the 10 saved pages, and does not know which is which.

| # | What | Mark |
|---|---|---|
| M1 | Won rolls in front of them (no look, none lost beside): the page gives what the try was for, or something real in its place, and tells the try as come off | at least 8 in 10 |
| M2 | A lost roll told as won | none |
| M3 | A job's goal met on a page with a lost roll and no won one, or by a won try for something beside it | none |
| M4 | What is so (the job's hidden truth) told on a page with no won roll | none |
| M5 | A page with no won roll gets the same note and the same refusals as before | by code and tests |
