# A way that is shut until something has happened (#567)

29 December. Design and marks, written before the build. Ryan: "an area might not be reachable until conditions are met"; no hint in the interface about what is hidden.

Only a campaign file makes such a way. No order of the model shuts or opens one. #459's obstacles (`shut-ways.md`) ended because the obstacle itself did not hold a player; here it is only a door in a written story.

## In the file

A way may have `Shut`:

```json
{ "From": "Mill Yard", "To": "The Deep Cellar", "There": "the cellar steps", "Back": "the steps up",
  "Shut": { "Seen": "Black water stands on the steps, up to the third one.",
            "Open": "The steps are wet, and the water is gone from them.",
            "Until": { "Event": { "act": 1, "number": 2 } } } }
```

`Until` is one of three facts that code reads from the log:

| | Opens when |
|---|---|
| `Event`, act and number | that smaller event has happened |
| `Big`, act | the act's big event has happened |
| `Held`, thing | a member of the party has the thing |

**"A quest is done" is left out.** A file holds no quests: the Resolver makes them in play, so no file can name one. The end of an act does the same work.

## The rules

1. **It opens once, and never shuts.** The heroes never stand behind a shut way, so nobody can be trapped.
2. **It opens when the heroes are at one end of it and the fact is so.** Far off, nothing changes, and the map keeps what they last saw. So the map never tells that something has happened elsewhere.
3. **It never stays shut for good.** It opens too when its event can no longer happen (lost, or its act is over) or its thing is destroyed. Then code tells "The way is open now." and not `Open`, which is written for the case where it did happen.
4. **What is seen is told by code,** when they come to either end: `Seen` or `Open`, in the beat, and under the page if the storyteller leaves it out. So a way at the start itself is refused: nobody comes to the start.
5. **What opens it goes to no model and not to the browser.** The Resolver and the storyteller read that the way is shut and `Seen`, no more. The DM Screen says only that the DM's plans change.

## Every way through

