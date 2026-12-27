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

## Result (27 December): the field fails, the question after passes

**An event with no place mostly happens where the party already stands.** Today's plans of the 8 unused worlds placed 29 of
48 events. Asked afterwards about the 19 others, the model put 14 at the start, 2 elsewhere and 3 nowhere, and both
readers agreed on 12 of the 13 they were shown.

| | T, today | F, a field | Q, asked after |
|---|---|---|---|
| Events with a place (of 48) | 29 | 48 | 45 |
| of them at the start | 14 | 15 | 30 |
| **P1 fit**, both readers (bar 24 of 30) | 27 of 29 | **20 of 30: fail** | **29 of 30: pass** |
| the same, places away from the start | 13 of 15 | 12 of 22 | 10 of 11 |
| P2, hangs together, each reader | 3 of 8 | 2 of 8 | the plan is T's |
| P4, later events with a clue at an earlier place that names it | 0 of 3 | 11 of 11 | not asked |

- **F fails because the place is chosen after the event is written** (the schema writes `Place` last). In 7 of the 10 misses
  both readers put the event at the start: its words said so already. A second wording with the place first is not tried.
- **P2 measured nothing.** Today's plans got 3 of 8 where the records have 43 to 48 of 48: the brief was new and the sheet
  showed no fronts. F lost n16 and n67 and gained n28.
- **P4 is inside F only and by words.** Of its 11 clues, 8 point on from where they lie, and 3 are sights of the far place
  given to an earlier one.
- **The brief** of #486 was adapted: no opening page, and it took the turning points of acts 2 and 3.
- **Today's own places** were moved by Q three times. The readers had not found two of them there (`OPEN`, `START`), but
  today's fit is high, so **ask only where the plan has no place**.

**Saved stories (reported, not blind, read by me).** The 11 placeless events of the six rehearsal stories, asked with the
world's places on the list (`run/saved.txt`): 9 fit, about 6 of them away from the start (Fish Market, Customs House, the
Side-Vent). One is wrong (a print near the Shuttered Chapel put at the Steps) and one names a place that was not listed.
So in our tales, whose events name places of the world, the question does add places to go to. In a typed world with one
place it does not.

**What this says for the way on.** Placing events is cheap and safe (one closed question each, about 0.2 s). It does not
by itself make an act travel: in the 8 gate worlds Q put 5 later events of act 1 away from the start, today's plans 3. Part 2
could act on those alone.

**Open:** Q with the world's places is untested blind. 7.5 GPU minutes of 15 were used. Runs, sheets, briefs and counts:
`spikes/event-place-469/`.
