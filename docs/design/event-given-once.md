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

## Result (25 December): G1, G2 and G6 missed

| | Mark | Bar | Reader 1 | Reader 2 | |
|---|---|---|---|---|---|
| G1 | The given page tells the event | 26 of 30, both | 24 | 25 | **missed** |
| G2 | Tells as new what the page before had told | 0 of 30 | 3 | 3 | **missed** (`head` has 2) |
| G3 | Goes against the page or line, `new` / `head` | `head` + 2 | 4 / 3 | 4 / 2 | met |
| G4 | The line left out, `new` / `head` | `head` + 2 | 3 / 2 | 2 / 2 | met |
| G5 | Failed turns | 0 | 0 | | met |
| G6 | Asked for, the next page names the next place | 16 of 20 | 9, by the words | | **missed** |

A turn took 7.7 s at the median, `head` 7.3 s. A hero's own thought or act, `new` / `head`: 4 / 4 and 5 / 9. The walk:
38 pages given the event in all, 16 told already, 42 due and waiting, 90 not there. Data: `spikes/event-given-469/`.

**Read after the marks** (numbers are set cards, as in `read.tsv`; the readers' card key is `key.json`). `head` is this
build without the ready state, not `v2`. About 30 GPU minutes in all.
- **G2:** on 19 and 127 (both readers) what comes in again is the event itself, which the check before giving did not
  stop; on 69 it is something else, and `head` does it too. So of G1's told pages, 22 (reader 1) and 23 (reader 2) are
  first tellings.
- **G6 as the coordinator put it ("the lead comes out"), read by two blind readers on the same 20 pages:** the page
  tells the lead on 18 and 17, and says where it leads on 14 and 14. The frozen mark, the place's name by its words, is
  9 (2 of them named on the given page already) and stays missed: a lead is mostly a sign ("bubbles rise from the mud"),
  and the added "It points to X" is often dropped from it (the beat names the place on 9 of 20, the page on 9).
  The lead was waiting on all 20 (`Notebook.waiting`). The asked-for question, run again on Gemma on the lines alone
  (no actions, no answer, so not what the run got; `asked.fsx`, `asked.tsv`), said yes on 8: named 2 of those 8 and 7 of
  the other 12.
- **The missed events** (38, 70, 75, 76, 132 by both readers; 60 by one): no beat or summary of those pages tells the
  event, and none of the six was repaired, so the Resolver's first answer dropped its note. Their notebook's scene,
  pending complication and earned secrets do not hold it; the secrets earned there are the next beat's lead. A reached
  beat's words are still listed as already true to the arc's writers (the next act's detail, the reviser), so the story
  may later be planned as if it had been seen. Not tried by playing on. No cure was built.

So the shape does not land. Code is on `claude/event-469`, not merged.

## Two mends after the result, with no run (coordinator, 25 December)

1. **A dropped event is not "already true".** `StoryArc.unshown`: a given page whose beat has less than one in five of
   the event's own words (not in the place's name or the page before). The arc's writers then read "over: no page showed
   it, so nothing may build on it". On the 30 given pages it names all 6 that a reader found untold, and 1 of the 24
   that both found told (which is then only left out of what has happened). **Chosen on those same pages**, so not proven.
   A turning point that no page showed still ends its act (`givenTo`, as `reached`); the writers read the same words
   beside it. **Where the mends do not meet:** a wrong yes of the check before giving marks an event reached with no
   `BeatGiven`, so `unshown` never looks at it.
2. **The check before giving** now asks the question written for events (`shownQuestion`, 0.9 in both orders), judged on
   unseen pages at 55 of 55 told found and 1 of 23 untold called told (`event-one-thing.md`). The old one found about 22
   of 29 and called none of 30 wrongly. So fewer repeats, at the price of about 1 event in 20 counted as happened and
   never given (its lead is still earned). Not run on the two repeats here (about 4 calls would tell).

**From the merge of `v2`:** a pressed button (#435) takes the party away, so no event is given on that page. No test
reaches it (no test calls the Resolver step directly).
