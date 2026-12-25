# Whole stories on the build of 24 December, read blind (#481)

## 1. The plan (written before any story was played)

- **Build:** v2 at 303ad7d7, frozen. Played in eval mode with `--difficulty normal` (what a new book gets), seed 481. The older stories had no difficulty.
- **Stories:** 12, each 12 turns, the player's lines written beforehand and never used (`evals/scenarios/night-481-1` to `-4`): 6 talkative (ask people about
  themselves, buy, small favours; 5 of them open with a person made for it), 6 exploring slowly. No line starts a fight.
- **Older stories among them:** 9 from #358's short group, to show how strict these readers are: `325-dev-new` seed 2 `bell-canals`, `bell-night`, `compass-shore`,
  `compass-woods`, `greyhollow-descent`, `greyhollow-trouble`, and the three of `311e-talk`. Readers are not told that there are two builds.
- **Reading:** #358's sheet, section 3, word for word ([story-reading-sheet.md](story-reading-sheet.md)); two readers a story, in batches drawn apart; quotes checked by
  code; the mark is the mean spoil over stories and readers.
- **Compared in two ways:** new against old as these readers mark them, and new against #358's short marks. The first is the fairer one. The lines
  differ too (no fights, more talk), so a difference may come from the lines and not from the build.
- **What 12 stories can show:** a fault in half of them or more, and a large change. A code's difference is called one only when the 90% interval of new minus old leaves out 0.
- **#433:** `opening-check.fsx` over the 12 page 0 records, and each record read beside its page.
- **New fault:** one that no open or closed ticket describes, seen by both readers or found in the log, that spoils (2 or more) at least one story.

## 2. The result (24 December)

All 12 stories finished, 156 pages. Ten readers, two a story, 1,024 quotes, all found on their pages. The raw count is `spikes/night-reading-481/score.py`.

**In short:** stories where the heroes talk to people are better, because people now answer in words. Stories where they explore are no better than before.
The two worst faults are still the same few images and pages that contradict each other. About 33 GPU minutes.

| | New (12) | Old (9) | New minus old (90%) |
|---|---|---|---|
| Would play on, 1 to 5 | 2.71 | 2.28 | +0.43 (+0.11 to +0.74) |
| Turn pages with a spoken line | 59 of 144 | 7 of 102 | |
| The same in the talk stories only | 55 of 72 | 3 of 30 | |

### Talking against exploring

The gain in "would play on" is all in the talk stories. This split was not in the plan, and it is 6 stories against 6.

| | Would play on | An act leads to nothing | Goes nowhere | Dropped | Same images |
|---|---|---|---|---|---|
| New, talk (6) | 3.17 | 0.33 | 0.67 | 0.92 | 2.33 |
| New, exploring (6) | 2.25 | 2.42 | 1.58 | 1.92 | 2.17 |
| Old, all (9) | 2.28 | 1.78 | 1.83 | 1.28 | 2.56 |

In an exploring story the worst fault is a search that finds nothing: #382 and #303 are closed, but the fault is still there.

### The ranking

"#358" is the mark its readers gave its short stories. Only a difference whose interval leaves out 0 is in bold.

