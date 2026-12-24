# Frozen picture sets (docs/evals.md § 3)

- `dev.jsonl`: the seed-1 stories of dev run `20261209-124450-falls-story` (commit 87648f4), copied line for line
  from its `pages.jsonl` (`{ Scenario, Seed, Page }`): 8 scenarios, 13 pages each, 96 shots. Pictures are redrawn
  from these pages so that every draw is compared on the same shots, casts and character texts.
- `small.jsonl`: one opening page with a gnome woman and a halfling man, for a blind check of #377 (`docs/design/portraits.md`). Not yet used.

Frozen: change these files only in a commit of their own.
