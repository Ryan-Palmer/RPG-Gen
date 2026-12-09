# Evals (v0, Phase 1)

Purpose: tell real progress from noise when prompts, models or rules change. v0 covers state, rules, prose
hygiene and latency, all computed by code. Story-quality judging (a Qwen judge calibrated on ~40 of Ryan's
scored pages) is later work: Holly found uncalibrated judges agree with Ryan no better than chance
(`docs/holly-lessons.md`).

Design reviewed by the advisor (7 Dec). The suite has two halves because scripted stories diverge by seed, so a
label on turn 5 of a story may have nothing behind it.

## 1. Labelled sets (decisions are taken here)

Frozen worlds (`src/RPGGen.Eval/Fixtures.fs`) and one input each, scored against a label a careful DM would
give. `evals/labelled/interpreter.json`: 60 items over 3 worlds (compass-beach, bell-steps, greyhollow-gate).

| Label | Correct if |
|---|---|
| `no-roll` | no Check, Contest or Attack, and nothing refused (since 8 Dec; `RPGGen.Eval compare` rescores older runs) |
| `roll` | some Check, Contest or Attack |
| `skill:A\|B` | some Check or Contest uses one of these skills or abilities |
| `attack:<id>` | an Attack on that target happened (the rules allowed it) |
| `refuse` | an Impossible action, or the rules refused it |
| `rest` | a TakeRest action |

Reported: accuracy and per class (Wilson 95% intervals), **missed-roll rate** (roll/skill/attack items with no
roll) and **false-roll rate** (no-roll items that rolled) separately, **false-refusal rate** (any non-refuse item refused by the Interpreter or the rules), errors, items whose answer changed between
repeats, median latency. Run: `dotnet run --project src/RPGGen.Eval -- labelled --repeats 3 --label <name>`.

`evals/labelled/resolver.json`: 28 Resolver items (frozen world, fixed actions and forced dice, scoring the ops).
Run: `resolver-labelled --repeats 3 --label <name>`.

`evals/labelled/interpreter-confirm.json`: 24 fresh Interpreter items (8 no-roll, 8 refuse, 8 roll guards),
written on 8 Dec after the baseline misses had been read. They guard against tuning to the 60-item set. Run
with `labelled --set confirm` only to confirm a change already chosen on the main set, on both the old and
the new prompt.

### Accepting an Interpreter change (rewritten 8 Dec against a same-session spread)

The first rule ("no right item becomes wrong") failed for an unchanged prompt: the 7 Dec baseline and its 8 Dec
rerun differed by 3 items, and two 8 Dec runs at the same commit (`20261208-111530-head-a`,
`20261208-111804-head-b`) differed by 3 (1 gained, 2 lost). So the noise is about 3 item flips, and some items
shift between sessions.

Each variant runs in the same session as two baselines at its parent commit. Items are compared with
`RPGGen.Eval compare <base>[,<base>] <new>` (runs by folder name or unique suffix; comma-joined runs are pooled); an item is right when it is right in at least 2 of 3 repeats. Accept only if all
hold, against **both** baselines:
1. Refuse items right: at least 7 of 8 (the 80% mark). No-roll items right: at least 14 of 16 (the 15% mark).
2. Roll, skill, attack and rest items: at most 2 lost (within the same-session spread).
3. Missed-roll at most 4%, errors 0, false-refusal at most 4 of 156 answers.
4. On the confirmation set, no class worse by item than the parent commit, after its refuse items are
   refreshed (the 8 Dec object-words wording was chosen while reading them).

**Amended 8 Dec, after the object-check result** (`20261208-114702-object-check` failed clause 1's no-roll half,
which the parent already failed at 13/16, so no change aimed only at refusals could pass it). From now on, clause
1 reads: the class the change targets must beat the spread (more than 3 items gained against each baseline), and
every other class must be no worse than the weaker baseline by more than the spread. The gate marks (false-roll
at most 15%, refuse at least 80%) are still checked at the phase gate, separately from accepting a change.

## 2. Story scenarios (state, prose and latency; not labels)

