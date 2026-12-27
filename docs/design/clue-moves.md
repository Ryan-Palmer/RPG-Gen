# When the one who holds the clue is gone (#486)

27 December 2026, on v2 `5d850e9f2`. Ryan: "self healing in that if a key character is killed or otherwise made unable to deliver
the clue, it is worked into some other character / plot point." The two older designs (`clue-healing.md`, `clue-facts.md`) moved
the clue itself and are parked. This page counts again after #469. No GPU.

**The clue is seldom lost now. The event is.** When somebody that an event needs dies, code drops the event. If it was the act's
turning point, nothing takes its place, so the act cannot end. The rule below moves that part of the plot, not a clue.

## 1. What is still lost

`spikes/clue-moves-486/count.fsx` and `beats.fsx`, over the saved eval stories.

**Clues: 6 in 3,217 stories** (41,255 turn pages; 9 more were on the party's own things). Two holders died, three turned hostile, one
thing was destroyed. Four of the six stood with another clue to the same secret, or their secret was earned later.

| The holder | What happens to the clue today |
|---|---|
| dead, or a destroyed thing | it can turn up anywhere, in its old words |
| hostile | it is on offer when they are near |
| fled, or left behind | it waits for them; after six pages with no clue of its secret in reach, it can turn up anywhere |

An event with a place needs none of them since #469: a won look or question tells the way there, by a sight or by another
person of the plan, whoever is dead. Every new act-1 event has a place; of the saved plans' events in acts 2 and 3, 83%.

**Events: 24 in 16 of 1,181 stories with a plan; 9 of the 156 stories of 20 turns or more.** All were lost in a fight: 12 to a dead
person, 11 to a dead creature, 1 to a destroyed thing.

- **Seven were the turning point of the act in play.** One got a successor from the reviser, 12 pages later. The other six stories
  had none at their end: act 1 could not end, whatever the players did. Five of the six still had other events that waited.
- **Why the reviser does not mend it:** its request says to give the lost event to somebody else, but a lost event is not among
  its choices, and Core refuses an edit of one. For a lost turning point it is asked again after every page (12 pages in each of two
  stories), and rewords other events each time.
- Three more were the turning points of acts not begun.
- Somebody whom an event needs turned hostile: 8 events in 4 stories. Fled: 3 in 1. None happened later. Nothing drops these: the
  event waits for them for one visit (#469).

The players in these stories seldom kill anybody who matters. A real one may.

## 2. The rule

**When the turning point of the act in play is lost and a smaller event of the act still waits, code makes that event the turning
point at once.**

- Which: the last one in the plan's order that has a place; if none has, the last one.
- In the plot step, after lost events are marked and a new act is detailed, also after a page of a fight. So an act whose turning point was
  lost before it began gets another when its events are written, and a saved story that is stuck is mended on its next page.
- It is recorded as the edit the reviser could have made (`MakeTurn`). No question, no words, no new prompt.
- The reviser is still asked about the loss, once, as for any lost event, and no longer after every page.
- No smaller event waits: nothing is done. One saved story of the seven is so.

## 3. Marks (set before the build)

From saved pages, no model.

1. Each of the 6 saved stories that lost the turning point of the act in play with another event waiting has a turning point again
   on the page of the loss: 6 of 6.
2. On every saved page whose act has a turning point that waits, the rule does nothing: 0 pages.
3. Planted: the turning point is lost after each turn page of every story with a plan. Wherever a smaller event waits there is one turning point
   again, and when the rest of the act's events happen it comes and ends the act: 0 failures.
4. `compass` and `skirmish` replay as they are; all tests pass.

Reported, no bar: how many times the reviser is asked, before and after.

**Not tested by this:** whether an act reads well when a smaller event ends it. That needs play.
