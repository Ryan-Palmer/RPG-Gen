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

## 4. Result (1 January, run `20270101-won-told-lost`, build 14a2ebe1d, 44 turns, one blind reader over 54 pages)

| # | Result |
|---|---|
| M1 | **Met: 11 of 13.** 13 new pages had only won tries. All 13 gave what the try was for (11) or something real (2), and 11 told the try as come off. On the 10 with somebody against the goal in front of the party it was 10 of 10. The other 2 are the pay office (below) |
| M2 | Met: no lost roll told as won (22 pages with a lost try) |
| M3 | Met: no goal met by a lost roll or beside one; the three won tries for something beside the goal, or that only asked, brought no goal |
| M4 | Met: nothing of what is so was told on a page with no won roll, by the reader |
| M5 | By code and `JobPageTests` |

The 10 saved pages, read in the same pile: of the 9 with only won tries, 4 gave nothing at all and 2 told every try as come off.

**Seen, and left:**

1. **Whoever gave way may still grumble as if they had not.** On one page the crutch was taken unseen, and then its keeper said that the crutches stay. True from where they stand, but it jars.
2. **The pay office** (evening 9 page 37, twice here): the page on which the party walks in has no such note, since the two people there are only then brought forward. The won question to the clerk gets a look and a sigh, and the answer comes from the wall.
3. **The second cause, with no rule at work:** 3 or 4 of 82 pages in the four evenings, and page 45 of evening 10. The Resolver lets a person refuse in spite of the dice. A won talk tells what somebody hides only through #444's note, which wants a talk roll of Medium or more. A mend would be one more note after a won roll, with its own set and run.
4. **One won and one lost try on a page** are treated as before: the stop holds, so that no lost roll is told as won.
5. **A won contest** (one roll against another) still brings a stop, if the answer tries for the goal. There was none in the four evenings.
6. **A won look** does not lift the stop: it finds, and does not take.

**Not measured:** how many pages a job now takes from start to end, and whether jobs feel too quick. The party can be done on the first page in front of somebody, by one won roll.

### 4a. After a second look at the pages

- **A fault found in the log, and mended after the run.** The reader saw the page and not the beat. Where the one who gives way had no words of their own, code still added "stands in the party's way, and will not have it" to the beat: on 1 of the 13 won pages. Later pages are written from that beat. Code no longer adds it, and `JobPageTests` checks that. The 44 turns were not played again.
- **Any won roll spends their stand**, also one for something beside the goal. So after a win on their first page, the page with a part of what is so as their reason does not come. That is what V2b of `jobs-in-play.md` leaned on, and its marks were not run again.
- **Beside the goal, only the note holds it back now.** That rests on three pages.
- **`GoalRefused` is now also written where they gave way**, so in the log it means "they have had their stand", not "refused". The trials' count of stopped goals (`JobTrials`) reads it in the old way.
- **Truths.** The reader did not know what is so. I set each new page beside the job's own truth by shared words, and read those with 3 in 10 or more: none told it. Two lost pages repeat the old notice on the wall, which the party had already been shown.
- **A near miss for M2:** one lost theft leaves the letters "in their grasp" on the page, though the log moves nothing. It is on the path that did not change.
- **The old build was not played.** What stands against the new pages is the ten saved ones, each told once.
