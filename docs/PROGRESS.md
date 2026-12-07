# Progress

Read `CLAUDE.md`, then this file, then the current phase in `docs/PLAN.md`.

## Current phase: 0 — Archive and spike

### Checklist

- [x] Archive v1: snapshot commit on `main` (`v1 final snapshot…`), branch `v2`, `POC/` and notebooks moved to `v1/`, ignore rule now `v1/POC/images/`.
- [x] Handoff docs: `docs/PLAN.md`, `docs/PROGRESS.md`, `docs/DECISIONS.md`, `CLAUDE.md`.
- [ ] S1 LM Studio through Agent Framework: streaming, structured output, thinking off, F# record/union schemas, tokens/s, time to first token vs raw HTTP, prompt-cache reuse, Workflows yes/no.
- [ ] S2 ComfyUI headless on 8188; klein text-to-image and multi-reference graphs in API format; timings; klein vs Z-Image consistency bake-off.
- [ ] S3 Voice: one-hour native check, else Python sidecar; old-man storyteller narrator chosen and frozen; streaming timings.
- [ ] S4 All loaded: VRAM and contention matrix; peak under 30.5 GB (31.5 GB hard ceiling).
- [ ] `docs/phase0-findings.md` written; report go/no-go to Ryan.

## Last done

Archived v1 and created the handoff docs.

## Next step

Spike S1: check NuGet for the latest stable `Microsoft.Agents.AI` / `Microsoft.Agents.AI.OpenAI`, read the current Agent Framework docs, then write `spikes/s1-llm/` as an F# console app against LM Studio at `http://127.0.0.1:1234/v1`.

## Open questions for Ryan

None.

## Later (ideas outside the current phase)

- None yet.