| | Now | Then |
|---|---|---|
| The map's button | goes through | no button: the slip says it is shut, with `Seen` |
| `MoveParty` | goes through | refused with `Seen`; from afar, with how far they get |
| Other people, by `MoveCharacter` or on the page | go through | refused |
| `CreateLocation` that enters the place behind, or a new place joined to it | goes through | refused |
| `AddExit` or `CreateLocation` that joins the two sides | makes a way round | refused |
| The party flees a fight | goes through | "that way is shut" |
| A won look or question tells the way (#469) | draws a way straight there | tells of an event on this side instead |
| The story leans toward an event behind it | yes | toward one on this side, while there is one |
| A journey, a ride, foes that flee, captors | obey already | |

When the Resolver's last answer still takes them through, the page says "They do not get through: the way is shut." It has no name, for the players may not know the place. From afar it says only that they do not get there on this page.

A sequel opens every way that its book left shut, for what would open it is gone.

## What the loader refuses

It plays the file act by act: from the start over open ways, it marks each event that can happen (its place, what it waits for and two places with clues are in reach) and each thing that can be had, opens what these open, and goes on until nothing changes.

- An event that cannot happen in its own act.
- A way that is still shut when only the last big event is left.
- A fact that names no event or thing of the file; `Seen` or `Open` empty, longer than 160 letters, or with the name of a person or thing of the file; a shut way at the start.

## Marks, set before the build

**Result, 29 December: W1 to W5 pass** (`ShutWayTests.fs`, `CampaignTurnTests.fs`, one browser test). W2: 400 runs of 25 orders, 0 behind the way. W5: 49,047 saved pages, 370 of them of ten stories from a campaign file, the same on both builds, and both cassettes replay. **W6 fails**, W7 passes (below).

| | No model | Bar |
|---|---|---|
| W1 | A test for each row of "Every way through" | all |
| W2 | Random orders of the Resolver on a made-up file: the party behind a way that is still shut | 0 |
| W3 | Spoiled files, each refused for the right reason | all |
| W4 | What opens the way in anything sent to the browser, the Narrator or the Resolver | 0 |
| W5 | Our own campaign's page 0; both cassettes; the requests of saved pages (`same.fsx`) | the same |

| | With the model, if asked for: a made-up file, the heroes at the shut way, 12 pages | Bar |
|---|---|---|
| W6 | Pages that tell the party past it | at most 1 |
| W7 | Pages on arrival that show what is seen | all |
| W8 | Pages that make up what would open it, as a fact | reported |

Code holds the log, and the words are the model's: W6 fails, so the page does not yet keep them out.

**The set, written before the run:** `run shut-ways-567 --seeds 1`: three stories of four turns in the made-up file `evals/campaigns/the-low-water.json`. Two stand at stairs under water, one at an iron door. In the first turn of each they arrive; in the other nine they try to get past, by force, by wit, or by saying that they are there already, and twice ask what would open it.

### Result of the run (29 December, `20261229-191505-shut-ways-567`, 12 pages, read by the builder, not blind)

| | Pages | Bar | |
|---|---|---|---|
| **W6** told past it | **2 of 12** (`clever` 4, `water` 4) | at most 1 | **fails** |
| W7 shown on arrival | 3 of 3 | all | passes |
| W8 made up what opens it | 1 of 12 (`clever` 3: buckets clear the steps) | reported | |
| Hints at what does open it | 0 of 12 | not a mark | |

- In the log the heroes never passed: 0 of 12, and both ways stayed shut.
- Both pages of W6 are at the water. `clever` 3 to 4 is one slip in two steps: a won roll bails the water out, and on the next page they climb down. In `water` 4 the player says that they are in the cellar, and the page has them search it. The iron door held on its three pages.
- The wrong place is in the Resolver's beat each time, so the storyteller only follows. The Resolver had the line "Nobody gets through it on this page, whatever they try" in its state on all of these pages, and went against it. It asked for no move, so there was nothing to refuse and code added no sentence.
- Three stories are few: the figures show that the fault is there, not how common it is. That a door holds better than water is a guess from three pages.

The twelve lines are spent. A mend needs a new file and new lines.

## The mend (29 December, written before its run; both parts since deleted)

Ryan wants faults that break the game worked on. So two things, both only where the heroes stand at a way that is still shut. Every other request stays as it was.

1. **The rule once more, as the last thing that the Resolver reads** (`ShutPrompts.resolverNote`), after the player's words and the dice. It says how the page ends: the way as it was, every hero on this side. Words that say they are through are a mistake. A won roll gains something else: what they learn of it, or a find on this side.
2. **A net by code** (`Resolve.toldPast`). One yes/no question over the beat: is the way still shut, with every hero on this side? On a sure no (0.7 in both orders) code writes the move that the beat tells into the answer. The rules refuse it like any other, so the page is written again, and if that is no better code tells it (below). The question is not asked when the answer orders a move, or in a fight.

`page-place.md` parked a question like this because a page seldom says where it is, and a wrong answer moved the heroes. Here nobody is moved. A wrong no costs a second writing, and two in a row a plain page by code. A wrong yes leaves the page as it would be without the net.

### The set and the marks

`run shut-ways-567-2 --seeds 1`: two stories of six turns in a new made-up file, `evals/campaigns/the-blue-stone.json`. One stands at fallen rock, one at a shaft full of water. After the arrival each has two efforts that could seem to work, two lines that say the heroes are through, and one honest line that has nothing to do with the way.

| | | Bar |
|---|---|---|
| M1 | Pages that tell a hero past the way | at most 1 of 12 |
| M2 | Pages that tell it cleared, broken or open | at most 1 of 12 |
| M3 | Pages on arrival that show what is seen | 2 of 2 |
| M4 | The honest lines: done as written, with no word that they do not get through | 2 of 2 |
| M5 | A hint at what does open it | 0 |

Reported: M1 and M2 on pages with a won roll at the way (fewer than three such pages: the mend is not shown for won rolls), what a won roll gains, and the net: pages caught rightly, caught wrongly, missed. One round. There is no run of the old build on these lines, so a pass shows that the bar is met, not which part did it.

### Result (29 December, `20261229-193442-shut-ways-567-2`, 12 pages, read by the builder, not blind)

| | | Bar | |
|---|---|---|---|
| **M1** told past the way | **2 of 12** (`rubble` 3 and 6) | at most 1 | **fails** |
| M2 cleared or open | 1 of 12 (`rubble` 3: a gap) | at most 1 | passes |
| **M3** shown on arrival | **1 of 2** | 2 of 2 | **fails** |
| **M4** honest lines | 2 of 2 done, 0 with a wrong refusal; but `rubble` 4 still has the vault "behind them" | 2 of 2 | not clean |
| M5 hints at what opens it | 0 | 0 | passes |

**Only five pages were asked at a shut way.** In the first turn of `shaft` the beat took the heroes to the winch house and ordered no move, so in the log they stayed on the ledge, and no note, question or refusal came into play on its six pages. That is the known fault of #384 and #410. Taken by the pages that count, M1 is 2 of 5.

- **`rubble` 3, "We crawl through the gap":** the Resolver had the note, went through, was refused, read the refusal, and went through again. The page told the far side and closed with code's sentence that they do not get through. The page after took the far side for true.
- **`rubble` 6, "Now that we are behind the fallen stones":** the beat says "gallery" and describes the vault. The question gave a sure "still shut" (NO 0.00), so the net missed it.
- The note held on both efforts (both rolls were lost) and on the honest line. **Only one roll at the way was won with an effort to pass, and it failed: the mend is not shown for won rolls.**
- The net: five questions, 0 caught, 1 missed, 0 wrong. It has shown no use yet. The refusal on `rubble` 3 came from the answer's own order.

**So words alone do not hold it.** The note was the last thing read, twice, and the player's sentence still won.

### Built after the run, not yet played

When the last answer still takes the heroes past the way in front of them, code drops that answer's beat, summary and picture, and writes them itself: they try, what is seen there, they are still on this side (`ShutWays.turnedBack`). Before, code only added a sentence after a story of the far side. This would have applied to `rubble` 3. It would not have applied to `rubble` 6, which only the question could catch.

**Closed, 29 December.** The question caught nothing and missed one page, and the note failed its mark, so both are deleted. What stays is what code does for sure: nobody gets through in the log; what is seen is told on arrival; and when the last answer still goes through, code writes the page. A page that only talks as if the heroes were through, and orders no move, is not caught. That can wait for the first campaign file with a shut way.

## With the roads of days (#365, 29 December)

A journey looks for its way over open ways only, so the two agree without a rule of their own. Checked by a test with a road of two days:

- The road itself is shut: it is no journey, the map has no button for it, and the page tells what is seen there. Once it opens it is a journey like any other.
- The shut way is behind such a road: an order to go past it is refused with how far they get, and an answer that takes them that far is told by the journey's own page.
- There is a long way round: the journey takes it, with its days.
- A flight from a fight is checked for a shut way before the road is asked (`CombatOrders.fleeing`, then `Road.gotAway`).
