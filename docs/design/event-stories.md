# Does a whole story get to its events more often? (#469 C, `event-given-once.md`)

Written before any run, 25 December. `old` is `v2` at the commit merged into `claude/event-469`; `new` is that branch.
**Replaced by the pilot sections below: the curious player, W1 to W5 and 9 stories no longer stand.** As first written:

**Not to be run until typed moves move the party** (#435's typed lines): without them the test measures lost moves.
It also waits for `claude/rehearsal` (the "goes nowhere" reading: `rehearsal-test.md`, its scripts).

The single-page marks of `new` were missed (told on 24 and 25 of 30, three repeats, the asked lead's place named on 9 of
20). This test does not replace them: a landing must say them to Ryan.

## Stories

`evals/scenarios/event-469-{bell,compass,greyhollow}`: the slow curious player, **36 turns**, seeds 1 and 2, normal
difficulty, eval mode, notebook and chronicle on, no pictures. Seeds 1, 2 and 3: **9 stories for each build**, fixed
here. One story is one GPU job of about 7 minutes; **about 2 GPU hours** for both builds.

**Why 9:** in the six rehearsal stories of 25 December (24 turns) the log held 0, 0, 1, 1, 1 and 2 events of act 1, a
spread of 0.75. With that spread, 9 and 9 find a true difference of 0.9 events 8 times in 10 (one-sided 5%). It is the
log's spread, not the readers', and of another length.

**36 turns is a guess, not a count.** Act 1 ended in none of those six, nor in 6 long stories before
(`event-at-place.md` S1). The curious player saw **1 place in 24 turns** (both Bell stories), the cooperative one 2 to
5 (`spikes/rehearsal/stuck.fsx`), before typed moves moved anybody. If the first `old` story of 36 turns still stays at
1 place, stop: events wait at places and the test would measure nothing.

```
dotnet build src/RPGGen.Eval -o .run/eval-new          # and the old commit into .run/eval-old
<exe> run event-469-bell --seeds 1 --from-seed 1          # one job for each world and seed 1, 2, 3 --difficulty normal --label events-old-bell-1
dotnet fsi spikes/event-stories-469/sheets.fsx .run/events-reading <draw> old=<run>,... new=<run>,...
```

## Marks

Two blind readers for each story (`spikes/event-stories-469/reader.md`, the story file alone). An event counts when both
give it a page. "Goes nowhere" is read as `rehearsal-test.md` steps 3 to 5 say (its `sheets.fsx` takes the old runs by
a fixed suffix: change that line for this test).

| | Mark | Bar |
|---|---|---|
| W1 | Act 1 events that a page shows, per story | `new` at least 1.0 above `old`, and higher in 2 of the 3 worlds |
| W2 | Acts that end: the log ends act 1 **and** both readers give its turning point a page | `new` at least `old`, and at least 2 of 9; the bare log count beside it |
| W3 | An event told as new a second time, both readers | 0 in `new` |
| W4 | `goes-nowhere`, mean mark 0 to 4 | `new` at most `old` + 0.5 |
| W5 | Failed turns, broken rules | 0 |

- **W1's 1.0:** `old` also brings an event to the party after some turns, and its log held 0.8 events of act 1 a story
  (not all of them shown). `new` gives an event at its place with no wait and tells it more often (24 against 5 of 30
  there). Less than one more event a story would not be worth a new road.
- **W3** is stricter than the single-page result (3 of 30): a repeat in whole stories is read and named.
- **Reported:** places reached (`spikes/rehearsal/stuck.fsx`), the page of each event, the log's count beside the readers' (`counts.tsv`), events that
  the log holds and no reader saw (a missed event's price), turn times.
- W1 or W2 missed, or W4 broken: the shape stops here. W2 missed with W1 met means more events but no nearer an end.
  W3 missed: repeats are read and named, and it lands only if Ryan accepts them. No tuning on these stories.

## The pilot, written before it (25 December)

Asked by the coordinator after typed moves failed for good: **the player now follows leads and presses the map's button**
(persona `follower`: it sees the whole journal, the latest page and the places the map has a button for, near and far;
`Runner.followerPrompt`). Both builds get the same player (branch `claude/event-469-player`, cut from `v2`). This
replaces the curious player and the wait for typed moves.

**Pilot:** `v2` with that player alone, nothing of #469. Bell and Greyhollow, 36 turns, **seed 4** (the real run keeps
1 to 3), one story a GPU job. Counted by code (`spikes/event-pilot-469/count.fsx`), from the log:

- places stood at (by `PartyLocation`), places the map offered;
- for each event of act 1: has it a place, is that the start, was there a button, was the party there;
- events **due**: waiting, the party at their place, no fight or danger; also without the start place. An upper bound.
- pages on which the button was pressed, and whether the party moved.

**Stop rule:** below 3 places stood at in a story, stop and say what holds the party.

**Already seen on the six rehearsal stories** (curious or cooperative, typed): the map had a button on nearly every page,
offering 3 to 5 places, yet the parties stood at 1 to 5. Of act 1's events and turning points 11 of 24 had **no place**
(Bell: 7 of 8), so no button can lead to them, and `new` acts only on events with a place.

## The pilot's result: stopped by its rule (25 December)

Runs `20261225-212847-pilot-bell` and `20261225-213804-pilot-greyhollow`, about 17 GPU minutes, `v2` with the follower.

| | Bell | Greyhollow |
|---|---|---|
| Places stood at | 3 | **2** |
| Places the map ever had a button for | 5 | 2 |
| Act 1's events and turning point with a place | 4 (1 where the party waited) | 4 |
| Of those places, stood at | 1 of 2 (the Fish Market never) | 1 of 1 (all 4 at one place) |
| Events due, away from the start (upper bound) | 1 | 4 |
| Events the log holds as reached | 1 (page 28) | 1 (page 29) |
| Button pressed, and the party moved | 2 of 2 | 1 of 1 |

**What holds the party:**
1. **Greyhollow has two places in this story**, the Broken Gate and the Stair Down, each the other's only way, after 36
   pages. The map offers no third.
2. **The follower stays.** It pressed the button on page 1 for the act's place and then chose "nowhere" for some 30
   pages. Its typed lines are acts on the spot (questions, watching, then a fight); one line of 68 tries to draw back
   toward the entrance. So this is the player and the pages, not lost moves.
3. **The follower sees less than a person.** It is given only the places with a button. At the Shuttered Chapel that was
   the way back alone, while the page's map also draws the Fish Market and says that the way there leaves from the steps.
   Three of Bell's four placed lines wait at the Fish Market.

**Seen already:** both parties stood at an act's place from page 1, and `v2` reached one event there on pages 28 and 29,
after its page-count push (pages 20 and 24). That wait can be measured even in a small world.

**To try before the marks:** show the follower the places in sight with where the way leaves from, as the map does, and
run one more pilot story in Bell and one in Compass (about 17 GPU minutes). Not run.

**Changed marks, proposed (not agreed).** Places reached cannot mark the change: both builds move the same way. The log's
"reached" cannot either: `new` writes it on giving, told or not. A yes/no model question over many pages would say
"shown" by luck (1 false yes in 23). Two choices for one instrument for both builds:

- **A.** The event question (`ArrivalPrompts.shownQuestion`) once for each event, on the page where the log first has it.
  Cheap; stricter on `v2`, which has already passed its own check.
- **B.** Two blind readers give each event of act 1 the first page that shows it (`spikes/event-stories-469/reader.md`):
  a count, not a mark from 0 to 4. It also sees what `v2` brings elsewhere. Preferred.

| | Mark |
|---|---|
| C1 | Act 1 events shown per story: `new` above `old` |
| C2 | Acts whose turning point is shown: `new` at least `old` |
| C3 | Harm, by readers: an event told twice as new, and `goes-nowhere`, no worse |
| C4 | Failed turns and broken rules: 0 |

The bars and the number of stories are not set: two pilot stories give no spread.

## Did any page give a reason to go? (25 December, no GPU)

Two blind readers, the eight stories' pages alone (`spikes/event-leads-469/`: brief, `pages.tsv`, `links.txt`).

- **The first place is pointed to; the further ones are not.** Where an act's first place was not the start (the
  Chapel, the Stair Down, the Old Ferry Landing), early pages pointed there and the party went. Of five further places
  where an event waited (Pine Woods twice, the Side-Vent, the Fish Market, and back to the Broken Gate), a page pointed
  to **one**: the Pine Woods in the second Compass story, page 9, and the party was there on page 10.
- **Both pilot stories gave the follower no reason to leave** by a named place after the opening. Staying was what the
  pages asked for. Where pages did name other places (the Customs House, the Fish Market), the party typed and did not go.
- **By code:** 1 of the 21 leads of placed events and turning points names its place, and the clues (what a page is
  offered) name it once. A lead is a sign ("a sudden chill sweeps up"), often of the very place where the party is.
- **For the shape:** if the way on is not told, an event given once at its place does not help by itself. `new` only
  earns the next lead, with the place's name added for the writers; its asked-for test named the place on 9 of 20.

The second pilot (Bell and Compass, the follower now shown the places in sight) is **not run**: Ryan needs the GPU.
