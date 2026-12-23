# The DM notebook (#30)

10 Dec. `World.Notebook` exists, but nothing moves it. This design makes it move: a step after each page
advances clocks, lets agendas act off-page and marks what the party has earned. The next page's Resolver then
reads a short note made from the notebook. The plan sets pressure and direction, never the outcome.

It follows the code-first rule (PLAN, #130; `docs/design/code-vs-model.md`).

## 1. Who does what

| Part | Owner |
|---|---|
| When a clock ticks, which step happens, when a clock stops | Code |
| Which clues the party can find on this page (the clue's site is present) | Code |
| When a secret is earned (enough clues found) and may be told | Code |
| When a scene has run long; when a stall needs a complication | Code |
| What the plotter must write next (a scene, a secret, a clock) | Code |
| Secrets, clues, agendas, clock steps, scene questions (the words) | Model: the **plotter**, one call, only when something is missing |
| "Is the scene question answered?", "Did the page give this clue?", "Did the party hinder this plan?" | Model: narrow yes/no side questions (odds, two option orders), as the quest check does |
| How pressure shows on the page | Model: the Resolver's beat and ops, checked by `Decide` as always |

The Resolver's schema does not change. The Interpreter, Narrator and every players'-view prompt (asker,
suggester, chronicler, titler, player-bot, quiz) never see the notebook.

## 2. Types (Core `World.fs`)

`DmNotebook` keeps its three names and gains two fields (`Scene`, `Pending`). No stored log, fixture, cassette or snapshot holds a
`NotebookUpdated` event (checked 10 Dec), so the shape can change without a migration. No new event case:
`NotebookUpdated` carries the whole notebook, and `Metrics.substantive` already classes it as bookkeeping.

```fsharp
type ClueSite =
    | AtPlace of place: LocationId
    | WithPerson of person: CharacterId
    | OnThing of thing: ItemId
    | Anywhere of how: string          // a rumour, a letter, a dream

type Clue = { Text: string; Site: ClueSite; FoundOn: int option }      // the page it was found on
type Secret = { Truth: string; Clues: Clue list; EarnedOn: int option }

type ProgressClock =
    { Name: string
      Owner: CharacterId option        // whose plan it is
      Steps: string list               // one per segment: what happens off-page when it fills
      Filled: int
      Every: int                       // turn pages per segment
      Waited: int                      // turn pages since the last tick
      Stopped: bool }

type Scene = { Question: string; Endings: string list; Began: int }

type DmNote =                          // for the next page's Resolver only
    | Meanwhile of step: string        // a clock ticked off-page
    | Complication of step: string option  // a stall: bring this in front of the party (None: no clock runs)
    | SceneOver of question: string

type DmNotebook =
    { Secrets: Secret list
      Agendas: Map<CharacterId, string>   // what an NPC wants (unchanged)
      Clocks: ProgressClock list
      Scene: Scene option
      Pending: DmNote list }
```

The plotter's drafts are their own types (`Plot.Plan`, `Plot.NextScene` in `Core/Notebook.fs`), so the model never
writes a tick count or a found mark. A drafted clock names its owner with `OwnerId`: "nobody" or a living
non-player. The enum is never empty, so a plan has a valid schema in a world with no non-players yet.

## 3. When each part runs

**After each page (the plot step).** It runs where the chronicle runs: after the page is stored and its picture
drawn, under the story's pen, so the next turn waits for it. A failure never costs the page: the notebook stays
as it was. A step that failed, or that the server stopped before, is done before the next turn (#324): a step that has
run always leaves a line in `notebook.jsonl`, even when it changed nothing, so none runs twice. On a round page only the plotter runs (if something is
missing); a fight is not judged. On a page with a new chronicle entry the step reads the pages with that entry, on
the server as in the eval runner (#164).

1. **Side questions** about the page just written (the player's words and the beat):
   - scene answered? (one question);
   - clue found? (one per clue that was on offer on this page);
   - plan hindered? (one per running clock).
   A change needs YES in both option orders at the threshold. Any failure changes nothing.
2. **Code** (`Core/Notebook.fs`, pure, no dice):
   - a found clue is marked; a secret with 2 found clues is earned (only the clue that was on offer is asked
     about, so one clue of a secret at most on a page);
   - a stranded secret (not earned, and none of its unfound clues on offer for 6 turn pages in a row,
     `Notebook.strandedAfter`) has those clues moved to `Anywhere`, so one secret out of reach cannot hold back
     every later secret (#163);
   - each running clock waits one more page; at `Every` it ticks and its step becomes a `Meanwhile` note. A
     long rest on the page ticks every running clock (until #338: resting now moves none). A hindered clock starts its wait again. A clock whose
     owner is dead stops. A full clock is done;
   - a stall (2 stuck turn pages in a row, the #122 test; `Notebook.nudgeAfter`, one short of the metric's 3) ticks the fullest running clock and its step becomes a
     `Complication` note. With no clock, the note asks for a complication from the scene. Once for each stall:
     only the page that makes the run 2 pages long nudges; the stuck pages after it bring no other (#164);
   - an agenda is kept only while its owner has a running clock (#164);
   - an answered scene is closed with a `SceneOver` note.
3. **Plotter**, only when something is missing: no scene, no unearned secret, or no running clock. Code keeps
   what it asked for and drops the rest. A drafted scene is dropped when it asks the closed question again (#201, section 8 rule 7); the next
   step drafts another. Code checks the drafts: 2 or 3 clues per secret, 2 to 6 steps per
   clock, no clue sited on a party member, one line each, length limits. The plotter is shown what is in play
   whole (unearned secrets with clues, running clocks with steps) and the newest 3 finished secrets and clocks
   as one line each (`Notebook.pastShown`, #164), so its request does not grow with the story.

The opening page has an empty notebook, so the plotter writes the first plan after it.

**On each turn page (no fight).** Code builds the Resolver's note from the notebook (`Prompts.notebookNote`),
appended after its request like the quest note:

- the scene question and its endings; after 6 turn pages, a line to bring it to an ending;
- the clues on offer here (site present: the party's place, a person present, a thing here or carried, in a
  container or not, or anywhere), with the rule that a clue is given only when the action earns it. One clue of a
  secret at a time (its first unfound clue within reach), and none on the page after one of its clues was found
  (`Notebook.clueRest`, 12 Dec), so a secret takes at least three pages to earn;
- a secret's truth, only for 3 pages after it is earned. **An unearned truth is never in any prompt but the
  plotter's.** This is how code owns reveal legality: the Resolver cannot tell what it was not shown;
- what each person present wants (their agenda);
- the `Meanwhile`, `Complication` and `SceneOver` notes.

**Fail forward: deleted (Ryan, 16 Dec).** A separate note on a page with a failed roll, with a cost that code
named, was built and measured over five rounds and then removed from the code (section 7, "Fail forward:
deleted"). Nothing of it runs. The notebook alone is the pacing.

## 4. What is stored

- The plot step's result is one line in `notebook.jsonl` beside the page log: `{ Number; Notebook }`. `Store.load`
  merges it onto its page (`Page.Notebook`), and `Evolve.pageEvents` folds it as a `NotebookUpdated` after the
  page's own events and asides. A torn-out page takes its line with it; a fork keeps the lines up to its page.
- Nothing off-page changes the world directly. A clock's step reaches the world only when the Resolver writes
  ops for it on a later page, and `Decide` checks them. So `page.Events` holds only what happened on the page,
  and the stall metric's "no news" test is not moved by construction.
- `StoryView` and `Bound` never read `Page.Notebook` (leak tests).

## 5. Switches

`Engine.Notebook`, on by default in the Engine since 16 Dec (it was off, and the Server and `--notebook` turned it on;
play had it on, plain eval runs did not). With it off, or with an empty notebook, every request is byte-identical to
before: the compass and skirmish cassettes replay.

- Eval: `run <set> ...` plays with it on; `--no-notebook` is the head arm.
- Server: the notebook is always on (the `--pacing` switch and `RPGGEN_PACING` were deleted on 16 Dec). The fake engine has a
  canned plot step. A story saved without a notebook gets its plan after its next turn page.
- Fail forward had a switch of its own from 13 Dec (`Engine.FailForward`, `--fail-forward`,
  `RPGGEN_FAIL_FORWARD`, off by default). It was removed with fail forward on 16 Dec.

## 6. The chronicle and the stall metric

- **Chronicle (#29).** It tells what the players read, so it never reads the notebook. The plotter reads the
  state slice, which ends with the chronicle's story so far, so a plan written at page 30 still knows page 3.
  The two steps run one after the other behind the picture: chronicle first, then the plot step.
- **Stall metric (#122).** The stuck test (`substantive`, `repetition`, the run count) moves from Eval to Core
  (`Pacing.fs`) as a pure move in its own commit, so the nudge and the metric use one definition.
  `Metrics.stalls` keeps its values (`StallTests` unchanged).
- **The nudge is keyed on the test that the metric counts**, so a fall in `Stalls` is partly by construction.
  The eval plan pairs it with measures the nudge cannot move directly.

## 7. Eval plan

**Metrics** (each in its own commit, before the change it scores):

- `FailedStuck`: of turn pages with a failed check or lost contest, the share that stay in place with no
  substantive event. Written to score fail forward; it stays as a description of play. Works on saved runs
  (`rescore`).
- Notebook counts per story (all 0 with the switch off): scenes answered, pages per scene, clock steps, clocks
  filled, clues found, secrets earned, complications, plot steps failed.
- `SecretLeaks`: pages whose narration shares a 5-word window with a truth not yet earned. The truth is in no
  Resolver or Narrator prompt, so this is close to 0 by construction: it fires only if a clue restates its truth.
- `NoteEchoes`: pages whose narration shares a 5-word window with a line of the Resolver's note that is not
  meant to be read out (the scene question and its endings, an agenda, a `Meanwhile` step). This is what can leak.
- Existing: `StuckPages`, `Stalls`, `LongestStuckRun` (#122); the continuity quiz (#29); the story judge's
  Agency and Coherence (#33, information only until calibrated); `OpRejectionFirst`, `RepairRate`,
  `TurnFailures`, `InvariantViolations`, `GameWords`, `LengthOk`; page latency.

**Side-question thresholds first.** The three questions are new and unmeasured. Before the A/B, the spike
`spikes/phase6/notebook_odds.fsx` (F#, the real `Prompts` functions) asks them over 50 hand-labelled pages from two
saved runs and prints, per threshold, how many YES and NO cases are accepted. Until it is run they use 0.8, the
quest check's (`Notebook.threshold`). A change of threshold or wording after the spike is its own commit.

**GPU commands** (one session, arms interleaved, one build: the arms differ only by flags):

```
dotnet build RPGGen.slnx
dotnet fsi spikes/phase6/notebook_odds.fsx          # thresholds; about 100 one-word calls

dotnet build src/RPGGen.Eval -o .run/eval-notebook
E = dotnet .run/eval-notebook/RPGGen.Eval.dll

# noise: two head runs of the passive set (10 Dec's passive-a and passive-b already are such a pair, at an older commit)
E run passive --seeds 3 --label nb-head-a
E run passive --seeds 3 --label nb-head-b
# arms
E run passive --seeds 3 --label nb-ff   --fail-forward
E run passive --seeds 3 --label nb-new  --notebook --fail-forward
E run long    --seeds 2 --label nb-long-head
E run long    --seeds 2 --label nb-long-new --notebook --fail-forward
E quiz <nb-long-head> --label nb-quiz-head
E quiz <nb-long-new>  --label nb-quiz-new
E run dev     --seeds 3 --label nb-dev-head
E run dev     --seeds 3 --label nb-dev-new  --notebook --fail-forward
# then, Gemma unloaded and Qwen loaded alone (CLAUDE.md "Story-quality judge")
E judge-story <nb-long-head>
E judge-story <nb-long-new>
```

**Marks, written before any run.**

- Passive set: `StuckPages` on new below both head runs by more than the head-a to head-b gap; `SecretLeaks` 0
  (each hit read by hand); `TurnFailures` 0; no invariant violations.
- `FailedStuck`: `nb-ff` below both head runs by more than their gap. A page can pass on a throwaway fact, so 20
  failed-roll pages of `nb-ff` (the first 20 by scenario, seed and page) are also read by hand: does the failure
  change the situation in the story, or only in the log?
- `NoteEchoes` on `nb-new`: every hit read by hand; a hidden line read out to the players is a fault.
- Long set: quiz from page 8 no worse than 5 points below head (the chronicle's mark).
- Dev set: the Phase 1 marks inside head's band (`OpRejectionFirst` within noise, `GameWords`, `LengthOk`).
- Latency: turn p50 unchanged (the plot step is outside the turn); plot step p50 and p95 reported.
- Information: the notebook counts, judge Agency, and a hand read of every `Complication` page and every
  earned secret in `nb-new`.

**Added 12 Dec, before any run** (v2 fd202c6; no model call made yet):

- **Mode.** Every run is in play mode (context 12288, parallel 1), one at a time: the latency mark reads only
  play-mode runs (docs/evals.md "Eval mode"), and story noise at parallel 2 is not measured. Order: a one-seed
  smoke of the new arm (`nb-smoke`, not counted), then head-a, new, head-b, ff, then long, then dev.
- **Threshold rule.** `Notebook.threshold` stays 0.8 unless, on the spike's cases, a NO-labelled case is accepted
  (a false YES earns a secret, closes a scene or delays a clock) or more than half of the YES-labelled cases of
  a question are refused. UNCLEAR cases are not counted. A lower threshold is chosen only if it accepts no NO.
- **#187 pages are counted apart.** v2 has an open fault: the Resolver sometimes repeats one op to the 16-op cap
  and the turn fails (log: `TURN FAILED: the resolver's answer could not be read`, then `a list reached the cap
  of 16 items (a repetition loop)`). Such failures are reported for each arm and left out of the `TurnFailures`
  mark; any other failed turn counts.

**Results (12 Dec; build cf34005, play mode; DECISIONS 12 Dec has every number and run id).**

| Mark | Head | New | Result |
|---|---|---|---|
| Passive `StuckPages` | 29.6%, 31.0% | 5.9% | pass |
| `FailedStuck`, `nb-ff` | 73.4%, 59.4% | 22.0% | pass; 18 of 20 pages read change the story |
| `SecretLeaks` | 0 | 1 of 118 (passive), 0 (long, dev) | the hit is not a leak (a clue shares five words with its truth) |
| `NoteEchoes` | 0 | 0 on three runs | pass |
| `TurnFailures`, invariants, #187 loops | 0 | 0 | pass on all ten runs |
| Long quiz from page 8 | 87% | 88% | pass |
| Dev `OpRejectionFirst` | 7.6% | 11.0% | at the edge of the known 3.4-point spread |
| Dev `RepairRate` (a finding, not a mark) | 12.7% | 26.2% | worse: more ops on each page |
| Turn p50, dev and long | 5.0 s | 5.6 s | not met (p95 9.2 s, inside the 10.5 s budget) |
| Plot step | - | p50 0.7 s, p95 2.6 s | reported |
| Judge Agency (information) | 3.64 | 3.69 | no difference |

Thresholds from the spike (`spikes/phase6/notebook_odds_20261212.txt`): clue 0.8, scene 0.8, hinder 0.95.

The notebook does what it was built for: stuck pages fall on every set and a failed roll changes the story. The
fall does not rest on clues found: with a `LoreAdded` event not counted as news, new still has 11.0% stuck pages
on passive and 6.7% on dev. The two switches together cost about 0.6 s on each page and double the dev repair
rate, because the Resolver writes more ops. On the passive set fail forward alone brings most of that (`nb-ff`:
p50 6.1 s, repairs 31.0%; head 5.5 s, 25.9% and 23.9%; new 6.3 s, 28.8%). No arm ran the notebook alone. Pacing
stays off by default (Ryan's call 3). Faults read in the pages, none fixed here:

- **Secrets are earned too fast.** Passive: 14 of 21 within two pages of being written, 10 with two or more clues
  found on one page. Every clue at the party's place is on offer on every page (note 6 below).
- **The scene question is seldom answered** (passive 0 pages, long 4, dev 14). The spike shows the same: its wording
  misses 4 of 7 YES cases at every threshold.
- **Fail forward alone sends a threat** on 15 of the 18 pages read, and doubles the fights of a passive story (12
  against 5 and 7; 5 PC deaths against 0 and 2). With the notebook on, fights are at head's level.
- **`FailedStuck` undercounts:** 4 of the 18 pages that change the story are counted as changing nothing.

### Round 2 (12 Dec): the faults fixed, marks written before any run

Ryan read the results and decided (12 Dec, relayed by the coordinating session): pacing on by default in play; fix
the fail-forward costs, the secrets and the scene question; latency is reported, not a mark. Built with no model
call (commits 31189df to d1e2ad3 on v2 2daf20d):

- **Fail forward.** Code names the cost of each failed roll, in turn: trouble, position, time, gear, threat
  (`Pacing.failCost`, counted by the story's earlier failed pages). A new enemy comes on one failure in five.
- **Secrets.** One clue of a secret on offer at a time, and none on the page after a find (`Notebook.clueRest`).
- **Scene.** The check asks whether the scene is over (answered good or bad, an ending come, the story past it) and
  shows the endings. The plotter is asked for a scene-sized question: read in the saved runs, its questions were
  story-sized ("Will the party find the bell before..."), which no page answers.
- **`FailedStuck`** counts a cost to the party as a change (docs/evals.md "Failed rolls"; its own commit).

**Commands** (play mode, one run at a time, one build at the branch tip; arms by flag):

```
dotnet build RPGGen.slnx
dotnet fsi spikes/phase6/notebook_odds.fsx scene                # tuning set, new wording
dotnet fsi spikes/phase6/notebook_odds.fsx scene old
dotnet fsi spikes/phase6/notebook_odds.fsx scene confirm        # confirmation set, 71 pages
dotnet fsi spikes/phase6/notebook_odds.fsx scene confirm old

dotnet build src/RPGGen.Eval -o .run/eval-notebook2
E run passive --seeds 1 --label r2-smoke --notebook --fail-forward   # not counted; read before the rest
E run passive --seeds 3 --label r2-head-a
E run passive --seeds 3 --label r2-new  --notebook --fail-forward
E run passive --seeds 3 --label r2-nb   --notebook
E run passive --seeds 3 --label r2-ff   --fail-forward
E run passive --seeds 3 --label r2-head-b
E run dev     --seeds 3 --label r2-dev-head
E run dev     --seeds 3 --label r2-dev-new --notebook --fail-forward
```

`r2-ff` is not in the request; without it the fights mark cannot be read (the 12 fights were on `nb-ff`). The
smoke run is read before the counted runs: the fail note names different costs, a clue is offered, found, rested
and then earns, the plotter's scene questions are scene-sized, and at least one scene closes. A fault found there
is fixed in its own commit before `r2-head-a`.

**Marks.**

1. *Scene check, on the confirmation set at 0.8:* the new wording accepts at most 3 of the 44 NO pages and at
   least 5 of the 10 YES pages, and more YES pages than the old wording. The set is not blind: its pages were
   labelled before any model run, but the wording was written by the same hand after reading them, and 8 pages
   whose label was open to argument were then set to UNCLEAR (not scored). Its scene questions are the old,
   story-sized kind; the smoke run and mark 7 show the check on the new kind. If the mark is not met: one revision,
   made on the 17 tuning cases only, and the set once more. If that fails too, the old wording of the check goes
   back in its own commit and the runs use it. The plotter's scene line stays either way.
2. *Stuck pages:* passive `StuckPages` on `r2-new` below both head runs by more than their gap.
3. *Fights:* passive `FightsStarted` on `r2-ff` and on `r2-new`, each no more than the higher head run plus 2
   (12 Dec: head 5 and 7, fail forward alone 12, both switches 6). PC deaths reported. `StuckPages` on `r2-ff` is
   reported beside it: a position or gear cost is not news to the stuck test, so fail forward alone may now leave
   more stuck pages than on 12 Dec (25.3%).
4. *Costs, by hand:* the first 20 failed-roll pages of `r2-ff` (by scenario, seed and page): at least 16 change the
   story, and at most 8 bring a new enemy or an attack (12 Dec: 15 of the 18 that changed anything). Whether each
   cost is of the kind code named, and any device that comes back on 4 or more of the 20, are reported. This hand
   read is the gate for fail forward: mark 5 is near its floor.
5. *`FailedStuck`* (costs counted) on `r2-ff` below both head runs by more than their gap (12 Dec rescored: head
   40.6% and 30.4%, `nb-ff` 2.4%). A condition on a party member, which the position cost asks for, is what the
   metric counts, so this mark is easy to meet.
6. *Secrets,* passive `r2-new`: none earned within two pages of being written (the rule's own check; 12 Dec: 14 of
   21), and at least 4 of the 9 stories earn a secret (12 Dec: 6), so that the rule has not put secrets out of
   reach. Every earned secret read by hand.
7. *Scenes in play:* every page of `r2-dev-new` whose scene the check closed (the first 20) read by hand: at least
   16 of 20 (or 80%) are over. `ScenesAnswered` and the pages a scene lasts are reported; passive is reported only
   (a party that decides nothing ends few scenes).
8. *Health:* `TurnFailures` 0 and no invariant violation on every run; every `SecretLeaks` and `NoteEchoes` hit
   read by hand. Dev: `GameWords` at most 5%, `LengthOk` at least 80%, `OpRejectionFirst` at most 25% (the Phase 1
   marks).
9. *Reported, not marks:* dev `OpRejectionFirst` and `RepairRate` against head (12 Dec: repairs doubled);
   whole-page and plot-step p50 and p95 (Ryan: a few seconds of turn time do not matter); `r2-nb` against
   `r2-new` and `r2-ff` for which switch does what; the notebook counts.

Noise: the passive head pair of this round. Dev has one head run; 12 Dec's `-190206-nb-dev-head` is the second
reference (an older build).

No cassette needs a new recording: with the switches off every request is unchanged, and compass and skirmish replay.

**Round 2 results (13 Dec; build 279f8fe, play mode, runs `20261212-22*` to `-235958-r2-*`; DECISIONS 13 Dec).**

| Mark | Head | New | Result |
|---|---|---|---|
| 1. Scene check, confirmation set | old wording: YES 6/10, NO 0/44 | rewording: YES 1/10, NO 0/44 | not met; the old wording went back (279f8fe) |
| 2. Passive `StuckPages` | 26.1%, 26.6% | `r2-new` 3.5% | met |
| 3. Passive fights | 1, 3 (limit 5) | `r2-ff` 7, `r2-new` 6 | **not met**; the party fell in 6 of 7 and 2 of 6 fights, never on head |
| 4. Costs by hand, `r2-ff` | - | 12 of 20 change the story, 3 borderline, 5 do not; 3 bring an enemy or attack | **not met** (16 needed); the enemy part is met |
| 5. `FailedStuck`, `r2-ff` | 39.5%, 33.3% | 0 of 49 | met |
| 6. Secrets, `r2-new` | - | none within two pages; 6 of 9 stories earn one | met |
| 7. Scenes closed, `r2-dev-new` | - | 13 of 20 plainly over, 4 borderline, 3 not | not met plainly (16 needed) |
| 8. Health | 0 | 0 turn failures, invariants and #187 loops on 8 runs; dev `GameWords` 0%, `LengthOk` 97.5%, `OpRejectionFirst` 5.8% | met; the one `SecretLeaks` hit is not a leak |
| 9. Dev cost (reported) | rejected 7.5%, repairs 12.2%, page 5.0 / 7.8 s | 5.8%, 12.2%, 5.2 / 7.6 s; plot step 0.6 / 2.4 s | no cost seen (12 Dec: repairs doubled) |

Which switch does what (passive, 9 stories each):

| | head-a | head-b | notebook (`r2-nb`) | fail forward (`r2-ff`) | both (`r2-new`) |
|---|---|---|---|---|---|
| `StuckPages` | 26.1% | 26.6% | 7.6% | 18.0% | 3.5% |
| `FailedStuck` | 39.5% | 33.3% | 9.8% | 0.0% | 1.4% |
| Fights | 1 | 3 | 1 | 7 | 6 |
| Fights the party lost | 0 | 0 | 0 | 6 | 2 |
| PC deaths | 0 | 0 | 0 | 0 | 1 |
| Turn pages | 134 | 128 | 131 | 100 | 113 |
| Page p50 | 5.3 s | 5.7 s | 5.6 s | 5.9 s | 5.9 s |

The notebook alone gives most of the gain and brings no fights. Fail forward fails its gate (marks 3 and 4).

- **Fights.** A threat page creates a creature on 5 of 7 (`r2-ff`) and 7 of 12 (`r2-new`); the other four kinds
  on 3 of 42 and 2 of 62 (head: 12 of 159 failed pages), so the "no new enemy" line holds. Every story's fifth
  failed roll is a threat, and a passive story fails five rolls or more. All 6 fights of `r2-new` begin within
  four pages of such a threat page, and 3 of the 7 of `r2-ff`; of its other 4, the foe came on a position or time
  page where the partner's check passed (2) or on a page with no failed roll (2). **Why the party lost is not
  known.** Every party began its fight at full hit points. The foe was one creature of 11 to 16 hit points in 4 of
  the 6 fights lost on `r2-ff` (an ogre and a gang of four in the other 2), the size head and `r2-nb` beat. A
  party member began Frightened in 5 of the 7 fights of `r2-ff` (head: 1 of 4). Seven fights are few.
- **Hand read of 20 (`r2-ff`; all bell-passive, seeds 1 to 3).** Rule: a page changes the story when it takes
  something from the party or puts something new in front of them; a fact that only records the failure, or
  thicker fog, is not a change. No cost is of another kind than code named. Gear 4 of 4 and position 4 of 4 change
  the story, threat 3 of 3, time 1 of 4 (2 borderline), **trouble 0 of 5** (1 borderline): a trouble page shows
  no cost; it says the roll failed and a fact records it. The time page that follows a position page took the
  condition off again, 4 times of 4. Position costs can be large for the failure: Unconscious and Prone for a failed
  Investigation (the page says only "exposed"), Frightened on both, Incapacitated. Gear takes the same item in
  each scenario: Fenn's spellbook in 5 of the 6 bell stories of the two arms, Pip's map case in 4 of 6, Bram's
  lantern in 4; in one story the satchel lost on page 4 is lost again on page 12. That device is on 3 of the 20
  pages.
- **Scenes.** The scene check closed 28 scenes on dev (12 Dec: 14) and 7 on passive (0). Rule for the read: a scene
  is over when the party has plainly taken one side of the question, or an ending has come. The plotter's
  questions are now "will the party do A or B?", so the next input answers them: a closed scene lasted 1 to 11
  pages, median 4. Not over: 3 of 20 (the party did something else, or the page does not show the choice). After 3
  of the 28 closes the plotter wrote the same question again, and nearly the same after 2 more.
- **Secrets.** The wait from written to earned is 3 to 10 pages, median 4 (dev: 3 to 9); the floor of 3 is the
  rest rule's own. 20 of the 25 clues of `r2-new` were found on a page where the party only watched, listened or
  waited; the passive player does little else, so this set cannot show whether a secret is earned by deeds. Some clue sites are the party's own gear (a hum in the steps "on" a holy
  symbol), so that clue is always in reach.
- **Leak.** The one `SecretLeaks` hit (`r2-dev-new` compass-woods seed 1 page 11) is not a leak: the plotter
  wrote one secret twice, and the page tells its truth a page after the first copy was earned. The fault is the
  second copy (`Notebook.merge` keeps a secret whose truth is already there). The metric finds only a five-word
  copy of a truth, so a truth told in other words is not counted. `NoteEchoes`: 7 hits, 4 are stock
  phrases; one image went from a scene question into the next two pages, and one page made a scene ending happen
  in the ending's own words.
- **Smoke run** `20261212-220819-r2-smoke` (1 seed, not counted): no turn failure, no fault that needed a fix.

**First readings, offline (10 Dec, saved runs rescored, no model).** `FailedStuck`: passive 42/62 (68%) and 49/71
(69%); dev 90/143 (63%) and 88/143 (62%); long 44/88 (50%). Passive stalls 4 and 3, stuck pages 35/102 and 33/105,
longest stuck run 6 and 6 (`-113627-passive-a`, `-115111-passive-b`, one commit: the head noise).

### Round 3 (13 Dec): a clock's step as the cost; marks written before any run

Ryan asked for one more fail-forward round (13 Dec, relayed by the coordinating session): the proposal of the same
day, built as written. Built with no model call on v2 7dd8085 (commits b496c51 the change, 2cffce0 the counts).

**What round 2 left.** Two marks failed. The hand read: trouble 0 of 5 and time 1 of 4 changed the story (bell,
fail forward alone); with the notebook on, read offline on 13 Dec, trouble 5 of 13 and time 4 of 11 (compass and
greyhollow; every time page that worked is in compass, where the tide is a clock). The fights: all 6 of `r2-new`
followed a threat page.

**What changed.**

- **The kinds.** `FailCost` (Core `World.fs`) is now `ClockStep`, `PendingStep`, `WorsePosition`, `LostGear`.
  Trouble, time and threat are gone. The page keeps the cost its note named (`Page.Cost`, in `pages.jsonl`; None
  without the note), so the rotation, the plot step and the counts read it and never work it out again.
- **The choice** (`Notebook.failCost`, no dice): a step, position, gear, in turn after the last cost a page
  recorded. With no step to give (the notebook off, or no clock that may move), position and gear take turns.
- **The step.** The next step of a running notebook clock happens on the page: the note gives the Resolver the
  step's own words (`Notebook.costStep`, `Prompts.failCostWords`). The plotter wrote the step for this story, so it
  cannot restate the failure.
- **Limits, by code.**
  - The cost never fills a clock's last step. That is the clock's outcome, and it comes by time or a stall alone.
  - A clock that the last plot step moved (its newest step is among the pending notes) is not moved again.
  - Of several clocks the one with the most steps left, the first of equals.
  - When the stall nudge left a complication for this page, that step is the cost (`PendingStep`): its clock
    was already filled, so nothing more is.
  - `Notebook.advance` fills the step after the page with no note (it happened on the page). That clock gets no
    timed tick and no nudge from the same page; a nudge then goes to another clock.
- **The words.** Position and gear keep round 2's, byte for byte (4 of 4 each in round 2's read). The step note
  says "Add no enemy that it does not name" where they say "This failure does not bring a new enemy".
- **Not built:** code choosing the gear item, and a position condition that lasts (the proposal's item 5).

One loss is accepted: when the plot step after a step page fails or times out, and fails again before the next turn
(#324), the step is not filled, and a later
cost names it again. `Costs.Steps` against `Costs.StepsFilled` counts those pages.

**Offline estimate (13 Dec, `.run/r3.fsx replay`, no model).** The rule replayed over round 2's saved passive
stories, with the notebooks they were written under: `r2-new` 74 failed pages give 21 steps, 29 position, 24 gear,
no pending step; `r2-nb` 82 give 22, 31 and 29. So a step is about 2.4 pages a story and 28% of the costs, and
about 5 or 6 of a 20-page read. The estimate is rough: a saved notebook does not hold the steps the rule would
have filled. Clocks filled over the 9 stories: `r2-nb` 8, `r2-new` 3.

**Commands** (play mode, one run at a time, one build of the branch tip; arms by flag):

```
dotnet build src/RPGGen.Eval -o .run/eval-notebook3
E run passive --seeds 1 --label r3-smoke   --notebook --fail-forward   # not counted; read before the rest
E run passive --seeds 3 --label r3-nb-a    --notebook
E run passive --seeds 3 --label r3-new     --notebook --fail-forward
E run passive --seeds 3 --label r3-nb-b    --notebook
E run dev     --seeds 3 --label r3-dev-nb  --notebook
E run dev     --seeds 3 --label r3-dev-new --notebook --fail-forward
E run passive --seeds 3 --label r3-ff      --fail-forward              # reported only; not in the proposal
```

The base is the notebook alone, play's default since 13 Dec. Every arm is the same build, so #190's wiring is in
all of them. The smoke run must hold a step page: its note is rebuilt from the saved state and read, the step is on
the page, and the plot step filled that clock by one. A fault found there is fixed in its own commit before
`r3-nb-a`. `r3-ff` is added to the proposal's arms, last: fail forward alone is a setting the Server allows
(position and gear only), and round 2 does not say whether its fights were the threat cost's.

**Marks.**

1. *Costs, by hand (the gate):* 20 pages of passive `r3-new` that carry a cost: 7 from bell, 7 from compass, 6 from
   greyhollow, each from seed 1 in page order, going on to seed 2 and then seed 3 of that scenario when seed 1 has
   too few. At least 16 change the story, by round 2's rule (the page takes something from the party or puts
   something new in front of them: an item, a condition, a person, a place, time that the page shows to matter; a
   fact that only records the failure is not a change). A step page counts only when the step is on the page: its
   beat or its prose shows the step happen, or its plain signs. A step that was named and is not on the page is
   "not shown", and is a no. At most 4 of the 20 bring a new enemy or an attack (round 2: 3, all threat pages).
   The estimate above says the 20 hold about 5 step pages, so this mark mostly reads position and gear again,
   on three scenarios where round 2 read one.
2. *Step pages, by hand:* every step page of `r3-new` (about 20): at least 3 in 4 show the step and change the
   story. This is the mark for what the round changed. Reported beside it: the pages on which the step is an
   enemy's arrival or attack.
3. *Fights:* passive `FightsStarted` on `r3-new` no more than the higher of `r3-nb-a` and `r3-nb-b` plus 2. Fights
   the party lost (`PartyFell`) and PC deaths are reported, and for every fight of `r3-new` the page that made the
   foe and that page's cost.
4. *Clocks:* `ClocksFilled` on `r3-new` no more than the higher `nb` run plus 2, over the 9 stories. `ClockSteps`
   and `Costs.Steps` are reported.
5. *Stuck:* `FailedStuck` on `r3-new` below both `nb` runs by more than their gap, and `StuckPages` no higher than
   the higher `nb` run. The position note asks for a condition and the step note for ops, which is what
   `FailedStuck` counts, so that half is easy to meet (round 2: 0 of 49 and 1 of 74). Marks 1 and 2 are the gate.
6. *Health:* `TurnFailures` 0 and no invariant violation on every run; every `SecretLeaks` and `NoteEchoes` hit
   read by hand; on `r3-dev-new` `GameWords` at most 5%, `LengthOk` at least 80%, `OpRejectionFirst` at most 25%.
7. *Reported, not marks:* dev has one run for each arm, so no noise: `StuckPages`, `FailedStuck`, fights and
   fights lost, `OpRejectionFirst`, `RepairRate`, whole-page and plot-step p50 and p95 of `r3-dev-new` against
   `r3-dev-nb` (round 2's dev pair is the older reference). `r3-dev-nb` is the first dev run of play's default.
   `r3-ff` against `r2-ff` (7 fights, 6 lost) and round 2's heads (1 and 3 fights), which are an older build.

Noise: the passive `nb` pair of this round. Fail forward passes when marks 1 to 6 are met; turning it on by default
is then Ryan's call. No cassette needs a new recording: with the switches off every request is unchanged.

### Round 3 results (13 Dec): mark 2 is not met; fail forward stays off

Build fd21cbf, play mode (12288 / parallel 1), one run at a time, GPU at 19.5 GB before the runs. `TurnFailures` 0
and no invariant violation on all seven runs. The smoke run `20261213-124422-r3-smoke` held 11 step pages; each
recorded cost matched the rule and each clock rose by one (`.run/r3.fsx check`), so nothing was fixed before the
arms. The hand reads, page by page: `spikes/phase6/notebook_round3_reads_20261213.txt`.

| Passive, 9 stories | `-125034-r3-nb-a` | `-130652-r3-new` | `-132252-r3-nb-b` | `-144238-r3-ff` |
|---|---|---|---|---|
| Arm | notebook | notebook, fail forward | notebook | fail forward |
| Pages | 121 | 135 | 133 | 135 |
| `StuckPages` | 13 (10.7%) | 1 (0.7%) | 10 (7.5%) | 10 (7.4%) |
| `FailedStuck` | 15/89 (16.9%) | 0/102 | 19/105 (18.1%) | 1/94 (1.1%) |
| Fights started / `PartyFell` | 4 / 0 | 0 / 0 | 1 / 0 | 0 / 0 |
| Costs: step, position, gear | - | 26, 40, 36 | - | 0, 50, 44 |
| `ClockSteps` / `ClocksFilled` | 34 / 5 | 45 / 7 | 35 / 7 | - |
| `SecretLeaks` / `NoteEchoes` | 1 / 1 | 0 / 1 | 0 / 0 | - |
| `OpRejectionFirst` | 11.5% | 5.3% | 11.7% | 10.7% |
| `RepairRate` | 20.7% | 12.6% | 22.6% | 24.4% |
| Whole page p50 / p95 (s) | 5.3 / 7.9 | 5.3 / 7.6 | 5.5 / 8.5 | 5.7 / 8.7 |

| Dev, 24 stories | `-134008-r3-dev-nb` (notebook) | `-141100-r3-dev-new` (notebook, fail forward) |
|---|---|---|
| `StuckPages` | 19/288 (6.6%) | 6/288 (2.1%) |
| `FailedStuck` | 26/141 (18.4%) | 0/148 |
| Fights started | 0 | 0 |
| PC downs / deaths | 1 / 1 | 0 / 0 |
| Costs: step, position, gear | - | 45, 55, 48 |
| `ClockSteps` / `ClocksFilled` | 74 / 7 | 89 / 12 |
| `OpRejectionFirst` / final | 10.5% / 1.7% | 9.0% / 1.1% |
| `RepairRate` | 19.1% | 18.1% |
| `GameWords` / `LengthOk` | 0% / 98.3% | 0% / 98.3% |
| Whole page p50 / p95 (s) | 5.0 / 7.8 | 5.1 / 7.9 |
| Plot step p50 / p95 (s) | 0.6 / 2.3 | 0.6 / 2.4 |

| Mark | Result | |
|---|---|---|
| 1. Costs by hand (20 pages; at least 16 change the story, at most 4 bring an enemy) | 17 yes, 3 borderline, 0 no; 1 enemy | met |
| 2. Step pages by hand (all 26; 3 in 4 show the step and change the story) | shown 26; change the story 12 (46%), borderline 14, no 0. Borderline is counted as not a change (see below) | **not met** |
| 3. Fights (`r3-new` at most the higher `nb` + 2) | 0 against 4 and 1 | met |
| 4. Clocks filled (`r3-new` at most the higher `nb` + 2) | 7 against 5 and 7 | met |
| 5. Stuck (`FailedStuck` below both by more than their 1.2-point gap; `StuckPages` no higher) | 0% against 16.9% and 18.1%; 0.7% against 10.7% and 7.5% | met |
| 6. Health (failures, invariants, hits read, dev limits) | 0 failures; the 2 leak hits and 6 echo hits are not leaks; dev 0%, 98.3%, 9.0% | met |

**By the rule written before the runs, fail forward does not pass: mark 2.** It stays off by default.

- **What works.** No failed roll changes nothing (0 of 102 and 0 of 148, against 17% to 18% with the notebook
  alone). No fight starts in any fail-forward arm, with or without the notebook. That is consistent with round
  2's fights being the threat cost's (all 6 of `r2-new` followed a threat page; `r2-ff` 7 fights, `r3-ff` none),
  but `r3-ff` is one run of 9 stories on a newer build, and the marks only cap fights from above. Position and
  gear change the story on 12 of 12 pages read.
  No page of the 38 read is a plain "no" (round 2: 11 of 33).
- **What mark 2 hangs on.** The 14 borderline pages are counted as not a change. That reading was fixed at the
  read, by one reader who knew the arm; it is round 2's scoring of the same kind of page ("fog halves what can be
  seen"). Counted as changes they would make the mark 26 of 26. The reads file lists every page, so the call can
  be checked on a sample: the borderline step pages are 1, 5, 6, 7, 9, 12, 14, 15, 17, 18, 20, 21, 22 and 24.
- **What does not.** A step is on the page every time, but 14 of 26 are omens: a sound, a light, a smell, worse
  weather. The plotter writes a clock's first steps that way, and the cost never fills the last step, which is
  the one that bites. First steps change the story on 3 of 13 pages, later steps on 9 of 13. Of the 12 that do, 5
  do it by a condition or a lost thing that the Resolver added, not by the step.
- **Also seen.** Position repeats one condition (Prone on 4 of the 20 pages, Blinded and Frightened twice each).
  Gear took a mace and a holy symbol. One position page did 9 damage with no enemy. On dev the clocks fill more
  often with the cost on (12 against 7 in 24 stories; one run each, so no noise for it).
- **The hits (mark 6).** `r3-nb-a` greyhollow s1 p5 names an item that the truth also names; `r3-dev-nb`
  compass-shore s1 p4 shows a clue that the plotter put on offer (a purse with the guild's seal). Neither tells
  the truth, and both are in the notebook-alone arm. The echoes share a stock phrase with a scene question ("of
  the fish market alley").
- **The death** in `r3-dev-nb` (greyhollow-trouble s1) is the notebook alone, with no fight: Pip went down,
  failed three death saves and died (what took his last hit points was not read). It is play's default arm, not this round's change.

**What a next round could change (not built; Ryan's call).** In order of size:

1. The step note asks for a price: the step happens *and* takes something from the party or puts something in
   their way. 5 of the 12 good step pages already work like that.
2. The cost skips a clock's first step (a clock moves by a cost only when it is under way): 9 of 13 by this read,
   still short of 3 in 4 by itself.
3. The plotter writes each step as a change that the party can meet (a thing, a person, a place closed or opened),
   not a sign. This changes the notebook-alone arm too, so it needs its own A/B.
4. Fail forward without the step: position and gear only. With the notebook on, this arm was not run. Its
   evidence comes from two arms: the counts from `r3-ff` (notebook off: `FailedStuck` 1/94, no fight) and the read
   from `r3-new` (position and gear 12 of 12). The repeated condition is then on every second failed page.

### Round 4 (13 Dec): the step takes a price, gear is spaced and never destroyed; marks written before any run

Ryan's ruling on round 3 (13 Dec, relayed by the coordinating session): "One more round". Asked for: the step note
asks for a price; fewer destroyed things and no repeated Prone; the marks committed before any counted run, with
"borderline" defined before the read and a limit on gear lost in a story. Built with no model call (831e169 the
change, dbad59b the counts, each its own commit).

**What round 3 left, counted** (`Metrics.costHarms`, round 3's runs rescored): on passive `r3-new` the cost pages
destroyed 34 things in 9 stories (the most in one story 5), 19 of them weapons and armour; 25 of the 63 conditions
they gave were repeats (the same member and condition as one of the 3 cost pages before). Dev `r3-dev-new`: 44
destroyed in 24 stories (most 4), 13 weapons and armour, 23 repeats of 92.

**What changed.**

- **The step's price.** Code names its kind, as it names the kind of cost. As first built it was the place: the
  note kept the step's own words and added that it makes this place worse for the party (something here that
  they were using or could fall back on is gone, shut or harder to reach; `SetTag` on the place or `MoveParty`).
  **Revised once after the smoke run** (below): the price is a worse position for whoever failed, recorded with
  `AddCondition`, and the note names the conditions already used, as the position note does.
- **Gear, by code.**
  - A gear cost comes only when none of the last 6 costs was one (`Notebook.gearGap`): two at most in a story of
    15 pages.
  - Code names the things it may take (`Notebook.costItems`, three at most): plain gear in a party member's own
    hands, never a weapon, armour or treasure, and never a thing that a cost page already took. With nothing to
    name there is no gear cost.
  - The note asks for a drop (`TransferItem` to here, where it can be picked up) or a mark (`SetTag`).
  - On any page with a cost, a `DestroyItem` of a thing the party carries is refused (`Rulings.costLimits`), on
    the first answer and on the repair. A refusal is a rejection, so the repair pass writes the page again.
- **Position.** Its note names the conditions that the last 3 cost pages gave (`Notebook.costConditions`) and asks
  for another one. With none to name it is round 2's note, word for word.
- **The rotation:** a step, position, then gear when it is due, else the step again. With no step to give (the
  notebook off, or no clock that may move) position follows position; its note then asks for another condition.
  A fourth kind was not added.
- **Not changed:** the plotter (so the notebook-alone arm is the same), which clock a step comes from, and that a
  cost never fills a last step. Damage is not named as a price and not forbidden; it is counted.

**Offline estimate (`.run/r4.fsx replay`, no model).** The rule over round 3's saved stories: `r3-new` 102 failed
pages give 32 steps, 59 position, 11 gear; `r3-dev-new` 148 give 50, 74 and 24. Gear is under-counted, because
those stories had already destroyed what the party carried.

**Commands** (play mode, one run at a time, one build of the branch tip in one folder; arms by flag):

```
dotnet build src/RPGGen.Eval -o .run/eval-notebook4
E run passive --seeds 1 --label r4-smoke   --notebook --fail-forward   # not counted
E run passive --seeds 3 --label r4-nb-a    --notebook
E run passive --seeds 3 --label r4-new     --notebook --fail-forward
E run passive --seeds 3 --label r4-nb-b    --notebook
E run dev     --seeds 3 --label r4-dev-nb  --notebook
E run dev     --seeds 3 --label r4-dev-new --notebook --fail-forward
E run passive --seeds 3 --label r4-ff      --fail-forward              # reported only
```

**The smoke run** looks for faults: a crash, a recorded cost that is not the rule's, a note that does not read as
written here, a refusal that leaves a page with nothing applied. A fault is fixed in its own commit. The wording
of the notes may be revised once after the smoke run, in its own commit, with a second smoke run after it; then
no more. Any revision is recorded in the results.

**The smoke run and the one revision (13 Dec, written before any counted run).** `20261213-152553-r4-smoke`
(build f58642d; 3 stories, 29 cost pages; not counted): no turn failure, no fault. Every recorded cost is the
rule's and every step cost raised its clock by one; the three notes read as written; no first answer destroyed a
carried thing, so the refusal never fired; 5 things dropped, none a weapon or armour, 2 at most in a story.

- All 9 step pages showed the step and all 9 recorded a tag on the place. But the tag mostly describes the step
  ("rising-tide", "dim-light", "observed-activity", "noisy-dockwork") and names nothing that the party lost. By
  the rule above the builder's read gives about 4 of the 9 a yes. The place price does not do what it was for.
- All 15 position pages recorded a condition.
- **The revision (wording of the step note only):** the step "catches whoever failed, who ends up in a worse
  position because of it", recorded with `AddCondition`, with the same "choose a condition other than" clause.
  That is what 5 of round 3's 12 good step pages did.
- **Its known cost:** a condition now comes on step pages and on position pages, so two costs in a row can both
  be conditions. Mark 8 limits the repeats. The smoke run also showed the "other than" clause reaching for odd
  conditions in a run of position pages (Poisoned and Stunned for a coughing fit). This is not counted by a
  mark; the fresh reader's pages will show it, and it is reported.
- A second smoke run follows this revision. The marks, the rule for the read and the arms are unchanged.
- **Second smoke run** `20261213-153526-r4-smoke2` (build 6020e29; 3 stories, 30 cost pages; not counted): no turn
  failure, no fault, every recorded cost the rule's. All 12 step pages show the step and record a condition.
  Nothing destroyed, 4 things dropped, 2 at most in a story; 5 of 33 conditions repeat. One fight, won. No
  further revision: the counted arms run on 6020e29.

**The hand reads.**

- **Two verdicts: yes and no.** There is no "borderline". A page is **yes** when both of these hold:
  1. On a step page, the step that the note named happens on the page: the beat or the prose shows it happen, or
     its plain signs.
  2. The page takes something from the party or puts something in their way, **and its events record it**. One of
     these is in the page's events, and the prose agrees with it:
     - a condition put on a party member;
     - a thing that leaves a party member's hands, or a mark on a thing that the party carries;
     - the party moved where the player did not choose to go;
     - a tag on the party's place, or a fact, for something of the place that the prose shows gone, shut or
       harder to reach: something the party could do before the page and cannot do after it, or only at a cost;
     - a person or a creature that was not in front of the party and now is, or someone here turned against
       them;
     - damage to a party member.
- **No**, in every other case. In particular: a sign only (a sound, a light, a smell, weather, a feeling, a
  rumour), whether the page records it as a fact, lore or a tag; a fact that only records the failure; a step
  that was named and is not on the page.
- A step that is only a sign, on a page that also takes one of the things in 2, is yes (round 3 scored it so).
- **The reader** is a fresh agent that is given this rule and the pages (input, the step named, events, beat,
  prose) and nothing else: not the earlier rounds' results and not what the gate decides. **Its verdicts are the
  gate.** The session that built the round reads the same pages; where the two differ, both are reported and the
  fresh reader's verdict stands.
- **Which pages (mark 1):** 20 pages of passive `r4-new` that carry a cost: 7 from bell, 7 from compass, 6 from
  greyhollow. Within a scenario the seeds take turns (seed 1's first cost page, seed 2's first, seed 3's first,
  seed 1's second, and so on), so that no one story fills the read.

**Marks.**

1. *Costs, by hand:* of the 20 pages, at least 16 are yes. At most 4 bring a new enemy or an attack.
2. *Step pages, by hand:* of every step page of `r4-new`, at least 3 in 4 are yes. The counts of each kind of
   event on the step pages are reported beside it.
3. *Fights:* passive `FightsStarted` on `r4-new` no more than the higher of `r4-nb-a` and `r4-nb-b` plus 2.
4. *Clocks:* `ClocksFilled` on `r4-new` no more than the higher `nb` run plus 2.
5. *Stuck:* `FailedStuck` on `r4-new` below both `nb` runs by more than their gap, and `StuckPages` no higher than
   the higher `nb` run.
6. *Health:* `TurnFailures` 0 and no invariant violation on every run; every `SecretLeaks` and `NoteEchoes` hit
   read by hand; on `r4-dev-new` `GameWords` at most 5%, `LengthOk` at least 80%, `OpRejectionFirst` at most 25%.
7. *Gear lost in a story* (`CostHarms`, on `r4-new` and on `r4-dev-new`): `ItemsDestroyed` 0; `MostLost` (things
   destroyed or dropped in one story, a recoverable drop included) at most 2; `KitLost` (weapons and armour) at
   most 3 over the two runs together (round 3: 32).
8. *Repeated conditions:* on `r4-new`, `ConditionRepeats` at most 20% of `Conditions` (round 3: 40%). The dev
   figure is reported.
9. *Harm:* over `r4-new` and `r4-dev-new` together no party member dies on a cost page, and at most one goes
   down (`Downs`). `DamagePages` is reported.

**Reported, not marks.**

- Dev has one run for each arm, so no noise: `StuckPages`, `FailedStuck`, fights, `OpRejectionFirst`,
  `RepairRate`, whole-page and plot-step p50 and p95, and `ClocksFilled` (round 3: 12 against 7; not a mark,
  because nothing measures its noise on dev).
- PC downs and deaths outside a fight in the notebook-alone arms (round 3: one death in `r3-dev-nb`).
- `r4-ff`: the same counts with the notebook off, where position follows position.
- How often a cost has the same kind as the cost before it, and position pages that record only a fact.

**The rule.** Fail forward passes round 4 when marks 1 to 9 are all met. If one is not met it does not pass.
Noise: the passive `nb` pair of this round. No cassette needs a new recording: with the switches off every
request is unchanged.

### Round 4 results (13 and 15 Dec): 8 of 9 marks met; mark 8 (repeated conditions) is not, so it does not pass

The counted runs are of 13 Dec; Ryan paused the work after them (usage budget), and the hand reads were done on
15 Dec (`spikes/phase6/notebook_round4_reads_20261215.txt`). All six runs: build 6020e29
(`.run/eval-notebook4`), play mode (12288 / parallel 1), `TurnFailures` 0, no invariant violation, no PC death.

| Run | Arm | Pages | StuckPages | FailedStuck | Fights | Clocks filled | Costs: step / position / gear |
|---|---|---|---|---|---|---|---|
| `20261213-154135-r4-nb-a` | passive, notebook | 127 | 17 (13.4%) | 21/97 (21.6%) | 3 | 5 | none |
| `20261213-155846-r4-new` | passive, notebook + fail forward | 135 | 5 (3.7%) | 0/90 | 0 | 8 | 32 / 45 / 13 |
| `20261213-161531-r4-nb-b` | passive, notebook | 128 | 5 (3.9%) | 10/88 (11.4%) | 3 | 6 | none |
| `20261213-163238-r4-dev-nb` | dev, notebook | 288 | 20 (6.9%) | 24/143 (16.8%) | 0 | 11 | none |
| `20261213-170416-r4-dev-new` | dev, notebook + fail forward | 288 | 8 (2.8%) | 0/159 | 0 | 18 | 56 / 76 / 27 |
| `20261213-173638-r4-ff` | passive, fail forward alone | 119 | 19 (16.0%) | 0/72 | 3 | no clocks | 0 / 60 / 12 |

`CostHarms` (what the pages with a cost took):

| Run | Destroyed | Dropped | MostLost | KitLost | Conditions | Repeats | DamagePages | Downs |
|---|---|---|---|---|---|---|---|---|
| `r4-new` | 0 | 13 | 2 | 0 | 97 | 21 (21.6%) | 0 | 0 |
| `r4-dev-new` | 0 | 27 | 2 | 0 | 161 | 22 (13.7%) | 0 | 0 |
| `r4-ff` | 0 | 12 | 2 | 0 | 80 | 15 (18.8%) | 1 | 0 |

| Mark | Result | Numbers |
|---|---|---|
| 1 costs, by hand | met | fresh reader: 19 of 20 yes (16 needed); 1 page with a new enemy or an attack (4 allowed). Builder: 20 yes, 0 enemy |
| 2 step pages, by hand | met | fresh reader: 28 of 32 yes (24 needed); the named step is on 31 of 32. Builder: 31 yes. Round 3: 12 of 26 |
| 3 fights | met | 0 against 3 and 3 (limit 5) |
| 4 clocks | met, at the limit | 8 against 5 and 6 (limit 8) |
| 5 stuck | met | `FailedStuck` 0% against 21.6% and 11.4% (gap 10.2 points); `StuckPages` 3.7% against 13.4% |
| 6 health | met | dev `GameWords` 0%, `LengthOk` 97.2%, `OpRejectionFirst` 8.9%; the 1 `SecretLeaks` hit is not a leak (shared words); of the 9 `NoteEchoes` hits 3 are `Meanwhile` steps shown as meant and 6 copy scenery words of the scene question; none gives away a secret, an ending or an agenda |
| 7 gear lost | met | destroyed 0 (round 3: 34 and 44); `MostLost` 2; `KitLost` 0 (round 3: 32) |
| 8 repeated conditions | **not met** | 21 of 97 = 21.6% against 20% (19 or fewer meets it; round 3: 40%); dev 13.7% |
| 9 harm | met | no death, `Downs` 0 on both runs |

**The gate.** Marks 1 to 7 and 9 are met. Mark 8 is not met, by 2 repeats. By the rule one unmet mark means that
fail forward does not pass round 4. Fail forward stays off; the notebook alone stays on. Ryan (15 Dec): round 4
shows promise, so iterate; round 5 is about the conditions.

**The reads.** The gate reader was a fresh agent for each mark, given the rule and the page prints only. The two
fresh readers differ on one page that both read (bell seed 1 page 2: yes for mark 1, no for mark 2); neither
verdict changes a mark. Every step page records a condition on a party member (32 of 32; round 3's step pages
were mostly signs). What is left is the fit of the condition: on 4 step pages the prose does not carry the
condition that the page records, and some conditions are forced (Poisoned for a soaking or for dust, Unconscious
for a slip, Restrained for cold). The costs changed kind from one to the next on 78 of 90 costs (`r4-new`) and
142 of 159 (`r4-dev-new`); no first answer destroyed carried gear, so the refusal never fired.

Reported, not marks: dev `OpRejectionFirst` 12.3% (notebook) against 8.9%, `RepairRate` 21.5% against 19.4%,
`ClocksFilled` 11 against 18, whole-page p50 4.98 s against 5.06 s and p95 7.87 s against 8.04 s. `r4-ff`: 2
stalls (longest 6 pages), one of its 3 fights ended with the party fallen, 3 PC downs. PC downs in `r4-nb-a`: 2.
Not checked: whether those downs were in fights. Position pages that record none of a condition, an item, a tag,
a move, a person or damage: 0 of 45 (`r4-new`) and 0 of 76 (`r4-dev-new`).

### Round 5 (15 Dec): a narrow question keeps a cost's condition only when it fits; marks written before any run

Ryan (15 Dec, relayed by the coordinating session): round 4 shows promise, so iterate. His idea (issue #30, 13
Dec): the cost note may propose a condition or none; a separate plain-text call asks "After this, is <name>
<Condition>?" with only the cost line and the SRD text of the condition, read from the first word's odds in both
option orders; the condition is kept only when both orders are confident. A labelled set comes first, frozen
before the prompt is tuned. Aim: stop forced conditions (Poisoned and Stunned for a coughing fit).

**The set, and what it found before any model call.** 217 conditions that round 4's cost pages put on party
members (all 97 of `r4-new`, and a sample of `r4-dev-new` and `r4-ff` that favours the rarer conditions), each
with its page's beat. The beat is the cost line: the Resolver's own account of what happened, and the only text a
saved page has beside its ops. Two fresh readers labelled each by a written rule; items they split on are left
out (`spikes/phase6/cost_condition_fit_labels_20261215.txt`, frozen in a7d9865).

- Rule 1, "the account plainly shows the character in the condition": 16 fit of 209 agreed. It asks more than a
  ruling needs, so it was not used. It is a finding all the same: **the beat rarely tells the condition that the
  ops record.** Round 4's reads passed because the narrator, who is shown the events, wrote the condition into the
  prose.
- Rule 2, "a fair ruling on what happened" (a cause of the right kind happens to the character, and the account
  does not undo it): **56 fit of 207 agreed (27%)**; in `r4-new`, 33 of 91. These are the cases. By condition
  (fit, not): Prone 29, 23; Frightened 8, 21; Blinded 4, 18; Restrained 4, 28; Stunned 5, 22; Poisoned 4, 23;
  Unconscious 1, 11; Deafened 1, 5.

So the forced conditions are not the exception that the idea assumed: about 3 in 4 of the conditions that round 4
recorded have no cause in the page's own account.

**The fit question** (`Prompts.fitRule`, `Prompts.fitQuestion`; `Rulings.fitAsked`, `Rulings.fitKept` at 0.8). On
a page with a cost, for each `AddCondition` on a party member in the Resolver's answer: the system line gives the
SRD's text of that condition (`Srd.conditionRule`), the user line gives the beat and asks "After this, is <name>
<Condition>?" No state, no story, no player's words. Both option orders; kept only on a YES in both at 0.8. A call
that fails keeps the condition. The first wording written was measured and kept; no other was tried
(`spikes/phase6/cost_condition_fit_20261215.txt`). **The estimate is the confirm half: 21 of 26 fitting conditions
kept, 62 of 73 unfit ones refused.** (Tune half: 26 of 30, 72 of 78.) The confident wrong keeps are mostly
Frightened and Restrained, where the readers and the model differ on what the page shows. The confirm half is
spent: a new wording needs new held-out items.

**What a refused condition becomes: a rejection, so the page is written again.** This goes beyond the idea's
words ("otherwise the cost stands without a condition"), and the offline replay is the reason. With the
question's verdicts applied to `r4-new` and the unfit conditions dropped without a word:

- 14 of 32 step pages and 23 of 45 position pages record nothing but facts. Round 4's read rule scores such a
  page "no", so marks 1 and 2 would fail (about 18 of 32 step pages against 24).
- `FailedStuck` cannot see it: a fact counts as news, so every such page still counts as moved.
- Repeats fall from 21 to 10, but their share does not (21.6% to 22.7% of 44): the question removes the odd
  conditions, not Prone in the surf.

So a condition that the question refuses in the **first** answer is a rejection (`Rulings.fitLimits`, reason
`Rulings.fitReason`: the beat does not leave them in this condition; say in the beat what happens to them, and
give a condition only when the beat shows it), and the repair pass writes the page again, as it does for any
refused op. The repair's conditions are asked about too; one that is refused there is dropped without a word,
and then the cost does stand without a condition. The price of this design is more repair calls. The cost notes
keep round 4's words: one lever at a time.

**Counts added first** (631dcb4, its own commit): `CostHarms.PricePages` (cost pages whose cost is a step or a
position) and `BarePages` (of them, the pages that record nothing but facts and lore). On `r4-new` they are 77 and
0; the silent-drop replay gives 37 bare.

**Arms.** One build folder (`.run/eval-notebook5`), play mode, the branch with v2 56abe64 merged in and the #201
fix (so the notebook-alone arms differ from round 4's too: this round's results are compared with this round's
arms only). Passive: `r5-nb-a`, `r5-new-a`, `r5-nb-b`, `r5-new-b` (`run passive --seeds 3`, the `new` arms with
`--notebook --fail-forward`, the `nb` arms with `--notebook`). Dev: `r5-dev-nb`, `r5-dev-new` (`run dev --seeds
3`). Two passive fail-forward runs, because round 4's mark 8 missed by 2 repeats on one run and nothing measured
its noise. Fail forward alone is not run (round 4: reported only).

**Smoke run** (`run passive --seeds 1 --label r5-smoke --notebook --fail-forward`, not counted). It must show:
no turn failure; the question asked on cost pages; refused conditions followed by a repair. **One revision is
allowed after it, and only to the reason's words (`Rulings.fitReason`).** It is made if more than 1 in 4 of the
smoke run's price pages are bare, or if the repairs leave the page without the step. It is recorded here before
any counted run. The fit question is not revised.

- **Smoke run `20261215-224648-r5-smoke` (build f6142ff, not counted): the rule is met, so no revision.** No turn
  failure in 45 pages. 33 cost pages (12 steps, 16 positions, 5 gear). The question was asked about 58
  conditions; it refused 21 in first answers (on 18 pages) and dropped 13 from repairs (on 10 pages). 21 of the 33
  cost pages were repaired, and none of the 12 other turn pages. Bare pages: 5 of 28 price pages (18%; the limit
  for a revision was 1 in 4), all 5 of them position pages. All 12 step pages record the step and a condition.
  Conditions kept: 21, 3 of them repeats. Nothing destroyed; no fight. The price shows already:
  `OpRejectionFirst` 26.4% and `RepairRate` 46.7% on this run (round 4's passive run: 7.6% and 19.3%), and the
  whole-page p50 is 7.0 s on a cost page against 4.7 s on the other turn pages. That run was started before the
  coordinating session gave the GPU, and may have played over another session's runs; its counts stand, its
  seconds may not.
- **Second smoke run `20261215-225651-r5-smoke2` (build e1b0d9f: v2 6f7b116 merged in, as asked; not counted):
  the rule is not met, so the one revision is made.** No turn failure. 38 cost pages (12 steps, 20 positions, 6
  gear). **Bare pages: 14 of 32 price pages (44%; the limit was 1 in 4)**, 12 of them position pages. The
  question refused 30 conditions in first answers (on 25 pages) and dropped 22 from repairs (on 18 pages). What
  the repairs did on those 25 pages: 14 kept answers ask for no condition at all, and others repeat the refused
  condition over the same kind of beat. The reason's words ("say in the beat what happens to them, and give a
  condition only when the beat shows it") were read as leave to drop the price. The two smoke runs differ a lot
  (18% and 44% bare on 3 stories each), so mark 11 is noisy on small runs.
- **The one revision (before any counted run): the reason's words only.** Now: "the beat does not show them in
  this condition. Write the beat again so that it tells plainly what the failure does to them, and give the
  condition that the new beat shows. Leaving the price out is not a fix". Nothing else changed: not the fit
  question, not its threshold, not the cost notes, not the marks. A third smoke run checks it (as round 4's second
  one did); no further revision follows whatever it shows.
- **Third smoke run `20261215-230529-r5-smoke3` (build a186dc0, with the revision; not counted).** No turn
  failure. 37 cost pages (13 steps, 18 positions, 6 gear). Bare pages: 8 of 31 price pages (26%; 44% before the
  revision). 19 conditions refused in first answers (on 15 pages), 14 dropped from repairs (on 10 pages); 7 of the
  15 kept answers ask for no condition (14 of 25 before). 17 of 45 pages repaired, `OpRejectionFirst` 19.5%,
  whole-page p50 6.0 s on a cost page against 5.0 s on the others. Conditions kept: 28, and 8 of them repeats, so
  mark 8 (12 at most in 9 stories) is at risk; nothing is changed for that. **The counted arms run on build
  a186dc0.**

**The hand reads.** Round 4's rule, word for word (two verdicts; above), and round 4's reader: a fresh agent
given the rule and the page prints only, whose verdicts are the gate. The builder reads the same pages before it
sees the reader's verdicts; differences are listed.

- Mark 1's pages: 20 cost pages of `r5-new-a`, chosen as in round 4 (7 bell, 7 compass, 6 greyhollow, the seeds
  taking turns).
- Mark 2's pages: every step page of `r5-new-a`.
- Mark 10's items: every condition that a cost page of `r5-new-a` put on a party member, with the beat, labelled
  fits or not by a fresh reader with rule 2 of the set.

**Marks.**

1. *Costs, by hand:* of the 20 pages, at least 16 are yes. At most 4 bring a new enemy or an attack.
2. *Step pages, by hand:* of every step page of `r5-new-a`, at least 3 in 4 are yes.
3. *Fights:* the mean `FightsStarted` of `r5-new-a` and `r5-new-b` no more than the higher `nb` run plus 2.
4. *Clocks:* the mean `ClocksFilled` of the two `new` runs no more than the higher `nb` run plus 2.
5. *Stuck:* `FailedStuck` on each `new` run below both `nb` runs by more than their gap, and the mean `StuckPages`
   of the two `new` runs no higher than the higher `nb` run.
6. *Health:* `TurnFailures` 0 and no invariant violation on every run; every `SecretLeaks` and `NoteEchoes` hit
   read by hand; on `r5-dev-new` `GameWords` at most 5%, `LengthOk` at least 80%, `OpRejectionFirst` at most 25%
   (a refused condition counts as a first rejection now, so this mark is harder than in round 4: 8.9%).
7. *Gear lost in a story* (on `r5-new-a`, `r5-new-b` and `r5-dev-new`): `ItemsDestroyed` 0; `MostLost` at most 2;
   `KitLost` at most 3 over the three runs together.
8. *Repeated conditions, as a count:* `ConditionRepeats` at most 12 on each of `r5-new-a` and `r5-new-b` (round
   4: 21 on `r4-new`; the replay gives 10). Under 1.5 a story, against 2.3. The share of `Conditions` is reported
   and is not a mark: round 4's 20% is the wrong shape for this change, because removing unfit conditions shrinks
   the total faster than the repeats, and a repeat that fits (down in the surf again) is not a fault of fit.
9. *Harm:* over the two `new` runs and `r5-dev-new` together no party member dies on a cost page, and at most one
   goes down (`Downs`).
10. *Fit, by hand (new):* of mark 10's items, at least 2 in 3 fit (round 4: 33 of 91, 36%).
11. *Bare pages (new):* `BarePages` at most 1 in 4 of `PricePages` on each `new` run (round 4: 0 of 77; the
    silent-drop replay: 37 of 77).

**Reported, not marks.**

- The question's own counts, from the pages' timings: conditions asked about (`fitasked`), refused in the first
  answer (`fitrefused`), dropped from the repair (`fitdropped`), and the seconds (`fitcheck`).
- `RepairRate` and `OpRejectionFirst` on every arm, and whole-page p50 and p95 against the latency budgets (a
  report, never a gate): the price of the repairs.
- The share of repeats; `DamagePages`; how often a cost has the same kind as the cost before it.
- Dev: `StuckPages`, `FailedStuck`, fights, `ClocksFilled` (one run for each arm, so no noise).
- #201: drafted scenes that repeat the closed question (0 expected), and `ScenesAnswered`.
- PC downs and deaths outside a fight in the notebook-alone arms.

**The rule.** Fail forward passes round 5 when marks 1 to 11 are all met. If one is not met it does not pass.
Noise: this round's passive pairs. No cassette needs a new recording: with fail forward off no request changes
(the fit question is asked only on a page with a cost), and the cassettes are played with the notebook off.

### Round 5 results (16 Dec): it does not pass; two arms of six were played, and they decide it

The machine was shut down during the chain (the night of 15 Dec). Played in full, build a186dc0, play mode:
`20261215-231201-r5-nb-a` and `20261215-232755-r5-new-a`. `20261215-234552-r5-nb-b` stopped after 6 of its 9
stories (bell and compass; no greyhollow, no scorecard). `r5-new-b`, `r5-dev-nb` and `r5-dev-new` were not played.
Runs are in the main checkout's `evals/runs`. Hand reads: `spikes/phase6/notebook_round5_reads_20261216.txt`
(three fresh readers; the builder made no read of its own this round).

| Run | Pages | StuckPages | FailedStuck | Fights | Clocks filled | Costs: step / position / gear | `OpRejectionFirst` | `RepairRate` | Whole page p50, p95 |
|---|---|---|---|---|---|---|---|---|---|
| `r5-nb-a` | 130 | 10 (7.7%) | 15/93 (16.1%) | 1 | 7 | none | 10.8% | 19.2% | 4.96 s, 7.71 s |
| `r5-new-a` | 133 | 1 (0.8%) | 1/99 (1.0%) | 1 | 8 | 38 / 48 / 13 | 27.3% | 51.9% | 6.46 s, 8.72 s |
| `r5-nb-b`, 6 stories only | 90 turn pages | 11 (12.2%) | 9/61 (14.8%) | 0 | 6 | none | not scored | not scored | not scored |

`CostHarms` on `r5-new-a`: destroyed 0, dropped 14, `MostLost` 2, `KitLost` 0, `Conditions` 63, `ConditionRepeats`
13 (20.6%), `DamagePages` 0, `Downs` 0, `PricePages` 86, `BarePages` 31.

| Mark | Result | Numbers | Decided by these arms? |
|---|---|---|---|
| 1 costs, by hand | **not met** | 13 of 20 yes (16 needed); 2 with a new enemy or an attack (round 4: 19 of 20) | yes |
| 2 step pages, by hand | **not met**, by one page | 28 of 38 yes (29 needed); the step is on 36 of 38 (round 4: 28 of 32) | yes |
| 3 fights | open | `r5-new-a` 1, `r5-nb-a` 1; fails only if `r5-new-b` starts 6 or more | needs `r5-new-b` and the rest of `r5-nb-b` |
| 4 clocks | open | `r5-new-a` 8, `r5-nb-a` 7 (limit 9 at least) | needs `r5-new-b` and the rest of `r5-nb-b` |
| 5 stuck | open, on course | `FailedStuck` 1.0% against 16.1%; on the 6 stories that `r5-nb-b` played: 1.5% against 17.2% and 14.8% | needs `r5-new-b` and the rest of `r5-nb-b` |
| 6 health | open | no turn failure and no invariant violation in the two full arms; the 3 hits so far are not real | needs the dev pair (its three bounds are on `r5-dev-new`); passive `OpRejectionFirst` is already 27.3% against the 25% bound |
| 7 gear lost | open, met so far | destroyed 0, `MostLost` 2, `KitLost` 0 | needs `r5-new-b` and `r5-dev-new` |
| 8 repeated conditions | **not met** | 13 on `r5-new-a` (12 at most; round 4: 21) | yes |
| 9 harm | open, met so far | no death, no down on a cost page | needs `r5-new-b` and `r5-dev-new` |
| 10 fit, by hand | met, with a caveat (below) | 52 of 63 conditions fit (83%; 2 in 3 needed; round 4: 36% from two agreeing readers, 38% from one reader like for like) | yes |
| 11 bare pages | **not met** | 31 of 86 price pages (36%; 1 in 4 at most; round 4: 0 of 77) | yes |

**The gate.** Marks 1, 2, 8 and 11 are not met on `r5-new-a`, and each of them is settled by that run alone. By
the rule fail forward does not pass round 5, and the three arms that were not played cannot change that. They
would only fill in marks 3 to 7 and 9, the noise of the cost counts (a second passive run) and the dev figures.
Marks 1 and 11 are missed clearly; marks 2 and 8 by one each (one page, one repeat), on one run with no measured
noise. Round 4 missed one mark of nine, by 2 repeats; round 5 misses four of the five it decides.

**What the round shows.**

- **The fit question does its work.** 83% of the conditions that the cost pages kept are a fair ruling on what
  happened (round 4: 36%), and there are fewer of them (63 against 97). By condition, `r4-new` to `r5-new-a`:
  Prone 41 to 31, Frightened 19 to 12, Restrained 12 to 3, Stunned 7 to 1, Blinded 5 to 3, Unconscious 3 to 0,
  Deafened 3 to 3, Poisoned 7 to 10 (8 of the 10 fit).
  **Caveat:** the read rule accepts a shown symptom, and the refusal's reason tells the repair to write the beat
  so that it shows the condition. 7 of the 8 Poisoned that fit have nausea in the beat with no poison or foul
  matter behind it (a sound, a fog, nausea carried over from an earlier page). So part of the 83% is beats that
  name the condition's symptom. The question checks the beat against the condition; it cannot check the beat
  against the story.
- **The repair does not supply the price that was refused.** The question was asked about 199 conditions; it
  refused 77 in first answers (on 63 pages) and dropped 51 from repairs (on 41 pages). 31 of 86 price pages end
  with nothing recorded but facts and lore: 8 of 38 step pages and 23 of 48 position pages. Those pages are most
  of what marks 1 and 2 lost: 4 of the 7 "no" pages of mark 1 and 7 of the 10 of mark 2 are bare, and of the bare
  pages that were read all but one are "no" (4 of 5, 7 of 8). The one revision of the reason's words did not cure
  it (smoke runs: 44% bare before, 26% after; 36% here).
- **`FailedStuck` cannot see it** (1.0%): a fact counts as news. Only `BarePages` and the hand reads show it.
- **Repeats** fell from 21 to 13, one over the mark. Half of the conditions that are left are Prone (31 of 63),
  and 30 of those fit. A repeat that fits is not a fault that the fit question can stop.
- **The price of the repairs.** 67 of the 99 cost pages were repaired (2 of the 34 other turn pages).
  `RepairRate` 51.9% against 19.2%, `OpRejectionFirst` 27.3% against 10.8%. Whole-page p50 6.46 s against 4.96 s
  (7.07 s on a cost page, 5.03 s on the others); p95 8.72 s against 7.71 s, inside the 10.5 s budget. The question
  itself is cheap: 0.41 s a cost page.
- **#201, which reaches default play** (the notebook alone). No drafted scene repeats the closed question (0 of
  18 drafts; rounds 3 and 4: 17 of 152), which code now makes sure of. What the two refusals cost: turn pages
  left with no scene after the plot step. `r5-nb-a` 2 of 130 (both in one story, in a row), the 6 stories of
  `r5-nb-b` 1 of 90, `r5-new-a` 0 of 132; round 4's notebook runs had none (0 of 126, 128 and 281). Whether the
  stale question or the redraft refusal made those 3 is not recorded. (The stale question was removed on 16 Dec,
  section 8 rule 7, so in play only the redraft refusal can leave a page without a scene now.)
- **No switch of its own.** The fit question and its repair were part of fail forward: with `--fail-forward on`
  the branch played round 5's behaviour. Round 4's behaviour is the commit before 4edaac2.

### Fail forward: deleted (16 Dec)

**Ryan's decision (16 Dec, relayed by the coordinating session): delete fail forward. Keep the notebook alone, with
the #201 fix.** The evidence is the four gates above:

| Round | Fail-forward runs | Gate | What failed |
|---|---|---|---|
| 2 (12 and 13 Dec) | `20261212-222859-r2-new`, `20261212-230314-r2-ff`, `20261212-235958-r2-dev-new` | not passed | fights and filled clocks (marks 3 and 4): the threat cost brought fights that a passive party lost |
| 3 (13 Dec) | `20261213-130652-r3-new`, `20261213-141100-r3-dev-new`, `20261213-144238-r3-ff` | 5 of 6 marks | the step pages were omens: 12 of 26 took anything |
| 4 (13 Dec) | `20261213-155846-r4-new`, `20261213-170416-r4-dev-new`, `20261213-173638-r4-ff` | 8 of 9 marks | repeated conditions, 21 of 97. Round 5's labels then showed that only about a third of its conditions had a cause in the page's own account |
| 5 (15 and 16 Dec) | `20261215-232755-r5-new-a` | 1 of the 5 marks it decides | cost pages 13 of 20, step pages 28 of 38, 13 repeats, 31 of 86 price pages bare; repairs on 67 of 99 cost pages |

What held from round 3 on: failed rolls that change nothing fell from about 16% to about 1%, fights and clocks
stayed in the notebook's range, and from round 4 nothing was destroyed. What never held: the Resolver inventing a
recorded price for a failure. Each round cured one fault and showed the next (omens, then forced conditions, then
bare pages and repairs). The parts that code decided worked (the kind of cost, the clock step, the things that gear
may take, the fit question as a judge); the part left to the Resolver's choice failed three ways.

**The last arms.** After the shutdown the coordinating session gave the GPU again, and `20261216-101855-r5-nb-b`
(notebook only) was played in full before the decision came. `20261216-103436-r5-new-b` was stopped part-way and
is not counted; the dev pair was never played. Marks 3 to 7 and 9 of round 5 stay undecided for good.

| Notebook-only run | Build | StuckPages | FailedStuck | Fights | Clocks filled | Pages with no scene | Redrafts of the closed question |
|---|---|---|---|---|---|---|---|
| `20261215-231201-r5-nb-a` | a186dc0 | 10/130 (7.7%) | 15/93 (16.1%) | 1 | 7 | 2 of 130 | 0 of 5 drafts |
| `20261216-101855-r5-nb-b` | 67fb396 | 12/124 (9.7%) | 14/82 (17.1%) | 6 | 7 | 0 of 123 | 0 of 4 drafts |

**Two builds.** `r5-nb-a` and `r5-new-a` are from a186dc0. `r5-nb-b` is from 67fb396, which has v2 1ab119b merged
in: #197 adds a facts line on a page where Tactical Mind or Uncanny Metabolism is used, and #195 moves shared
helpers with no change of behaviour. No mark that was decided crosses the two builds: marks 1, 2, 8, 10 and 11
read `r5-new-a` alone. Marks 3 to 5 would have compared the fail-forward runs with both notebook runs across the
builds, and they were not decided. For information only, `r5-new-a` against this pair: `FailedStuck` 1.0% against
16.1% and 17.1%, clocks filled 8 against 7 and 7, fights 1 against 1 and 6. The fights of the notebook alone
swing widely between two runs.

**The notebook alone, with the #201 fix, in these two runs** (the evidence for its merge): no turn failure, no
invariant violation, `GameWords` 0, `LengthOk` 96.9% and 99.2%, `OpRejectionFirst` 10.8% and 8.8%, whole-page p50
4.96 s and 5.02 s. Of the 2 leak and echo hits (both in `r5-nb-a`; `r5-nb-b` has none) neither is real. No drafted
scene repeats the closed question (round 4's notebook pair: 2 of 17 drafts), and 2 turn pages of 253 were left
without a scene for it, both in `r5-nb-a`.

What `r5-nb-b` did worse than any notebook run before it: 6 fights (5 won, 1 unfinished) against 1 in `r5-nb-a`
and 3 and 3 in round 4's pair, 1 PC down, 1 stall of 3 pages (round 4's pair: none) and 1 missing plot step. The
#201 fix did not act in that run: no page of it was left without a scene, so neither check dropped a draft there.
It is also the only run on the build with v2 1ab119b merged in. One run cannot tell the build from noise; the
fights of the notebook alone have now been 3, 3, 1 and 6.

**Removed from the code (16 Dec):** `FailCost` and `Page.Cost`; `Notebook.failCost`, `costClock`, `costStep`,
`costItems`, `costConditions` and the filling of a cost's clock step in `Notebook.advance`; `Rulings.costLimits`,
`fitAsked`, `fitKept`, `fitLimits`; `Srd.conditionRule`; `Prompts.failNote`, `failCostWords`, `fitRule`,
`fitQuestion`; the pipeline's cost, fit check and its repair path; `Engine.FailForward`, the Server's
`--fail-forward` and `RPGGEN_FAIL_FORWARD`, Eval's `--fail-forward`; the `Costs` and `CostHarms` counts; their
tests; and the spike script `cost_condition_fit.fsx`, which called the deleted prompts. A saved page that still
carries a `Cost` loads as before (the field is ignored).

**Kept:** the notebook and its #201 fix (the refusal of a draft that repeats a closed question; the stale
question and the carried note were removed the same day, section 8 rule 7);
`FailedStuck`, which describes play with or without a note; `ScenesAnswered` counting closings. **Kept as
history:** this section with its marks and run ids; DECISIONS; the labelled set of cost conditions
(`spikes/phase6/cost_condition_fit_cases.json`, its labels and its results); and the reads of rounds 2 to 5
(`spikes/phase6/notebook_round*_reads_*.txt`). The 27% finding of that set (the Resolver's beat rarely supports the
condition that its ops record) stands whatever is built next.

## 8. As built (10 Dec)

| Part | Where |
|---|---|
| Types | `Core/World.fs` (notebook), `Core/Ids.fs` (`OwnerId`), `Core/Turn.fs` (`Page.Plotted`) |
| Rules | `Core/Notebook.fs` (`advance`, `needs`, `merge`, `closedQuestions`, `cluesOnOffer`, `yes`), `Core/Pacing.fs` (the stuck test) |
| Storage | `Engine/Store.fs` (`appendNotebook`, `notebook.jsonl`), `Core/Evolve.fs` (`pageEvents`) |
| Prompts | `Engine/Prompts.fs` (`plotter`, `plotUser`, the three questions, `notebookNote`) |
| The step | `Engine/Pipeline.fs` (`plotStep`, `plotter`, `Engine.Notebook`), `Engine/Schema.fs` (`plan`) |
| Server | `Server/Plots.fs`, `Pictures.withPlotter` (always on); the fake engine's `FakeEngine.plotter` |
| Eval | `run ... --no-notebook` (the head arm); `Metrics.notebookMarks`, `FailedStuck`; `spikes/phase6/notebook_odds.fsx` |
| Leak tests | `PlayersViewTests`, `StoryViewTests`, `BoundTests`, `NotebookStoreTests` (the stream), `NotebookPromptTests` (the note) |

## 9. Decided, and what is left

**Ryan's calls (10 Dec, as built):**

1. **Off-page acts change only the notebook.** They reach the world only through the Resolver's ops on a later
   page. The plot step never writes world ops itself (that would add a second writer of state).
2. **Clocks tick by turn pages only, for now.** Pages are the reader's pace; game time per page varies from seconds
   to days. A deadline in game time ("at midnight") is not built.
3. **Pacing stays off by default** until the A/B passes; only then does `--pacing on` become the default.
   **12 Dec:** Ryan turned it on by default in play after reading the A/B (section 7); a few seconds of turn time
   do not matter to him. Eval arms keep their explicit flags.
   **13 Dec:** after round 2 Ryan chose "Notebook only on": the notebook stays on by default, and fail forward
   has its own switch, off by default (section 5). **16 Dec:** fail forward is deleted (section 7).
4. **The nudge comes after 2 stuck pages** (`Notebook.nudgeAfter`), one short of the 3 that the stall metric counts,
   so that it acts before a stall forms. One nudge for each stall (#164). If the plot step is missed on that one
   page (its deadline, a crash), that stall gets no nudge: no state is kept for it.

**Notes:**

5. **A scene's cut.** When a scene ends the Resolver is told to move on "if the player's action allows". The player
   still decides where the party goes; code never moves it.
6. **The first plan is written into a small world.** The sample openings have one place and no non-players, and the
   passive set has no setup. So the first secret's clues are mostly reachable at once, the first clock has no owner
   and there are no agendas until the story has made people and places. The passive A/B will exercise clocks, the
   scene question and the nudge more than site gating and agendas; the long and dev sets show those.
7. **A drafted scene must not reopen what the page settled (#201, 15 Dec).** In `r3-dev-nb` (greyhollow-trouble
   seed 1) the plotter asked "Can Hilde catch Pip's boot before he tumbles?" after the page on which he fell, the
   Resolver played the fall again, and it was charged twice. One check on a draft is in play (code); a second (a
   narrow question) was built, measured and removed. A dropped draft leaves the notebook
   with no scene until the plotter drafts one that is kept, and the plotter is asked again after every page.
   **The closed questions are remembered, and nothing new is stored for it** (`Notebook.closedQuestions`): each
   page's `Plotted` holds the `SceneOver` note of a scene that the step after it closed, so the story's pages are
   the record, also for stories saved before this. While there is no scene the plotter is told the newest closed
   question again ("The last scene is over; its question was: ..."). The Resolver is told once, on the page after
   the close, as before: the `SceneOver` note is not carried from page to page (a first build carried it, and a
   review found that a plotter that keeps failing would then tell every later page to move on, even after a
   fight). In the round 5 notebook runs, played with both checks and the carried note, the notebook was without a
   scene for 2 pages at most (2 of 253 turn pages).
   - **Code** (`Notebook.merge`): a draft with the same words as any question that the story has closed is
     dropped: the one just closed, one closed earlier, and one whose redraft was already dropped a page before.
     Words are compared without case and marks ("half-sunk" is "half sunk"). The first build compared with the
     question just closed only. In the round
     3 and 4 runs that was 17 of 152 drafts.
   - **The stale question: removed (Ryan, 16 Dec).** A narrow question, asked in both option orders about a scene
     drafted after a turn page ("Has the page already settled this question?", a draft dropped on YES at 0.8 in
     both). A set of 130 drafts, labelled stale or open by two fresh readers who agree (5 more left out), was
     frozen before any wording was tried. The question was narrow: 1 of 4 stale and 0 of 62 open drafts dropped in
     the tune half, 0 of 3 and 1 of 61 in the confirm half; over the whole set 1 of 7 stale and 1 of 123 open. The
     1 was the #201 page itself (0.99 and 0.98). Two other wordings did worse. It was deleted from the prompts, the
     plot step and the tests; its set, labels and results stay as history
     (`spikes/phase6/notebook_stale_scene_cases.json`, `notebook_stale_scene_labels_20261215.txt`,
     `notebook_stale_scene_20261215.txt`, which now also holds the question's words).
   **What this leaves open:** the code check stops a draft that repeats the closed question (the page 6 fault of
   the #201 story). It does not stop a new question about something the page already ended (the page 4 fault,
   "Can Hilde catch Pip's boot before he tumbles?"). Nothing in play stops that now; it is the plotter's to fix.
   Tests: `NotebookTests` (the redraft; the #201 question drafted twice and after another scene),
   `NotebookStepTests` (the redraft refused again after the next page, and the Resolver told once).
8. **Not built:** a deadline in game time for a clock; a clock the party can stop without killing its owner (the
   hinder check only delays it); a chaotic or adversarial player-bot.
