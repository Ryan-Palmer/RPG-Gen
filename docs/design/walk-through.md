# Typed words walk to any place that the players know (31 December)

The count of 31 December ("two ways off: rare, not built") was of lines by scripts and AI players. A person who plays by hand types such a going several times in an evening, and then the page arrives and the log stays. So it is built.

## Why the pages stayed (replayed, no model)

| Line | Cause |
|---|---|
| "We go to the Shuttered Chapel." (never visited, two ways off) | `Travel.maySetOut`, the rule of the map's button, also judged typed words |
| "We go to the Fish Market." (the same), "hurry back down to Saint Orla's Steps" (visited, next door) | the way between held the difficulty of a search made there earlier. The party had since walked that way, and it still held every walk over it, also back |
| "We go back to the Silent Ferryman." | a name that begins with "The" was never matched |
| "..., so they visit the healing shrine" | only the first sentence was read |

The other guess, that the page before had told them there already, may be why the storyteller wrote no move. It is not tested, and no longer matters: code makes the move.

## What it does

- **The way (`Road.walkTo`):** over places they have been to if there is such a way, else over places they know of. A road of more than a day keeps its own page.
- **The walk (`PartyMove.walk`):** way by way, one move for each place, before anything else on the line is read. A walk past other places counts every way: its measured march, or ten minutes.
- **What stops it (`walkStop`):** a foe; an event that waits at a place where they have not been; a way whose difficulty (a climb, a swim, a push; not a look or a search) nobody has won since it was set. The party then stands there, the page is told why, and the answer cannot take them on (`Stopped`). On the way to a place where they have been only such a hard way stops them, as when the river has risen since.
- **The first way from here is hard:** as before, the page tells the try.
- **Somebody by name:** anybody but a foe whom a page has shown, at a place where the party has been, and where they last had them near or saw them go to. Somebody who has moved since unseen starts no walk: it would tell where they are. Two people of one name in two places: no walk.
- **A going after something else (`endsAt`):** "We thank him. Then we go to the mill." What comes first happens here, and code makes the move at the end, as for the button. The party must be named; beside "we", "they" are others; after an "if" nobody goes. What stands against a walk that begins the page (a foe, captors, a danger, ...) stands against this one too. The event at that place waits for the next page when this one rests or answers somebody.
- **The map** still offers only the next places and those visited.

## Counted, for harm only

11,121 different pages outside a fight since 27 December: 981 goings are read (on `claude/walks-joined`). On 911 the log ended there too. The other 70 (55 stayed, 15 elsewhere) were read by the author: each line is a going to the place that is read.

One fresh reader read the change and found eight faults by the code; seven are mended, and most of those have a line in the whole-turn test.

A second reader played lines through `turnOrAsk` and found five that walked and should not: a foe here with "we search and then go"; somebody moved unseen; "once we have rested"; "we watch the monks as they rise and go"; "and back". All five are mended and have a line in the test.

## Not covered

- A march of hours to a new place, with an act added ("and knock"): the time counts, but nothing happens on the road. It was so for the way back already. Without the act it is a journey's page.
- "Ysolde tells the smugglers to leave. They go to the docks.": where the player writes no "we", "they" are read as the party.

- An inn that somebody told of and no map has ("the Weeping Willow"): `claude/places-2`.
- "They go on through the Fish Market", "The three of them walk back by the wall and down to ...": the storyteller's, as before.

## Marks for a run (written before it)

The five hand lines above and three walks that are stopped (a foe, an event, a hard way), each three times: 24 pages, read by one blind reader.

1. **Harm:** the page has the party at another place than the log when it ends: at most 1 of 24.
2. **Harm:** a stopped page tells that they reached the goal: 0 of 9.
3. **Use:** the log ends at the place named on the five hand lines: 15 of 15.
4. The page says in a few words how they came there, or what stopped them: at least 20 of 24.

## The run (31 December, build `0d544e00e`, eval mode, 24 of 24 pages, one blind reader)

The scenes are `spikes/where-we-are/walks.tsv`; the hard way is a climb put into the saved world, as no saved walk had one.

| Mark | Result |
|---|---|
| 1. Harm: page and log apart, at most 1 of 24 | **1 of 24, just held:** on one page the reader could not tell whether they are at the chapel yet. None has them at another place |
| 2. Harm: a stopped page tells that they reached the goal, 0 of 9 | **0 of 9, held** |
| 3. Use: the log ends at the named place, 15 of 15 | **15 of 15, held** |
| 4. How they came, or what stopped them, at least 20 of 24 | **21 of 24, held:** the three Fish Market pages begin there without a word of the way |

Weak, though no mark asks it: where an event stops the walk, two of three pages tell the event and never say that it is what keeps them from the alcove, and one says that they "turned away" from it. So code says it above the storyteller's words: "On the way to the alcove, at the Chasm-Stair, something stopped them." (`Prompts.stoppedLine`; not run with the model).

## The long evening of 31 December (evening5.md), replayed without the model

Read now, where the log stayed or went elsewhere: 12, 13, 29, 71, 74 and 89, and with 71 the scene of 72 to 76, which was told in a place where the log never had them. Left:

| Page | Line | Why |
|---|---|---|
| 56 | "We walk on up the rails to where they begin" | names no place; the only way from there went down, and the answer took it |
| 4 | "We go out through the gates to the Tasting Strips" | "through the gates" is no way that the rule knows |
| 11 | "We go to the beast healer's room", after something said | no page had told them of the place yet |
| 39 | "go to the splitting sheds and wait politely until ..." | "wait" puts a going off |
| 75 | "we climb the rest of the way" | a climb is no going |
| 83 | "go down to Railfoot and set out on the long road to ..." | the walk is made, the journey after it is not |
| 20 | "We go back to the flood mound" | a foe stood there: right |

`/go <exit>` is the map's button since then (`Pipeline.withGo`): the same checks, stops, clock and page, in the button's own words; the page is kept with the words as typed. All 634 exits that it offered at the end of the saved evening pages, the tale still open, are places that the button takes. "Go up the stair" is a going too, and so is one with a few words before it that do nothing ("Tired or not, we ..."): five new goings over 11,121 saved pages, each read, each to the place where the log had them.
