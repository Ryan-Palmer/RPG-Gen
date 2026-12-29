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

**Not built:** the rule once more at the end of the Resolver's request, beside the player's words and the dice. The Resolver went against the same rule in its state, so whether the place helps is a guess, and there is no run for it. Instead `campaign-file.md` tells writers to choose a barrier that effort cannot shift.
