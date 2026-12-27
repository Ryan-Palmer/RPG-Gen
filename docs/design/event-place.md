# Events that have places, and a way laid to them (#469)

27 December. Plans only: no story is played and nothing is built into play. Marks frozen before any model call.

## Why

11 of 24 act-1 events in the six rehearsal stories have no place: 10 list no cast place in `needs`, 1 lists a place that
was never made (`spikes/event-leads-469/placeless.txt`). 1,085 of 1,935 clues sit at their own event's place.

**The risk, known.** Fields added to the planner's request have broken plans twice (#469: 17 of 20 that hang together
fell to 10, `first-mystery.md`), and planning over given places did once (#327: 36 of 48). This step adds a field to
that request. So the harm mark below decides as much as the fit mark does.

## The arms

- **T, today:** the plan as `v2` writes it.
- **F, a field:** the spine writes up to five places first, each with an id (`P1` to `P5`; `START` is the start), and each
  turning point chooses one id. Act 1's call may write two more (`N1`, `N2`), and each of its events chooses one. All
  required, all enums, so the list grows before the event takes from it. Code turns the id into the cast place. After
  the routes, each event of act 1 but the first must have a clue at an **earlier** place (the start, or the place of an
  event listed before it; the turning point is last) whose words name the event's place. Code checks, asks the routes
  once more, and counts what still misses.
- **Q, asked after:** T's plans unchanged, then one closed question for each event of act 1 and each turning point:
  "Where does this happen?", the plan's places and the start, or none of them. It cannot harm a plan. It cannot add a
  place the plan never wrote.

## Worlds

- **Wording:** `spikes/act-journey/play-worlds.json`, as many as needed.
- **The run:** the first 8 of the 15 reserve worlds of `spikes/act-journey/shut/draw.tsv` (n62, n28, n67, n16, n17, n35,
  n07, n66), which no model has seen. One draw each for T and F.

## Marks

| | Mark | Bar |
|---|---|---|
| P1 | **Fit.** 30 events and their places for each of T, F and Q, drawn by hash, in one mixed sheet; two blind readers with the brief of #486 unchanged ("where does the event happen"). Both say `PLACE`, or `START` when the place given is the start | F or Q: at least 24 of 30 (the words reading got 17) |
| P2 | **Harm.** Each reader, each plan of T and F, mixed and unmarked: does it hang together? | F at most 1 plan below T, each reader |
| P3 | **A place.** Events of act 1 and turning points with a place | reported |
| P4 | **The way there.** Later events of act 1 with a clue at an earlier place that names it | F at least 9 in 10, after the second ask |

8 worlds are few: P2 can only show a large harm. A pass of P1 and P2 goes to the coordinator; nothing is played.

## Part 2 and one event at a time

Today the earlier clue would **not** be offered. The notebook holds the aim's secret alone, and clues come from the
notebook. In 455 saved stories the party stood at an earlier place while a later event waited for 778 of 805 such events,
and that event was the aim then for 116 (`spikes/event-leads-469/earlier.fsx`). So part 2 needs one change in play, built
only after the plans pass: **a clue laid at an earlier place is on offer whenever the party is there and its event waits,
aim or not, and that one find tells the lead** (earned and told, so no page tells it twice). The aim does not move.

## Cost

Up to 15 GPU minutes. If F is built, both cassettes must be recorded again.
