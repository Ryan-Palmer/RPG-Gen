# Progress

Read `CLAUDE.md`, then this file, then the current phase in `docs/PLAN.md`.

## Current phase: 1 — Core and a text-only playable game

Phase 0 is done (go given by Ryan, 7 Dec); its record is `docs/phase0-findings.md`.

### Checklist

- [x] Read "What's new in F# 9/10/11"; features noted in `CLAUDE.md`.
- [x] Scaffold: `RPGGen.slnx`, `global.json`, `Directory.Build.props` (net11.0, warnings as errors, nullness on), central package versions. Evidence: `dotnet build RPGGen.slnx`.
- [x] Core contract types (`src/RPGGen.Core`: Ids, Dice, Rules, World, Ops, Events, Turn), reviewed by the advisor; fixes applied (same-page placement, one path per mechanic, rule-free fold, party never splits, log versioning).
- [x] JSON round-trip of every Op, Event, Page, World, header (FsCheck). Evidence: `dotnet run --project tests/RPGGen.Engine.Tests` 12/12.
- [x] Schema probe: Gemma follows the generated Resolution schema, 10/10 valid. Evidence: DECISIONS 7 Dec, `RPGGen.Eval probe`.
- [x] `Srd.fs`: 12 classes, 38 weapons, 13 armours, XP table, XP budget, trap tiers, potions, 15 stat blocks; figures checked against the SRD text and pinned by tests.
- [x] `Evolve.fs` (rule-free fold), `Sheet.fs`, `Checks.fs` (d20 tests, contests, attacks, conditions), `Decide.fs` (ops -> events, all errors collected), `Mechanics.fs` (actions -> rolls; attack damage and rests), `Setup.fs` (level-1 PCs, opening page). Evidence: `dotnet run --project tests/RPGGen.Core.Tests` 41/41, incl. 400-case properties (invariants, fold = state, undo) and a check that ~25-90% of generated ops are accepted.
- [x] Engine: prompts and state slice; Interpreter, Resolver (one repair pass), Narrator (worn-phrase note); turn pipeline; cassettes; persistence (`story.json` + `pages.jsonl`). Evidence: Engine.Tests 15/15 incl. replay of the recorded `compass` story; live smoke `RPGGen.Eval play` ~4–6 s per text page.
- [x] Interpreter roll fix: a bare-string case in an object union was always chosen (0/5 rolls); all cases now objects (5/5). Same fix for places/destinations. See DECISIONS 7 Dec.
- [x] Server: Giraffe on 127.0.0.1:5080 (`.claude/launch.json` entry `storybook`): list, create (SSE opening), load, turn (SSE stages + narration), tear out. Bare page `web/index.html`. Evidence: a turn played in the browser pane (page 6 of a smoke story, dice line and streamed narration shown).
- [x] Eval harness v0 (state, rules, latency metrics), scenario set `dev/` frozen, noise floor (3 seeds), first baseline. Metric definitions reviewed by the advisor first. Evidence: `docs/evals.md`; baselines `20261207-224651-baseline`, `20261207-224938-baseline-a`, `-231458-baseline-b`, `20261208-094034-baseline` (DECISIONS 8 Dec).
- [x] Interpreter gate marks (`docs/evals.md`: errors 0, missed-roll ≤ 5%, false-roll ≤ 15%, refuse ≥ 80%, skill ≥ 85%). Evidence: `20261208-140925-rollcheck-a` / `-141547-rollcheck-b`: missed 0/102, false-roll 3/48 and 2/48, refuse 24/24 and 23/24, skill 74/84 and 73/84 (88%, 87%). Story `20261208-141908-rollcheck`: TurnFailures 0.
- [x] Resolver weak spots (quest start only; completion unshown, see above; AdvanceTime after a rest). Evidence: DECISIONS 8 Dec; `20261208-145746-res-quest-a`/`b`, `-151558-quest-rest`.
- [ ] Heldout scenarios at the phase gate.
- [ ] Play checkpoint 1 with Ryan (text only).

