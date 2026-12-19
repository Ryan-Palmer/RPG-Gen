# Full code review, 13 Dec 2026

Scope: `src/` and `tests/` on `v2` at 271909d (about 79k lines of F#). Read only: nothing built, run or changed.
No model, GPU or service was used.

How it was done:
- **Bug pass** (`/code-review high`). Read line by line: `Pipeline.fs`, `Notebook.fs`, `Rulings.fs`, `Obstacles.fs`,
  `PartyMove.fs`, `Encounter.fs`, `AttackChoice.fs`, the changes to `Decide.fs` and `Combat.fs` since the 10 Dec
  Core review (775d4f4), and the server's turn path (`Program`, `Scribe`, `Pictures`, `Plots`, `Chronicles`,
  `Memories`, `Bound`, `Backend`). Plus greps across the tree for partial functions and ignored results.
- **Quality pass:** one Opus agent, grep and word scans over the whole tree.
- **Dead switches:** one Opus agent, checked against `docs/DECISIONS.md` and `git log`.
- I spot-checked every agent finding used below.

Not covered line by line: most of `src/RPGGen.Eval`, `Prompts.fs` text, `Store.fs` (reviewed on 10 Dec),
`Recall.fs` (#31, under A/B), the web TypeScript.

Severity: **high** = wrong play or wrong eval results; **medium** = a real fault with a narrow trigger, or a cost
on every change; **low** = tidiness.

## 1. Bugs

| # | Where | Sev | Finding | Fix |
|---|---|---|---|---|
| B1 | `src/RPGGen.Engine/Pipeline.fs:1859`, `:1950`; `src/RPGGen.Server/Plots.fs:29` | medium | The plot step's catches re-raise every `OperationCanceledException` as cancellation. On the server's 3-minute deadline (or the Eval HttpClient's 5-minute timeout), a slow plan call throws out of `plotStep`. The notebook as code moved it (found clues, clock ticks, the closed scene) is then not recorded for that page. The doc at `Pipeline.fs:1842` says it always is. | Give the plan call its own deadline inside `plotStep`. When that deadline cancels it, return `advanced` with a Problem. Guard the catches with `when ct.IsCancellationRequested` (as `Pipeline.fs:986`, `Llm.fs:325`). |
| B2 | `src/RPGGen.Eval/Program.fs:20`, `:878-900` | medium | Eval ignores flags it does not know. A typo in an arm flag (`--notebok`, `--recal`, `--fail-foward`) runs the head arm under the treatment's label. The scorecard records the arm, so it can be caught, but only if someone looks. `flag` also takes the next token blindly (`--label --recall` sets the label to `--recall`), and `Option.map int` throws a FormatException on a bad number. | Each command lists its known flags and stops with exit 2 on any other. Parse numbers with `Int32.TryParse` and a clear message. |
| B3 | `src/RPGGen.Core/Rulings.fs:507-526` | low | `dropXp` drops the Resolver's AwardXp whenever the ops hold a CompleteQuest of an active quest. If Decide then refuses that CompleteQuest, the page pays no XP at all. | Drop the award after the ops are applied (as `applyPaying` does for foes), only when the quest really ended. |
| B4 | `src/RPGGen.Server/Voice.fs:304` | low | `work ... \|> ignore` discards the voice worker's Task. Each job has its own try/with, so this is narrow: a fault outside a job would end the reading silently, with no log. | Keep the Task; log when it faults. |
| B5 | `src/RPGGen.Eval/RecallEval.fs:174` | low | `let! _ = Recall.remember ...` throws away a Result, so a failed embedding goes unseen in the recall eval (#31). | Fail the item, or log it. |
| B6 | `src/RPGGen.Engine/Store.fs:553` | low | A tear-out rollback that cannot restore a file is ignored (`\|> ignore`), with no log. | Log a restore that fails. |
| B7 | `tests/RPGGen.Engine.Tests/NarrationTests.fs:151-156`, `tests/RPGGen.Eval.Tests/JudgeRunTests.fs:75-103`, `StoryJudgeTests.fs:107`, `VisionTests.fs:86` | low | Test fakes count with `x.Value <- x.Value + 1` or `bodies <- body :: bodies`. Under parallel requests these race, and the tests can flake. | Use `Interlocked` and `ConcurrentQueue`, as the other fakes do. |
| B8 | `src/RPGGen.Core/Commands.fs:68`, `src/RPGGen.Core/Srd.fs:913`, `src/RPGGen.Eval/Images.fs:845-848` | low | Partial functions (`List.head`, `List.find` at module start, `.Value`). Safe today by the data, unguarded. | `tryHead`/`tryFind` with an explicit error. |

Checked and dropped: a colliding id in the target question (`Obstacles.here`; ids are unique across kinds,
`World.idTaken`); missing keys in the roll check's odds map (`Llm.parseOdds` fills every answer); the memo after a
tear-out (`memory.jsonl` is keyed by text hash, so a rewritten page gets its own vectors).

### Conventions (CLAUDE.md)

| # | Where | Sev | Rule broken | Fix |
|---|---|---|---|---|
| C1 | `Pipeline.fs:1184-1608` | medium | "Names are words": `world0`, `world2`, `world3`, `slice0..2`, `raw1`, `undropped1`, `drops1`, `events2`, `rejected1` (about 32 uses). | `before`, `resolved`, `closed`, `beforeSlice`, `closedSlice`, ... |
| C2 | `src/RPGGen.Core/Decide.fs:25`, `:34` | medium | "Names are words": `type Ctx`, `type V<'a>`, `ctx` parameters (and in 4 test files). | `Context`, `Checked<'a>`. |
| C3 | `Schema.fs:111-122`; `Decide.fs:1916`, `:1937`; `Mechanics.fs:170`; `Pipeline.fs:463`; `Srd.fs:594`; `FightOrders.fs:52`; `Checklist.fs:114`; `Runner.fs:169`; `VisionTests.fs:345-500`; `Images.fs:809-836`; `RulingsSet.fs:263`; `StoryJudge.fs:501` | low | "Names are words": `props`, `typ`, `obj`, primed names (`use'`, `open'`, `member'`, `done'`, `log'`), single letters in multi-line lambdas (`q`, `t`, `p`, `o`, `s`). | Words: `properties`, `featureUse`, `question`, ... |
| C4 | everywhere | low (Ryan rules) | `ct` (about 120), `ctx` in Giraffe handlers (22), `rng` (about 50): .NET and Giraffe idioms. `hp`, `dc`, `ac`, `xp`, `op` are domain words. | Ryan decides: allow as idioms, or rename. |
| C5 | — | — | Mutable state: no `let mutable` or `ResizeArray`/`HashSet` accumulator in `src` where a fold would do. Every `let mutable` and registry is a documented exception (Rng counter, `Speech.readWhole`, concurrent registries, .NET interop). Tests: see B7. | — |

## 2. Quality

### Modules too large or mixed

| Where | Sev | Concerns inside (lines) | Proposed split |
|---|---|---|---|
| `src/RPGGen.Core/Decide.fs` (2241) | high | lookups 1-165, harm and death saves 182-330, time and conditions 332-516, XP 518-572, rest 577-713, budget 715-760, newNpc 762-850, `decide`/`applyOps` 852-1492, spellcasting 1494-1864, class features 1866-2241 | Before Decide: `Harm.fs`, `Clock.fs` (time, expiries, conditions), `Rest.fs` (rest, XP). After Decide: `CastSpell.fs`, `UseFeature.fs`. Decide keeps lookups, `decide`, `applyOps`. |
| `src/RPGGen.Engine/Pipeline.fs` (1962) | high | engine 1-123, narrate/opening 124-230, side questions (cast 274-369, rulings 370-453, objects/target/attack 455-649, move 963-1033), interpret 650-843, settle 844-1077, resolve 1078-1388, turn 1389-1684, table calls 1685-1787, plot step 1788-1962 | `SideQuestions.fs` (cast beside Illustrate), `Interpret.fs`, `Resolve.fs`, `TableCalls.fs`, `PlotStep.fs`. Pipeline keeps Engine, opening, turn. |
| `src/RPGGen.Engine/Prompts.fs` (1981) | medium | slice and facts 9-321, instructions 322-571, odds questions 572-934 and 1761-1890, non-prompt logic (`wornPhrases`, `tidy*`, `chronicleDue`), eval-only prompts (image judge 1020-1080, story judge 1081-1167, player bot and quiz 1409-1503), notebook 1637-1981 | `Slice.fs`, `QuestionPrompts.fs`, `NotebookPrompts.fs`, `TablePrompts.fs`. Eval-only prompts move to Eval; `tidy*` to their callers. Text unchanged, so the cassettes stay valid. |
| `src/RPGGen.Core/Combat.fs` (1578) | medium | initiative 47-177, targets 178-253, defaults 254-363, foe AI and morale 364-591, round engine 593-1289, round pages 1290-1506, endings 1507-1578 | `Initiative.fs`; foe AI into `Tactics.fs`; `Round.fs` for 593-1289. |
| `src/RPGGen.Eval/Metrics.fs` (1213), `Runner.fs` (1053), `Program.fs` (938) | medium | Metrics: prose, fights, stalls (aliases of Pacing), notebook, recall. Runner: scenarios, git, play, `overall`, `rescore`, HTML, `run`. Program: seven command handlers and five inline ones. | `ProseMetrics`, `FightMetrics`, `PlotMetrics`; `Scenarios`, `Scorecard`; one module per command plus `Cli.fs`; Program is dispatch only. |
| Giant functions | medium | `Decide.decide` (590 lines, 32 op cases), `castPaid`, `Pipeline.turn`, `resolveWith`, `Combat.roundAnswered`, `Runner.overall`, `Metrics.ofStory`, `Runner.rescore` | One function per op case or stage. |

### Duplicated helpers

| Copies | Sev | Keep |
|---|---|---|
| "Share of an answer, None under 0.5 mass": `Completion.fs:21`, `Hostility.fs:33`, `Notebook.fs:215`, `Objects.fs:398`, `Slips.fs:34`, `Illustrate.fs:400`, `Mechanics.fs:641` (re-implements `Rulings.verdict`), `PartyMove.fs:95`, `Rulings.fs:252`; variants `Mechanics.fs:612`, `StoryJudge.fs:221` | medium | New `Core/Odds.fs` (share, shares, verdict, allAtLeast, one `leastMass`). |
| Whole-word lookaround regex: `Cues.fs:135`, `Jumps.fs:134`, `Spellcasting.fs:232`; variants `Ask.fs:30`, `Objects.fs:137`, `Illustrate.fs:351`, `RecallEval.fs:33` | medium | `Cues.hasWord`. |
| Eval JSONL read/append, about 12 copies (`Images.fs:121`, `:149`; `Program.fs:48`, `143`, `358`, `449`, `499`, `593`, `650`, `685`; `Faults.fs:305`, `Quiz.fs:384`, `StoryJudge.fs:702`, `Compare.fs:55`) | medium | `Eval/Jsonl.fs`. |
| Run-folder resolve (14 copies in Eval `Program.fs`, plus `Images.fs:631`, Latency) and the `yyyyMMdd-HHmmss` folder name (16 copies) | medium | `Runs.resolve`, `Runs.create`. |
| Worn phrases: `Prompts.fs:938` `words` = `Pacing.fs:42`; `Prompts.fs:943` stopwords lack "but", "had", "were"; `Prompts.fs:977-987` = `Pacing.phrases` | medium | Use Pacing. A prompt change: re-record the cassettes and cite an eval run. |
| `Metrics.fs:206-210`, `288-289`, `736-751`: aliases of Pacing and Names | low | Call Pacing and Names; delete the aliases. |
| `Prompts.fs:15` `gold` = `Bound.fs:86` `coin`; `Bestiary.fs:153` `names` = `Bound.fs:79`; `Bound.fs:76` vs `StoryView.fs:604` `signed` (U+2212 vs "-"); Eval/Server `findRoot`; HTML encode (`Illustrations.fs:41`, `ImageSheets.fs:48`, `PortraitLabels.fs:214`, `Runner.fs:898`, `Bound.fs:24`); median (`VoiceEval.fs:391`, `Vision.fs:392` vs `Stats.fs:41`); `error.Split('\n')[0]` five times in `Pipeline.fs:1698-1785` beside a local `firstLine` at `:1809`; zero-second `CallRecord` markers built three times (`Pipeline.fs:775`, `:788`, `:1389`); four on/off matches (Server `Program.fs:566-583`) | low | One each. |
| `Store.fs`: six side files (pictures, voice, asides, chronicle, notebook, memory), each with its own `whole*`/`append*`/`recorded*`/`with*` quartet | low | One generic side-file helper. |

### Dead code and unused exports

| Where | Sev | Status | Fix |
|---|---|---|---|
| `Ids.fs:152` `Id.ofFoe`, `:155` `Id.attackName`, `:161` `Id.entity`; `Objects.fs:334` `weaponNamed`; `Rulings.fs:106` `contestWon`, `:239` `drink`; `Server/Backend.fs:108` `live`; `Server/Voice.fs:132` `relayOf` | medium | no caller | Delete. |
| Tactician remnants: `Turn.fs:162-176` (`Orders.FoeKind`, `FoeOrder`, `FoeOrders`), `FoeId` (`Ids.fs:62`), `AttackName` (`Ids.fs:74`), `Schema.fs:156-165` | medium | tests only (`FightSchemaTests.fs`); foe AI is code since #100 | Delete with the tests. The `TacticianFailures` metric (`Metrics.fs:35`, `:701`, `Runner.fs:622`) goes in a commit of its own. |
| `Decide.fs:2145` `sneakAttack`, `:2205` `tacticalMind`, `:2228` `uncannyMetabolism` | medium | tests only; the header at `:2138` ("not wired yet") is stale: `inspire` is wired | Ryan decides: wire or delete. Fix the header. |
| Wrappers: `Decide.fs:304` `stabilise`, `Combat.fs:591` `morale`, `Combat.fs:1421` `playRound`, `Pipeline.fs:408` `rulingQuestion` | low | tests only | Tests call the `*With` form; delete the wrappers. |
| `Eval/Faults.fs:127` `plant` | low | only a phase 3 spike | Delete. |
| Misplaced doc comments: `Rulings.fs:72-77` (contestWon's doc sits on `effectCondition`), `:159-164` (drink's on `healingPotions`) | low | — | Move or delete with the wrappers. |
| About 250 public definitions used only in their own file (most in `Metrics.fs`, `StoryJudge.fs`, `Notebook.fs`) | low | — | Make them `private`. |
| Test seams (`Checks.attack`, `Combat.join`, `Rng.forPage`, `Pictures.oneAtATime`, `Scribe.isStarted`, ...) | — | tests only | Keep: test seams. |

Other: `Pipeline.fs:1314` decides "repair kept" with `obj.ReferenceEquals`. Correct today, but it breaks silently
if `better` ever builds a new record. Return the choice instead (low).

## 3. Dead switches and options

Ryan's rule: a feature we do not want is deleted, because git can bring it back.

| Switch | Defined / parsed | Retired by | Used today | Verdict | Goes with it |
|---|---|---|---|---|---|
| `--voice-order speak-first`, `RPGGEN_VOICE_ORDER`, `Voice.Order` | `Server/Voice.fs:22-24`, `:376-391`; `Pictures.fs:352-357`; parsed `Server/Program.fs:560-565` | 7ada7ec (draw-first, Ryan 10 Dec); PLAN:101 | Server tests only (7 in `VoiceTests.fs`; `Voice.silent` uses SpeakFirst). Never in play or the fake engine | **DELETE** | The `Order` type, `Settings.VoiceOrder`, the held-sentence branch; port the 7 tests to draw-first; CLAUDE.md:65; PLAN:101 ("a tunable"); stale text at `Voice.fs:20` and DECISIONS:193 |
| `Engine.PictureCast` as an option (None) | `Pipeline.fs:93-97`, `:122`, `:1612-1620` | DECISIONS:297 (`Some Tiebreak` since 12 Dec) | Nothing sets None: dead branch | **DELETE** the option | CLAUDE.md:73 "None turns it off". `Page.Cast` None stays (old pages, missing odds) |
| `CastRule.QuestionOnly`, `CastRule.Both`; `cast --ask` alone and `--both` | `Pipeline.fs:43-51`, `:342-343`; parsed `Eval/Program.fs:214-217` | DECISIONS:288 (question alone failed), :297 (tiebreak replaced the intersection) | Eval `cast` arms and `PictureCastTests.fs` | **DELETE** | Then `CastRule` has one case: drop it. `cast --ask` becomes the tiebreak; drop `--tiebreak`. Stale "(the play default)" at `Eval/Program.fs:206`; evals.md "Picture cast"; CLAUDE.md:73 |
| `rulings --cure` and the cure question | `Pipeline.fs:368-428` (`cure` bool); `Prompts.fs:688-700`; `Rulings.fs:278-282`, `:312-323`; `Turn.fs:115-116` (`CureAnswer`); parsed `Eval/Program.fs:405` | DECISIONS:293 (Ryan 12 Dec: cure failed the blind set) | Eval `--cure` and tests (`FeaturePlayTests.fs:274-294`, `RulingsTests.fs:271`, `RulingsSetTests.fs`) | **DELETE** | Collapse `rulingQuestionWith`/`askRulingWith` into the play forms; `useFeatureWith`'s answer parameter; CLAUDE.md "`--cure`"; design doc section 6 |
| `run --no-worn-note`, `Engine.WornNote` | `Pipeline.fs:80-81`, `:118`, `:1600`; `Eval/Runner.fs:920`; parsed `Eval/Program.fs:881` | DECISIONS:32 (kept on measurement, 8 Dec) | Nothing since 8 Dec | **DELETE** | `Arm.WornNote`, the scorecard field, evals.md:169 |
| `run --no-chronicle`, `Arm.Chronicle` | `Eval/Runner.fs:922`, `:1028`; parsed `Eval/Program.fs:883` | DECISIONS:182 (#29; the chronicle is always on in play) | Nothing since the #29 A/B | **DELETE** (low) | The scorecard field, evals.md:638. Keep `quiz --without-chronicle`: the memory pass mark is defined against it |
| AdvanceTime rest-drop path (`Mechanics.restTime`, `RestDropped`, timing `restdropped`) | `Mechanics.fs:703-716`; `Pipeline.fs:1084`, `1105`, `1122`, `1147`, `1249`, `1268`, `1361` | 6a79516 (#1): `AdvanceTime` is `[<ModelHidden>]`; the strict schema stops the Resolver writing it | Nothing in play; tests (`DecideTests.fs:145-149`, `ResolveTests.fs:172-247`) | **DELETE** the drop path. **KEEP** the `AdvanceTime` case (stored logs and tests use it) | `RestDropped` fields, span tag, timing doc, those tests |
| `PartyMove.leftEveryOrder` (first design's rule) | `PartyMove.fs:124-126` ("never used") | DECISIONS:282 (#182 redesign) | Eval `moves` report line and one test | **DELETE** (low) | `LeftEveryOrder` in MoveSet, the report line, the test |
| `Backend.live ()` | `Server/Backend.fs:108` | — | Nothing | **DELETE** | — |

Keep, and note only:
- **`--fail-forward` (#30)**, **`--recall` (#31)** with `recall --lexical`/`--floors` and `quiz --recall`:
  under active A/B.
- **Engine `Notebook` defaults to false** (`Pipeline.fs:119`) while play has it on (DECISIONS:238). So a plain
  eval run, and the cassettes, no longer test the play path. Settle it when #30 ends: default on, and `--no-notebook`
  for the head arm.
- **`StartFight` op** (`Ops.fs:97`, `[<ModelHidden>]`): waiting on a measured prompt change (DECISIONS:183), not
  retired. Ryan's call.
- **Server `--pacing`** now means the notebook alone (fail forward has its own switch). Rename to `--notebook` when
  #30 ends.

Checked and fine: `--comfy off` and `--voice off` (service off-switches, tested); `--pacing off`; `--fake*`,
`--stories`, `--urls` (e2e); `rulings --words`, `moves --probe`, `rulings --probe`, `cast` without `--ask` (the name
match is the tiebreak's input); image eval flags; `--difficulty`, `--notebook`; reverted wordings (#129, #114
wording2, the #30 scene rewording, #131(b), #137) left nothing in `src`; every threshold has one value.
The slip check (#4) runs in play, though DECISIONS:135 says "NOT kept": add one DECISIONS line.
