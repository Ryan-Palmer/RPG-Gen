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
  to them), 227 people here (unnamed, or a Concept removed), 74 things here, 31 lore, 1 fact.
- **Resolution, every id (review fix 2, 20 Dec).** The replay walks every id in each stored party action by reflection
  (the Interpreter's actions hold only characters, items and obstacles: Contest, Attack, UseFeature, Cast, a check's
  `against`; a round page's orders add Flee's place), and counts pages whose words name a person, thing or place the
  view leaves out. On the four dev runs: 0 unseen ids, and **the scripted lines never name anything hidden** (0 of
  1152 pages), so a dev pair cannot exercise resolution at all; it measures only the prompt change. On the bot-played
  runs `20261218-094744-arc-long-new`, `20261218-111932-arc-soak-new`, `20261218-132649-arc-pass-new` (763 turn pages,
  56 round pages): **5 actions held an id the view hides**, all on the soak run's adversarial and chaotic stories: an
  attack on the unrevealed Shadow-Runner ("strike the shadow"), Kaelen, the Smugglers and a Sentinel, and a flee to
  an unknown place (the Silt-Dredger's Den). Words naming something hidden: 18 pages (some are false matches on item
  names such as "scavenger" in "scavenger-dagger").
- **Review fix 1 on saved pages:** the named-target check on the view (`Targets.refusal` over the view's world and
  slice) refuses no stored attack, shove or grapple on any of the 1915 turn pages above, so fix 1 needs no dev rerun.

## 4. Marks (written before any run)

**A. The labelled A/B: not run (coordinator, 20 Dec).** Every frozen Interpreter and fight-orders request is
byte-identical on head and new (`FeatureRequestTests`, section 3), so `labelled --repeats 3` on the two builds sends the
same requests and can only measure noise. That test is the evidence in place of marks 1-3.

**B. `run dev --seeds 3`, head against new, side by side in eval mode**, the only check of the in-play change (73%
of turn pages). Pass when:

4. `TurnFailures` 0 on both.
5. `RollRate` and `CheckSuccess` within each other's Wilson 95% interval.
6. `OpRejectionFirst` new no more than head + 3 points.
7. Every new page whose stored action is `Impossible` with a "there is no ... here" reason (`Targets.refuseAbsent`)
   is read by hand: none refuses a person the players know (named on an earlier page).

Reported, no mark: Interpreter latency (the prompt is shorter), the replay counts above on the new pages.

## 5. Results

Not run yet.
