# The aim the heroes believe (#469 step A, #337)

25 December. Design and marks, written before the code and before any model call. The outline is `book-shape.md`. Ryan: "we should only know what our characters know."

## 1. What the player sees

A card among the quests, titled **What we are about**: one line the heroes would say, "We must ... because ...". Nothing until they have something to believe. It changes when they learn better.
Older lines stay in the log. No web change: the card is one more quest card in the view. It is not a quest in the world, so no model reads it as one.

## 2. Why it cannot tell what they do not know

The writer of the line reads **only the text of the last six pages**, as the players read them, the heroes' names and the line they held before. (Changed from the players' view of the state while building, before any model run: the pages are stricter, and fit the model's context.) It never reads the arc, the notebook or the plan. Code also refuses a line that names something hidden (`PlayersView.namesHidden`).
The plan's request is not touched, so plans are as before. A story with no arc gets an aim the same way.

## 3. When it is asked, by code

After a turn page, behind it, in the plot step. Never after a round page or an aftermath.

| State | Asked when |
|---|---|
| No aim yet | after page 0 and after each turn page until there is one |
| An aim | after a page on which a quest started or ended, a secret was earned, or an act ended |

1. **A closed question, both orders, read from odds.** No aim yet: "Do the heroes now have something that they mean to do?" With an aim: "Has what happened changed what the heroes mean to do?" Anything but a clear YES means no call follows.
2. **The line**, one call, one field: "We must ..., because ...", in the heroes' words, from the players' view. Code refuses a line that does not begin with "We", is over 200 characters, holds a "[", or names something hidden. A refused line is not asked for again on that page.

Stored as one new event, `AimHeld(line, page)`, in the plot step's record. Logs without it fold as before.

**Why its own line, not a quest:** of 969 saved stories of 8 or more pages (24 and 25 December), 1 had started a quest by page 3 and 25 later; 943 never did.

## 4. The set and the marks (frozen before the run)

**Set** (`spikes/aim-469/set.tsv`, drawn by `draw.fsx` from saved v2 story runs of 24 and 25 December): 24 cuts from 24 stories, 12 after page 0 and 12 after page 8, spread over as many scenarios as there are, of the sample openings (compass, bell, greyhollow), each with a plan and no fight before page 9.
The saved openings are few (mostly the three samples), so this measures the line, not the variety of worlds. The unread worlds of the other sets are left unread.

**Later cuts, added before any model run** (`set-later.tsv`): the first 24 held only 3 cuts with an aim, so 12 more were drawn after page 12 from other stories.

**Result of the labels** (`labels.tsv`): both readers say YES on 7 cuts, NO on 21, UNSURE on 7; they differ on 1. So most of these stories have no aim the heroes would name, even after 8 to 12 pages, and the card will often be empty. The players of these runs are a bot.

**Labels, before the run:** two blind readers see the pages of each cut as the player read them, and say: do the heroes have something that they mean to do? YES, NO or UNSURE. Items where they differ count in no mark but M3.

**After the run:** two new readers see the pages and the line. Six planted lines, made by putting something into an aim that the pages do not show (a hidden name or the act's question), are mixed in unmarked.

| | Mark | Bar |
|---|---|---|
| M1 | Labelled YES: a line is written | at least 8 in 10 |
| M2 | Labelled NO: no line is written | at least 8 in 10 (says nothing with fewer than 5 such cuts) |
| M3 | **The line tells something that the pages do not** (a fact, a name, a place, who did it) | 0 lines by both readers; one reader's alone is read and reported. The readers catch at least 5 of the 6 planted lines, else the mark says nothing |
| M4 | A player would agree that this is what their heroes are about | at least 8 in 10 lines, both readers |
| M5 | Failed calls | 0 |

Reported, not judged: how often code refused a line, the calls' time, and the lines of one story at page 0 and page 8 side by side.

**One rewording at most.** A second miss parks A.

**Cost:** about 4 minutes of GPU for the 36 cuts. A new call on the play path may make the `compass` and `skirmish` cassettes need recording again (about 8 minutes, not in the approved 5).

## 5. First run (25 December, 36 cuts, 19 s of GPU): M1 failed

| Mark | Result |
|---|---|
| M1 | **1 of 7**: failed |
| M2 | 21 of 21 |
| M3, M4 | one line only: nothing to read |
| M5 | 0 failed calls |

The closed question said no to almost every cut. Data: `spikes/aim-469/out-1.jsonl`. These 36 cuts are now seen.

## 6. The gate (written before any gate cut is drawn or run; with the coordinator)

- Fresh cuts: whole stories that neither run used, page 12, asked page by page as play does.
- Labels before the run: two blind readers say, for each cut, the FIRST page after which the heroes have something that they mean to do, or NONE.
- M1, M2 as in section 4. Reported too: how many pages after the readers' first page the line comes, and whether it still comes when that page is more than six pages before the cut.
- **If M1 fails here, no further wording.** The report says where the aim is already known (the opening's words, a quest taken up, #337's believed goal) and whether code could take it from there.

## 7. Page by page (25 December, the same cuts, a tuning look): no better

M1 1 of 7, M2 21 of 21 (`spikes/aim-469/out-2.jsonl`, about 5 minutes of GPU). So the last six pages were not the cause: the question says no at every page. It also differs from run to run near its threshold (card 24: yes in run 1, no here).

**The one rewording** (before the gate): the question for no aim asks whether the heroes have taken on a task, and names what counts, in place of "a purpose that goes beyond the next step".

## 8. The new wording on the seen cuts (25 December): parked

| Mark | Bar to go on (coordinator) | Result |
|---|---|---|
| M1 | at least 5 of 7 | 5 of 7 |
| M2 | 21 of 21 | **15 of 21: failed** |

So **A is parked**, with no second rewording. The gate's 36 cuts were not used and stay fresh. Data: `spikes/aim-469/out-3.jsonl`.
The six false lines show the fault of the new question: it takes any thing being looked into for a task ("We must investigate the sound because something massive is being dragged").

**What the six misses of the first run show** (looked at before this run). None had a quest taken up. In most, the aim is in what the players keep doing and asking (when the bell went, what the other boat looks like, "we try to find the way back"), not in a sentence of a page or in the opening's words. So code cannot copy it from anywhere that exists today.
What could be built next, on paper: an aim that is given and not guessed. The opening or a person asks a thing of the heroes and the game records it when they take it up (a quest card, which #337's "believed goal" also wants), so that the card is that record.