## Last done

Core rules engine and its tests (7 Dec). Character sheets gained `Expertise`, `HitDie` and `Attacks` (needed for SRD stat-block numbers; nothing logged yet, so no migration).

## Next step

**8 Dec:** all baselines are done and recorded in DECISIONS (8 Dec entries), with run ids. Pass marks failing: Interpreter false-roll 23% and refuse 71%; story TurnFailures 1 (a Resolver op-repetition loop, seen twice in ~860 pages). Prompt wording alone did not help: two variants were rejected, and the item-level noise is about 3 of 60 items. Accept rule and confirmation set: `docs/evals.md`. Per-item comparison: `python scripts/compare-labelled.py <base run> <new run>`.

**Done since:** the array cap, a 3,000-token cap on JSON replies and one resample for unparsable replies. TurnFailures is now 0 (`20261208-103212-resample`). Architecture explainer: `docs/architecture.html`, also published as a private artifact for Ryan.

**Object-words prototype** (`spikes/phase1/object_words.py`, run on the fixtures with `RPGGen.Eval dump .run/proto`, 3 repeats per item):
- A nullable `Uses` field failed. The model wrote "null" for missing items (7 of 9) or named a held item instead (a key became the thieves' tools).
- A string field, "copy the object words from the player's text", named 6 of 9 missing items in every repeat (potion, vial, wand, master key, horn, grappling hook). It missed the crossbow (empty) and the key (named the chest). The bell was named, but the quick matcher wrongly matched it.
- It also names everyday things every time: flask, bread, waterskin, coins. A strict check would refuse those.
- Ryan chose: everyday supplies assumed, money exact (rules-cuts, 8 Dec).
- Full spike over all 84 labelled items (`spikes/phase1/object_check.py`, 3 repeats; answers in `.run/proto/object_words_raw.json`):
  - The copy wording plus a whole-word check against party items, items here, people here and their belongings, and the place: 12 of 15 refuse items caught, but 5 innocent actions refused every time. The model copies the thing acted on ("prints in the wet sand", "a floating crate").
  - An "own gear" wording made it fill the field from the sheet (Fenn's "leather satchel of books" on 9 actions). Rejected.
  - Copy wording plus a code cue, refusing only when the player marks the object as the actor's ("her potion", "with the key", "the horn he carries"): 11 of 15 caught (baseline about 7 of 15; main set 7 of 8). False refusals: "his hand" (exclude body parts) and Old Tam's boat (1 of 3). Still missed: the crossbow (empty), "the iron chest with its key" (copied the chest), the grappling hook (no cue), and the absent bell thief (not an object problem).
- Next: build it into Core (field on PlannedAction, matcher with unit tests, prompt line), then run the variant against the two same-session baselines `20261208-111530-head-a` and `-111804-head-b` under the rewritten accept rule. Refresh the confirmation set's refuse items first. Then check every code refusal in a dev story run.

**State at ~17:00, 8 Dec (before a compaction): working on the his/her misread.**
- Committed: 6 fresh items naming someone else's things with his/her (`9fe0710`, confirmation set now 64 items; must not be refused).
- Baselines done: `20261208-164833-confirm-owner-head-a` (88%) and `20261208-165251-confirm-owner-head-b` (90%). Of the 6 new items, only the oilskin-coat item is refused (6/6, "Mira has no oilskin coat"). The ledger item gets a Medium Persuasion roll 6/6 (arguably right: private records; its label is doubtful, revisit in its own commit). The net-basket misses (2/6) are Easy rolls, not refusals.
- First measurement of the copier-only owner change (`20261208-165841-confirm-owner`, rerun on the right load as `confirm-owner-r2`): the oilskin item fixed (0/3 -> 3/3), false refusals 3 -> 0, but two refusals lost and reproduced: "Mira unlocks the iron chest with **its** key" (3/3 -> 0/3) and "Ysolde pours holy water from **her** vial" (3/3 -> 1/3). The carved-stone loss is the Interpreter giving Medium instead of Easy on a byte-identical request (run-to-run variation).
- LM Studio reloaded Gemma on its own mid-session (context 8192, parallel 4, TTL 60m): the first story run (`20261208-170645-owner`) is void (65 transport 400s). Reloaded with our settings; every run log now starts and ends with `lms ps`. Tell Ryan.
- Fix in progress (uncommitted): code guard `Objects.otherOwnerNamed` (tests in ObjectsTests): the copier's SomeoneElse counts only when a his/her/their sits just before the object words and another character here is named earlier in the sentence. Offline scan of both sets: every someone-else item has the name first; only the whip and seal-ring refusals still rest on the copier.
- interpreter-confirm.json is spent for this fix (the guard was fitted to its losses). Fresh unseen set `interpreter-owner.json` (23 lines, subagent-written, b770766), baseline from a worktree at HEAD (`I:\Repos\RPGGen-head`, remove after).
- Guard results (no reboot after all): `confirm-guard` still lost the chest key; `owner-guard` vs `owner-head` (unseen set): refuse 33/36 vs 31/36, no-roll 24/33 both, false refusals 0 both (head never refused these lines); `guard-main` refuse 23/24, missed rolls 0; stories `20261208-174550-guard` TurnFailures 0, invariants 0, RollRate 72%.
- Owner fix done and committed (481db88, DECISIONS 8 Dec "Owner question").
- F#-only and style pass (Ryan, 8 Dec; CLAUDE.md rules: F# not Python, no mutable state, folds/CEs/active patterns, [<TailCall>], names are words). Done: compare command (9691e2c), spikes owner/rest/roll in F# (results match the Python ones), Core and Engine idiom fixes (405e4eb, b570484, d800b9c, 0182ced, 75c4ac1, 2e5d1ee, ea37989; every prompt/schema change proven byte-identical by dump diff + cassette).
- Style pass merged: the three subagent branches (Engine names 5f47167, Core names 5f0bc2d, Eval/Server/tests ce06bcc) and Core's find*/update* lookups (26843ed). After the merges: build clean, Core 65/65, Engine 16/16, dump identical to the pre-rename dump (`.run/dump-new` vs `.run/dump-merged`).
- Quest note committed (f0d966b, DECISIONS "Quest note"): main quest-ended 0/6 -> 6/6, confirmation 3 of 4 gained, no guard lost.
- After the compaction (~21:15-22:00, 8 Dec):
  - `confirm-merged` lost 3 items against `confirm-immutable`. A same-session A/B (`20261208-213632-ab-old` at 69ab0d4 in a worktree, `-214104-ab-new` at HEAD) shows no losses for the new build (4 gained, 0 lost); the old build misses the same basket and shove lines. The older NoRolls were the Interpreter's own, so the change is session variation, not the refactors. Dump identical to 69ab0d4's; cassette 16/16.
  - Story run `20261208-210821-questnote`: TurnFailures 2 (gate is 0), both Resolver op loops (both attempts looped); 4 more loops rescued by the resample (earlier runs: 1-3). No page had a quest op, so the quest note never entered a prompt: this run is no evidence for or against the note.
  - Done and committed: Store module over a `StoriesRoot` (f711bbd); Server scribe, one MailboxProcessor per story (89136e0; `getStory` still reads outside the scribe, so a read during a tear-out can see either state, which is harmless); word cues in `Core/Cues.fs` (c6b1f7c, same matches on all 518 eval strings).
  - **Found the op-loop cause:** Microsoft.Extensions.AI rewrites `ChatOptions.ResponseFormat` schemas for OpenAI strict mode and turns every `maxItems` into a `"description": "maxItems: 16"` string, so the array cap never reached LM Studio (`spikes/phase1/schema_passthrough.fsx`: Resolution and Interpretation schemas differ only there; via `RawRepresentationFactory` they arrive unchanged). DECISIONS lines on the cap ("LM Studio enforces it", "the cap alone did not end the loop") were wrong about why: it never arrived.
  - Fix (now committed, below): `Llm.runJson` sets the response format on the raw OpenAI options (temperature, reasoning, token cap still from ChatOptions; checked offline), and a reply with any list at the cap counts as a loop and is resampled (offline: 15 items pass, 16 resampled then Error). Same-session heads running on the current binary: `resolver-labelled --label rhead` and `--set confirm --label rhead-confirm` (log `.run/rhead.log`); `ab-new` is the Interpreter head, `questnote` the story head. Then: rebuild, live probe (cap 3, ask for a dozen), re-record the cassette, Resolver main + confirm, Interpreter confirm, story run; count pages with 16 ops; DECISIONS with run ids; fix the explainer's "Lists stop at 16" bullet.
  - Array-cap fix committed (632df9d, DECISIONS "Array cap never reached LM Studio"): story TurnFailures 2 -> 0 (`20261208-220503-cap`), Resolver main 93% -> 96%, confirm 0 lost, Interpreter confirm 0 real losses. One invariant violation in that run (a 42-character id), fixed in `Slug.unique` (61a2eec).
  - Architecture explainer updated and republished (side questions, quest note, scribe, the cap).
  - In-play quest check (`play --script evals/play/quest-nets.txt`, story `stories/20261208-223319-smoke`, log `.run/questplay.log`): StartQuest on page 3, CompleteQuest on page 6, 0 failures. But page 6 "We drive the creature away from the nets for good" made Bram attack **Old Tam** (no creature in state; the id enum forced the only other person) and killed him; the bystander rule did not fire because the Resolver had created Tam as **Hostile** on page 2 (he was chatting, then gave the quest). Offline: 80 attacks in saved pages, 27 do not name their target (25+ are real monsters with "the creature" intents, so a naming rule would break combat); 68 of 622 hostile NPC creations are everyday people (58 customs guards, arguable; Tam, chapel keeper, hermit, clerks).
  - Quest check verdict: page 3's goal was "Find out what has been stealing Old Tam's fish"; page 6 completed it with the thief unseen: a premature completion. Naming fix committed (a7a279e: whole words, not "the"). Attitude: labels (a6da1fe), 10 items (3dc6e61), heads `20261208-224010-attitude-head-a`/`-224548-attitude-head-b`: no-hostile-created 19/21 and 21/21, hostile-created 9/9 both: the set barely shows the fault. Stories show it plainly (`.run/peaceful_hostile.py`): every run creates the Chapel Keeper Hostile 1-4 times and 5-10 everyday people Hostile on peaceful pages. **Testing (uncommitted):** `Attitude` cases reordered Indifferent | Friendly | Hostile (schema enum order). Runs `attitude-order-a/b` (Resolver) and `run dev --seeds 3 --label attitude-order` (log `.run/attorder.log`). Gate: hostile-created stays 9/9; people-hostile on peaceful pages and Chapel Keeper counts fall clearly below every run above. Subagents (worktrees, offline only): blind attitude confirm items, Server tests, dev/test scripts, re-creation metric; merge each after review.
  - Merged from subagents: 8 blind attitude confirmation items (bbf7a4c), Server tests 18/18 (7261ae1), `scripts/dev.ps1` + `test.ps1` + Fantomas 8.1.3 local tool (fafaec6; Fantomas check is warning-only: 42 of 49 files would change, Ryan to decide on a one-off format commit; `dev.ps1 down` also unloads Gemma if dev.ps1 loaded it, flagged to Ryan).
  - OpenTelemetry committed (25a5c13, Ryan approved 8 Dec): spans per stage, GenAI spans/metrics for model calls; checked by replaying the cassette with a listener. **Aspire Dashboard not started yet:** Docker Desktop's disk image is on C: (9 GB free); Ryan to move it to I: (Settings → Resources → Advanced → Disk image location) before the image is pulled. Then: `docker run -d --name rpggen-dashboard -p 127.0.0.1:18888:18888 -p 127.0.0.1:4317:18889 -e DOTNET_DASHBOARD_UNSECURED_ALLOW_ANONYMOUS=true mcr.microsoft.com/dotnet/aspire-dashboard`, a dashboard service in dev.ps1, and a live trace check.
  - Attitude enum reorder rejected (DECISIONS 8 Dec: no gain on attitude items, lost the goblin-kill XP 6/6 → 0/6); `Rules.fs` restored to HEAD. The hostile-bystander fault in stories stays open for after the gate.
  - **Heldout gate, written 9 Dec before the run (HEAD 6eafad9, Eval built on it).** Run once: `run heldout --seeds 3 --label gate-heldout`, then on the same build `run dev --seeds 3 --label gate-dev` for comparison. Pass (docs/evals.md marks, on the heldout run): InvariantViolations empty; TurnFailures 0; GameWords <= 5%; LengthOk >= 80%; OpRejectionFirst <= 25%. Compare heldout with gate-dev: report any rate outside gate-dev's 95% interval. Read every refusal, demotion, quest op and rest page in the heldout stories and list each fault. A TurnFailure from a double op loop fails the mark; report it plainly, no rerun. Heldout scenarios are not used to tune anything afterwards. Hostile-on-calm-pages counter (subagent, own commit) rescored onto both runs afterwards; information only, not a gate mark.
  - (~23:50, 8 Dec) Everything committed; the attitude test is done (above). **Next:** port the peaceful-page hostile counter to F# (`.run/peaceful_hostile.py` is the old Python), then the heldout gate (write the gate here first; run once; read every refusal, demotion, quest op and rest page).
  - LM Studio's 17:17 "auto-reload" was a crash: `%LOCALAPPDATA%\CrashDumps\llama-server.exe.44168.dmp` at 17:17 on 8 Dec; LM Studio restarted the model with defaults. Holly's voice process wrote three Python crash dumps on 6-7 Dec. LM Studio's server logs were 25.8 GB on C: (Ryan cleared the old ones); heavy eval days add ~5-6 GB.
  - Aspire Dashboard running (container `rpggen-dashboard`, UI 127.0.0.1:18888; Docker disk on I:). A replayed turn's trace shows every stage. All four subagent branches merged (confirm items, Server tests, scripts, Recreations metric + `rescore`: 82 slip pages in 4,826, 1.7%, noise 2-10 per run, mostly monsters on open invitations; Ryan to say whether reinforcements of a present monster type count).
  - Open for Ryan: `dev.ps1 down` also unloads Gemma when dev.ps1 loaded it; Fantomas one-off format (42 of 49 files); Recreations question above.
  - **Next:** the in-play quest check (`play --script evals/play/quest-nets.txt`, read every quest page for a wrong or missing completion), then the heldout gate (write the gate here first; run once; read every refusal, demotion, quest op and rest page).

- Gate for the guard: owner set no refuse lost vs head and no-roll gained; confirmation refuse back to baseline (chest key, vial refused); main refuse at head level (24/24 written gate; `Bram flies up to the cave` is flaky, 2/3 at head); missed rolls 0; stories TurnFailures 0. Then DECISIONS, commit, push, remove the worktree.
- Quest-ending evals committed (b4a2e30, 2eea6e3): fixture `tam-nets`, label `quest-ended`, 4 main + 8 confirm items. Next after the owner fix: Resolver baselines on both sets, then the quest note fix.
- After that: quest completion (fixture-based plan, item 2 below), the duplicate-character continuity issue, then the heldout gate.

**State at ~16:30, 8 Dec: the heldout gate is still blocked by quest completion only.** Night rests are fixed (DECISIONS, 8 Dec, "Rest check"): all 12 scripted rest pages right, fresh rest items 18/18, guards 12/12. Remaining blockers:
- **Quest completion (item 2 below).** Two playthroughs cannot show it: `evals/play/quest-nets.txt` started a quest but never earned a completion; `evals/play/quest-basket.txt` (a one-page errand) started no quest at all (the Resolver treated carrying the basket as an errand already under way). Next: the fixture-based plan in item 2 (a fourth fixture with an active quest; items: finished, progress only, unrelated, task asked again).
- **The object check misreads "his" as the actor's when an NPC owns the thing.** "Old Tam asks us to carry his net basket up to his hut, and we agree" refused Mira ("Mira has no net basket"). Known since the haggle-for-his-boat item; now seen in play, where every NPC job phrased with "his/her" will hit it. Idea to measure: the object copier also says whose the object is (the actor's, someone else's, unclear); code refuses only for the actor's own. Interpreter refuse items and the haggle item measure it.
Then the continuity issue (duplicate characters), then the gate.

**State at ~15:45, 8 Dec: the heldout gate is BLOCKED; do not run it on this candidate.** Two problems found before the gate (advisor review):
1. **Night rests often get no long rest.** "We find somewhere safe to rest until dawn" and "We make camp for the night" became only a Survival search, or a ShortRest, in 0–3 of 3 pages per run (`-133622-rules`, `-141908-rollcheck`, `-151558-quest-rest`); mixed kinds on one page (the first wins). Plan: fresh Interpreter items first (find-then-rest, camp phrasings; guards: waiting for nightfall, asking where to sleep), in their own commit; check the `rest` label scores the kind; spike offline (code cue rule vs a side question read from odds) over every saved page with a rest word (negatives: "nearest", "shipped that night", "anyone camping here"); gate: the four scripted lines get the right kind, zero rests added elsewhere; live: all 12 scripted rest pages get exactly one rest of the right kind. Resting despite a failed campsite search goes on Ryan's list.
2. **Quest completion unshown.** `play --script evals/play/quest-nets.txt` started "The Missing Catch" (page 3) but never completed or updated it; that run never earned a completion (searches failed, "safe for now"). Next: replay a task that plainly ends on one page with no roll. If CompleteQuest does not fire: a fourth fixture with a StartQuest setup op (do not touch the three frozen ones), an ended-quest label (scorer, own commit), four items (finished, progress only, unrelated, task asked again), baseline, then a code-built note after the user content only when a quest is active.
Checked: the quest play created "Shadowy Figure" (a bandit captain, whose SRD stat block carries a pistol) on page 3 and again on page 4, and page 7 handed one of its pistols to Mira as Old Tam's reward (accepted). Same-name character re-creations per 24-story run: 3 (`-133622-rules`), 10 (`-141908-rollcheck`), 15 (`-151558-quest-rest`); some are legitimate (three "Thug"s in a crowd), others are continuity slips ("Hooded Figure" re-created four pages later, "Wet Shadow" three times). A Resolver continuity issue to measure (a story metric for same-name re-creation, own commit) after the two blockers; also whether TransferItem should require the holder to be present.

**State at ~15:30, 8 Dec:** Resolver weak spots handled (DECISIONS, 8 Dec): StartQuest prompt line (quest 0/6 → 6/6, fresh 0/6 → 3/3 each); rest time by a code guard (0 doubled nights). Watch at play checkpoint 1: two doubtful short-lived quests in 288 pages; OpRejectionFinal 15–30 of ~650.

Next: the heldout scenarios (phase gate: run once, read every demotion and refusal, compare with dev), then play checkpoint 1 with Ryan (text only). Items for Ryan: RollRate 85% → 72% (code overrules "when in doubt, roll" on ordinary acts); DC 5 needs no roll; quests now start; multi-actor "We ..." roll checks judge the paraphrase.

**State at ~14:30, 8 Dec:** the roll check is in (DECISIONS, 8 Dec): the Interpreter false-roll mark passes (main 3/48 and 2/48, missed rolls 0). Object check, DC 5 rule, unasked-action rule and roll check are all live. Watch OpRejectionFinal (15–29 of ~630 across recent story runs).

Next: Resolver weak spots (quest 0/3: agreeing to a task makes no StartQuest; AdvanceTime after a rest 0/3), measured on `resolver-labelled` against same-session heads; then heldout scenarios (phase gate), then play checkpoint 1 with Ryan (text only; rules cut to review: DC 5 needs no roll).

**State at ~13:45, 8 Dec:** object check done (separate copier call). Two code rules against false rolls are in and measured live (DECISIONS, 8 Dec): DC 5 checks need no roll; unasked party actions are dropped. The false-roll mark still fails (~25%; spellbook and prayer 6 of 48). The confirmation set has 12 fresh knowledge/social items (6 no-roll, 6 roll); baseline `20261208-133328-confirm-rules`.

Next: a roll check as its own call, built on what the spikes showed:
1. Kev's framing (bare action, the SRD rule, no state, no proposed check): Gemma 9/10 with it (`spikes/phase1/kev_framing.py`).
2. Read the odds, not votes: plain-text first word, no schema, `logprobs` with `top_logprobs` 10, case/space variants summed (Holly's `first_word_odds`, `I:\Repos\Holly\app\lmstudio.py`). Demote a check only when p(no roll) ≥ a threshold in both option orders; tune the threshold so missed rolls stay 0.
3. Run it only on Easy checks of knowledge/social/search skills. Spike offline over saved outputs first; gate: fresh no-roll items demoted, zero demotions on any roll item (main and confirmation). Then build, then 2 main + confirmation + story runs.
After that: Resolver weak spots (quest, AdvanceTime after a rest), heldout scenarios, play checkpoint 1 (rules cut to review: DC 5 needs no roll).

**Earlier state, ~12:00 (before a context compaction):** object check built (`199ad0c`), improvised weapons (`6a3de4a`), accept rule amended (`6de4c9e`). Running in the background, one after another: `labelled --label object-check-2`, `labelled --set confirm --label confirm-object-check-2`, then `run dev --seeds 3 --label object-check` (logs in `.run/oc2.log`, `.run/coc2.log`, `.run/oc-stories.log`). When they finish:
1. Compare `object-check-2` and the first run (`20261208-114702-object-check`) against `-111530-head-a` and `-111804-head-b` with `scripts/compare-labelled.py`. Is the false-roll rise (13/48 vs 10 and 9) real? If it is, try ObjectWords after Kind and check that extraction still works.
2. Confirmation: `confirm-object-check-2` vs `20261208-114131-confirm-head`. The shield slam should now be allowed.
3. Story run: sort every code refusal ("has no ...") into correct / a thing the beat mentioned but nobody created / someone else's possession. Only "We search their boat." tests the last kind, so call it barely tested. Check whether "his waist" needs adding to the body list. Compare RollRate and OpRejection with `20261208-103212-resample`, counting the check's refusals separately.
4. Record the result in DECISIONS (keep or revert the object check), then report to Ryan. After that: false rolls (the open gate mark), Resolver weak spots, heldout scenarios, play checkpoint 1.

Next, in separate commits, each measured:
1. Cap model-output arrays with `maxItems` 16 in `Schema.fs`. Check with the probe that LM Studio enforces it. Re-record the cassette, add a DECISIONS entry, then run the Resolver set and one story run.
2. Structural Interpreter levers (Core contract change, so DECISIONS entry plus an advisor review first):
   - `Uses`: the item the action relies on, as the player named it, or null. Code matches it against the actor's, the party's and the location's items, and refuses if nothing matches.
   - A short "what goes wrong if it fails" field before `Kind`, so field order makes the model reason about risk before it picks NoRoll or a check.
   Judge on the 60-item set, then confirm with `--set confirm`.
3. Resolver weak spots (quest 0/3, AdvanceTime after a rest 0/3), then the heldout scenarios, then play checkpoint 1.

**Baseline status when the PC was turned off (7 Dec ~23:42):** finished: `20261207-224651-baseline` (Interpreter labelled set, 3 repeats), `20261207-224938-baseline-a` and `20261207-231458-baseline-b` (stories, 3 seeds each). Interrupted at its start: `20261207-234105-baseline-nonote` (delete it). Not started: the Resolver labelled set. Next session: rerun `run dev --seeds 3 --label baseline-nonote --no-worn-note`, then `resolver-labelled --repeats 3 --label baseline` (Gemma must be loaded at 12,288 context: `lms load google/gemma-4-26b-a4b-qat -c 12288 --gpu max --parallel 1 -y`), then analyse.

Original plan (7 Dec ~22:50): `labelled --repeats 3 --label baseline`, then `run dev --seeds 3 --label baseline-a`, `--label baseline-b`, and `--label baseline-nonote --no-worn-note`. Outputs in `evals/runs/` (ignored by git); record the run ids and headline numbers in DECISIONS and here. If interrupted, rerun whichever is missing.

Then: compare A vs B for the noise spread; compare note vs no-note on EchoMean; check pass marks in `docs/evals.md`; decide the first prompt fixes (false rolls 25%, refusals 62% in the sanity run) and test them on the labelled set with a run id. Then the Resolver labelled set, heldout scenarios, and play checkpoint 1 with Ryan.

Eval harness v0 is built: `docs/evals.md` (advisor-reviewed design, pass marks written before baseline).

Known prompt issues seen in smoke runs (for the evals to measure, not to fix blind): things introduced in a beat but not created (a chest kept as a tag); conditions left on too long (Prone across pages); skill choice sometimes off (Sleight of Hand to lever a box open); occasional MoveCharacter of a party member (rejected, repaired).

SRD text is at `.run/srd/srd.txt` (re-extract with `.run/tools/Scripts/python.exe` + pypdf if missing). Server: `dotnet run --project src/RPGGen.Server` or the `storybook` launch entry.

## Open questions for Ryan

- Holly: after the `HF_HOME` move, start Holly once to confirm it still finds its models.
- Gemma was originally loaded at 30,208 context (Holly's setting); v2 reloaded it at 12,288.

## Queued in this phase (Ryan, 8 Dec)

- Done (f711bbd): `Store` as a module of functions over the stories root (it is a stateless class today); maybe `StoriesRoot` as a single-case union.
- Done (89136e0, as a claim/release scribe rather than running the turn inside the agent, since the turn streams to the response): Server: one `MailboxProcessor` per story in place of the `ConcurrentDictionary<string, SemaphoreSlim>` turn locks: messages `TakeTurn` / `TearOut` / `Load`, state `Idle | Busy` passed through the loop, a `TakeTurn` while busy replies "busy" (keeps the 409). Agents are not resilient (Ryan): every message handled inside `try ... with` that replies `Error` and keeps looping; every path answers the reply channel; callers use `PostAndAsyncReply` with a timeout; subscribe to the agent's `Error` event and log it. The story agent never queues (busy replies at once). The later job queues (ComfyUI, Phase 3; voice, Phase 4) are better as bounded `System.Threading.Channels` with a chosen `FullMode` (back-pressure; Ryan): voice `Wait` (every sentence, in order); images `Wait` or a small `DropOldest`, decided then.
- Done (c6b1f7c): Regex patterns as named module values or active patterns (`mayCue`, `mayRest`, `dropUnasked`'s group words).

## Later (ideas outside the current phase)
- Prompt nit (seen in the Aspire GenAI view, 8 Dec): the party sheet runs fields together, "8 gp Looks:" and "grumbling about it Carrying:". Add separators ("; Looks:", ". Carrying:"). A prompt change: A/B with eval runs, after the gate.

- Kev (open, Apache-2.0, Qwen3.5-4B LoRA, its own Python server, https://github.com/jaredpalmer/kev) as a yes/no classifier, if the Interpreter's object extraction proves the weak link. Try giving the Interpreter the last page or two first (Holly's approach). Needs Ryan's OK to download. Jev is hosted only, so out.

- FLUX.3 base model for portraits (once per character), if identity quality needs more.
- Gemma experts on CPU (`--n-cpu-moe`) if VRAM gets tight; needs an LM Studio per-model setting that Holly would share.
- Phase 3: top-50% portrait crops + staging line + visual text (default), measure peak VRAM with 4 refs, sharper image judge.
- Phase 4: wire `/park`/`/unpark` into the turn; consider torch.compile for voice.
