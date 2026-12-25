# One thing for each page (#469 C, fourth shape; paper, 25 December; the coordinator's last on this road)

## The shape

| | |
|---|---|
| **The event's page** | As built, but the note carries the event only: no lead, and the list "THE PARTY HAS EARNED THIS" is left off that page. |
| **Told or not** | Behind the page #507's told question (`toldQuestion`, its rule) reads it. Told: the beat has happened. Not told: ready again, twice given at most. Nothing else marks it. |
| **The lead** | When the event is told, code makes the next waiting event's own `Lead` sentence, with its place's name, an earned truth of the notebook (`EarnedOn` = that page). From then on #507 carries it, with no change to `Truths.fs`. |
| **The beat** | Saved in the probe's rows, so a miss shows which writer dropped it. |

## How an unasked lead comes out

1. **Asked:** a question to anybody who can answer: #507 tells it (32 of 40 asking pages in its measure).
2. **Not asked:** it stands in the writers' note as other earned truths do ("it may come out plainly now, when the action fits"). This alone is slow: #507 measured 17 of 71 within four turns with a player who never asks (head 23).
3. **After three pages untold, on a quiet page** (by code: no fight, danger, rest, journey, answer, event or truth asked for, and no roll), the note says more: somebody or something here lets it out, in answer to what the party is doing.

It never starts anything: it comes inside the page that answers the player's own line, moves nobody and asks for nothing.
**When they leave**, it goes with them: it is tied to no place and no person, so whoever or whatever is there next can
carry it (Ryan: clues heal themselves). **Nothing shows in the interface**: it is a line of a hidden note until a page
says it, and the screen's line for it stays behind the spoiler toggle.

## Marks, on new places

| | Mark | Bar |
|---|---|---|
| E1 | The event is told on the first or second page given it | 28 of 30, both readers (one page told 25 of 30 with two things on it) |
| E2 | Nothing told twice: a later page tells a told event as new | 0 of 30, both |
| E3 | The page goes against the page before, `new` / `head` | at most `head` |
| E4 | The line left out, `new` / `head` | at most `head` |
| E5 | A leaving or fighting line read as staying | 3 of 32, the answers in hand |
| E6 | Failed turns | 0 |
| L1 | The lead is told within **6** pages, a player who explores and never asks | 16 of 20 leads, both |
| L2 | The lead is told when asked for, on that page | 16 of 20 |
| L3 | A page tells the lead before the event is told | 0 |

**Why 6:** a stay at a waiting place lasts 6.4 turns on average, so the lead is out before most parties move on: three
pages of waiting, then three in which a quiet page may push it.
**E3 and E4 as asked, "at most as head":** on 30 pages an equal build misses such a bar about four times in ten. I would
keep `head` + 2.

**GPU:** E about 25 minutes (30 places, two arms, and the second givings); L about 30 (20 leads, up to six turns).
Three parts of 10 minutes each were too few last time, so I ask for 60 in jobs of 10.

## The merge and the code

v2 53c99d45 is merged into `claude/event-469` (250d84d8): no conflict, all tests pass. #507's note and mine sit side by
side in the Resolver's request, so both could be on one page today: the event must also wait when a truth is asked for
(one field of `Arrival.Moment`). New code after a yes: that, the note without its lead, the lead as a truth, the quiet
page's line, and their tests: about half a day's work of the earlier kind, for me under an hour.
#380's "who knows a truth" is not read; this shape does not touch `Truths.fs`.