`evals/scenarios/dev/*.json`: 8 scenarios over 3 openings, 12 inputs each, including three "trouble" scenarios
of reckless or impossible play. `heldout/` runs only at phase gates. Run:
`dotnet run --project src/RPGGen.Eval -- run dev --seeds 3 --label <name> [--no-worn-note]` -> 
`evals/runs/<stamp>-<label>/` with `pages.jsonl`, `scorecard.json` (git commit, model, loaded context, settings),
`report.html` (scorecard and seed-1 stories to read), `log.txt`.

Metrics:
- `TurnFailures` (errors after one retry) and `TransportRetries` (counted apart).
- `InvariantViolations` after every page (Core `Invariants.check`). **Must be empty.**
- `OpRejectionFirst` (first attempts, including the ones a repair replaced) and `OpRejectionFinal`;
  `OpsAcceptedPerPage` (so emitting fewer ops cannot look like improvement); `RepairRate`.
- `RollRate`, `CheckSuccess`, `DcHistogram` (descriptive).
- `GameWords`: pages whose narration has game terms by pattern (`DC 15`, `HP`, hit points, saving throw, d20,
  a number plus "damage", armour class, "level 3", natural 1/20). Ordinary words like "roll" don't count.
- `LengthOk`: pages of 90–160 words; `WordsMedian`.
- `EchoMean`: mean share of a page's 4-word phrases already used in the previous 8 pages.
- `UnknownNames`: pages with capitalised words (not sentence-initial) found nowhere in the state slice after
  the page or the player's input. A cheap proxy for invented people and places.
- Latency p50 / p95 per stage and per page.

### Proposed: `Recreations` (same-name re-creation; 8 Dec, descriptive only, no pass mark)

The Resolver sometimes creates a character who already exists in the story under the same name, which breaks
continuity. Clear cases are rare and are named people ("Barnaby" re-created five pages after he appeared, both
at the cliff foot with the party; "Hooded Figure" re-created four pages later at the fish market). Most counted
cases are generic creatures ("Cave Dweller", "Grey Wolf", "Dread Skeleton"): a second one while the first still
stands. Whether that is a slip or a reinforcement is Ryan's call; six narrations were read, and some present the
new one as a first appearance. Rule, computed by code from the saved pages (`Metrics.recreations`):

- **Name match:** the same set of name words, ignoring case, numbers, "the"/"a"/"an" and word order
  ("The Chapel Keeper 2" = "Chapel Keeper"). Near-names ("Shadowed Skulker" and "Shadow Skulker") do not match,
  so the metric is a lower bound.
- **A re-creation:** a `CharacterCreated` of a NonPlayer on a page after the opening whose name matches someone
  who, **in the state before that page** (what the Resolver saw), is not Dead (Down counts as alive) and is at
  the party's location or at the new character's location.
- **Legitimate, not counted:** repeats within one page (a crowd: "Thug", "Thug" on one page get `-2`, `-3` ids;
  the earlier one is not in the state before the page).
- **Ambiguous, not counted:** repeats of someone dead or elsewhere (a second dockworker in another street may
  be a new person). Known miss: "Wet Shadow" in `-151558-quest-rest` (compass-shore s3) counts on page 10 but
  not on page 11, where the first two stand in a "shelter of the landing" the party had left.
- **Numerator:** pages with at least one re-creation. **Denominator:** pages played (the opening excluded), the
  same shape as `GameWords` and `UnknownNames`. Also reported: `RecreationStories` (stories with one) and
  `RecreationSamples` (names re-created, with counts).
- **Known false positive:** real reinforcements of a generic kind ("Dread Skeleton" -2 to -7 as the party
  presses deeper). Code cannot tell them from a slip without reading the prose; a narration rule is not used.

