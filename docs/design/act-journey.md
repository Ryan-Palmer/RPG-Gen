# An act is a journey to a place (#469)

24 December 2026. Design and marks, written before any run; nothing is built. Ryan: "we should go to the place where the act happens" and "The acts will have a
narrative of a journey to a place / event and the world will inform and encourage the quest". Counts: `act-endings-count.md`: today the turning point is where the
act starts, was never made, or nothing told the party of it. This replaces `far-place.md`'s "the plan does not know of it".

## 1. What code decides

- **How far, rolled before the writer is asked**, so the story it writes fits the distance. Seeded by the world and the party. Stretches and miles are #348's (`Road.miles`).

  | | Near (a walk, 1 to 3 miles) | A road (4 to 10 miles, a journey) | Days (22 to 44 miles) |
  |---|---|---|---|
  | Act 1 | 1 in 4 | 3 in 4 | never |
  | Acts 2 and 3 | 1 in 4 | 1 in 2 | 1 in 4 |

  The coordinator said "a day away". #348 has no such length: its next one is about two days or more.
- **Which place is allowed:** a `Place` in the cast, not where the story starts, a different one for each act.
- **When it is made: when the act begins**, from where the party then stands, with a way and its miles. It uses `siteRoutes` and #335's line that adds the turning point's place (on `claude/events-336`); nothing else of that branch.
- **Acts 2 and 3:** all three places are named at page 0, and each is made only when its act begins. If the party already stands there, nothing is made or rolled again. The DM screen's log counts it.

## 2. What the arc writer is asked

One new field on each turning point, `Place`, and one line for each act, by its roll:

- `Place: the exact name of the Place in your Cast where it happens. A different one for each act, and never {start}.`
- `Act 1's place is half a day's road from {start}.` (near: "a short walk from"; days: "several days' journey from")

Code checks the three names. A bad one asks for the one redraft that the checks already use. **If it is still bad the arc is kept**, and that act derives its place as today. So no story loses its arc for this.
Code puts the place first in the turn's `Needs`, so no record or event changes and old stories fold as before. The cast stays at most eight, three of them now these places.

## 3. What the players see

- **The map:** nothing new. The place appears once a page names it, by name alone (its description is its name). The map then offers the journey if the way has 4 miles or more.
  Nothing marks it as the goal. The turning point's words and the cast's role never leave the server.
- **One map for the book.** Each act adds its place when it begins; nothing is taken away. (This is how I read "a book on one map per act".)
- **Who speaks of it** is 81bc27bb's: at least one clue that names the place early, three in all, self-healing. I give it the place's id and name.

## 4. The turn waits there

Today a turning point is told wherever its people are, or anywhere once pushed. Added: **not before the party stands at its place.** The people it needs come to them, as now.

- A road or days: the journey page moves the party, and code ends it at the place (47 of 48 pages ended there). A near place is walked in ordinary turns and keeps #435's fault.
- **This line must not land before the clue that names the place.** Without it a story could wait for ever at a place nobody mentions.
- Old stories: unchanged, as their turns have no chosen place (the line reads only places chosen by §2).

## 5. The run

**Sets**, picked by code from saved openings' worlds (before any plan) and listed in the repo before the run: 4 seen worlds to word the two lines, 20 blind worlds, run once.
Head and new side by side on the same worlds, eval mode. Two readers who have not seen the code, blind to the arm.

| Mark | Bar |
|---|---|
| M1 code: plans kept within two tries | new at least head less 1, of 20 |
| M2 code: turning points with a good place (cast place, not the start, all three different) | at least 54 of 60; act 1 at least 18 of 20 |
| M3 readers, act 1: the place is really elsewhere than the start, at the distance told, and the event can happen there | both pass at least 16 of 20 |
| M4 readers, each plan alone: hangs together | new at most 2 fewer than head (both readers pass) |
| M5 readers, opening pages in pairs: which is better, or no difference | pairs lost by both readers at most 2 more than pairs won by both |
| Made on page 0 with a way and its miles; told only at its place; acts 2 and 3; old stories | tests (acts 2 and 3 cannot be measured live: 3 acts of 991 ended) |

**GPU, an estimate from step 1's 10 s a spine and about 10 s a page:** wording 2 minutes, plans 8, opening pages 7: **17 minutes, stop at 25.** LM Studio only. Re-recording the two cassettes at landing is extra, about 8 minutes.

## 6. Least sure of

- Whether a place named at page 0 still fits act 3. The reviser can reword a turning point at an act break; it keeps the place.
- "Near" acts keep today's weakness (no journey page). It could be dropped from act 1.
