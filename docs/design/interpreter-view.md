# What the Interpreter sees (#247)

Written 20 Dec, before any run. Follows #239 (`docs/design/narrator-view.md`: the Narrator's players' view).

## 1. The problem

The Interpreter read the full state slice (`Slice.stateSlice`) and its grammar offered every id in the world
(`Schema.Ids.ofWorld`). So a player's words could resolve to a person, thing or way the world hides, or to a place the
arc made that no page has named, and the slice showed each arc-made person's Concept (the arc's secret role).

## 2. Changed

`Interpret.View` (`Interpret.view world pages`): `PlayersView.seen pages "" world`, the world before the page, as the
Narrator's view without the page's own words (none are written yet).

- **Slice:** `Slice.playersSlice` over it (the Narrator's rules: no one and nothing hidden, no hidden way the party has
  not gone, no unknown place nor who is there, no arc-made Concept, no quest, fact, lore or promise naming those).
- **Grammar:** `Schema.Ids.ofSeen`: characters `PlayersView.showsCharacter`, items `showsItem` (not destroyed),
  locations not `Unknown`, quests whose title and goal name nothing hidden. In `ofWorld`'s order, so a world that hides
  nothing gives the same schema text.
- **Orders call (a fight):** the role lists stay the fight's (anyone in the fight is seen); characters, items,
  locations and quests are the view's, and the exits come from the view's world (`Commands.exits`: a way to an
  unnamed arc place is tagged hidden there).
- **Attack and target questions:** read the view's world (`AttackChoice.offeredTargets` and `Obstacles.offered` already
  skip what is tagged hidden; the view adds the arc layer).
- **Unchanged, real world:** every code check (`answerChecks`, `orderChecks`, `Obstacles.settle`, `Mechanics`, the
  object check, the roll, rest and no-magic questions). `Targets.refuseAbsent` reads the real world and the view's
  slice text.
- **Eval:** `Labelled.run`, `Labelled.recheck`, the fight-orders command and `FightOrders.recheck` use the same view.

**#255** (a tag-hidden person's name in free text is not filtered) is left open. With the person's id in no enum, words
that name them cannot resolve to them (test). Fixing `PlayersView.hiddenNames` would also change the Narrator's prompt,
which this A/B does not measure.

## 3. Measured first (no model)

- **Frozen sets:** every frozen Interpreter and fight-orders item's request (schema and prompt) is byte-identical to
  the full-slice request (`FeatureRequestTests`): no fixture hides anything. So `labelled` on head and new sends the
  same requests, and its A/B measures only noise.
- **Cassettes:** compass and skirmish replay unchanged (Engine tests 295/295): no re-record needed.
- **Saved play** (`spikes/interpreter-view-247/replay.fsx`, `dropped.fsx`), runs `20261219-204834-245-dev-head`,
  `-dev-new`, `20261219-170151-239-head`, `-239-new`: the Interpreter's request changes on **840 of 1152 turn pages**
  (73%). Lines dropped on the two 245 runs: 645 under OTHER KNOWN PLACES (unnamed arc places), 327 under HERE (ways
  to them), 227 people here (unnamed, or a Concept removed), 74 things here, 31 lore, 1 fact. **No stored action on any
  of the 1152 pages named a character or item id the view does not offer**, so the bug did not show in these runs; the
  change is a guard plus a large change to the prompt in play.

## 4. Marks (written before any run)

**A. `labelled --repeats 3`, head (v2) against new, separate build folders (`.run/eval-head-247/`,
`.run/eval-new-247/`), same session.** Requests are byte-identical (section 3), so any difference is noise. Pass when,
by `compare head new`:

1. LOST at most 3 items (the same-session spread, docs/evals.md "Accepting an Interpreter change").
2. Refuse items and no-roll items: new no worse than head by more than 3 items.
3. Errors 0; missed-roll at most 4%; false refusal at most 4 answers.

**B. Optional, if the coordinator gives the GPU: `run dev --seeds 3`, head against new**, the only check of the
in-play change (73% of turn pages). Pass when:

4. `TurnFailures` 0 on both.
5. `RollRate` and `CheckSuccess` within each other's Wilson 95% interval.
6. `OpRejectionFirst` new no more than head + 3 points.
7. Every new page whose stored action is `Impossible` with a "there is no ... here" reason (`Targets.refuseAbsent`)
   is read by hand: none refuses a person the players know (named on an earlier page).

Reported, no mark: Interpreter latency (the prompt is shorter), the replay counts above on the new pages.

## 5. Results

Not run yet.
