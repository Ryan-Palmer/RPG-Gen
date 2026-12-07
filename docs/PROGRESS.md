# Progress

Read `CLAUDE.md`, then this file, then the current phase in `docs/PLAN.md`.

## Current phase: 1 — Core and a text-only playable game

Phase 0 is done (go given by Ryan, 7 Dec); its record is `docs/phase0-findings.md`.

### Checklist

- [x] Read "What's new in F# 9/10/11"; features noted in `CLAUDE.md`.
- [x] Scaffold: `RPGGen.slnx`, `global.json`, `Directory.Build.props` (net11.0, warnings as errors, nullness on), central package versions. Evidence: `dotnet build RPGGen.slnx`.
- [x] Core contract types (`src/RPGGen.Core`: Ids, Dice, Rules, World, Ops, Events, Turn), reviewed by the advisor; fixes applied (same-page placement, one path per mechanic, rule-free fold, party never splits, log versioning).
- [x] JSON round-trip of every Op, Event, Page, World, header (FsCheck). Evidence: `dotnet run --project tests/RPGGen.Engine.Tests` 12/12.
- [x] Schema probe: Gemma follows the generated Resolution schema, 10/10 valid. Evidence: DECISIONS 7 Dec, `RPGGen.Eval probe`.
- [x] `Srd.fs`: 12 classes, 38 weapons, 13 armours, XP table, XP budget, trap tiers, potions, 15 stat blocks; figures checked against the SRD text and pinned by tests.
- [x] `Evolve.fs` (rule-free fold), `Sheet.fs`, `Checks.fs` (d20 tests, contests, attacks, conditions), `Decide.fs` (ops -> events, all errors collected), `Mechanics.fs` (actions -> rolls; attack damage and rests), `Setup.fs` (level-1 PCs, opening page). Evidence: `dotnet run --project tests/RPGGen.Core.Tests` 41/41, incl. 400-case properties (invariants, fold = state, undo) and a check that ~25-90% of generated ops are accepted.
- [ ] Engine: prompts and state slice; Interpreter, Resolver (with one repair pass), Narrator; turn pipeline; cassette recording/replay; persistence (`story.json` + `pages.jsonl`); pipeline tests from cassettes.
- [ ] Server: Giraffe; new story, take a turn (SSE narration stream), page list; a bare text page to play in.
- [ ] Eval harness v0 (state, rules, latency metrics), scenario set `dev/` frozen, noise floor (3 seeds), first baseline. Metric definitions reviewed by the advisor first.
- [ ] Play checkpoint 1 with Ryan (text only).

## Last done

Core rules engine and its tests (7 Dec). Character sheets gained `Expertise`, `HitDie` and `Attacks` (needed for SRD stat-block numbers; nothing logged yet, so no migration).

## Next step

Engine: prompts and the state slice; Interpreter / Resolver (one repair pass) / Narrator agents; the turn pipeline; cassettes; persistence. SRD text is at `.run/srd/srd.txt` (re-extract with `.run/tools/Scripts/python.exe` + pypdf if missing).

Probe findings to carry into the Resolver prompt: the model dumps narration into location `UpdateDescription` (restrict it to lasting physical change); it used `Heal` for a long rest (rests are code's); it left bought bread on the ground instead of giving it to the buyer; it applied Damage while the beat said "unhurt"; it used a slug as a display name.

## Open questions for Ryan

- Holly: after the `HF_HOME` move, start Holly once to confirm it still finds its models.
- Gemma was originally loaded at 30,208 context (Holly's setting); v2 reloaded it at 12,288.

## Later (ideas outside the current phase)

- FLUX.3 base model for portraits (once per character), if identity quality needs more.
- Gemma experts on CPU (`--n-cpu-moe`) if VRAM gets tight; needs an LM Studio per-model setting that Holly would share.
- Phase 3: top-50% portrait crops + staging line + visual text (default), measure peak VRAM with 4 refs, sharper image judge.
- Phase 4: wire `/park`/`/unpark` into the turn; consider torch.compile for voice.
