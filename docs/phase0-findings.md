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
