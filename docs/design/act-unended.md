# Why act 1 does not end, over the long stories since #469 (#288, 27 December)

No GPU. `spikes/act-end-288/unended.fsx` reads saved stories: 21 of 36 pages on builds with #469 in its landed shape
(`way-new3`, the `v2` arm of the point-again run, and the three campaign sets). The hunt's copies of one story, #469's
two earlier shapes and the dropped pointing rule are left out.

**Act 1 ended in 8 of 21, all by page 20.** Generated worlds: 2 of 12. Stories from a campaign file: 6 of 9. An act
ends when its turning point happens, and that waits for two smaller events (or none left).

## The 13 that did not end

One main cause each. "Most a cure could gain" replays the party's own saved places with the cause removed, one event a
page. It ignores fights and what a changed story would have made the party do, so each figure is a ceiling.

| Cause | Stories of 13 | Most a perfect cure of it could gain |
|---|---|---|
| The turning point was open, the party stood at its place, and it was not told | 6 (46%) | 6 (told on the page after arriving) |
| Too few smaller events for the turning point to open | 4 (31%) | **0** by itself (telling every smaller event and no more ends none) |
| Too few pages: it opened on page 35, or the party got there on page 36 | 2 (15%) | 2 |
| The party never stood at its place after it opened | 1 (8%) | 0 by telling |
| Told, but not counted | 0 | 0 |
| The turning point was lost (#486 part 1) | 0 | **0: it would have saved none of these** |

Ceilings for wider cures, of the 13:

| Cure | At most |
|---|---|
| Every event told on the page after the party stands at its place (today's shape, never held) | 6 |
| The same, once the party has stayed two pages | 3 |
| Only the turning point, on the page that arrives | 8 |
| Every event on the page that arrives | 11 |

## Where the pages went

In the 13, of 468 pages: 135 at a place where an event still waited, 114 at an event's place with nothing left there,
219 at a place with no event of the act. Act 1 events happened 22 times on pages 1 to 12, 4 times on 13 to 24 and once
on 25 to 36.

On the pages that began beside an event still missing at the end (a page can count for two events):

| Pages | Events | What stood in the way |
|---|---|---|
| 27 | 2 | It waits for a person who is elsewhere |
| 25 | 1 | A fight or a stand-off lasted |
| 18 | 5 | Another event of the place goes first (one a page) |
| 16 | 10 | The model was not sure that the heroes are there |
| 11 | 7 | Found due, then held or left |
| 6 | 6 | Not asked, another reason |

## Is 36 pages too few?

**No: the stories stall, they are not slow.** One of 27 events came after page 24, and no act 1 ended after page 20.
More pages of the same play would end few of these.

**What this cannot say** is how a person fares. These players move on fast. A slow player gets more pages beside an
event, which helps where the model was only unsure. It does not help where the event waits for a person: that wait
ends only when the party leaves and comes back, so a player who stays is never given it. This ends no act by itself,
but it is a fault for exactly that player.

## One proposal, not built: the turning point meets the party as they arrive

At most 8 of 13, against 6 for any repair of today's shape. Walking into the place where the act comes to its head and
finding it under way is what an event that waits at a place should do; nothing chases the party.

The difficulty is that code learns of a move only from the Resolver's answer (these players type their moves), and the
event must be in that same request. So the Resolver's note would be conditional: "if what they do brings them to X,
then what happens there is this". That has not been tried, and a second writer failed twice in #469. So it is a probe
first, about 20 GPU minutes, marks to be frozen before it: on saved lines that arrive, the page tells the arrival and
the event; on saved lines that do not arrive, nothing of the event is told.