Offline evidence (`spikes/phase1/recreations.fsx`, 17 saved 24-story runs, 4826 pages, 8 Dec): 100 creations
were re-creations under this rule, on 82 pages (1.7%) in 66 of 408 stories; 30 more repeated someone dead or
elsewhere and 23 were same-page crowds. Per run: 2 to 10 pages. Noise: `baseline-a` and `baseline-b`
(commits `42089a5` and `53c1a16`, which differ only in a progress note) gave 2 and 10 pages, so the same-config
spread covers the whole range seen; the 3 / 10 / 15 same-name creations noted in PROGRESS for `-rules`,
`-rollcheck` and `-quest-rest` (all kinds; the script finds 3, 10 plus 1 loose, and 15) are not a trend. One
24-story run cannot confirm a fix; a change counts only if it moves outside that spread. Three scenarios carry
most of it: compass-trouble (a re-creation in 18 of its 51 stories), compass-woods (15) and greyhollow-descent
(14); every other scenario has at most 8, and the three bell scenarios 7 between them. Opinion (input,
scenario and page position are confounded): these pages are open invitations ("Bram challenges the woods to
show themselves", "Bram shouts up at the cave mouth", "We press on deeper", "We sit down and wait"), where the
Resolver brings on a newcomer instead of using someone already there; only 9 of the 100 inputs use a word of
the re-created name.

Applying it to a saved run: `RPGGen.Eval rescore <run> [--out <file>]` recomputes every story metric from
`pages.jsonl` with the current code (failures and retries from the original scorecard) and writes
`rescore.json` beside the scorecard, which is left alone. On 8 Dec it reproduced every existing `Overall`
metric of all 17 saved runs exactly and gave the same re-creation pages and stories as the script. If old
pages stop reading as the current `Page` type, the script is the instrument.

### Information only: Hostile NPCs created on calm pages (9 Dec, not a gate mark)

While the party only talks, the Resolver sometimes brings on someone already Hostile (the Chapel Keeper greeting
the party as an enemy on page 1). Counted by code from the saved pages (`Metrics.calmPage`, `calmHostiles`,
`isPerson`), a port of an earlier untracked Python counter (deleted under the F#-only rule):

- **Calm page:** a page after the opening with at least one action, every action `NoRoll` or a skill check of
  Persuasion, Deception, Insight, Intimidation or Performance (contests, attacks, rests, saves and other checks
  are not calm).
- **Counted:** `CharacterCreated` events on calm pages of a NonPlayer whose attitude is Hostile.
- **People:** those whose Concept and Name contain none of goblin, wolf, skeleton, zombie, rat, spider, bandit,
  thug, cultist, ghoul, beast, bear, boar, orc, kobold, bat, crab, snake, scout, as whole words with a plural
  s/es (hyphens split words, so "bandit-captain" is a bandit). The Python matched substrings, so "bear" in
  "beard" made an old man a monster; whole words is intended. "Wolves" is not matched.
- **Reported:** `CalmPages`, `CalmHostileCreated`, `CalmHostilePeople` (counts) and `CalmHostileSamples` (people's
  names with counts), in the scorecard and in the `rescore` line.
- **Limits:** the Concept is often a stat-block key, so a Gondolier made as a `bandit` is a monster here, and
  creatures with no listed word ("Salt-Crusted Horror", "Cave Dweller") count as people.

On 9 Dec (`rescore`): `-220503-cap` 88 calm pages, 13 Hostile created, 6 people; `-225742-attitude-order`
91, 13, 9; `-210821-questnote` 88, 17, 10. The Chapel Keeper is created Hostile 2 to 4 times per run.

## Noise and decisions

- Model sampling is not seeded; seeds drive the dice. Stories diverge after the first sample, so seeds are
  **not** paired; the unit of comparison is the scenario.
- Noise: the baseline is run twice (2 x 3 seeds = 6 runs per scenario); a metric's noise is its spread over
  those 6. A story-metric change counts only if it moves outside that spread on most scenarios.
- Decisions on prompts and models are taken on the labelled sets (60 items x 3 repeats, paired by item);
  story runs guard against regressions.
- Never change a metric, label or scenario in the same commit as the thing it scores; prompt or model commits
  cite a run id.

## Pass marks (written 7 Dec, before the first baseline)

Phase 1 gate:
- Stories: `InvariantViolations` empty; `TurnFailures` 0; `GameWords` <= 5%; `LengthOk` >= 80%;
  `OpRejectionFirst` <= 25%.
- Interpreter set: errors 0; missed-roll <= 5%; false-roll <= 15%; refuse >= 80%; skill >= 85%.

The first sanity run (1 repeat, before the baseline, run 20261207-224418-sanity) showed missed-roll 0%,
false-roll 25%, refuse 62%, skill 96%: the false-roll and refuse marks are expected to fail at baseline.
