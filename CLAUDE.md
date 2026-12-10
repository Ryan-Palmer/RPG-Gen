# RPGGen

An illustrated, narrated D&D storybook written by playing. v2 is in progress on branch `v2`; v1 is archived in `v1/` (read-only).

## Start here, every session

1. Read `docs/PROGRESS.md` (current phase, checklist, exact next step).
2. Read the current phase in `docs/PLAN.md` (the source of truth; edit it when a decision changes).
3. Record decisions in `docs/DECISIONS.md` (dated, with evidence).

Update `docs/PROGRESS.md` at the end of each unit of work and before any long-running command.

Backlog and open decisions live on GitHub (since 9 Dec): issues in `Ryan-Palmer/RPG-Gen` and the project board "RPGGen v2" (`gh project view 1 --owner Ryan-Palmer --web`; lanes Backlog, Next, In progress, Waiting on Ryan, Done). `gh` is at `C:\Program Files\GitHub CLI\gh.exe` (a shell opened before 9 Dec may need it on PATH). Add an idea with `gh issue create` and `gh project item-add 1 --owner Ryan-Palmer --url <issue>`; close an issue when its work is pushed: `gh issue close N --comment "<commit and evidence>"` (a "Fixes #N" commit on `v2` does not close it, since `main` is the default branch), and move its card to Done (`gh project item-edit`). The repo is public: issues are public too. PROGRESS.md stays the handoff note for the current phase.

## Standing rules

- Commit and push freely in this repo. Work on `v2`.
- Never stop or kill a process that v2 did not start. If VRAM is short because something else is running, report it and wait.
- VRAM: aim for ≤ 30.5 GB in normal play; 31.5 GB is the hard ceiling, last resort only, and Ryan must be told.
- Downloads and installs only from the authorised list in `docs/PLAN.md`; ask Ryan about anything else.
- A checklist item is ticked only with evidence beside it (test output, eval run id, screenshot path). Report failures plainly.
- Stay in phase. Ideas for later go in `docs/PROGRESS.md` under "Later".
- Eval discipline: measure noise first; frozen scenario sets; never change a metric in the same commit as what it scores; prompt or model changes cite an eval run id.
- F#, not Python (Ryan, 8 Dec): Python is only for the voice sidecar. Spikes, probes and eval tooling are F# (`.fsx` with `dotnet fsi` referencing the built DLLs, or `RPGGen.Eval` commands) calling the real `Prompts`, `Llm` and Core functions, so they test the app code, our types and the Agent Framework. The earlier Python spikes in `spikes/phase1/` are history; port one before running it again.

## F# conventions

