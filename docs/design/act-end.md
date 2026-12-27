# Why act 1 does not end (#288)

27 December. The 12 stories of #469 (`way-to-event.md`): 36 turns each, the follower player. No GPU. Scripts:
`spikes/act-end-288/` (`trace.fsx`, `after.fsx`, `live.fsx`). Six new stories ran `503203c71`, six old ones the design
before it; `live.fsx` asks today's code (`db9d50509`) what it would do on the saved pages.

**Answer.** Mostly a fault in the game: **a place is pointed at once.** Events share places, so after the one way there
nothing points back, neither to the other events at that place nor to the turning point. Some is the test player, and one
story is length.

## Each story

"Events" are the smaller events that code recorded (of 3; act 1 needs 2, then the turning point).

| New | Events (turn) | Way told and passed over | Awaited at the end | Would more pages end it? |
|---|---|---|---|---|
| Bell 1 | 1 (8) | none | two events and the turn, all at the Steps | no pointer back after turn 8 |
| Compass 1 | 3, then the turn (10) | none | nothing: act 1 ended | |
| Bell 2 | 2 (6, 35) | one event: there 1 page, left | that event, the turn | likely: enough only on turn 35 |
| Compass 2 | 3 (4, 6, 10) | none | the turn | not for this player: 30 pages unused |
| Bell 3 | 3 (5, 7, 9) | none | the turn | not for this player: 29 pages unused |
| Compass 3 | 3 (3, 6, 11) | the turn: there 2 pages, held once, left | the turn | not for this player: 30 pages unused |

Old stories (no ways, no waiting at places, so they count for no cause below): Compass 1, Bell 2 and Compass 3 recorded
one event each (turns 30, 22, 16); Bell 1, Compass 2 and Bell 3 none. The turning point was awaited in all six. Blind
readers saw 9 events in these six, so code recorded less than the pages told.

**Events per page is not flat.** Compass 2, Bell 3 and Compass 3 had two events by turn 6 or 7 and one more in the 29 or
30 turns after. For a slow human explorer, "would more pages do it" is unknown: the follower is not one.

## The causes, from the five new stories that did not end

**1. The game: a place is pointed at once (4 of 5: Bell 1, Compass 2, Bell 3, Compass 3).** `wayToTell` passes over any
place already told in the act. After enough events the party won a look or a question elsewhere on 9, 12 and 15 turns
(Compass 2, Bell 3, Compass 3; 15 in Bell 1, after turn 8). Today's code offers the turning point's place on **none** of
those 51. In all six new plans at least two events of act 1 share a place; in five, the turning point shares one.

**2. The test player.** It goes where the last page points and does not try the map unprompted: with a button for the
turning point's place on offer, it pressed it 0 of 23, 0 of 25 and 1 of 27 turns. It followed all 14 ways it was told. It
also leaves early (below). A person may press the buttons; we do not know.

**3. Length: Bell 2 only.** It had enough events on turn 35 of 36.

**Also: an event needs two pages at its place** (asked about after the first, told on the second). In the new stories a
stay of 1 page got an event 0 times in 3, of 2 pages 5 in 9, of 3 or more 10 in 11. Where an event was due and the next
page did not tell it: the party left (6 times), or a rule held it for a reason that the saved page does not record (5).

## One rule to try

**A way counts as told only until the party has stood at that place.** If an event of the act still waits there when they
leave, a later won look or question points back to it ("Fresh tracks led back toward ..."). One pointer for each
departure. No clock. A few lines where `WaysFound` is read or written.

On the saved pages it would first fire on turn 10, 14, 9 and 12 in the four stalled stories.

### Marks, set before any run

Today's `v2` against `v2` with the rule, 6 stories each (Bell and Compass, seeds 1 to 3), 36 turns, follower, eval mode.

| | Mark | Bar |
|---|---|---|
| R1 | stories whose act 1 ends | the rule arm has at least 3 more, of 6 |
| R2 | second pointers followed: the party is at the place within two pages | at least half |
| R3 | two blind readers: a second pointer that reads as old news repeated | at most 1 in the 6 stories |
| R4 | failed turns, broken rules | 0 |

**GPU: about 70 minutes** on two lanes (12 stories at 8 minutes each). A longer run is not needed to show this fault, and
a longer follower run would not show what a slow person does.

## Acts 2 and 3: events without a place

Not a dead end, and not a gap to close yet. An event with no place is asked about by the question "has it happened?", as
before #469 (`ArcStep`, `waitsAtPlace`). In the four saved stories with an act-2 plan, 12 of 16 act-2 events had a place
in the plan (4, 4, 3, 1); the low one is today's wording. Closing it needs new wording for the placement question, which
speaks of where the story starts. Do it once act 1 ends reliably.
