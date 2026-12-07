# Progress

Read `CLAUDE.md`, then this file, then the current phase in `docs/PLAN.md`.

## Current phase: 0 — Archive and spike

### Checklist

- [x] Archive v1; handoff docs.
- [x] S1 LLM. Evidence: findings § S1.
- [x] S2 Images. FLUX.3 klein chosen. Evidence: `docs/evidence/phase0/image-bakeoff2-*`.
- [x] S3 Voice. bard-1 frozen; cloned output WER 0–1.7%. Evidence: findings § S3 and S4 follow-up.
- [x] S4 VRAM layout run for real over 3 turns: all stages under 30.5 GB with voice parking, FLUX.3 eviction and its text encoder on CPU. Evidence: `docs/evidence/phase0/layout-turns-te-cpu.json`.
- [x] FLUX.3 action-staging rerun. Reference size made no difference; cropped head-and-shoulders references + a staging line fixed it (action shown 6/6). "Provisional" dropped. Evidence: findings § FLUX.3 action-staging rerun; `docs/evidence/phase0/image-action-*`.
- [ ] Bring `docs/PLAN.md` up to date with Phase 0 outcomes: FLUX.3 replaces FLUX.2 (Decisions table, Illustration section, download list: FLUX.3 int8 model + qwen3vl_4b int8 TE, already downloaded; FLUX.2 fp4 TE downloaded but unused); sequential turn and the VRAM layout (Speed section); voice = Python sidecar (drop native option); ComfyUI launch command now under `C:\Users\Ryan\AppData\Local\Comfy-Desktop\ComfyUI-Installs\ComfyUI` (see findings § S2). Fix `CLAUDE.md`'s ComfyUI row to point at the findings launch command. Update memory note `rpggen-v2-plan`.
- [ ] Report Phase 0 go/no-go to Ryan with the sheet and a cloned-voice sample.

## Last done

S4 layout verified over real turns (7 Dec). Voice sidecar now has `/park` and `/unpark` (`voice/engine.py`, `voice/server.py`). Evidence copied to `docs/evidence/phase0/` (tracked).

## Next step

Finish the three unticked Phase 0 items above, in order. Services used: LM Studio (Gemma at 12k context), ComfyUI headless on 8188 (launch command in findings § S2), voice sidecar on 8766 (`HF_HOME='I:\.cache\huggingface' HF_HUB_OFFLINE=1 voice/.venv/Scripts/python.exe -m uvicorn server:app --app-dir voice --host 127.0.0.1 --port 8766`). Stop them by the PID listening on the port.

Then Phase 1 (after Ryan's go-ahead): read "What's new in F# 9/10/11"; scaffold the solution; design the Core contracts (World, Op, turn record, model-output schemas, party turns and combat rounds, room for a DM notebook) and check them with the advisor before building on them.

Carry-over: Phase 3 — cropped head-and-shoulders refs + staging line (default), layout boxes only if needed, no text in scenes, best-of-N with Gemma vision, a sharper image judge (targeted counts; calibrate with Ryan). Phase 4 — wire `/park`/`/unpark` into the turn; consider torch.compile for voice.

## Open questions for Ryan

- Holly: after the `HF_HOME` move, ask Ryan to start Holly once to confirm it still finds its models.
- Gemma was originally loaded at 30,208 context (Holly's setting); v2 reloaded it at 12,288. Holly may want it reloaded at its own context.

## Later (ideas outside the current phase)

- FLUX.3 base model for portraits (once per character), if identity quality needs more.
- Gemma experts on CPU (`--n-cpu-moe`) if VRAM gets tight; needs an LM Studio per-model setting that Holly would share.