| # | Fault | New | Old, same readers | New minus old (90%) | #358 | The worst case |
|---|---|---|---|---|---|---|
| 1 | The same images again and again | 2.25 | 2.56 | -0.31 (-0.58 to 0.00) | 2.38 | `bell-water` p4 and p8: "The mist clung to the surface of the Grand Canal like a heavy, wet shroud" |
| 2 | A page contradicts an earlier one | 2.08 | 1.67 | +0.42 (-0.12 to +0.99) | 1.81 | `bell-eels` p11: they left for the customs house, but "Ysolde leaned toward the eel seller" |
| 3 | Something important is dropped | 1.42 | 1.28 | +0.14 (-0.60 to +0.83) | 1.76 | `greyhollow-below` p5: a goblin "clutching a rusted scimitar", gone on p6 |
| 4 | An act leads to nothing | 1.38 | 1.78 | -0.40 (-1.13 to +0.39) | 1.33 | `compass-cave` p12: "a shoreline that had grown silent and empty of all secrets" |
| 5 | The story goes nowhere | 1.12 | 1.83 | -0.71 (-1.58 to +0.33) | 1.68 | `compass-market` p0 to p12: "the Pale Crew watched from the trees, their knives glinting" |
| 6 | Nobody speaks | 1.00 | 1.67 | -0.67 (-1.39 to +0.08) | 1.14 | `bell-fishmarket` p4: "He muttered a few names of collectors", and none is told |
| 7 | The player's words are not played | 0.88 | 1.33 | -0.46 (-1.26 to +0.39) | 0.63 | `bell-eels` p12: a question for the clerk is put to "the woman" |
| 8 | Vague | 0.83 | 0.61 | +0.22 (-0.36 to +0.79) | 0.36 | `compass-market` p6: "the shadows there have teeth" |
| 9 | Told again | 0.71 | 0.56 | +0.15 (-0.43 to +0.71) | 0.61 | `bell-roofs` p9 to p12: the same watchman arrives four times |
| 10 | A person who wants nothing | 0.58 | 0.56 | +0.03 (-0.58 to +0.58) | 0.44 | `greyhollow-outside` p10: Kargun "remained a silent, watching presence" |
| 11 | Pages built the same way | 0.50 | 0.00 | **+0.50 (+0.21 to +0.83)** | 0.17 | `bell-eels` p2 to p4: a smell, the question again, one speech |
| 12 | Pages end the same way | 0.50 | 0.33 | +0.17 (-0.33 to +0.67) | 0.40 | `greyhollow-outside` p5: "the darkness of the descending stairs seemed to stir, waiting" |

Below 0.5: a mystery never fed 0.42 (old 1.00, #358 0.82), no cause 0.38, against the dice 0.38, other 0.33 (old 0.00), unfair 0.25, unclear 0.25, the same
people 0.21, forced 0.17, puppet 0.12, tone 0.04. **Overwritten 0.00 (old 0.50, #358 0.31).**

### What got better, what got worse

- **Better:** overwritten pages are gone. People speak (#379), and readers would play on more gladly in the talk stories.
- **Leaning better, not shown:** the same images, goes nowhere, nobody speaks, a mystery never fed.
- **Worse:** talk pages are now all built the same way (#497).
- **Leaning worse, not shown:** contradictions.
- With 24 codes at 90%, two or three differences can come from chance. The player's lines differ too: more talk, no fights.

### New faults, each with a ticket

"New" means that no ticket described it, not that the build of 24 December made it.

| Ticket | Fault | Spoil |
|---|---|---|
| #490 | Asking what something costs buys it (5 of the 11 pages that spent gold); the rope was then bought twice | 2, and gold is lost |
| #491 | Somebody else answers in place of the person asked (5 of 56 replies) | 3 |
| #492 | A guard attacks two resting heroes without a word | 3 |
| #493 | Somebody who is already there arrives again on every page | 3 |
| #499 | A failed look takes back what was already found | 3 |
| #494 | A person who joins the party turns into their class | 2 |
| #495 | A torch that went out is burning again | 2 |
| #496 | A named person is suddenly in the heroes' boat | 2 |
| #497 | Every page of a talk is built the same way | 2 |
| #498 | What a person tells about a place is not there when the party comes | 2 |

### Closed tickets whose fault is still there

- **#329, gold only:** `compass-market` p1 to p4 has prices in copper and silver ("Two silver for the glass, dearie"), and each copper costs a gold piece.
  1 of 12 stories. No spoken price in copper or silver on 873 older pages (`433-new`, `433-open`, `325-dev-new`, `311e-talk`).
- **#303 and #385, a won roll told as a failure:** `greyhollow-outside` p7, a 17 against 10 to follow a track: "the swirling grit and shifting dust offered no
  answers". The Resolver's beat already says so. `bell-water` p10, a won Medicine check, tells nothing (one reader).

### The opening's record (#433)

All 12 page 0 records keep their event, and all 12 pages tell it. The corrected name check left nothing out. 6 of the 12 events have a crate, a chest or a boat
being moved (#434, #482).
