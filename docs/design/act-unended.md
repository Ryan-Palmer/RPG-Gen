# Why act 1 does not end, over the long stories since #469 (#288, 27 December)

No GPU. `spikes/act-end-288/unended.fsx` reads saved stories: 21 of 36 pages on builds with #469 in its landed shape
(`way-new3`, the `v2` arm of the point-again run, and the three campaign sets). The hunt's copies of one story, #469's
two earlier shapes and the dropped pointing rule are left out.

**Act 1 ended in 8 of 21, all by page 20.** Generated worlds: 2 of 12. Stories from a campaign file: 6 of 9, but those
are three sets of one scenario on another branch's build, so the two figures are not a fair comparison. An act ends when
its turning point happens, and that waits for two smaller events (or none left). Today's shape can do it: in 5 of the 8 the
turning point was given on the page after it was first found due, in 2 it was given 5 and 11 pages after that, and in 1
the page told it unasked.

## The 13 that did not end

One main cause each. A cure's figure replays the party's own saved places, keeps what the story told, adds what the cure
would tell (one event a page), and ignores fights and how a changed story would have moved the party. So each is a
ceiling. **A** is today's shape never held: every event told on the page after the party stands at its place. **B** is
every event told on the arriving page.

| Cause | Stories of 13 | A gains | B gains |
|---|---|---|---|
| The turning point was open, the party stood at its place, and it was not told | 6 (46%) | 5 | 5 |
| Too few smaller events for the turning point to open | 4 (31%) | 1 | 3 |
| It opened on page 35: too few pages | 1 (8%) | 1 | 1 |
| The page has the party at its place, and the log has them elsewhere | 1 (8%) | 0 | 1 |
| The party never stood at its place after it opened | 1 (8%) | 1 | 1 |
| Told, but not counted | 0 | | |
| The turning point was lost (#486 part 1) | 0 | **#486 would have saved none of these** | |
| **All** | **13** | **8** | **11** |

- **"Told but not counted" is 0 by construction:** an event that is given counts. Only a reader could find a page that
  told one unasked.
- **The log is not always right.** Both readers of the point-again run put the party at a place that the log did not.
  Only its six `v2` stories have those labels (one story changes row above, and Bell 1 of that run has it too). The other
  15 stories have none, so more places may be wrong than shown.

Narrower cures, of the 13: only the turning point, on the page after, 6; on the arriving page, 8. Smaller events only,
0. Any event once the party has stayed two pages, 4.

## Where the pages went

In the 13, of 468 pages: 135 at a place where an event still waited, 114 at an event's place with nothing left there,
219 at a place with no event of the act. Act 1 events happened 22 times on pages 1 to 12, 4 times on 13 to 24 and once
on 25 to 36.

For the turning points alone, in the stories where one was open and the party stood by: an awaited person 6 pages,
another event first 4, found due then held or left 4, the model not sure 4, not asked 3.

On the pages that began beside any event still missing at the end (a page can count for two events):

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
event, which helps where the model was only unsure, and not where the event waits for a person.

## One proposal, and it is small: a pressed way brings the event with it

**When the party presses the map for a place near by where an event waits, that page tells the event.** Today no
arriving page does: an event is found due only after a page at its place, and a page that moves the party holds it
(`Arrival.waits`). On a press the destination is known to code before the Resolver is asked (`PartyMove.press`), so the
note need not be conditional and no question is asked of the player's words. Walking into a place and finding it under
way is what an event that waits there should do; nothing chases the party.

**It is not the cure for act 1: at most 2 of the 13 would end.** That is this change alone, on top of what each story
told, with fights, dangers and awaited people still holding the event. The 11 in the table above needs every other hold
and doubt gone as well. In the 13 it would tell at most 30 events: 9 that the story never told, 21 sooner
(`act-holds.md`, which also tries it with a limit on holds). (127 of the 163 arriving pages in the 21 stories are presses
for a near place.)

- **Also against it:** a person may type the move, which gains nothing. The arriving page carries more. An event counts
  once given, so a page that drops it loses it.
- **If it is wanted,** about 20 GPU minutes first, marks frozen before: press pages from saved stories, played with and
  without the note: the page tells both the arrival and the event, and nothing of the line is lost.

**So no one change makes these acts end.** The waits are spread: an awaited person, a long fight, another event first,
an unsure model, too few events. One smaller fault is noted and not proposed: an event that waits for a person waits
until the party leaves and comes back, so a player who stays is never given it (27 pages, 2 stories).
