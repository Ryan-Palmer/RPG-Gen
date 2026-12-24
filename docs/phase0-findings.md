# Phase 0 findings

## S1 — Agent Framework over LM Studio (7 Dec 2026)

Code: `spikes/s1-llm/Program.fs`. Model `google/gemma-4-26b-a4b-qat` at 30,208 context (as Holly loads it).

**Packages (latest stable on NuGet):** Microsoft.Agents.AI / .OpenAI / .Workflows **1.28.0**; they pull Microsoft.Extensions.AI **10.11.0** and OpenAI 2.14.0 (MEAI 11.0.1 exists but AF 1.28 depends on 10.11; stay on what AF resolves). Giraffe 8.3.0, FSharp.Core 11.0.101, FsToolkit.ErrorHandling 5.2.0, FSharp.SystemTextJson 1.4.36, FSharp.Control.AsyncSeq 4.15.0, Expecto 11.1.1, FsCheck 3.6.0.

**Current API shape (1.28):** `OpenAIClient(cred, OpenAIClientOptions(Endpoint, Transport)).GetChatClient(model).AsIChatClient()` → `.AsAIAgent(ChatClientAgentOptions(Name, ChatOptions = …))`. `RunAsync`, `RunAsync<'T>`, `RunStreamingAsync`; per-run options via `ChatClientAgentRunOptions(chatOptions)`. Sessions are `AgentSession` / `CreateSessionAsync` (v1's `AgentThread`/`GetNewThread`/`CreateAIAgent` are gone).

| Question | Result |
|---|---|
| Thinking off | **Must be set**: by default Gemma 4 spends the whole budget on `reasoning_content`. `ChatOptions.Reasoning = ReasoningOptions(Effort = ReasoningEffort.None)` is sent as `reasoning_effort: "none"`, and LM Studio honours it (0 reasoning tokens). |
| F# records via `RunAsync<'T>` | Works (600–660 ms for ~80 output tokens). The generated schema makes strings nullable. |
| F# unions via `RunAsync<'T>` | **Fails.** The schema exporter can't see through the FSharp.SystemTextJson union converter and emits an empty schema. |
| Unions via hand-built schema | **Works.** `ChatResponseFormat.ForJsonSchema(schema, name)` on `ChatClientAgentRunOptions`, then deserialise `r.Text` with FSharp.SystemTextJson (`WithUnionExternalTag().WithUnionNamedFields().WithUnionUnwrapRecordCases()`). Enums for entity ids and the DC ladder were respected. 650–800 ms. |
| Streaming | First text **47–87 ms**; ~175 words/s (120 words in ~0.7 s). |
| Framework overhead vs raw HTTP | Not measurable at this scale: comparable calls were 640–1,040 ms raw vs 600–1,090 ms through the framework; differences track output length. |
| Prompt cache | A 2,786-token prefix costs little: 500 ms for 33 output tokens. Prefill isn't a bottleneck at our slice size. |
| Middleware | A `DelegatingChatClient` subclass sees every call with usage counts; this is where cassettes and timings go. F# quirk: `base.X` can't be called inside `task { }`; route through a private member. |
| Workflows | Not adopted. The pipeline is five steps with one fan-out and the event log is our checkpoint, so plain composition is simpler. Revisit if the pipeline grows. |

**Decisions for Phase 1:**
1. Model-output types get **hand-built JSON schemas** from a small F# schema builder, so each turn's schema can carry the current entity ids and the DC ladder as enums. FSharp.SystemTextJson does the deserialising. `RunAsync<'T>` is only for trivial records.
2. Every agent sets `ReasoningEffort.None` unless an eval shows a stage benefits from thinking.
3. **The model picks the skill, code picks the ability.** In the spike it paired Athletics with Dex; 5e ties Athletics to Strength. Schemas should offer skills (and "raw ability" only where 5e allows), and Core maps skill → ability from SRD data.
4. **State slice per call:** use an `AIContextProvider` (`ChatClientAgentOptions.AIContextProviders`); its `Instructions` apply to one call and never enter history. Pattern: rwjdk samples `AIContextProviders/`, `AIContextProviderFactory/`.
5. **Cassettes:** record/replay at the HTTP layer with a custom `HttpMessageHandler` on the OpenAI transport (as in the spike's `CaptureHandler`; samples `WatchRawRequestAndResponse/`). Replay returns a canned `HttpResponseMessage`, so tests exercise the real Agent Framework code path. Usage counts come from `response.Usage` (`updates.ToAgentResponse().Usage` when streaming).
6. **Chat Completions, not Responses:** the samples mostly use `GetResponsesClient()`, but v1 found that instructions didn't work through the Responses API against LM Studio, and `GetChatClient()` works fine. Stay on Chat Completions.
7. Interpreting and resolving each take ~0.3–0.8 s, and narration streams at ~175 words/s, so the LLM side of a turn should be about 2 s plus narration.

## S3 — Voice (in progress)

**Native route: rejected after a quick check (7 Dec).** The official VoxCPM README points to `tc-mb/llama.cpp-omni`, but its Windows releases are only a GUI installer (`Comni-Setup-*.exe`), not a CLI or library. `bluryar/VoxCPM.cpp` has no releases. `0xShug0/audio.cpp` has prebuilt Windows CUDA zips, but it isn't on the authorised list and its VoxCPM2 parity is unverified. Per Ryan ("just use Python if it proves tricky"), v2 uses the Python sidecar. The F# `Speaker` interface keeps the door open.

**Voice candidates (7 Dec):** `voice/design.py` made 4 old-man storyteller voices × 2 takes (grandfather, bard, sage, innkeeper) in `voice/data/candidates/`. Voice design runs at about real time (14–19 s for 14–17 s of audio, not streamed). The faster-whisper large-v3-turbo round-trip word error rate is 0.00–0.02 for all eight, so none are garbled. VRAM: desktop baseline is ~4.1–4.5 GB with no models loaded (measured after the script exited); VoxCPM2's own use is measured in S4.

**faster-whisper note:** its `decode_audio` breaks with the installed `av` (`metadata_errors` keyword). Pass a 16 kHz float array instead (soundfile + torchaudio resample).

**Narrator chosen (7 Dec):** Ryan picked **bard-1** ("An old male storyteller with a deep, resonant, slightly gravelly voice, theatrical and expressive"). It is copied to `voice/data/narrator/reference.wav` + `reference.txt` (committed) and cloned on every page.

## S2 — ComfyUI + FLUX.2 klein 4B (7 Dec 2026)

Code: `spikes/s2-comfy/klein.py` (graph builder + runner), `spikes/s2-comfy/bakeoff.py`. Outputs (ignored by git) in `spikes/s2-comfy/out/`.

**Setup facts (changed since planning):**
- Ryan's desktop app updated itself to **Comfy Desktop with ComfyUI 0.47.0**. The code is now at `C:\Users\Ryan\AppData\Local\Comfy-Desktop\ComfyUI-Installs\ComfyUI\ComfyUI\main.py`; the venv (`I:\ComfyUI Docs\.venv`) and models (`I:\ComfyUI Docs\models`) are unchanged. The old `resources\ComfyUI` (0.14.1) path is stale.
- Headless launch that works (cwd = `...\ComfyUI-Installs\ComfyUI`): `"I:\ComfyUI Docs\.venv\Scripts\python.exe" -s ComfyUI\main.py --base-directory "I:/ComfyUI Docs" --user-directory <repo>/.run/comfy-user --database-url sqlite:///<repo>/.run/comfy-user/comfyui.db --input-directory <repo>/.run/comfy-input --output-directory <repo>/.run/comfy-output --listen 127.0.0.1 --port 8188`. Since #34 also `--extra-model-paths-config <repo>/comfy/words.yaml` (without it pictures still come, with the slower CPU text encoder). Separate user/DB/input/output dirs so it never clashes with the desktop app's SQLite DB.
- The template package ships official klein templates (`comfyui_workflow_templates_json/templates/image_flux2_klein_*`), and also **FLUX.3 klein** templates. FLUX.3 is not on the authorised list; ask Ryan before trying it.

**Graph (API format, flattened from the 4B distilled edit template):** CLIPTextEncode → per reference `ReferenceLatent(VAEEncode(ImageScaleToTotalPixels(ref)))` on the positive, and the same chain on `ConditioningZeroOut(positive)` for the negative → `CFGGuider(cfg 1)` + `KSamplerSelect(euler)` + `Flux2Scheduler(steps 4, w, h)` + `RandomNoise` → `SamplerCustomAdvanced` → `VAEDecode`. With no references it is plain text-to-image. CLIPLoader type is `flux2`.

| Measurement (RTX 5090, models warm) | Result |
|---|---|
| Text-to-image 1024×768 | **0.62–0.94 s** (median 0.73–0.83 s) |
| Portrait 768×1024 | 0.83–0.94 s |
| Scene with 2 portrait references | **2.4–3.1 s** (median 2.5 s) |
| VRAM, ComfyUI with klein + bf16 text encoder loaded | ~12 GB (16.5 GB total GPU with ~4.3 GB desktop baseline) |

**Consistency (6 scenes, text-only vs 2 portrait refs; gouache):** references visibly win. Text-only drifted (Bram bald in 3 of 6, shield alternating steel/wood, Mira younger); with references Bram kept the portrait's grey hair and wooden shield and Mira her face, bob and hood in all 6. Contact sheet: `spikes/s2-comfy/out/consistency-grid.jpg`. **Decision: page images use portrait references** (Z-Image fallback not needed).

**Prompt fixes for Phase 3:** avoid asking for text (signs render gibberish); add "no text, no signature" (a fake artist signature appears in corners); give the reference prompt explicit staging, because one image put Mira on the wolf's back.

**Art style samples:** watercolour, gouache, engraving, oil (`spikes/s2-comfy/out/styles-grid.jpg`). Default until Ryan picks: **gouache** ("classic children's book illustration, opaque gouache painting, rich colour, gentle lighting, painterly brushwork").

### Image bake-off 2: FLUX.2 klein (4 and 8 steps) vs FLUX.3 klein (16 steps), engraving style

Code: `spikes/s2-comfy/bakeoff2.py`, `spikes/s2-comfy/klein3.py`. Each model made its own portraits, then 6 scenes × 2 seeds with both portraits as references. Gemma 4 vision (temperature 0, JSON schema) counted drawing errors. Sheet: `spikes/s2-comfy/out/bakeoff2/sheet.jpg`.

| Model | Time per scene (2 refs) | Mean errors (Gemma) | Right two people | VRAM (ComfyUI) |
|---|---|---|---|---|
| FLUX.2 klein 4B, 4 steps | 2.1 s | 0.50 | 9/12 | ~12 GB (bf16 TE) |
| FLUX.2 klein 4B, 8 steps | 3.9 s | 0.58 | 8/12 | ~12 GB |
| **FLUX.3 klein int8, 16 steps** | **5.4 s** | **0.25** | **12/12** | **~8 GB** |

By eye (agrees with Gemma): FLUX.2 swapped or lost identities (two Miras; Bram as a cloaked old man; Mira as a bearded man; Bram missing; Mira fused onto the wolf). FLUX.3 kept both characters right in every scene, but stages action stiffly: characters tend to stand side by side facing the viewer (on the cliff, Mira stands beside it rather than climbing). More steps did not help FLUX.2.

**Decision: FLUX.3 klein is the image model.** Phase 3 work on action staging: `Flux3LayoutPrompt` bounding boxes (the Resolver places each character and gives each box its action), smaller reference megapixels to weaken the pull toward portrait poses, and keeping text out of scenes (signposts still render gibberish).

**FLUX.3 graph (API format):** UNETLoader `flux3-image-klein-int8-convrot`, CLIPLoader `qwen3vl_4b_int8_convrot` type `flux3`, VAE `flux2-vae`; CLIPTextEncode → ZeroOut negative; `ReferenceMultiLatent` inputs `{positive, negative, vae, "resolution": "resize", "resolution.megapixels": 1.0, "images.image0": …, "images.image1": …}` → outputs 0/1 = positive/negative; `KSampler(steps 16, cfg 1, euler, simple)` on `EmptyFlux2LatentImage(1024×768)`. Prompts cite references as `<ref_image_0>`, `<ref_image_1>`.

**Gemma vision as image judge:** usable but noisy. It flagged the wolf as a "third person" and was strict about scene adherence. Fine for best-of-N picking and for trends; calibrate it against Ryan's judgement before trusting absolute numbers.

**Downloads:** `hf` with Xet ran at ~1.5 MB/s here; `HF_HUB_DISABLE_XET=1` gave ~8 MB/s.

## S4 — VRAM and contention (7 Dec 2026)

Code: `spikes/s4-contention/contention.py` (parallel and `sequential` modes; peak sampled from nvidia-smi every 0.1 s).

**Parallel (narrate ‖ image ‖ voice), FLUX.2:** every stage slowed 3–6× (first audio 1.7 s → 9.7 s; image 2.6 s → 6.9 s); peak 31.6 GB. Rejected; Ryan prefers quality over speed anyway.

**Sequential, FLUX.3, everything resident:** peak **31.8 GB** (over the 31.5 GB ceiling) and **2.5 GB spilled into shared system memory**, which made narration erratic (1.1–5.2 s for the same ~150 words). Over budget is not just tight, it is unstable.

**Resident footprints (with Gemma at 12k context + vision projector):** desktop ~3.5 GB, Gemma ~16 GB, voice ~5.9 GB, FLUX.3 ~4 GB idle and ~6.5 GB extra while sampling 1024×768 with 2 refs.

| Lever | Effect |
|---|---|
| Evict FLUX.3 after each image (`POST /free`) | idle drops by ~4.5 GB; next image +2 s (reload from RAM cache) |
| FLUX.3 text encoder on CPU (`CLIPLoader device=cpu`) | barely changed VRAM; with eviction images took 14 s. Rejected. |
| **Park VoxCPM2 in system RAM between uses** (drop KV/prompt caches, `.to("cpu")`; on unpark `.to("cuda")`, `setup_cache`, rebuild prompt) | **frees ~5.3 GB in 0.5 s; back in 0.55 s**; speech unaffected (3 cycles tested) |
| Gemma experts on CPU (`--n-cpu-moe`) | not exposed by `lms load`; only via LM Studio's per-model GUI default, which Holly would inherit. Not used. |

**Chosen layout (to verify end-to-end in Phase 4):** Gemma always resident. Turn runs sequentially: narrate (Gemma) → illustrate (FLUX.3 loaded, voice parked) → evict FLUX.3, unpark voice → speak → park voice. Expected peaks ~29.5 GB, under the 30.5 GB target; ~3 s of swapping per turn.

Voice speed: ~1× real time without torch.compile at 10 timesteps (Holly reached ~3.7× with compile). Streaming keeps up with playback; compile is a later option.

**Process hygiene:** stop our own services by the PID listening on their port, never by command-line pattern (a pattern match also hit our own shells).

### S4 follow-up: the chosen layout, run for real (3 turns, 7 Dec)

Code: `spikes/s4-contention/layout.py`. Turn = narrate → illustrate (voice parked) → `/free` FLUX.3 (poll until VRAM drops) → `/unpark` → speak whole narration → `/park`. Peaks sampled per stage. Evidence: `docs/evidence/phase0/layout-turns-te-cpu.json`.

| Stage | Text encoder on GPU | **Text encoder on CPU (chosen)** |
|---|---|---|
| Idle before turn (Gemma + desktop, voice parked) | 19.3–20.5 GB | 20.6–20.8 GB |
| Narrate peak / time (~120 words) | 20.0–20.6 GB / 0.8–2.2 s | 20.7–20.9 GB / 1.0–2.1 s |
| **Illustrate peak** / time | **31.2–31.7 GB ✗** / 6.7–6.9 s | **27.8–28.2 GB ✓** / 14.0–14.2 s |
| Speak peak (unpark+speak+park) | 25.8–26.2 GB | 25.9–26.3 GB |
| Voice first audio / speed | 1.0–2.1 s / 1.07–1.10× | 0.8–1.1 s / 1.06–1.08× |
| Park / unpark | 0.48–0.57 s / 0.55–0.58 s | same |

- The earlier "TE on CPU barely helped" result was confounded (voice resident); in the real layout it saves ~3.5 GB at peak for +7 s per page. **Decision: FLUX.3 text encoder on CPU** (`CLIPLoader device=cpu`). Later option: keep it on GPU with ComfyUI `--reserve-vram` so it is offloaded before sampling.
- With the voice parked, narration is steady near 1 s again, which supports the shared-memory-spill explanation for the erratic S4 timings.
- `/free` returns before memory is released on the first load; poll VRAM (threshold idle + 1.5 GB).
- **Cloned voice checked:** STT round-trip WER 0.000 / 0.017 / 0.009 on three ~45 s narrations generated after unpark; peak 0.24–0.27, no clipping. Sample: `docs/evidence/phase0/cloned-narration-turn0.wav`.

### Not done in Phase 0 (decided by reasoning, not tested)

- **Agent Framework Workflows:** not spiked; plain composition chosen because the pipeline is short and our event log is the checkpoint.
- **Z-Image text-only arm:** not run; superseded once references and FLUX.3 were in play.
- **Prompt-cache reuse:** not isolated; a 2.8k-token prefix cost ~0.5 s total, so prefill is not a bottleneck either way.
### FLUX.3 action-staging rerun (7 Dec)

Judge v2 (`bakeoff2.py`, committed on its own in 0423236) adds `action_shown` and is given the scene text. Scenes: wolf, cliff, bridge × seeds 100/101, FLUX.3 16 steps, text encoder on CPU, the same f3-16 portraits.

| Variant | Action shown (judge) | By eye |
|---|---|---|
| Full-length refs at 1.0 MP (bake-off 2) | 3/6 | Bram poses facing the viewer in every scene |
| Full-length refs at 0.5 MP | 2/6 | no change |
| Full-length refs at 0.25 MP | 5/6 | no real change; the judge's 5/6 is noise |
| Full-length refs 0.5 MP **+ staging hint** | 4/6 | most of the gain: bridge both gripping ropes, Mira climbing; wolf seed 100 drew two wolves, seed 101 the wolf merges behind Bram |
| Top 50% crop of portraits 0.5 MP + hint | 6/6 | best staging (Bram pays out the rope two-handed, both brace on the bridge), but **equipment below the crop line drifted**: Bram's shield missing in 3 of 4 cliff/bridge images; trouser colours vary |
| **Top 50% crop + hint + `visual` text pasted (MIRA/BRAM)** | 4/6 | **best overall by eye**: the same staging, shield back in all 6, tunic and trousers steady. Wolf seed 101 drew a second shield |
| Top 70% crop + hint + `visual` text | 5/6 | shield in all 6, but Bram drifts back toward standing on the cliff; wolf seed 101 again has a second shield |

Staging hint: "Show the action in mid-movement, seen from the side, not posing for the viewer." Code: `bakeoff2.py staging <tag> <crop> <desc>` and `staging_sheet`. Sheets in `docs/evidence/phase0/`: `image-action-refsize-sheet.jpg`, `image-action-hint-sheet.jpg`, `image-action-crop50-hint-sheet.jpg`, `image-action-crop50-desc-hint-sheet.jpg`, `image-action-crop70-desc-hint-sheet.jpg`; judge scores `image-action-*-scores.json`.

- **Cause:** the full-length, front-facing portraits pull every figure into the portrait pose. Reference size does not matter; what the references show, and the prompt, do. A crop drops whatever is below the cut, so the `visual` text has to carry the equipment.
- **Decision (by eye; the judge does not separate these variants):** FLUX.3 is no longer provisional. Phase 3 defaults: page-image references are the **top 50% of each portrait**, plus the staging line, plus each character's `visual` text; full-length portraits stay for the character sheet. Tuning items: crop height, duplicated props (the second shield). Layout boxes stay an option, not a known risk.
- **The judge is noise at n=6:** it scored three reference sizes 3/6, 2/6 and 5/6 for images that look the same, gave 0 errors to the two-wolves image, and rated the best set 4/6. Phase 3 image evals need targeted questions (count the animals, the shields, each person's hands) and calibration against Ryan's eye before any number is trusted.
- **Unmeasured:** the 28.2 GB illustrate peak was with 2 references; PLAN allows 3–4. Measure the peak with 4 in Phase 3.
- Timing: the first image of a new prompt took ~11 s (text encode on CPU ~8 s); a second seed of the same prompt took 2–3 s.

## Phase 0 summary — go

| Area | Result |
|---|---|
| LLM | Agent Framework 1.28 over LM Studio works. Reasoning off is required. Hand-built schemas for unions. |
| Images | FLUX.3 klein (12/12 identity; ~14 s per page with its text encoder on CPU). Action staging fixed (by eye) with top-half portrait crops + a staging line + `visual` text. Image judge needs sharper error checks in Phase 3. |
| Voice | VoxCPM2 Python sidecar; narrator bard-1; STT round-trip WER 0.02; ~1× real time; parks in 0.5 s. |
| VRAM | Fits under 30.5 GB with sequential stages, voice parking and FLUX.3 eviction. |
| Art style | Engraving (Ryan's pick). |
| Disk | All models and caches on I: (`HF_HOME`, pip cache moved). |
