# RPGGen v2 — the illustrated, narrated storybook

## Context

v1 (`POC/`, Dec 2025 – Feb 2026) proved the idea but hit a wall. The review found: the LLM rewrote the whole world as JSON twice a turn and lost things; narrator prose was parsed back into state; no dice; one location only; no measurement; characters changed appearance every image; turns took 3½–4 minutes.

v2 is a clean restart. The goal is a storybook you write by playing: each turn becomes a page with an illustration, the DM's narration (spoken aloud), and a page-turn animation. Code owns truth (state, dice, rules); models supply imagination. It must be fast, and it must come with an eval harness so progress is measured, not guessed.

This file is the handoff for implementation. It carries the machine facts needed; do not rely on the planning transcript.

## Decisions agreed with Ryan

| Topic | Decision |
|---|---|
| Stack | F# server on the latest .NET and F# (.NET 11 / F# 11), using **Giraffe** on ASP.NET Core, + web page in **TypeScript compiled by plain `tsc`** to ES modules (no bundler; Ryan, 8 Dec; from Phase 2). Voice runs as a small Python sidecar (Phase 0: the native route was rejected). |
| F# style | Modern F# throughout (see "F# conventions" below). |
| Agents | **Microsoft Agent Framework**, latest stable (GA 1.0 shipped April 2026; v1 used `1.0.0-preview.251219.1`), on `Microsoft.Extensions.AI`. |
| Rules | As close to real D&D as possible (the 5e System Reference Document): classes, levels and XP, HP, AC, spell slots, class resources. Code rolls. Cut anything that hurts the storybook flow. |
| Input | Typed now. Design so push-to-talk can be added later. |
| Narrator | A VoxCPM2 *designed* voice (from a text description), frozen as the reference clip. **bard-1**, an old-man storyteller (Ryan's pick in Phase 0); may be tuned later. |
| Art style | **Engraving** (hand-coloured woodcut; Ryan's pick in Phase 0); tuned once core mechanics and GUI work. |
| LLM | `google/gemma-4-26b-a4b-qat` in LM Studio (already installed and loaded). |
| Images | **FLUX.3 klein** (int8, 16 steps) in ComfyUI, with cropped character portraits as references (Phase 0 bake-off; replaced the planned FLUX.2 klein 4B, which swapped identities). Ryan accepted its licence on Hugging Face. |
| v1 | Commit as a final snapshot (not the images), then move to `v1/`. |
| Downloads | Pre-approved list below. Anything else: ask first. |

### Why this stack (options weighed)

| Option | For | Against |
|---|---|---|
| **F# server + web page** (chosen) | Typed ops and pure reducers suit F# best; Ryan's first language; CSS does page-turns well; the page can be checked in the browser pane | Voice model needs a Python sidecar |
| Python server + web page | One runtime with the voice/ML code | Weaker typing for the state engine; not Ryan's first language |
| All F# with Fable | Shared types end to end | Heavier JS toolchain; animation work is awkward. Ryan may revisit once v2 works well; keep the API typed and the page thin so a later port is easy. |
| Console | Simplest | No storybook, images or audio |
| Pygame | One Python process | Poor text layout; hard to verify automatically |
| Unity | Best animation | Heavy; slow iteration; very hard to drive and check autonomously |

## Machine facts (verified 7 Dec 2026)

- **GPU:** RTX 5090, 32,607 MiB VRAM; 128 GB RAM. ~30 GB was in use at check time with Gemma loaded, so the LM Studio load settings need checking.
- **LM Studio:** server at `http://127.0.0.1:1234/v1`. **Use `127.0.0.1`, never `localhost`** (Holly's config notes ~2 s per request lost to IPv6 lookup; v1 used `localhost`). Installed: `google/gemma-4-26b-a4b-qat` (15.6 GB), `google/gemma-4-31b-qat` (18.9 GB), `qwen/qwen3.8-27b` (17.7 GB), `qwen3.5-4b`, `text-embedding-nomic-embed-text-v1.5`. CLI: `lms`.
- **ComfyUI (updated 7 Dec):** Comfy Desktop with **ComfyUI 0.47.0**; code at `C:\Users\Ryan\AppData\Local\Comfy-Desktop\ComfyUI-Installs\ComfyUI\ComfyUI\main.py` (the old `Programs\ComfyUI\resources` path is stale). Data at `I:\ComfyUI Docs\` (`.venv`, `models\`). comfy-cli is not needed: the HTTP API plus a direct launch covers everything.
  - Headless launch on port **8188** (the desktop app's 8000 stays free), with its own user, DB, input and output dirs under `.run/`: see `docs/phase0-findings.md` § S2 for the exact command.
  - Models in use: FLUX.3 klein int8 + `qwen3vl_4b_int8_convrot` + `flux2-vae` (see Illustration). Also installed: FLUX.2 klein 4B, Z-Image Turbo, Wan 2.2, ACE-Step.
- **Voice (Holly, `I:\Repos\Holly`):** VoxCPM2 (`openbmb/VoxCPM2`, Apache-2.0, ~8 GB VRAM, 48 kHz), in-process Python. Venv has `voxcpm 2.0.3`, `torch 2.11.0+cu128`. Files to port from (copy, don't import across repos):
  - `app\tts_voxcpm.py` — engine, prompt cache, cache-size trim, worker-thread streaming. Calls the private `_generate_with_prompt_cache`, so **pin `voxcpm==2.0.3`**.
  - `app\tts_common.py` (leading-silence trim), `app\speech_text.py` (`SentenceChunker`, text clean-up), `app\louder.py` (+4 dB with limiter), `app\stt.py` (faster-whisper `large-v3-turbo`, for voice evals).
  - Holly's measurements: ~0.08 s to first sound, ~3.7× real time at 16 steps; TTS fell from ~26 to ~3 steps/s when a 31B LLM was generating on the same GPU. Holly and v2 cannot run at the same time.
  - Voice design usage: `model.generate(text="(A warm, weathered storyteller)Hello…", cfg_value=2.0, inference_timesteps=10)`.
- **Tools:** .NET SDK **11.0.100 is installed and is the newest on winget** (`Microsoft.DotNet.SDK.11`; runtime 11.0.0), so nothing needs installing today. Python 3.12.9, Node 24.11. No `uv`.
- **Repo:** `I:\Repos\RPGGen`, branch `main`, remote `origin` (GitHub). v1 client code worth porting: `POC\RPGGen\Illustrator.fs` (`queueWorkflow`, `getHistory`, WebSocket completion loop).

## Architecture

### Layout

```
v1/                       archived POC + notebooks (v1/POC/images stays gitignored)
src/RPGGen.Core/          pure F#: domain types, ops, reducer, rules, dice. No IO.
src/RPGGen.Engine/        turn pipeline, prompts, LLM / ComfyUI / voice clients, persistence
src/RPGGen.Server/        Giraffe on ASP.NET Core: API, SSE, audio WebSocket, serves web/
src/RPGGen.Eval/          console app: scenario runner, metrics, HTML report
web/                      storybook page (index.html, book.css, ES modules compiled by tsc from web/src/*.ts)
voice/                    voice: VoxCPM2 Python sidecar
comfy/workflows/          API-format graphs (JSON)
tests/RPGGen.Core.Tests/  Expecto + FsCheck
tests/RPGGen.Engine.Tests/ cassette-based pipeline tests
tests/e2e/                Playwright (Node)
evals/scenarios/{dev,heldout}/   evals/baselines/   evals/runs/ (gitignored)
stories/                  saved stories (gitignored)
scripts/dev.ps1           up | down | status | logs      scripts/test.ps1
spikes/                   Phase 0 throwaway scripts      docs/   CLAUDE.md   .claude/launch.json
```

Plain NuGet `PackageReference` with central package versions (no Paket; fewer tools to drive).

### F# conventions

- **Target:** `net11.0`, `<LangVersion>latest</LangVersion>`, pinned with a `global.json` (`rollForward: latestFeature`). At the start of Phase 0 run `winget upgrade Microsoft.DotNet.SDK.11`; if a newer 11.0.x exists, install it.
- **Before writing Core,** read Microsoft's "What's new in F# 9 / 10 / 11" pages and note in `CLAUDE.md` which features the code will use. Do not rely on memory for F# 11.
- **No nulls.** Our own types never admit null. Anything from .NET that might be null becomes an `Option` at the edge (`Option.ofObj` and friends) and stays that way inward.
- **`Result` for either-or outcomes.** Use **FsToolkit.ErrorHandling** for what the language lacks: the applicative `validation { }` expression (op validation collects every error, not just the first), `asyncResult { }`, and the `traverse` / `sequence` functions.
- **`async { }` as the starting default** (cold), with `task { }` at interop edges: Giraffe handlers, Agent Framework and `HttpClient` calls. **Judge it in Phase 1:** Giraffe, Agent Framework and `HttpClient` are all Task-based, so if bridging is constant friction, switch to `task { }` everywhere (with `taskResult { }` from FsToolkit and `taskSeq` / `IAsyncEnumerable` for streams). Pick one style per project and be consistent; note the choice in `CLAUDE.md`.
- **Streams** (narration tokens, audio chunks, turn events): `AsyncSeq` (`FSharp.Control.AsyncSeq`) if the code is `async`, `taskSeq` if it is `task`.
- **Data:** records and discriminated unions for all domain data (not v1's mutable classes); `_.Property` lambda shorthand; other newer language features as the "what's new" pages allow. Warnings as errors.
- **Serialisation:** `System.Text.Json` + `FSharp.SystemTextJson` so records and unions round-trip; no hand-rolled mutable DTOs.
- **Server:** **Giraffe** (latest stable that supports .NET 11) on ASP.NET Core. Routes with Giraffe's endpoint routing; SSE and the audio WebSocket as Giraffe `HttpHandler`s over the underlying `HttpContext`; static files for `web/`. If the current Giraffe release does not yet support .NET 11, report it at the Phase 0 checkpoint instead of silently changing framework.
- **Formatting:** Fantomas with a checked-in config; `dotnet fantomas --check` runs in `scripts/test.ps1`.

### One turn

Each stage is an Agent Framework agent. State changes come back as structured output, not tool calls (there are reports of tool-call loops with Gemma 4 in LM Studio, and schema output is grammar-constrained so it cannot be malformed).

1. **Interpret** (small, not streamed, ~40 tokens out). Player text → `{ actor, intent, check }` where `check` is `None` (no roll needed: talking, looking, trivial acts) or `{ ability, skill, dc, advantage, reason }`. `dc` is an enum from the ladder 5/10/15/20/25, never a free number. May return `impossible` with a reason (e.g. using an item nobody holds).
   **Checks on the interpretation (8 Dec; DECISIONS):** code drops actions for party members the player did not name (unless the text speaks for the group), and very easy (DC 5) skill and ability checks succeed without a roll (a rules cut). Then two small model calls, each with its own narrow question and no state: the **object copier** (only when the text has an ownership cue: the object each actor handles, copied from the player's words; code refuses what nobody has), and the **roll check** (Easy skill and ability checks, not Stealth or saves: "does this need a roll?" in Kev's framing, odds from logprobs in both option orders; the roll is dropped only when both are sure). Asking the Interpreter itself for either shifted its roll choices; separate calls leave its request unchanged.
2. **Roll** (code). Seeded RNG per story, so runs replay. d20 + modifier + proficiency vs DC → critical failure / failure / success / critical success, plus margin. The page shows the roll.
3. **Resolve** (not streamed, ~150 tokens out). Given the state slice, action and roll result → `{ ops[], beat, illustration { shot, focus, mood }, summary }`. Code validates every op. Rejected ops go back once with error messages for a repair; anything still rejected is dropped and logged. **State is committed here.**
4. **In sequence after commit** (Phase 0, S4: running these in parallel slowed each 3–6× and overfilled VRAM):
   - **Narrate** (streamed prose to the page). Input is the beat plus the applied ops rendered as facts. Policy: the narrator adds sensory colour only. It may not introduce named characters, items, exits or state changes; anything that matters must already be an op. This closes v1's "two writers" problem, and the unbacked-claim metric (below) checks it.
   - **Illustrate** (voice parked). Code builds the prompt; the LLM only supplies the one-line `shot`. Then evict FLUX.3.
   - **Voice** (unpark, speak the whole narration sentence by sentence, park). The voice reads each page after its picture (#14, Ryan, 10 Dec: the picture comes sooner and there is no ~40 s cost per page); the voice is parked before the picture is drawn. Since 31 Dec the next turn does not wait for the reading: a player who goes on ends it at the sentence's end, and a muted page is not read.
5. **Page committed** to the story log with action, check, roll, ops applied and rejected, narration, summary, asset paths and per-stage timings.

### World model and ops (`RPGGen.Core`)

- **Entities with stable ids:** `Character` (PC/NPC, concept, frozen `visual` description, abilities, proficiencies, level, HP, conditions with optional expiry in game minutes, attitude, location, tags), `Item` (holder is exactly one of: location, character, container), `Location` (description, `visual`, exits, tags), `Quest`. Plus world `facts` (key → value), `lore` (canon notes), a clock in minutes, weather.
- **A world is many locations.** The scene is a query: the party's location and whoever is there. People can leave and places persist.
- **Ops are a discriminated union** (~20): `CreateCharacter`, `CreateItem`, `CreateLocation`, `AddExit`, `MoveCharacter`, `MoveParty`, `TransferItem`, `DestroyItem`, `Damage(severity)`, `Heal`, `AddCondition(minutes option)`, `RemoveCondition`, `SetAttitude`, `SetTag`, `RemoveTag`, `SetFact`, `AddLore`, `StartQuest`, `UpdateQuest`, `CompleteQuest`, `AdvanceTime(minutes)`, `SetWeather`, `AwardXp`, `GainLevel`, `Equip`, `SpendResource`, `RestoreResources(rest)`, `UpdateDescription`. `SetTag`, `SetFact` and `AddLore` are the generic escape hatches so free-form play is not rejected.
- `apply : World -> Op -> Result<World * Event list, Rejection>`. Invariants hold by construction: nothing can be deleted by omission, an item has one holder, ids and names are immutable, characters die by condition and are never removed.
- **Event sourcing.** The story is an append-only JSONL log of turn records; the world is a fold over it. Save, load, replay, paging back and "tear out the last page" (undo) all come from this.

### Rules (D&D 5e, from the SRD)

Follow real D&D so it is familiar and consistent. Source: the D&D System Reference Document, which Wizards of the Coast publish under CC-BY-4.0. Use only SRD content, carry the attribution it requires, and keep classes, spells, monsters and equipment as **data files** so rules are tested against the text and not invented by the model.

- **Rules set 1 (Phase 1):** six abilities and modifiers; proficiency bonus by level; the 18 skills; saving throws; DCs; advantage/disadvantage; AC; attack rolls and weapon damage dice; HP and hit dice; the SRD conditions; classes as data (hit die, proficiencies, saves); XP and levelling; short and long rests; equipment, inventory and gold.
- **Rules set 2 (Phase 5):** spellcasting (slots, spell data, concentration); class features with real mechanics; monster stat blocks; combat rounds with initiative; death saves.
- **Resources:** one generic `Resource { name; current; max; recharge }` covers spell slots and class pools (rage uses, ki and so on), which is how D&D handles what other games call MP, SP or action points.
- **Storybook adaptations (the cut list, reviewed at each play checkpoint):** no grid, distances as zones (close / near / far); one page is one party action, or one combat round; action economy starts as one action plus movement per round, with bonus actions and reactions added only if they are missed; no encumbrance or spell components. Anything else that slows the story gets cut the same way, and each cut is recorded in `docs/rules-cuts.md`.
- **Who decides what:** the model classifies the action (ability check, attack, cast a spell, use a feature or item, talk, move, rest) and picks the DC from the ladder; code looks up the numbers on the sheet, rolls, and applies the result.
- **Code first (Ryan, 10 Dec, #130):** code owns legality and numbers (legal options built into the schemas, rule tables for results the dice already fix, foe tactics as game AI); a narrow yes/no side question reads what code cannot read from the words; a prompt edit is the last resort. The model keeps invention, prose, the beat and judgement of the fiction, and stays the fallback where no rule fits. Aim: consistent and fair, not predictable. See `docs/design/code-vs-model.md`.
- **World bible:** each story has one (genre, tone, how magic works, limits), written at creation and placed in every prompt. That, plus the rules above, are the only restrictions.

### LLM layer (Microsoft Agent Framework)

- **Packages:** latest stable `Microsoft.Agents.AI`, `Microsoft.Agents.AI.OpenAI`, `Microsoft.Extensions.AI` (check NuGet at Phase 0; a guide dated October 2026 listed `dotnet-1.23.0`). **Read the current docs and the 1.0 migration notes before coding**: v1's API names (`CreateAIAgent`, `GetNewThread`, `AgentThread`) come from a preview build and several were renamed at GA. Do not write against the v1 code or from memory.
- **One agent per role:** Interpreter, Resolver, Narrator, plus Chronicler (summaries), Player-bot and Judge (evals). Each is a chat-client agent over LM Studio's OpenAI-compatible endpoint, with its own instructions and sampling settings (temperature about 0.2 / 0.4 / 0.9; thinking off).
- **Structured output, not tools, for state changes:** Interpreter and Resolver return typed results through the framework's structured-output support (JSON schema, grammar-constrained in LM Studio). The Narrator uses streaming runs.
- **Middleware on `IChatClient`:** a delegating client records and replays every request/response as a **cassette** (deterministic tests), and another captures per-call timings and token counts for the eval harness. Use the framework's OpenTelemetry hooks if they give this for free.
- **Turn pipeline:** start as plain F# `async` composition calling the agents (five steps, one fan-out; our event log is already the checkpoint). Spike **Agent Framework Workflows** in Phase 0 and adopt them for the pipeline only if streaming events surface cleanly and they add no measurable latency. Record the decision either way.
- **Evals:** check whether `Microsoft.Extensions.AI.Evaluation` (evaluators, reporting, response caching) fits the judge metrics before hand-rolling them.
- **Prompt cache:** the stages share no prefix (measured, #34, `docs/design/speed-pass.md`): each starts with its own instructions. LM Studio reuses only a repair's copy of the Resolver's prompt. Sharing one would save .2-.3 s a page at most, so it is not planned.
- **Risks to settle in spike S1:**
  1. Schema generation and deserialisation for F# records and unions (v1 fell back to mutable classes with `[<JsonRequired>]`). Fallback: pass a hand-built JSON schema as the response format and deserialise with `FSharp.SystemTextJson`.
  2. Chat Completions vs Responses API against LM Studio (v1 noted that instructions did not work through the Responses API).
  3. Passing LM Studio-specific options (thinking off, sampling) through the framework.
  4. Any added time to first token compared with a raw HTTP call.

**State slice (about 3–4k tokens):** world bible; party sheets; current location, exits, who and what is present; active quests; facts and lore matching names in the action; the last 3 pages verbatim; a rolling chronicle re-summarised every ~8 pages in the background. Embedding retrieval (nomic is already installed) comes in Phase 5. **As built (10 Dec):** the slice prints every fact and lore line (nothing is matched by name; a saved 25-page story holds 0 to 8 facts and no lore), the chronicle is #29, and retrieval is #31 (`docs/design/retrieval.md`): behind `--recall`, off by default, the Resolver alone reads the few older pages closest to the action.

### Illustration

- ComfyUI headless on port 8188 (launch command in `docs/phase0-findings.md` § S2). After each image, `POST /free {"unload_models":true,"free_memory":true}` and poll VRAM until it drops (idle + 1.5 GB).
- **Model (Phase 0 bake-off 2):** **FLUX.3 klein** int8, `flux3-image-klein-int8-convrot.safetensors`; text encoder `qwen3vl_4b_int8_convrot.safetensors` (CLIPLoader type `flux3`; since #34 on the GPU before FLUX.3 loads, its output kept in a file, and on the CPU at any doubt: `docs/design/speed-pass.md`); `flux2-vae.safetensors`. `ReferenceMultiLatent` → `KSampler(16 steps, cfg 1, euler, simple)`. References are cited in the prompt as `<ref_image_0>`… ~5 s per page (measured, #34; ~14 s with the text encoder on CPU) (a second image from the same prompt: 2–3 s). FLUX.2 klein 4B was rejected: it swapped and lost identities.
- **Consistency:** each character gets a full-length portrait at creation (shown on their sheet). Page images use **the top 50% of the portraits** of the characters present (cap 3–4; measure peak VRAM with 4) as references, plus a staging line ("show the action in mid-movement, seen from the side, not posing for the viewer"), plus each character's `visual` text, which carries the equipment below the crop. Full-length references pulled every figure into the portrait pose. Tuning items: crop height, duplicated props. Keep text out of scenes (signs render gibberish) and add "no text, no lettering, no signature". The art style is a fixed string chosen once per story, held in code (default: engraving): a named preset (`Illustrate.styles`, #10) picked in the wizard and kept in the story header; old stories and tales use their world bible's string. Seed = hash(story, page).
- **Options if staging needs more:** `Flux3LayoutPrompt` boxes placed by the Resolver; best-of-N with a vision judge.
- **Graphs:** built in code (see `spikes/s2-comfy/klein3.py`), stored under `comfy/workflows/` if a static form helps.
- **Client:** port v1's `Illustrator.fs` with close handling, timeouts and error reporting added.

### Voice

- **Python sidecar (Phase 0 decision; native VoxCPM2 rejected in S3).** The engine talks to one F# `Speaker` interface, so this can change later.
- **Sidecar** (`voice/`, port 8766; Holly's monitor uses 8765): `GET /health` (includes `parked`), `POST /speak` (streamed 48 kHz mono L16 PCM), `POST /reference`, `POST /transcribe` (WAV bytes in, text out: faster-whisper `large-v3-turbo`, loaded on first use, on the GPU, for the voice evals only), `POST /dictate` (the same on the CPU with silence cut out, for push-to-talk, #45: no VRAM), `POST /park` and `POST /unpark` (move the voice model to system RAM and back, ~0.5 s each, frees ~5.3 GB; `/park` also drops the speech-to-text model if loaded). Pinned `voxcpm==2.0.3`, torch 2.11.0+cu128. Started with `HF_HOME=I:\.cache\huggingface HF_HUB_OFFLINE=1`.
- Narrator: **bard-1** (Ryan's pick), frozen as `voice/data/narrator/reference.wav` + `.txt` and cloned on every page. Cloned output: STT round-trip WER 0–1.7%, ~1× real time at 10 timesteps.
- Start with `compile = false` (torch.compile needs triton-windows and minutes of first-run compile); turn on only if measurement says it is worth it.
- The F# server relays audio to the browser over a WebSocket (played with Web Audio) and saves it per page so paging back can replay it.

### Storybook page

- **Book spread:** illustration on the left page; on the right, the player's action as a heading, a dice badge, then the narration. A new turn flips the page (CSS 3D). Arrow keys or page corners flip back and forward; input is disabled on old pages with a "return to the latest page" control.
- **While a turn runs:** dice animation during Resolve, text appears as it streams, the illustration fades in when ready.
- **Ribbon tabs (toggles):** Party (portrait, abilities, HP, conditions, inventory), Quests, Places, Journal (the chronicle).
- **Other:** audio mute and replay; library of saved stories; new-story wizard (world bible, art style, characters); `prefers-reduced-motion` respected.
- **Transport:** `POST /api/stories/{id}/turns`; `GET /api/stories/{id}/events` (SSE: stage progress, narration deltas, image ready); WebSocket for audio. A **fake-engine mode** serves canned turns with no GPU, for UI tests.

## Speed

> **Priority update (Ryan, 7 Dec 2026): book quality matters far more than speed.** A couple of minutes per turn is acceptable. Run stages sequentially rather than in parallel where contention hurts, and evict models between stages if that buys better models or settings. Never exceed the 31.5 GB VRAM ceiling. The latency targets below are now aspirations, not requirements; quality metrics win any trade-off.


v1: ~210–240 s per turn. **Targets (to be measured in Phase 0, not promised):** first narration text ≤ 3 s, first audio ≤ 4 s, illustration ≤ 8 s, whole page ≤ 15 s.

Levers: three short constrained calls in place of ~11 round-trips; no full-state rewrites; `127.0.0.1`; thinking off; everything streamed. (Parallel stages were tried in Phase 0 and rejected.)

**Measured turn layout (Phase 0, S4 follow-up; 3 real turns, Gemma at 12k context):** Gemma always resident. Narrate (peak ~20.9 GB, ~1–2 s for 120 words) → illustrate with the voice parked and FLUX.3's text encoder on CPU (peak ~28.2 GB, ~14 s) → `/free` FLUX.3 → unpark voice, speak, park (peak ~26.3 GB; first audio ~1 s; ~1× real time). Every stage stays under 30.5 GB. With the text encoder on GPU beside FLUX.3 the image stage peaked at 31.7 GB, over the ceiling (#34 runs it before FLUX.3 and unloads it). Running over budget also spilled into shared memory and made the LLM's speed erratic, so the budget is a stability limit, not just a margin.

**VRAM budget: aim for 30.5 GB or less in normal play** (of 32.6 GB), so that opening a browser or similar does not tip the machine over. **Hard ceiling 31.5 GB**, used only as a last resort when nothing else works, and reported to Ryan as a known limit ("be careful what else is open while playing"), not left as a surprise. Never above 31.5 GB. `dev.ps1 status` and the eval latency report both show peak VRAM against this budget.

**Planning-time estimate (superseded by the measured layout above):** Gemma ~16–18 GB + VoxCPM2 ~8 GB + klein ~8.4 GB ≈ 33 GB, about 2.5 GB over budget before any mitigation. v1 handled this by evicting models every turn (`lms unload --all` after the DM and illustrator calls, plus the `UnloadAllModels` node), which meant reloading a 27B model twice a turn and was a large part of the 3½ minutes. v2 aims to keep everything resident. Mitigations in order: cap LLM context (8–12k); the 3.85 GB fp4 text encoder; let ComfyUI move the text encoder to RAM between encodes; text encoder on CPU; and only as a last resort, evict the image model between pages (never the LLM). **GPU contention is a tunable to measure** (order and overlap of image vs voice vs narration), not an assumption.

## Tests and eval harness

**Unit (Expecto + FsCheck):** reducer and ops (properties: any op sequence keeps the invariants; `fold(log) = state`; undo), rules and dice, schema round-trips, prompt builders (snapshots), sentence chunker, workflow builder.
**Pipeline (cassettes):** whole turns replayed from recorded model output, including the repair path.
**UI (Playwright, fake-engine mode):** page flip, paging back, tabs, audio state, screenshots.

**Evals (`RPGGen.Eval`):**
- **Scenarios:** world bible, party, opening, then either a fixed action script or a player-bot persona (cooperative, chaotic, adversarial). `dev/` (8 × ~12 turns) for iteration; `heldout/` (4) run only at phase gates.
- **State:** op rejection rate, repair rate, parse failures, invariant violations (must be 0).
- **Fidelity:** unbacked-claim rate (narration asserts a state-relevant fact with no op or state behind it; judge model plus a cheap check for names not in state); missed-consequence rate; continuity quiz against the state every few turns.
- **Rules:** DC distribution, success rate, no-roll rate, and "impossible action accepted" rate on adversarial scripts.
- **Story quality:** judge rubric (coherence, responsiveness, agency, prose) using `qwen/qwen3.8-27b`, a different model family from the generator, loaded only after generation finishes; plus an n-gram repetition measure.
- **Images:** per-character attribute checklist answered by Gemma 4 vision from each `visual` description; cast accuracy; an HTML contact sheet per scenario for review by eye.
- **Voice:** speech-to-text round-trip word error rate (faster-whisper), clipping and silence checks, real-time factor, time to first audio.
- **Latency:** per-stage p50/p95; time to first text, audio, image; whole page.
- **Output:** `evals/runs/<timestamp>/` with `turns.jsonl`, `scorecard.json`, `report.html`, compared against a named baseline.

**Discipline:**
1. Measure run-to-run noise first (baseline × 3 seeds). A change counts only if it clears the noise.
2. Scenario sets are frozen. Held-out runs only at phase gates.
3. Never change a metric or judge prompt in the same commit as the thing it scores.
4. Every prompt or model change cites an eval run id in its commit message.

## Phases

Each phase ends with tests green, a scorecard where relevant, and a short note in `docs/`.

- **Phase 0 — Archive and spike (go/no-go).** *Done 7 Dec; results and the changes they forced are in `docs/phase0-findings.md` and folded into this plan.*
  - Archive: commit v1's working tree as a final snapshot (images excluded), `git mv` `POC/` and the two notebooks into `v1/`, change the ignore rule to `v1/POC/images/`, create branch `v2`.
  - S1 LM Studio through Agent Framework (latest stable): streaming + structured output + thinking off; F# record/union schemas; tokens/s, time to first token (vs raw HTTP), prompt-cache reuse; Workflows yes/no.
  - S2 ComfyUI: headless start on 8188 (if 0.14.1 fails on missing packages, `pip install -r requirements.txt` in its venv); klein text-to-image and multi-reference graphs in API format; timings. Bake-off: klein multi-reference vs Z-Image text-only on a fixed 12-shot consistency set.
  - S3 Voice: one-hour check of native VoxCPM2 (`llama.cpp-omni`); otherwise the Python sidecar with VoxCPM2 2.0.3. Narrator candidates; streaming timings.
  - S4 All three loaded: VRAM and contention matrix; find the cheapest set of mitigations that keeps peak use under 30.5 GB (31.5 GB hard ceiling).
  - Output `docs/phase0-findings.md`. **Checkpoint with Ryan:** report go/no-go and any fallback taken. Voice and art style do not block: prepare a handful of old-man storyteller voice candidates and art-style samples, let Ryan pick quickly (he is available), and carry on with a default if he hasn't picked yet.
- **Phase 1 — Core and a text-only playable game.** Core types, ops, reducer, rules set 1 from SRD data with tests; LLM client; turn pipeline; persistence; a bare page to play in text. Eval harness v0 (state, rules, latency), noise floor, first baseline. **Play checkpoint 1:** Ryan plays text-only.
- **Phase 2 — Storybook page.** Book layout, page flip, paging, streamed text, tabs, library, new-story wizard, character creation; Playwright tests; `launch.json`.
- **Phase 3 — Illustration.** Comfy client, portraits, multi-reference page images, style presets, image evals and contact sheets.
- **Phase 4 — Voice.** Sidecar integration, streamed playback, saved audio, voice evals. **Play checkpoint 2:** the full experience.
- **Phase 5 — Deeper rules.** Rules set 2: spellcasting, class features, monsters, combat rounds. Adversarial rules scenarios added to the dev set (in their own commit). **Play checkpoint 3:** review the cut list.
- **Phase 6 — Long stories and quality.** Chronicle summaries, retrieval, 50+ turn player-bot soak runs, judge metrics, prompt iteration under the discipline above, a speed-tuning pass.
- **Later (not in this plan's scope):** push-to-talk input, export a finished book to PDF or static HTML, distinct NPC voices, a map view, music (ACE-Step is installed).

## What approving this plan authorises

**Downloads (official sources only):**

| File | Size | Source | Licence | Goes to |
|---|---|---|---|---|
| **`flux3-image-klein-int8-convrot.safetensors`** (in use; downloaded 7 Dec) | 5.83 GB | `huggingface.co/black-forest-labs/flux-3-image-klein-comfy` (`diffusion_models/`) | gated; Ryan accepted the licence | `...\models\diffusion_models` |
| **`qwen3vl_4b_int8_convrot.safetensors`** (in use; downloaded 7 Dec) | 4.86 GB | same repo (`text_encoders/`) | as above | `...\models\text_encoders` |
| `flux-2-klein-4b-fp8.safetensors` (downloaded; superseded by FLUX.3) | 4.07 GB | `huggingface.co/black-forest-labs/FLUX.2-klein-4b-fp8` | Apache-2.0 | `I:\ComfyUI Docs\models\diffusion_models` |
| `flux2-vae.safetensors` (in use, also by FLUX.3) | 336 MB | `huggingface.co/Comfy-Org/flux2-dev` (`split_files/vae`) | check on download | `...\models\vae` |
| `qwen_3_4b_fp4_flux2.safetensors` (downloaded; unused) | 3.85 GB | `huggingface.co/Comfy-Org/flux2-klein-4B` (`split_files/text_encoders`) | Apache-2.0 (repo) | `...\models\text_encoders` |
| `openbmb/VoxCPM2` weights (probably already cached by Holly) | ~2B params | Hugging Face | Apache-2.0 | HF cache |
| faster-whisper `large-v3-turbo` (voice evals; probably cached) | ~1.6 GB | Hugging Face | MIT | HF cache |
| `acestep_v1.5_xl_sft_bf16.safetensors` (music listening test, #47; Ryan approved 22 Dec; lost, unused) | 9.97 GB | `huggingface.co/Comfy-Org/ACE-Step-1.5` (`split_files/diffusion_models`) | MIT (ACE-Step); the Comfy-Org repackage says Apache-2.0 | `...\models\diffusion_models` |
| `qwen_0.6b_ace15.safetensors` (same) | 1.19 GB | `huggingface.co/Comfy-Org/ACE-Step-1.5` (`split_files/text_encoders`) | as above | `...\models\text_encoders` |
| `qwen_1.7b_ace15.safetensors` (same) | 3.71 GB | `huggingface.co/Comfy-Org/ACE-Step-1.5` (`split_files/text_encoders`) | as above | `...\models\text_encoders` |
| `ace_1.5_vae.safetensors` (same) | 337 MB | `huggingface.co/Comfy-Org/ACE-Step-1.5` (`split_files/vae`) | as above | `...\models\vae` |
| D&D SRD text/data (rules data files) | small | Wizards of the Coast's official SRD (CC-BY-4.0) | CC-BY-4.0 | `src/RPGGen.Core/data/` |

**Installs:** a venv in `voice/` (torch from the cu128 index, `voxcpm==2.0.3`, `kaldifst==1.9.0`, starlette, uvicorn, soundfile, numpy, faster-whisper; `triton-windows<3.8` only if compile is turned on); a newer .NET 11 SDK patch via `winget` if one exists; NuGet packages (Microsoft.Agents.AI and its OpenAI / Workflows packages, Microsoft.Extensions.AI and its Evaluation packages, Giraffe, Expecto, FsCheck, FSharp.SystemTextJson, FsToolkit.ErrorHandling, FSharp.Control.AsyncSeq and similar); the Fantomas dotnet tool; `@playwright/test` and its Chromium; `typescript` (npm, for `tsc`; Ryan approved 8 Dec); OpenTelemetry (`OpenTelemetry`, `OpenTelemetry.Exporter.OpenTelemetryProtocol`, `OpenTelemetry.Extensions.Hosting`) and the Aspire Dashboard Docker image `mcr.microsoft.com/dotnet/aspire-dashboard` for local traces (Ryan approved 8 Dec); the Aspire CLI 17.0.1 as a .NET tool in `I:\.tools\aspire` (Ryan installed it 8 Dec); the fonts IM Fell English (`IMFeENrm28P.ttf`, `IMFeENit28P.ttf`) and EB Garamond (variable `EBGaramond[wght].ttf`, `EBGaramond-Italic[wght].ttf`), both SIL OFL, downloaded once from the `google/fonts` GitHub repository into `web/fonts/` (Ryan approved 9 Dec, issue #2; nothing loads from the internet at run time); nothing further for ComfyUI (Ryan updated the desktop app to 0.47.0, which brought its own packages). For the grog3d spike (#127; Ryan approved 10 Dec, "downloads are fine for what is required"): the `facebook/grog3d` weights from Hugging Face, a CUDA 12.8 / PyTorch 2.8 Linux base image and the Python packages the model's own install steps need, all inside one Docker image on I:.

**Actions:** start/stop the LM Studio server and load/unload models with `lms`; run ComfyUI headless on 8188; run the voice sidecar and the app server; commit and push on branch `v2`.

**Git:** commit and push to `origin` freely in this repo (Ryan's standing permission). Use a `v2` branch.

**Not authorised without asking:** klein 9B (gated, non-commercial licence, needs Ryan's Hugging Face login); any cloud API; any download or tool not listed; stopping a process v2 did not start (if VRAM is short because Holly or something else is running, report it and wait).

## Handoff protocol (read this first when implementing)

Implementation will run for many sessions and through context resets. The repo, not the conversation, must hold the state.

**First actions, before any code:**
1. Copy this plan to `docs/PLAN.md`. From then on that file is the source of truth; edit it when a decision changes.
2. Create `docs/PROGRESS.md`: current phase, a checklist for that phase, what was done last, the exact next step, open questions for Ryan.
3. Create `docs/DECISIONS.md`: dated one-line entries (what, why, eval run id or spike result that justified it).
4. Write `CLAUDE.md` pointing at those three files, plus commands, ports and the standing rules.
5. Check that memory holds Ryan's F# conventions and the standing rules: push freely, never kill foreign processes, VRAM target 30.5 GB with a 31.5 GB hard ceiling.

**Standing rules:**
- **On any fresh context:** read `CLAUDE.md` → `docs/PROGRESS.md` → the current phase in `docs/PLAN.md` before doing anything else.
- **Update `PROGRESS.md`** at the end of each unit of work and before any long-running command, so an interruption loses nothing.
- **A phase is done only when** every box on its checklist is ticked with evidence beside it (test output, eval run id, screenshot or contact-sheet path). Report failures and skipped items plainly; never tick a box on a partial result.
- **Stay in phase.** Do not start later phases early, and do not add features that are not in the plan; put ideas in `PROGRESS.md` under "later".
- **Core contracts are load-bearing.** After Phase 1, any change to the `World`, `Op` or turn-schema types gets a `DECISIONS.md` entry and is flagged for review at the next checkpoint.
- **When stuck** (same failure three times, or a spike contradicts the plan): stop, write up what was tried in `PROGRESS.md`, take the documented fallback if there is one, otherwise ask Ryan.
- **Design-review points:** the Phase 0 findings, and the Phase 1 gate before the UI is built on top of the Core.

**Design points left to the implementer (Ryan's call: design them during implementation, then check each with the advisor before building on it):**
1. **Core contracts as F# types:** `World`, `Op`, the turn record and the three model-output schemas. Consider building each turn's JSON schema with the current entity ids as enums, so the model cannot reference something that does not exist.
2. **Party turns and combat rounds:** the pipeline above shows one action per turn. Real D&D needs one typed message to drive several characters, and a combat round (initiative, monster actions chosen by the model and rolled by code) to map onto one page. Settle this in Phase 1 so Phase 5 does not force a pipeline redesign.
3. **Story direction:** nothing above makes a story go anywhere. Consider a hidden DM notebook in state (secrets, NPC agendas, countdown clocks), updated in the background. Leave room for it in the state model from Phase 1 even if it is built in Phase 6.
4. **Eval definitions:** exact metric definitions, judge rubrics and the frozen scenario lists. The builder is grading its own work here, so get these reviewed by the advisor before the first baseline, and keep to the eval discipline above.

## Working autonomously

- `scripts/dev.ps1 up` starts LM Studio's server, ComfyUI, the voice sidecar and the app, each with a health check and a log file; `status` reports health and free VRAM; `down` stops only what it started.
- `.claude/launch.json` entry `storybook` runs the server (port 5080) so the page can be driven and screenshotted in the browser pane. Generated images are checked by viewing the files and the contact sheets.
- `CLAUDE.md` records the commands, ports, the eval discipline, and the standing rules: push freely, never kill foreign processes, VRAM target 30.5 GB with a 31.5 GB hard ceiling.
- Stop and ask Ryan at: the Phase 0 checkpoint, the two play checkpoints, and anything outside the authorised list.

## Verification

1. `scripts/dev.ps1 up` then `status`: all four services healthy; VRAM headroom reported.
2. `scripts/test.ps1`: `dotnet test` (Core properties, cassette pipeline tests) and `npx playwright test` pass.
3. `dotnet run --project src/RPGGen.Eval -- run dev --seeds 3`: scorecard written; invariant violations 0; compare to baseline in `report.html`.
4. In the browser pane: new story → create two characters (portraits appear) → play five turns → pages flip, text streams, illustration and narration arrive → page back and replay audio → open the Party tab and confirm HP, conditions and inventory match the log.
5. Contact sheet for one dev scenario: the same character is recognisably the same across pages.
6. Voice: round-trip word error rate within the threshold set in Phase 0.
7. Latency table from the eval run set against the targets above.
