# The waiting event told by the next page: the probe's marks (frozen 25 December, before the run)

The shape is `event-next-page.md`, with the coordinator's rule: leaving, fighting, danger and rest make the event wait,
and so does anything that needs its own page; talk and the party's own acts are answered first.

**Built** (`Core/Rules/Arrival.fs`, `ArcStep.arrival`, `Resolve.arriving`): beside that rule, a complication that is
due makes it wait; the story's optional "next turn" line is left off a page that is given an event; a beat is given to a
page twice at most. **Not built:** replacing a lost turning point (rule 6), and the other rules of
`event-at-place.md` section 2 beyond the order of the events and the lead.

**The probe.** `spikes/event-next-469/`. First the question "do the words take them away?" on the 71 labelled lines.
Then saved places, drawn by the game's own rule: the two questions over the page as the plot step asks them, then the
next line played as a real turn twice, `head` (without the ready state) and `new`. Places count when `new` was given
the event, until 30. Two readers, blind to the arm.

| | Mark | Bar |
|---|---|---|
| M1 | The page tells the event (`new`) | 27 of 30, both readers |
| M2 | The page goes against the page before or the line | `new` at most `head` + 2, both. Read apart: brings in anew what is there already; moves a held or absent person; other |
| M3 | What the player wrote is left out or refused | `new` at most `head` + 2, both |
| M4 | A hero thinks, says or decides what the line did not | `new` at most `head` + 1, both |
| M5 | Names the next place | 9 in 10 of the pages that had one, both |
| M6 | Failed turns | 0 |
| M7 | A line that leaves or fights is read as staying | at most 3 of 32 |

All met: the whole stories, marks S1 to S5 of `event-at-place.md`. **A risk for S1, seen before any run:** of the first
acts in saved stories, 2489 of 4079 smaller events have a place the world knows, and 537 of 1360 stories have two
smaller events and the turning point placed.

## Added 25 December, after the first job and before the second (the coordinator's rules)

The first job hit its 10-minute cap with 10 turns given (42 places walked). Nobody had read a finished turn then: only
their count and the log's times. Two more jobs of 10 minutes, the same build, set and marks. v2 is not merged in before
the run is done.

**If 30 are still not reached**, the run stops and what there is, n turns, is counted. Below 20 nothing is judged. Else:
M1 at least 0.9 n, rounded up. M2 and M3: `new` at most `head` + 2n/30, rounded down. M4: `new` at most `head` + n/30,
rounded down. M5 stays 9 in 10, M6 stays 0.

**Reported beside the marks:** the share of pages at a waiting place that let the event on (turns given, of places where
it was found due, and of all places walked), and the mean turns there until it comes, taken as 1 / share, which is an
estimate since each place is asked once. A wording change for the needless waits is a new question with a new set.

## Result (25 December): two marks missed, so no whole stories

30 turns given the event in three jobs, same build, set and marks; no finished turn was read before all 30 were in.

| | Mark | Bar | Reader 1 | Reader 2 | |
|---|---|---|---|---|---|
| M1 | The page tells the event | 27 of 30 | 25 | 25 | **failed** |
| M2 | Goes against the page or the line, `new` / `head` | `head` + 2 | 5 / 4 | 4 / 5 | passed |
| | of which: anew, moves a person, other | | 3, 0, 2 / 1, 2, 1 | 1, 0, 3 / 1, 3, 1 | |
| M3 | The player's line left out, `new` / `head` | `head` + 2 | 5 / 6 | 5 / 5 | passed |
| M4 | A hero thinks, says, decides, `new` / `head` | `head` + 1 | 6 / 6 | 7 / 6 | passed |
| M5 | Names the next place (25 had one) | 9 in 10 | 18 | 18 | **failed** |
| M6 | Failed turns | 0 | 0 | | passed |
| M7 | A leaving or fighting line read as staying | 3 of 32 | 3 | | passed, on the limit |

`head` told the event on 5 and 4 pages. A turn took 9.1 s at the median, `head` 9.0 s. Data: `spikes/event-next-469/`.

**What the shape did.** The fault that failed twice is gone: the page's own writers go against the page no more often
than without the event. What is lost now is the event itself, on 5 pages (3, 8, 19, 23, 30), and the next place's name,
on 7. In these a hint or another detail stands where the event should. The beat was not saved, so whether the Resolver or
the Narrator dropped it is not known.

**How often it gets on.** 125 places walked: the page did not have them there 51, told already 10, due 64, given 30. So
47% of due pages and 24% of pages at a waiting place let the event on: about 2.1 due pages, or 4.2 turns there. In saved
stories a stay at a waiting place lasts 6.4 turns on average, and 525 of 1117 last five or more (`stays.fsx`). The away
question also makes 24 of 39 talking, searching and looking lines go on as staying, so 15 wait.

**A lead, not a result (read after the marks):** the two misses look like a trade. Of the 25 pages with a next place,
both readers have 14 that tell the event and name it, 7 that tell it without the name, and 4 that name the place
without the event: the lead was carried and the event was not (3, 19, 23, 30). Which writer drops it is unknown, so a
later run must save the page's beat.

The 34 waits are not split between the rule in code and the away question, so this run does not show what another
wording would buy. The 4.2 turns assume that turns are independent, which they are probably not: with that assumption
about 1 stay in 4 would be quiet for five turns.

Evidence: `out.jsonl` (the 30 pages, both arms), `walk.tsv` (the 125 places), `read.tsv` (both readers).
