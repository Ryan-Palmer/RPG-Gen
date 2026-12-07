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

- S1 done (findings in `docs/phase0-findings.md`).
- S2 in progress: `flux2-vae.safetensors` downloaded; `flux-2-klein-4b-fp8.safetensors` downloading to `I:\ComfyUI Docs\models\diffusion_models` (as `.part` until complete). ComfyUI 0.14.1 would not start on the old venv (`comfy_aimdo` missing); Ryan opened the desktop app, which is updating the venv and installing a newer ComfyUI. Do not pip-install into its venv. Retry headless on 8188 once Ryan says the update is done (log: `.run/comfyui.log`).
- S3 in progress: native voice rejected (see findings). Python sidecar written: `voice/engine.py`, `voice/server.py`, `voice/design.py`. `voice/.venv` being created (torch 2.11.0 cu128 + voxcpm 2.0.3).
- VRAM finding: `dwm.exe` holds ~7.4 GB and LM Studio's Gemma ~17.1 GB (30k ctx + vision projector). See S4.

## Next step

1. When `voice/.venv` is ready: run `voice/design.py` (4 old-man storyteller voices × 2 takes), show Ryan `voice/data/candidates/index.html`, pick one with `--pick`.
2. When ComfyUI's update is done: headless on 8188, API-format klein graphs, timings, art-style samples for Ryan.

## Open questions for Ryan

None.

## Later (ideas outside the current phase)

- None yet.
