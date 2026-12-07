# Progress

Read `CLAUDE.md`, then this file, then the current phase in `docs/PLAN.md`.

## Current phase: 0 — Archive and spike

### Checklist

- [x] Archive v1: snapshot commit on `main` (`v1 final snapshot…`), branch `v2`, `POC/` and notebooks moved to `v1/`, ignore rule now `v1/POC/images/`.
- [x] Handoff docs: `docs/PLAN.md`, `docs/PROGRESS.md`, `docs/DECISIONS.md`, `CLAUDE.md`.
- [x] S1 LM Studio through Agent Framework. Evidence: `docs/phase0-findings.md` § S1, `spikes/s1-llm/`. Thinking off works; unions need hand-built schemas; first text 47–87 ms.
- [ ] S2 ComfyUI headless on 8188; klein text-to-image and multi-reference graphs in API format; timings; klein vs Z-Image consistency bake-off.
- [ ] S3 Voice: one-hour native check, else Python sidecar; old-man storyteller narrator chosen and frozen; streaming timings.
- [ ] S4 All loaded: VRAM and contention matrix; peak under 30.5 GB (31.5 GB hard ceiling).
- [ ] `docs/phase0-findings.md` written; report go/no-go to Ryan.

## Last done

S1 done: Agent Framework 1.28 over LM Studio works; findings in `docs/phase0-findings.md`.

## Next step

Spike S2: download the klein files (authorised list), start ComfyUI headless on 8188, get API-format klein text-to-image and multi-reference graphs, time them, and make a few art-style samples for Ryan.

## Open questions for Ryan

None.

## Later (ideas outside the current phase)

- None yet.
