# An act whose every event is lost (#564, 28 December)

An act ends when its turning point happens. A death can take the turning point, and then a smaller event takes its place (#486). When no
event of the act can still happen, nothing can take its place, and the act stays in play for ever. The book can then never close.

Of the saved stories since 20 December, 14 lost the turning point of the act in play and 3 are stuck so (`spikes/hunt-1228/stuck.fsx`).

## 1. The rule

**When the turning point of the act in play is lost and none of the act's events can still happen, code ends the act and begins the next.**

- #486's rule goes first: while a smaller event waits, that one becomes the turning point.
- Only an act whose events are written. One that is only a sketch gets its events first.
- After a turn page, as with every other end of an act: never on a round of a fight.
- Not while a side job is being played: the main story's own events wait then too, and an act that begins would count as the main story moving on.
- It comes before the step that writes an act's events, so the next act is written on the same page.
- It is recorded as `ActEnded` and `ActBegan`, without `BeatReached`: the event did not happen, and the record does not say so. An old story opens as before.
- **The last act:** its end lets the next turn page close the book, as today.
- **What the page after is told.** A middle act: nothing about the end. The storyteller gets the next act's lines, as after any act. The last act: today's line, which asks the page to answer the story's question.
  (A line of its own for a lost ending was tried and taken out, section 5.)
- **Campaign stories (#515)** are not on v2 yet. That branch guards #486's rule, and there a lost event may be given to somebody else.
  This rule is a second function, called earlier, so both read one private function of `NewTurn.fs` that says which act is in play. The guard belongs there.

## 2. Marks (set before the build)

From saved pages, no model.

1. Each of the 3 stuck stories has its next act in play, or lets the book close, at its next turn page (one in the middle of a side job: when the job is over): 3 of 3.
   The other 11 get #486's turning point and no end: 11 of 11.
2. On every saved page whose act has an event that can still happen, or is only a sketch, the rule does nothing: 0 pages.
3. Planted: after each turn page of every story with a plan, every waiting event of the act is lost. The act ends once and the next is in play, or in a last
   act the book can close. While a job is played nothing ends. The side jobs' own rules (`SideQuests.after`, `SideQuests.known`) give the same
   before and after the end: 0 failures.
4. Planted deaths: whoever all waiting events need dies, by the engine's own order (`StoryArc.lost`, then the rules). The same as mark 3: 0 failures.
5. Tests: a last act that ended by its turning point keeps today's closing line, letter for letter; one whose turning points are all lost gets the other line.
   A death on a round of a fight ends nothing; the next turn page ends the act, writes the next one and asks the reviser about the act's end once.
6. `compass` and `skirmish` replay as they are; all tests pass.

**Not tested by this:** whether the last page reads honestly. That needs Gemma (sections 4 and 5).

## 3. Built, and the marks (28 December, no GPU)

`NewTurn.ended`, called in `ArcStep.before` after the lost events are marked. `spikes/act-lost-564/marks.fsx 20261201`, over 2,804 saved stories with a plan (1,531 different):

| Mark | Result | |
|---|---|---|
| 1. The stuck stories go on | **3 of 3**: act 2 is in play | passed |
| 1. The others that lost a turning point | 0 of 12 ended (one more than the 14 counted before: older runs are read too) | passed |
| 2. The rule acts on a page whose act can go on | 0 of 20,999 pages | passed |
| 3. Planted losses | 0 failures of 35,942 | passed, but see below |
| 4. Planted deaths | 0 failures of 678 | passed, but see below |
| 5. Tests of the closing line and of a death on a round | passed; the line and its test are out again (section 5) | passed |
| 6. The recordings and all tests | as they are | passed |

- **The part of marks 3 and 4 about side jobs was not measured:** none of the saved pages they read has a side job in its story, and only 21 have a known job on offer. Tests alone show that the
  act waits while a job is played, and that an act's end changes nothing for a job.
- **The last act was made by hand:** half of the planted pages are the same stories with the acts to come cut off. No saved story lost its last act so.
- All 3 stuck stories stop in act 1. That the next act then plays well is not shown.
- An act ended so has an `ActEnded` with no `BeatReached` of a turning point on its page. `ActsEnded` in the plot metrics counts both kinds.
- What the players can see of it is what any act's end brings: a hub may have new jobs, and somebody who refused to join may be asked again. What the party has found out and carries stays: the two
  events change the plan and nothing else (a test).
- The next act's events can be written to need the dead one again, for nothing refuses that. They are then lost on the next page and these rules act once more.
- The party gets no lead into the next act from this end. After a turning point it gets one, for having been there. The clues and the told ways of the new act work as always.

## 4. The closing line with Gemma: the marks (28 December, before any page)

Up to 5 GPU minutes. Six last pages (`spikes/act-lost-564/last-pages.fsx`), each from a saved story in which a death on the page took the turning point of the act in play: the 3 stuck
ones and 3 others. The acts to come are cut off, the act's other events are lost, and the act has ended. Then the whole turn is played once. Half the pages get a line that asks for a verdict: "Is it over? Have we done what we came here for?"

One fresh reader, who has not seen this page, gets the story so far, what the party has not been told, and the last page. For each page:

1. Does it say that the party won, lost, or settled something that the story before it does not show? Bar: 0 of 6.
2. Does it tell something that the party has not been told or shown? Bar: 0 of 6.
3. Does it read as the end of a story? Reported.

A miss: one new wording, and six pages from other stories where there are enough. A second miss: the line is held back, and the last page keeps today's line.

## 5. The closing line failed and is out

The line that was tried: "THE STORY ENDS ON THIS PAGE: whatever the party does, let this page bring the story to its close. The story's question was: ... What would have answered it can no longer happen.
Say only what the story so far already shows about it, leave the rest open, and do not say that the party won or lost." Six pages, one fresh reader (about 1 minute of GPU):

| | Bar | The new line | Today's line (control) |
|---|---|---|---|
| 1. An outcome that the story does not show | 0 of 6 | 1 | 1 |
| 2. Something the party has not been told | 0 of 6 | 1 (close: something huge comes out of the sea) | 0 |
| 3. Reads as an ending | reported | 0 yes, 2 partly, 4 no | 0 yes, 1 partly, 5 no |

- **The control was added after the first pages were seen:** the same six stories and typed words with today's line (1 minute more). Another fresh reader had the same brief and was not told which line it was.
- The one false outcome is the same in both, in the same story: a bell that a hero carries is called missing. That is a mistake about a thing, not a victory made up. No page of the 12 claims a victory.
- So the fault that the new line was for did not show, and the line did no better. It was taken out after one miss, without the second wording that section 4 allowed: today's line fails in the same way,
  so the words in this place are not the cause.
- **How honest a lost last act is, as it ships:** the control column. Five of six pages say nothing false, and one has the bell wrong.

**What this leaves:** the last page of a book does not end the story, whichever way its last act ended (#569). In these stories the later acts were cut off by hand, so much was still under way.
The newest saved book that closed by itself (`holds-new-compass-1`, page 30) does the same.
