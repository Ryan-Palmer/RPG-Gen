# When the one who holds the clue is gone (#486)

27 December 2026, on v2 `5d850e9f2`. Ryan: "self healing in that if a key character is killed or otherwise made unable to deliver
the clue, it is worked into some other character / plot point." The two older designs (`clue-healing.md`, `clue-facts.md`) moved
the clue itself and are parked. This page counts again after #469. No GPU.

**The clue is seldom lost now. The event is.** When somebody that an event needs dies, code drops the event. If it was the act's
turning point, nothing takes its place, so the act cannot end. The rule below moves that part of the plot, not a clue.

## 1. What is still lost

`spikes/clue-moves-486/count.fsx` and `beats.fsx`, over the saved eval stories.

**Clues: 6 in 3,217 stories** (41,255 turn pages; 9 more were on the party's own things). Two holders died, three turned hostile, one
thing was destroyed. Five of the six had another clue to the same secret, or their secret was earned later.

| The holder | What happens to the clue today |
|---|---|
| dead, or a destroyed thing | it can turn up anywhere, in its old words |
| hostile | it is on offer when they are near |
| fled, or left behind | it waits for them; after six pages with no clue of its secret in reach, it can turn up anywhere |

An event with a place needs none of them since #469: a won look or question tells the way there, by a sight or by another
person of the plan, whoever is dead. Every new act-1 event has a place; of the saved plans' events in acts 2 and 3, 83%.

**Events: 24 in 16 of 1,181 stories with a plan; 9 of the 156 stories of 20 turns or more.** All were lost on a page of a fight or just after one (7% of all pages are): 12 to a dead
person, 11 to a dead creature, 1 to a destroyed thing.

- **Seven were the turning point of the act in play.** One got a successor from the reviser, 12 pages later. The other six stories
  had none at their end: act 1 could not end, whatever the players did.
- **Why the reviser does not mend it:** its request says to give the lost event to somebody else, but a lost event is not among
  its choices, and Core refuses an edit of one. For a lost turning point it is asked again after every page (12 pages in each of two
  stories), and rewords other events each time.
- Three more were the turning points of acts not begun.
- Somebody whom an event needs turned hostile: 8 events in 4 stories. Fled: 3 in 1. None of the 11 happened later, and of the 19 other events
  that waited in the plans on those pages only 1 did. So the turn is not shown to be the cause. Nothing drops these: the event waits for them for one visit (#469).

The players in these stories seldom kill anybody who matters. A real one may.

## 2. The rule

**When the turning point of the act in play is lost and a smaller event of the act still waits, code makes that event the turning
point at once.**

- Which: the last one in the plan's order that has a place; if none has, the last one. (After the marks: one whose lead the party has not earned goes
  before both, section 4.)
- In the plot step, after lost events are marked and a new act is detailed, also after a page of a fight. So an act whose turning point was
  lost before it began gets another when its events are written, and a saved story that is stuck is mended on its next page.
- It is recorded as the edit the reviser could have made (`MakeTurn`). No question, no words, no new prompt.
- The reviser is still asked about the loss, once, as for any lost event, and no longer after every page.
- No smaller event waits: nothing is done here. One saved story of the seven is so. Since 28 December the act then ends (#564, `act-lost.md`).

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

## 4. Built, and the marks (27 December, no GPU)

`Core/NewTurn.fs`, called in `ArcStep.before`. `spikes/clue-moves-486/marks.fsx`:

| Mark | Result | |
|---|---|---|
| 1. A turning point again on the page of the loss | **7 of 7** | passed |
| 2. The rule acts on a page whose act has one | 0 of 18,079 pages | passed |
| 3. Planted losses that leave the act without an end | 0 of 17,950 | passed |
| 4. The recordings and all tests | as they are | passed |

- Section 1 said six stories with another event waiting. On the page of the loss all seven had one; one of them had none left at its end.
- The reviser's asks about a loss in those seven stories, replayed with none of its edits kept: 65 today, 7 with the rule.
- One more line was needed, found while building: the story now leans toward the turning point also when no smaller event waits any more. It asked
  for two that had **happened**, so with one lost and one told, a turning point without a place never came.
- **Changed after the marks, from a review:** a turning point whose lead the party has already is in reach at once, before the act's other events.
  The first pick took such an event on 453 of 18,024 planted losses. An event whose lead is not earned now goes first, which leaves 46, where there is no other. The marks were run again
  and pass.
- The seven are few, and the rule was written after reading them. Mark 3 plants the loss by hand: it shows that an act can end, not that it does in play.

## 5. Not built: it needs a model

**What the dead one had to say or do is still gone.** The act goes on without it. To give it to somebody else needs one of these, and each needs a trial:

1. **Let the reviser do what it is asked.** Offer it the lost event among its choices, to give to somebody else or to write anew, and let Core keep that
   edit. This is the nearest to Ryan's words, and it mends a request that cannot be answered now. A trial: the 24 saved losses for tuning, planted deaths in new worlds for the gate; blind
   readers say whether the new event can happen and still has the old one's point. **Proposed first.**
2. **Ask whether the event needs the dead one at all.** Of the 24 lost events 11 do not name them, and some of those could happen as they are. By words alone code
   gets this wrong: an event may show the dead one without the name.
3. **Ask whether the fight was the event.** In 9 of 24 the party fought at the event's own place. No page of a fight is asked "has it happened?".

A plain clue in the notebook stays as it is: 6 in 3,217 stories do not pay for a design that failed twice.
