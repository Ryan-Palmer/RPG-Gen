# Step 1 on paper: do the road's people fit a slow story's places? (#506)

25 December, written and committed before any reader starts. No model of the game is run.

**The pages.** Saved pages since 23 December with nobody there, every look lost and no danger near, at a place in the open (`open.txt`, sorted by name before any person was drawn). One a story, by hash (`draw.fsx`, `key.jsonl`).
- **A change from the plan:** only 13 different slow stories have such a page, and 11 of 24 were drawn from other saved runs, one a scenario, no place more than four times. Those players are bots and some of their lines are wild. The result is given for the 13 and the 11 apart too.
- The Broken Gate has 5 of the 24, Saint Orla's Steps 4.

**The people.**
- **Drawn:** as code would. The rows of `carry.txt` that could stand anywhere, but for three that need open or rough land, which the state does not know: 11 rows, in an order by hash, one after another.
- **Picked:** a person who fits, chosen by a picker (a model) from the other 101 road rows, for this page alone. The picker was told nothing of the drawn ones or of the test. Nothing is written for it. It is an upper bound: code could not choose so well.

**The readers.** Four, blind. Each reads all 24 pages once, with one person: half of them drawn, half picked, not told that there are two kinds. Readers 1 and 2 have the same cases, readers 3 and 4 the others. So each case has two readers.

| | Mark, for the drawn people | Needed |
|---|---|---|
| 1 | Can be here: both readers | 20 of 24 |
| 2 | The reader's line is about the person, with a reason: both | 16 of 24 |
| 3 | Denies the page above: either | at most 2 |

The same counts for the picked people have no mark. How to read them:
- **Drawn fails, picked has 20 or more:** the places can take somebody, but not these rows. A small table for such places may mend it.
- **Both fail:** the places, or the hour, take nobody, or the readers are strict. No table is proposed from this.
- **Drawn passes:** the question for Ryan.

Reported: each failed place with its setting (quay, town, shore, cave mouth, gate, wood, village) and hour, and the readers' reason. A split of 24 into seven settings is thin, so it is a direction only.
