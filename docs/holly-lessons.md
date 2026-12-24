# Lessons from Holly (Gemma 4 in LM Studio)

Source: Ryan's Holly project (`I:\Repos\Holly`, its commit history, and Claude's memory notes for it), read on
7 Dec 2026. "M" = Holly measured it; "B" = believed or observed without a count. The Holly evidence (file and
commit references) is in the research report summarised here; the published Holly artifacts are summarised
separately below when that digest lands. Status says what RPGGen does with each lesson.

## Apply now (Phase 1)

| Lesson | Evidence | RPGGen status |
|---|---|---|
| Long history outweighs the system prompt; the model copies its own past replies (tone drift, stock closers). | M | **Design already avoids it:** the narrator never sees earlier narration, only one-line page summaries. Keep it that way. |
| A short per-request note appended after the user content, never stored in history, is the lever that works. | M | Use for the narrator's worn-phrase note (below). |
| Worn-phrase note: name the repeated three-word openings and four-word phrases from the last 8 replies and say "don't say them again, nor the same thing in other words" (0/16 repeats vs 5/16 for "put it differently"). | M | **Applied** in `Prompts.wornPhrases` for the narrator (Phase 1). Measure with the eval repetition metric. |
| Never quote example phrasings in rules: they become stock phrases (8/28, 8/74 replies). | M | Review prompts: keep examples only where they classify (skills), not for prose. Narrator prompt has none. |
| Don't offer a "no answer" option as an equal choice; Gemma always takes it. | M/B | Matches our NoRoll finding (a bare-string case was always chosen). Every action kind is now an object. |
| A name in a closed choice must not share its first letters with something the model may want to say instead: the grammar completes the wrong name with no error ("Acrobatics" became `Attack`). | M (ours, 23 Dec, #317) | Proven for the kind of act; the choices at risk are listed in `docs/design/forced-names.md`. |
| Thinking off (`reasoning_effort: none`) everywhere; with thinking on, Gemma judges looped past 12k tokens. | M | Already so. |
| With thinking off Gemma sometimes emits a stray leading "thought". | B | **Applied:** the narrator stream drops a lone leading "thought". |
| Gemma can't do date arithmetic; compute dates in code. | M | Already: the clock is rendered as day N, HH:MM by code. |
| Stable prompt prefix; everything that changes at the end. | M | Partly: each agent's instructions differ, so the three calls of a page do not share a prefix. Prefill measured ~0.5 s for 2.8k tokens (S1); revisit in the speed pass. |
| `json_schema` strict works in LM Studio (Holly's judges), ~28% slower than free text. | M | We rely on it; probe 10/10 valid. |
| Folds and summaries at temperature 0, and even then they vary run to run: take 3 runs where it matters. | M | For the Phase 6 chronicle. |
| LM Studio can silently reload a model at a smaller context after a crash and truncate prompts with no error; check the loaded context before requests. | M | **To do:** `dev.ps1 status` and the eval runner check Gemma's loaded context. |
| Load with other models unloaded (6x slower prompt reads otherwise); parallel=1, flash attention on. | M | Our `lms load ... --parallel 1` matches; note for `dev.ps1`. |

## Apply to the eval harness

| Lesson | Evidence | RPGGen status |
|---|---|---|
| LLM judges of tone were at chance against Ryan (Spearman -0.04 to -0.14); rules in the judge prompt didn't help; a judge calibrated on 77 of Ryan's scored replies reached +0.44. Gemma judging Gemma pulled agreement down. | M | Story-quality judge numbers are **not trusted until calibrated against Ryan's ratings**. Prefer objective metrics (state, rules, repetition, fidelity checks against state). Judge with a different model family. |
| Evals from an empty history miss drift; replay real long histories. | M | Soak runs (Phase 6) replay 50+ pages; dev scenarios run ~12 pages. |
| Many prompt variants failed to beat baseline in blind rounds. | M | Keep the noise floor and blind comparisons; expect most changes to be noise. |

## From the published Holly artifacts (Project Guide, Research Digest, Holly v2, Judge the Judges)

Caveat: Holly's replies are ~15 spoken words; RPGGen narrates 90–160 words, so habit and drift effects are
likely larger here.

**Judges (most important for the eval harness)**
- A judge given rules agreed with Ryan no better than chance on taste. What worked: calibration with Ryan's own
  scored examples and notes, no rules: rank agreement +0.30 -> +0.44 (+0.48 with more), plateau by ~40
  examples. Never include examples of the item being judged (+0.54 -> +0.42). (E)
- Qwen judged best (+0.53 on 77 replies); Gemma 4 31B +0.25 and half a point lenient; adding Gemma to an
  ensemble pulled agreement down. Averaging three Qwen samples gained ~0: errors are systematic. Thinking
  judges did no better. (E)
- Every judge rated a confident line that made no sense as good; most of Ryan's low scores were nonsense or
  made-up facts, exactly what judges miss. **The human ear stays the final judge.** (E)
- Pass/fail checklists with quoted evidence, field order reason -> quote -> verdict -> overall score: few false
  failures but low recall. Pairwise comparisons were human-only, blind and shuffled. (E)
- => RPGGen: objective metrics first (state, rules, fidelity against state, repetition); story-quality judge
  scores are reported but not used as gates until calibrated on ~40 of Ryan's scored pages; judge = Qwen, never
  Gemma. Collect Ryan's free-text notes with his scores.

**Eval method**
- Write the pass mark before the run. Per-scenario Wilson intervals; report pass^k; resample over scenarios,
  not runs; paired sign test scenario by scenario; extra runs only for split scenarios, kept out of headlines. (M/L)
- Scorecards record model, runtime and settings; comparisons warn when they differ. (M)
- Refactors must send byte-identical requests on a replay corpus (our cassettes); keep orderings deterministic
  (no hash-ordered lists in prompts). (M)
- A simulated user from a different model family found bugs scripts missed; Gemma playing the user quit early.
  => the Phase 6 player-bot should not be Gemma. (E)
- Gemma is not deterministic even at temperature 0: run each scenario 3 times; re-run a single failure before
  it counts. (M)

**Prompting**
- Examples get recited word for word; write them for other situations, and flag 6+ word copies from prompts. (M)
- Instructions placed in data (tool results; for us, facts and state) get read out. Facts state what happened;
  the prompt says how to write. (M)
- Persona traits leak into facts; scope traits explicitly and keep facts exact. (M)
- A targeted note naming the drift cut drift ~87% vs 35–38% for re-sending the whole persona. (L)
- Dated fact records beat rewritten prose notes (stale facts survived nightly rewrites). => our event-sourced
  state already is this. (M)
- LM Studio: "engine protocol predict request failed" mid-request 3/164 runs: retry once. Pin the runtime
  version. Time to first token grows with message count. (M)
- Didn't work: self-verification by the same model; an agent loop instead of a fixed pipeline for a 26B model;
  over-broad forcing. (M/O)

## Not relevant or not adopted

- Tool calling quirks (Gemma's chat template drops most schema keys in tool definitions; named `tool_choice` rejected): we use `response_format`, not tools.
- Holly's history folding (20k-token trigger, two-thirds drop): RPGGen keeps no chat history.
- Unsolicited memory injection made Holly parrot it back (7/9): relevant later if retrieval feeds the narrator; feed facts to the Resolver, not prose hints to the narrator.
- Samplers (DRY, min_p) were never needed in Holly.
