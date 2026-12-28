# An act whose every event is lost (#564, 28 December)

An act ends when its turning point happens. A death can take the turning point, and then a smaller event takes its place (#486). When no
event of the act can still happen, nothing can take its place, and the act stays in play for ever. The book can then never close.

Of the saved stories since 20 December, 14 lost the turning point of the act in play and 3 are stuck so (`spikes/hunt-1228/stuck.fsx`).

## 1. The rule

**When the turning point of the act in play is lost and none of the act's events can still happen, code ends the act and begins the next.**

- #486's rule goes first: while a smaller event waits, that one becomes the turning point.
- Only an act whose events are written. One that is only a sketch gets its events first.
- After a turn page, as with every other end of an act. Never in the middle of a fight.
- It comes before the step that writes an act's events, so the next act is written on the same page.
- It is recorded as `ActEnded` and `ActBegan`, without `BeatReached`: the event did not happen, and the record does not say so. An old story opens as before.
- **The last act:** its end lets the next turn page close the book, as today. While a side job is being played it waits, because the
  main story's own last event waits then too.
- **What the page after is told.** A middle act: nothing new. No page is told that an act ended. The last act: today's line asks the page to answer
  the story's question. When the last turning point was lost, the line says instead that the thing that would have settled it can no longer
  happen, that the page must not say that the heroes won or lost it, and that it leaves open what is open. It names nobody.
- **Campaign stories (#515)** are not on v2 yet. That branch leaves them out in the one `match` of `NewTurn.fs` that both rules use.

## 2. Marks (set before the build)

From saved pages, no model.

1. Each of the 3 stuck stories has its next act in play, or lets the book close, after its next turn page: 3 of 3. The other 11 get #486's turning point and
   no end: 11 of 11.
2. On every saved page whose act has an event that can still happen, or is only a sketch, the rule does nothing: 0 pages.
3. Planted: after each turn page of every story with a plan, every waiting event of the act is lost. The act ends once; the next is in play and
   nothing else of the world has changed (jobs, quests, notebook, things, people). In a last act the book can close, and it does not while a job is played: 0 failures.
4. Planted deaths: whoever all waiting events need dies. The engine's own order (lost events, then the rules) gives the same: 0 failures.
5. The line for the last page names nobody of the plan who is not in the story's question, in every planted last act: 0 lines.
6. `compass` and `skirmish` replay as they are; all tests pass.

**Not tested by this:** whether the last page reads honestly. That needs Gemma.
