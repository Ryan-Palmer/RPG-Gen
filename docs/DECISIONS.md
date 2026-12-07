# Decisions

Dated one-line entries: what was decided, why, and the evidence (eval run id or spike result).

- 2026-12-07 — v2 is a clean restart; v1 archived in `v1/`. Why: review of v1 (whole-world rewrites, two writers of truth, no dice, no evals). Evidence: v1 review artifact.
- 2026-12-07 — Stack: F# (.NET 11) + Giraffe server, plain web page, Agent Framework over LM Studio, FLUX.2 klein 4B in ComfyUI, VoxCPM2 voice. Why: Ryan's choices during planning; see `docs/PLAN.md`.
- 2026-12-07 — Rules follow D&D 5e SRD, with storybook cuts recorded in `docs/rules-cuts.md`. Why: Ryan wants familiar, consistent rules.
- 2026-12-07 — Narrator starts as an implementer-picked old-man storyteller voice; art style is an implementer-picked default. Both are tuned later. Why: Ryan's instruction; they should not block Phase 0.
- 2026-12-07 — Git: commit and push freely in this repo. VRAM: target ≤ 30.5 GB, hard ceiling 31.5 GB. Why: Ryan's instruction.
- 2026-12-07 — Narrator voice: bard-1 (VoxCPM2 designed voice), Ryan's pick. Evidence: STT round-trip WER 0.02.
- 2026-12-07 — Page images use FLUX.2 klein 4B with character portrait references (~2.5 s) rather than text-only (~0.8 s). Evidence: S2 consistency bake-off.
- 2026-12-07 — Native VoxCPM2 route rejected; Python sidecar. Evidence: S3 quick check.
- 2026-12-07 — Model-output schemas hand-built (F# unions not supported by RunAsync<T> schema export). Evidence: S1.
- 2026-12-07 — Quality over speed: a turn may take a couple of minutes; stages may run sequentially and models may be evicted between stages. Why: Ryan's instruction. Evidence: S4 showed parallel stages slow each other 3–6x and push VRAM to 31.6 GB.
- 2026-12-07 — Art style default: engraving (hand-coloured woodcut). Ryan's pick.
- 2026-12-07 — Image model: FLUX.3 klein (int8, 16 steps) instead of FLUX.2 klein 4B. Evidence: bake-off 2 (12/12 correct people vs 9/12; 0.25 vs 0.50 mean errors; ~5.4 s with 2 refs; ~8 GB). Stiff action staging was the open weakness; resolved by the next entry.
- 2026-12-07 — VRAM layout: Gemma resident; sequential turn; VoxCPM2 parked in system RAM between uses (0.5 s each way, frees ~5.3 GB); FLUX.3 evicted after each image (+2 s). Evidence: S4 (all-resident peaked 31.8 GB with 2.5 GB shared-memory spill and erratic LLM speed).
- 2026-12-07 — FLUX.3 text encoder runs on CPU. Evidence: layout run, image peak 31.2–31.7 GB with it on GPU vs 27.8–28.2 GB on CPU; +7 s per page.
- 2026-12-07 — FLUX.3 no longer provisional. Page-image references are the top 50% of each portrait, plus a staging line ("mid-movement, seen from the side, not posing for the viewer"), plus each character's `visual` text (without it, equipment below the crop drifts); full-length portraits stay for character sheets. Reference megapixels do not matter. Evidence: action-staging rerun, judged **by eye** on the sheets in `docs/evidence/phase0/image-action-*`; judge v2 scores (2/6–6/6) are within its noise at n=6 and do not separate the variants.
