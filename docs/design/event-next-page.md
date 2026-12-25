# The event told by the page's own writers (#469 C, third shape; paper, 25 December)

The second writer failed twice (`event-at-place.md` sections 6 and 9). Two parts of it held and stay: reading the
finished page answers "are they there?" (1 false of 30), and naming the next place works (44 of 44).

## Which proven way fits

| Way | How the words reach the page | How often it held |
|---|---|---|
| **#338, the night's event** | a hidden note to the Resolver: "in the beat, what the party did, then this" | told in its moment 12 of 12, 11 of 12, 19 of 20; lost on 1 of 44 pages |
| #379, a person's answer | a field of the Resolver's answer; code appends the line if it is missing | 60 of 60. It carries a quoted line, not an event |
| #400, code's lines for a round | code's sentences that the Narrator must carry | failed: results told wrongly on 10 of 114 pages |

**#338 fits.** One writer, which reads the player's line and the last page, and whose ops move people properly.

## The shape

1. A turn page ends; "are the heroes at X?" is YES at 0.9 in both orders, and the event is not told there already (the closed question): the event is **ready**.
2. On the next turn code looks at the player's line first. If it leaves, or fights, or meets a danger, or a rest is taken: **wait**. Nothing is lost.
3. Else the Resolver gets the note: the event happens here now, after what the party did; stop there; name Y; never what a hero does, says, thinks or decides.
4. Code marks it told. After the page, the closed question reads it; if left out, ready once more (as #437).

## What should win

Saved stories, 71 next lines written while the heroes were at a place with a waiting event (one reader, `spikes/event-469/compete.tsv`):
fight or urgent danger 18, leaves 14, talks to somebody 13, does something of its own 12, goes to the event's matter 9, open 5.

- **If any line that asks for something wins** (the coordinator's rule, read strictly), the event comes on 14 of 71 pages, 1 in 5.
- **Recommended:** the player wins by going first. Leaving and fighting make the event wait; talk and own acts are answered first and the event comes after, on the same page, as at camp. That lets it come on 39 of 71.

## What the 11 clashes would have become

| Clashes | Under this shape |
|---|---|
| 5, 9, 16, 18, 20 (first probe) | held: the page does not have them there |
| 8, 14 (first probe) | recorded as told already, no page |
| 79 | waits: "We jump from the steps into the canal" |
| 16, 53, 85 (second probe) | told by the next page's writers, after the answer (under the strict rule: they wait). Whether they repeat or move a held man again is **not known from paper** |

## Marks, and minutes

30 saved places where the next line lets the event on by rule 2. Each is played twice from the same page and line: `head` (today) and `new` (the note). Two blind readers.

| | Mark | Bar |
|---|---|---|
| M1 | The page tells the event | 27 of 30, both |
| M2 | The page goes against the last page or the line | `new` at most `head` + 2 |
| M3 | What the player wrote is left out or refused | `new` at most `head` + 2 |
| M4 | A hero thinks, says or decides what the line did not | `new` at most `head` + 1 |
| M5 | Names the next place | 9 in 10, both |
| M6 | Failed turns | 0 |

About 60 turns: **about 10 GPU minutes** (#338's 36 pages took 4). Building it: the note, the ready state and rule 2 in code, with tests; no prompt but the new note changes.
