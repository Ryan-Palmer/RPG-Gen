# Progress

Read `CLAUDE.md`, then this file, then the current phase in `docs/PLAN.md`.

## Current phase: 0 — Archive and spike

### Checklist

- [x] Archive v1: snapshot commit on `main`, branch `v2`, `POC/` and notebooks moved to `v1/`.
- [x] Handoff docs: `docs/PLAN.md`, `docs/PROGRESS.md`, `docs/DECISIONS.md`, `CLAUDE.md`.
- [x] S1 LLM through Agent Framework. Evidence: findings § S1, `spikes/s1-llm/`.
- [x] S2 Images. FLUX.3 klein chosen. Evidence: findings § S2 and bake-off 2, `spikes/s2-comfy/out/bakeoff2/sheet.jpg`.
- [x] S3 Voice. Python sidecar, narrator bard-1 frozen in `voice/data/narrator/`. Evidence: findings § S3.
- [x] S4 VRAM and contention. Layout chosen. Evidence: findings § S4, `spikes/s4-contention/out/*.json`.
- [x] `docs/phase0-findings.md` written; go/no-go reported to Ryan (go).

## Last done

Phase 0 complete (7 Dec 2026). Decisions: FLUX.3 klein, engraving style, bard-1 narrator, sequential turn with voice parking and FLUX.3 eviction.

## Next step

Phase 1 (after Ryan's go-ahead): read the "What's new in F# 9/10/11" pages; scaffold the solution (`global.json`, `Directory.Packages.props`, Core/Engine/Server/Eval + tests); design the Core contracts (World, Op, turn record, model-output schemas, party turns and combat rounds, room for a DM notebook) and **check them with the advisor before building on them**.

Carry-over tasks for later phases:
- Phase 3: FLUX.3 layout boxes for action staging; smaller reference megapixels; keep text out of scenes; best-of-N with Gemma vision.
- Phase 4: voice `/park` and `/unpark` endpoints in `voice/server.py` (pattern in findings § S4); measure the full sequential turn; consider torch.compile.

## Open questions for Ryan

None.

## Later (ideas outside the current phase)

- FLUX.3 base model for portraits (once per character), if identity quality needs more.
- Gemma experts on CPU (`--n-cpu-moe`) if VRAM gets tight; needs an LM Studio per-model setting that Holly would share.
