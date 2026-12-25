# The event is given once (#469 C, fifth shape; 25 December)

`event-one-thing.md` closed with this: no question after the page decides whether it told the event.

## The rules, as built (`claude/event-469`, ded57dbb)

1. A turn page ends with the heroes at a waiting event's place (`thereQuestion`, 0.9 in both orders). If the page tells
   it already (`toldQuestion`, as before), it has happened. If not, the next page may be given it.
2. It waits for anything bigger (`Arrival.waits`, now also a truth asked for) and for words that take the heroes away.
3. The page that is given it: the Resolver's note carries the event only. No lead, and no earned truths.
4. Given, it has happened (`BeatReached`), once. A beat with a place has no "next turn" line and no beat question.
5. The next waiting beat's lead becomes an earned truth of the notebook, told with its place's name added by code
   (`StoryArc.withPlace`), and #507 carries it. This changes #507's prompts for a placed beat's lead in every case.

**A fault found in the build of the third shape:** `ArcStep.before` left the arrival's events out of what it returned, so
in play no event was ever made ready. The probes called `arrival` itself, so their pages stand; the branch never ran it
through a game. Mended, with a test through `before`.

**Old paths not changed:** the push after a long drift may still put a placed beat's words in the pending complication.

## Marks, frozen before the run, on new places (`spikes/event-given-469/`)

| | Mark | Bar |
|---|---|---|
| G1 | The given page tells the event (`new`) | 26 of 30, both readers |
| G2 | The given page tells as new what the page before had told | 0 of 30, either reader |
| G3 | The page goes against the page before or the line, `new` / `head` | at most `head` + 2, both |
| G4 | The line left out, `new` / `head` | at most `head` + 2, both |
| G5 | Failed turns | 0 |
| G6 | Asked for, the next page names the next place | 16 of 20 |

**Why 26 for G1:** a missed event is gone for good, though the way on is not. An act has three: at 26 of 30 a party
misses none of them about 2 times in 3 (0.87³ = 0.65); at 25, 0.58. **G2 may well miss:** the check before giving found
about 3 in 4 of the told events (22 of 29 on seen pages), and 10 of 74 places had told theirs already, so about 1 of 30
given pages may repeat it.

G1 to G5 are read on the 30 given pages, `head` being the same line without the ready state. Each given page then gets
the plot step, which earns the lead. G6: on the first 20 of those where somebody is there to ask and a next beat has a
place, a writer who reads no prompt asks for the lead without saying it; the page names the place (by its words, checked
by code).

**Counted, no mark:** for each given page that readers say did not tell the event, what later text speaks of it as
shown (the page's beat and summary, saved; the plot step's notebook). Reported too: heroes' thoughts and acts beyond the
line, and the beat of every given page.

**Added after the 30 pages, before any was read:** only 16 of them have both an earned lead and somebody to ask, and G6
needs 20. The walk goes on from card 143 for 8 more given pages (`run.fsx 143 22`). They count for G6 only; G1 to G5
are read on the first 30.
