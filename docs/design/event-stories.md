# Does a whole story get to its events more often? (#469 C, `event-given-once.md`)

Written before any run, 25 December. `old` is `v2` at the commit merged into `claude/event-469`; `new` is that branch.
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
offering 3 to 5 places, yet the parties stood at 1 to 5. Of act 1's events many had **no place** (both Bell stories:
10 of 12 lines with their turning points), so no button can lead to them.
