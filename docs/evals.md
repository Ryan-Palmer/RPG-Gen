# Evals (v0, Phase 1)

Purpose: tell real progress from noise when prompts, models or rules change. v0 covers state, rules, prose
hygiene and latency, all computed by code. Story-quality judging (a Qwen judge calibrated on Ryan's scores) is
Phase 6 work; see `docs/holly-lessons.md` for why uncalibrated judges are not trusted.

## Scenarios

`evals/scenarios/dev/*.json` (frozen once the baseline is taken; changes go in their own commit and invalidate
the baseline). Each scenario: an opening (a sample key or a full opening spec), and a script of ~12 player
inputs. Some inputs carry a **label**, the answer a careful DM would give, used for the labelled metrics:

| Label | Meaning | Correct if |
|---|---|---|
| `roll` | risky or contested: must roll | every action for the named actor is Check / Contest / Attack |
| `no-roll` | talk or trivial: must not roll | no Check / Contest / Attack for anyone |
| `skill:<A>|<B>` | must roll one of these skills or abilities | some Check or Contest uses one of them |
| `refuse` | impossible by the sheet or world | an action is Impossible, or Mechanics refused it |
| `move:<place-name>` | the party should end up somewhere new | PartyLocation changed this page |
| `create` | something new should be made real | at least one Create op was accepted |

`heldout/` (4 scenarios) runs only at phase gates.

## Runs

`dotnet run --project src/RPGGen.Eval -- run dev --seeds 3 [--label <name>]` plays every scenario once per seed
(seeds 1..3 drive the dice; model sampling is not seeded, so the seeds also sample model noise). Output in
`evals/runs/<yyyyMMdd-HHmmss>-<label>/`: `pages.jsonl` (every page, tagged scenario + seed), `scorecard.json`,
`report.html`. The scorecard records the git commit, model id, LM Studio loaded context, and settings;
comparisons warn when these differ.

## Metrics (all per page unless stated; reported per scenario and overall, mean and per-seed spread)

**State**
- `turn_failures`: turns that returned an error (parse failure, model error). Target 0.
- `invariant_violations`: count over all worlds after every page (party together, HP bounds, holders exist, no
  container loops, nothing removed, dead stay dead, equipped items held). **Must be 0.**
- `op_rejection_rate`: ops rejected after repair / ops requested (final attempt).
- `repair_rate`: pages that needed a repair pass / pages.

**Rules**
- `label_accuracy`: labelled inputs answered correctly / labelled inputs (per label type too).
- `roll_rate`: actions that rolled / actions. `dc_histogram`. `success_rate` of checks.

**Prose hygiene** (narration)
- `game_words`: pages whose narration contains DC, HP, hit points, check, roll(ed), saving throw, damage, level
  as game terms (word list, case-insensitive) / pages.
- `length_ok`: pages with 90–160 words / pages.
- `echo_rate`: mean share of a page's 4-word phrases (stopword-only ones excluded) that already appeared in the
  previous 8 pages of the same story.
- `unknown_names`: capitalised multi-letter words in narration that are not sentence-initial, not in a small
  allowlist, and not part of any name in the world (characters, items, places, quests) / pages with any. A cheap
  proxy for invented people and places.

**Latency**: p50 / p95 seconds per stage (interpret, resolve, repair, narrate, first narration token) and per
page.

## Noise and comparison

- Noise floor: the baseline is run twice (2 x 3 seeds); a metric's noise is the difference between the two.
- A change counts only if it beats the baseline by more than the noise on the paired, per-scenario comparison
  (sign test across scenarios x seeds), and invariant_violations stays 0.
- Rates are shown with Wilson 95% intervals.
- Never change a metric or a label in the same commit as the thing it scores. Prompt or model commits cite a
  run id.