- Latest .NET and F# (`net11.0`, `LangVersion latest`). Warnings as errors.
- Names are words (Ryan, 8 Dec): `world`, `character`, `action`, `item`, not `w`, `c`, `a`, `i`. A single letter only in a tiny, obvious scope (a one-line lambda); prefer `_.Name` there.
- No nulls in our types: convert to `Option` at the edge.
- No mutable state unless performance needs it (Ryan, 8 Dec): folds, `List.map`/`choose`/`groupBy`, list and sequence expressions, computation expressions (FsToolkit `result`, `option`, `validation` with `and!`, `taskResult`) and, where nothing clearer fits, tail recursion (a module-level `let rec` with `[<TailCall>]`; attributes cannot go on local functions) instead of `let mutable` or `ResizeArray`/`HashSet` accumulators; sequential tasks over a list with `TaskSeq.mapAsync` + `TaskSeq.toListAsync`. Exceptions: shared concurrent sinks (the engine's call queue) and measured hot paths. Applies to scripts and spikes too.
- `Result` for either-or; FsToolkit.ErrorHandling for `validation { }`, `asyncResult`/`taskResult`, `traverse`/`sequence`.
- **Chosen (Phase 1): `task { }` everywhere outside Core** (Engine, Server, Eval), with `taskResult { }` and `taskSeq { }` / `IAsyncEnumerable` for streams. Core is pure and synchronous (no IO, no tasks).
- Nullness checking is on (`<Nullable>enable</Nullable>`): match .NET values against `null` at the edge, or use `Option.ofObj`.
- Newer features in use: `_.Property` lambdas (F# 8), union `.IsCase` properties and bool partial active patterns (F# 9), `and!` in `task` (F# 10), record spreads `{ ...r; X = 1 }` (F# 11). Avoid anything the F# 11 page marks as needing `LangVersion preview`.
- JSON shape (Engine `Json.options`): external tags, named fields, unwrapped record cases, fieldless cases as strings; None omitted, missing reads as None. Model-output schemas come from `Engine/Schema.fs`, never by hand.
- Tests are Expecto console apps: `dotnet run --project tests/<project>`.
- Records and discriminated unions for domain data. `System.Text.Json` + `FSharp.SystemTextJson`.
- Server: Giraffe on ASP.NET Core. Formatting: Fantomas.

## References

- Microsoft Agent Framework: current docs on learn.microsoft.com, plus Ryan's recommended sample set https://github.com/rwjdk/agent-framework-samples (comprehensive C# examples; translate to F#). A local, up-to-date clone is at `I:\Repos\MAF Samples` (read it, don't modify it). Useful folders: `AIContextProviders`, `StructuredOutput`, `WatchRawRequestAndResponse`, `TokenUsage`, `Telemetry`, `Workflow.*`, `WhyIDontUseWorkflows`. The same author's extensions library, https://github.com/rwjdk/agent-framework-toolkit, was suggested by Ryan for use if needed. Do not code against v1's preview API names.

## Machine and services

| Service | Address | Notes |
|---|---|---|
| LM Studio | `http://127.0.0.1:1234/v1` | Always `127.0.0.1`, never `localhost` (IPv6 lookup costs ~2 s). Model `google/gemma-4-26b-a4b-qat`. CLI `lms`. |
| ComfyUI (headless) | `http://127.0.0.1:8188` | ComfyUI 0.47.0 (Comfy Desktop). Launch command in `docs/phase0-findings.md` § S2. Data dir `I:\ComfyUI Docs`. Port 8000 is the desktop app's; leave it alone. |
| Voice sidecar | `http://127.0.0.1:8766` | Holly's monitor uses 8765. Start: `HF_HOME='I:\.cache\huggingface' HF_HUB_OFFLINE=1 voice/.venv/Scripts/python.exe -m uvicorn server:app --app-dir voice --host 127.0.0.1 --port 8766` |

Stop our own services by the PID listening on their port, never by command-line pattern.
| App server | `http://127.0.0.1:5080` | |
| Aspire Dashboard (traces) | `http://127.0.0.1:18888` (UI), OTLP `127.0.0.1:4317` | Docker container `rpggen-dashboard` (`docker start rpggen-dashboard` / `docker stop rpggen-dashboard`; created 8 Dec with `docker run -d --name rpggen-dashboard -p 127.0.0.1:18888:18888 -p 127.0.0.1:4317:18889 -e DOTNET_DASHBOARD_UNSECURED_ALLOW_ANONYMOUS=true mcr.microsoft.com/dotnet/aspire-dashboard`). Docker's disk image is on I:. The Server always exports to it; Eval only with `OTEL_EXPORTER_OTLP_ENDPOINT=http://127.0.0.1:4317`. Traces are in memory only (lost when the container stops). Query from a shell with the Aspire CLI (`I:\.tools\aspire\aspire.cmd`, PowerShell): `aspire.cmd otel traces --dashboard-url http://127.0.0.1:18888 --nologo --non-interactive`, `otel spans <service> --search rollcheck --format Json`; service names `rpggen-server`, `rpggen-eval`. |

Disk: C: is nearly full; keep everything on I:. `HF_HOME=I:\.cache\huggingface` (user env var, set 7 Dec; pass it explicitly to processes started from shells that predate it). pip's cache is `I:\.cache\pip` (`%APPDATA%\pip\pip.ini`). ComfyUI models live in `I:\ComfyUI Docs\models`.

GPU: RTX 5090, 32.6 GB. Holly (`I:\Repos\Holly`) and RPGGen cannot run at the same time.

## Commands

- Build: `dotnet build RPGGen.slnx` (don't rebuild `src/RPGGen.Eval` while an eval is running: its binaries are in use; compile-check with `-o .run/evalcheck`)
- Tests: `dotnet run --project tests/RPGGen.Core.Tests`, `tests/RPGGen.Engine.Tests`, `tests/RPGGen.Server.Tests` and `tests/RPGGen.Eval.Tests` (four projects; `scripts/test.ps1` finds them all). The Engine tests replay the `compass` cassette ( after any prompt or schema change re-record it with `dotnet run --project src/RPGGen.Eval -- play --record tests/RPGGen.Engine.Tests/cassettes/compass`, deleting the old folder first). The `skirmish` cassette (#99, a fight played to its end) replays the same way; after a change to a fight's prompts, schemas or Core rules re-record it with `-- play --skirmish --record tests/RPGGen.Engine.Tests/cassettes/skirmish`. After a change to `Cassette.key`, rename a cassette's files offline with `dotnet run --project src/RPGGen.Eval -- cassette rekey <folder>`
- Server: `dotnet run --project src/RPGGen.Server` (127.0.0.1:5080), or the `storybook` entry in `.claude/launch.json`. Pictures need ComfyUI on 8188 (`scripts/dev.ps1 up comfyui`); without it pages are stored without pictures. A page is shown as soon as its text is written; its picture follows as a `PictureReady` event and a line in the story's `pictures.jsonl` (merged by `Store.load`), and the next turn waits for it (DECISIONS, 9 Dec). `--comfy off` (or `RPGGEN_COMFY=off`) turns pictures off, `--comfy <url>` points elsewhere. Pages are read aloud by the voice sidecar on 8766 (#14; audio in `voice/<n>.wav` + `voice.jsonl`, live over the `/api/voice` WebSocket); `--voice off` (`RPGGEN_VOICE=off`) turns it off, `--voice <url>` points elsewhere, pages are read after their picture (`draw-first`, the default since 10 Dec); `--voice-order speak-first` reads as the narration streams. Without the sidecar pages stay silent. `--pacing on` (`RPGGEN_PACING=on`; #30, `docs/design/dm-notebook.md`) turns on the DM's notebook (a plot step after each page, behind the picture and the chronicle, recorded in the story's `notebook.jsonl` and never sent to the page) and the fail-forward note; off by default until its A/B passes. The running server locks `src/RPGGen.Server/bin`: stop the preview before `scripts/test.ps1` or the e2e run
- Evals (see `docs/evals.md`): `RPGGen.Eval labelled --repeats 3 --label <name>` (Interpreter set), `RPGGen.Eval resolver-labelled [--set confirm] --repeats 3 --label <name>` (Resolver set; `--set confirm` for its confirmation set), `RPGGen.Eval run dev --seeds 3 --label <name>` (stories). Outputs in `evals/runs/` (ignored). Recompute a saved story run's scorecard (e.g. after adding a metric): `RPGGen.Eval rescore <run> [--out <file>]`. Rescore a saved Interpreter run with this build's code checks (no model): `RPGGen.Eval labelled-rescore <run>`. Continuity quiz over a saved run (#29, docs/evals.md): `RPGGen.Eval quiz <run> --label <name>`; the long set (`run long --seeds 2`) is the cooperative player-bot for 24 turns. The DM's notebook arms (#30): `run <set> ... --notebook --fail-forward` (both off unless given; the passive set `run passive --seeds 3` is the one meant to show stalls). Per-item comparison: `RPGGen.Eval compare <base>[,<base>...] <new>[,<new>...] [--all]` (Interpreter or Resolver runs; folder names or unique suffixes; comma-joined runs pooled).
- Web page: TypeScript in `web/src/*.ts`, compiled to `web/*.js` (committed). `npm install` once (npm cache on I:: `$env:npm_config_cache='I:\.cache\npm'`), then `npm run build` (plain `tsc`) or `npm run watch`. The Phase 1 text page is at `/text.html`.
- Fake engine (no GPU, for UI work and Playwright): `dotnet run --project src/RPGGen.Server -- --urls http://127.0.0.1:5081 --fake` (or the `storybook-fake` launch entry); stories default to `.run/fake-stories`, `--stories <dir>` to change. Env equivalents `RPGGEN_URLS`, `RPGGEN_STORIES`, `RPGGEN_FAKE_ENGINE=1`, `RPGGEN_FAKE_STORY`, `RPGGEN_FAKE_PACE` (0 = instant). The fake engine also draws a fake plate (a tiny embedded PNG) 8 s × pace after each page, so page-then-picture works without ComfyUI, then a fake `cover.png` after a story's first picture (#38); `--comfy off` turns both off. It also reads each page with a fake speaker (a short tone per sentence); `--voice off` turns that off. A turn whose words mention "wolves" starts the canned fight (`Server/FakeFight.fs`, #102): three round pages, one per turn.
- UI tests: `pwsh -File scripts/test.ps1 -E2E` (Playwright against the fake engine on 5081; browsers in `I:\.cache\ms-playwright` via `PLAYWRIGHT_BROWSERS_PATH`). Screenshots: `$env:RPGGEN_SCREENS='1'; npm run test:e2e` (written to `tests/e2e/screens/`, not committed).
- Story-quality judge (#33; docs/evals.md "Story-quality judge"): `RPGGen.Eval judge-story <run> [--repeats N] [--as <name>] [--scenarios a,b] [--seeds 1,2]` scores a saved story run's turn pages with `qwen/qwen3.8-27b` and adds the scores to its scorecard. It never loads a model and stops unless Qwen is loaded alone: `lms unload google/gemma-4-26b-a4b-qat`, `lms load qwen/qwen3.8-27b -c 8192 --gpu max --parallel 1`, judge, `lms unload qwen/qwen3.8-27b`, `scripts/dev.ps1 up lmstudio`. Reported only, never a gate, until calibrated on Ryan's scored pages
- Illustrate a saved story (Phase 3; needs ComfyUI on 8188): `dotnet run --project src/RPGGen.Eval -- illustrate <story folder> [--pages 0,2,5-6]` writes `pages/<n>.png`, `portraits/<id>.png` and an `illustrations.html` contact sheet in the story folder.
- Image evals (docs/evals.md § 3; #9): `RPGGen.Eval images draw [--set dev] --label <name> [--reseed <tag>] [--scenarios a,b] [--pages 0-3]` (ComfyUI) redraws the frozen set `evals/images/dev.jsonl` into `evals/runs/<stamp>-<label>/`; `images judge <run> [--repeats N] [--as <name>]` asks Gemma 4 vision the checklist (LM Studio, logprobs); `images sheets <run or story folder>` (offline) writes `sheets/<scenario>.html`; `images compare <base>[,<base>] <new>`; `images calibrate <run> [--sweep | --threshold P]` (#114: the judge odds at other YES thresholds against calibration.json; read-only).
- Voice eval (#14; docs/evals.md § 4): `RPGGen.Eval voice <story folder> [--out <file>] [--voice <url>]` transcribes each saved `voice/<n>.wav` through the sidecar's `POST /transcribe` (faster-whisper, loaded on first use) and reports WER, clipping, silence, real-time factor and first audio. Needs the sidecar running; reported only.
- Smoke play: `dotnet run --project src/RPGGen.Eval -- play`; schema probe: `-- probe`; dump slice and schemas: `-- dump <folder>`
- Services: `pwsh -File scripts/dev.ps1 up|down|status|logs [lmstudio|comfyui|voice|app]` (default all). `up` starts only what is not already answering, waits for each health check, logs to `.run/logs/<service>.log` and records the listening PID in `.run/pids/<service>.pid`; for LM Studio it runs `lms server start` if needed and loads Gemma (`-c 12288 --gpu max --parallel 1`) only if it is not loaded with those settings (loaded with other settings: warns, never loads a second copy). `down` stops only a recorded PID that still listens on its port (LM Studio: `lms server stop` / `lms unload` only if dev.ps1 started / loaded it). `status` is read-only: health, owned PIDs, `lms ps` context/parallel, GPU memory against 30.5 / 31.5 GB. `logs <service> [-Tail N] [-Follow]`. `-WhatIf` dry-runs `up`/`down`.
- All tests: `pwsh -File scripts/test.ps1` builds, runs every `tests/*.Tests` project and `dotnet fantomas --check src tests` (local tool, `dotnet tool restore`; config in `.editorconfig`). The codebase is Fantomas-formatted (#56, 10 Dec) and the check fails on any file that needs formatting (here and in CI): run `dotnet fantomas src tests` before committing; `-NoFormat` skips it. Exits non-zero on any failure.
- CI: `.github/workflows/ci.yml` runs the same build, four test projects, Fantomas (strict) and Playwright (fake engine) on every push and pull request to `v2`, on ubuntu-latest (cassette keys ignore line endings, #90); `gh run list --branch v2`, `gh run view <id> --log-failed`; a failed e2e run uploads the `playwright` artifact (HTML report, traces).
- Gemma lessons from Holly (measured): `docs/holly-lessons.md`. Read before changing prompts.
