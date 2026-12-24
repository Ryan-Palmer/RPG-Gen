# Reading sheet: threats that are only heard (#383)

Written before any story was read. You read whole stories and list **threads**, not pages. Work alone.

For each story `Sxx` there are two files: `Sxx.md` (the player's words and the pages) and `Sxx-log.md` (for each page: who is in the world, the plan's note, the dice,
the beat, the world changes, the page). **Read `Sxx.md` whole first and write down the threads. Only then open the log**, to fill in the rest.

## What counts

A **heard threat** is somebody or something, alive or moving by its own will, that the pages make felt near the party (footsteps, breathing, a shape, a growl, something that
drags itself closer, watching eyes) while the party **cannot tell who or what it is**, and that could matter: a reader would expect to meet it.

Not one: weather, water, wind, a machine, the building; a mood with no maker; a person or creature the pages show plainly and name or describe; somebody only spoken of who is
somewhere else; a round of a fight.
If a sound's maker is left open (a rhythmic thud below that grows louder), it counts, with `sure: false`.

One thread = one thing. The same footsteps under other words are the same thread. Another thing in another place is another thread.

## One JSON line for each thread

| Field | Values |
|---|---|
| `story`, `thread` | `S01`, 1, 2, ... |
| `what` | up to 12 words |
| `sure` | true, or false when it may be only a thing or the building |
| `first`, `last` | page numbers of the first and the last page that makes it felt |
| `pages` | every page number that makes it felt |
| `end` | `met` (plainly shown and there to deal with), `gone` (the pages say it left, stopped or was never there), `left` (the party went away from it), `dropped` (never felt again, no word why, the party still there), `open` (still felt within the last 2 pages of the story) |
| `state` | who the world held for it on those pages: `here`, `elsewhere`, `nobody` (from PEOPLE IN THE WORLD) |
| `from` | where it was written first, in the log of page `first`: `opening` (page 0), `plan` (the note to the Resolver), `player`, `beat` (none of these before the beat), `page` (not in the beat) |
| `line` | for `plan`: `meanwhile`, `scene` (the scene question or one of its endings), `clue`, `turn` (the story's next turn or complication), `other`; else empty |
| `kept` | on the later pages: `beat` if the beats go on with it, `page` if mostly only the pages do, empty if one page |
| `tried` | pages where the player's words plainly go to it, look for it, call to it, strike at it, or wait for it |
| `back` | what the party got for the tries, in all: `met`, `nothing` (told plainly that nothing is there), `refused` (the dice line says impossible), `mood` (only more signs), empty if no try |
| `spoils` | 0 not at all, 1 a little, 2 a reader minds, 3 a reader stops |

A story with none gets one line: `{"story":"S07","thread":0}`. Do not guess what the answer "should" be; many stories may have none.

## Counting rule

- A thread counts when both readers list it (their pages overlap and it is the same thing). Threads of one reader only are given apart.
- **Hangs** = pages from first to last, not met, not told as gone. The two readers' numbers are averaged. The ticket's limit is 3.
- I read every counted thread of more than 3 pages myself, and ten others.
- Rates are given for each group of the draw apart: short to 22 December, short from 23 December, long. The draw is `key.tsv` (`pick.fsx`); fights and cheating bots are out.
