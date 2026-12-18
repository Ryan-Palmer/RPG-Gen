# LM Studio llama-server aborts (#176): findings, 18 Dec 2026

Read-only gathering. Nothing on LM Studio or the GPU was touched.

## Every abort found

Source: `%APPDATA%\LM Studio\logs\main.log` / `main.old.log` ("Engine protocol runtime exited unexpectedly") and `~\.lmstudio\server-logs\`.

| When | exitCode | Runtime | Notes |
|---|---|---|---|
| 25 Nov, 1 Dec | 0xC0000005 | older | from the issue comments |
| 8 Dec 17:17 | 0xC0000374 (heap corruption) | | |
| 10 Dec 20:58:42 | 0xC0000409 | 2.86.1 | |
| 11 Dec 16:26:48 | 0xC0000409 | 2.86.1 | server log: prompt 100.0% at 16:26:40, "Channel Error" 16:26:46 (6 s) |
| 11 Dec 17:23:29 | 0xC0000409 | 2.86.1 | |
| **18 Dec 11:18:27** | **0xC0000409** | **2.87.1** | eval mode (ctx 24576, parallel 2) |

The 0x40010004 and SIGTERM exits on other days are normal shutdowns, not crashes.

## The 18 Dec case

- Server log `2026-12-18.6.log`: a request's prompt processing reached 100% at 11:18:17 (the request before it answered fine in ~1 s). At 11:18:23 (6 s later) "Channel Error / TypeError: terminated": the llama-server process died during generation. Same shape as 11 Dec 16:26 (100% then 6 s).
- Then ~45 queued requests failed within 4 s ("fetch failed"), and `main.log` logged exitCode 3221226505 (0xC0000409, a fast-fail/abort) at 11:18:27. Model reloaded at 11:19:14 (ctx 24576, 31.56 GB free before load).
- Why the log has no request body: LM Studio logs the *completed* prediction, not the pending one, and does not keep the child's stderr. The crashing request is only the last "Running chat completion" with no matching "Generated prediction". Our Eval log has the stage and story (see `evals/runs/20261218-111825-arc-*-crashed`, `20261218-111828-arc-*-crashed`); each shows "OPENING FAILED: transport: Service request failed".
- Load: only one eval run (arc-soak-new) was running at the crash, on one model at parallel 2. The five runs that started within 7 s of each other (11:18:25 to 11:18:28) started after the crash: the eval script began its next pairs, and they failed at once because Gemma was gone (correction from the #211 session, 18 Dec). Earlier today's long runs (9:47 to 10:20 onward) had no abort.
- Runtime: `backend-preferences-v2.json` selects **cuda13-avx2 2.87.1** (auto-update attempted at 09:08, the download log line says aborted, but the folder exists and is selected). The earlier note said "stay on 2.87.0"; the machine had moved to 2.87.1 without a decision. So the fix expected from 2.87.x did not stop it.
- An unrelated earlier failure today: `20261218-102022-arc-soak-new-crashed`, HTTP 400 at p21 of `compass-cooperative` (no LM Studio error found; probably a context overflow at 24576, not an abort). Not part of #176.

## Pattern

1. Three of four recent aborts are 0xC0000409, 3 to 6 s after prompt processing hit 100%, i.e. in the first generation tokens or in the sampler/grammar step (our calls use JSON-schema structured output).
2. They happen under load on 2.86.1 and 2.87.1; no runtime has been clean for long, and other crash codes plus managed .NET crashes (issue comments) point at the machine as well.
3. No dump exists; the abort text is lost.

## Recommendation

1. **Do now (no model needed): get the abort text.** LM Studio drops child stderr. Ryan enables Windows crash dumps once (admin shell): `HKLM\SOFTWARE\Microsoft\Windows\Windows Error Reporting\LocalDumps\llama-server.exe`, `DumpFolder` on I:, `DumpType=2`. Next abort then gives a faulting stack.
2. **Keep runs to two at a time.** Load did not cause the 11:18 crash (one run, parallel 2), but at most two eval runs at once on one model stays the rule (parallel 2).
3. **Pin the runtime** (Ryan's call, LM Studio UI > Runtime): 2.86.1 aborted, 2.87.1 aborted, 2.80.1 was selected in the v1 preference file. If aborts continue, try 2.84.0 or 2.83.0 and compare over a week; keep the runtime version in each run's `Settings`.
4. **Client recovery** (the only code option): in `Llm`, on a transport failure ("Service request failed", connection reset) wait for `GET /v1/models` to list the model again (LM Studio reloads it in ~12 s; here the reload was by hand/script), then retry the call once, and fail the run only if the retry also fails. Today's runs lost hours because every in-flight call failed at once and the stories ended with OPENING FAILED. Needs a model reload to test; I left it unwritten. Worth its own ticket.
5. Record the runtime version in `Settings` of every eval run so aborts can be matched to versions (small, no model).
