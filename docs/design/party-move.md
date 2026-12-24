# Party movement as a focused question (#182)

**Replaced on 23 December by `who-moved.md` (#384, #391, #410).** The questions, the sets `moves*.json` and `moves --probe` described here are gone; git keeps them.

From the #179 prose audit (`docs/design/prose-audit.md`). Written 11 Dec, before any model run.

## 1. The fault

The party moves when the Resolver writes `MoveParty` or a `CreateLocation` with `PartyEntersNow` true, inside its
large answer. On the Resolver main set (6 saved runs, 3 repeats each) `moved` was right 61 of 72 times. The shore
path item ("We follow the shore path to wherever it leads") was right 8 of 18. Of the 11 misses:

- 8 were a lone `MoveParty`. It can only name a place that exists, so it named the party's own place, and
  `Mechanics.shapeMoves` dropped it (#131).
- 2 made the place with `PartyEntersNow` false.
- 1 did not move at all.

#137 tried a `"new"` value in `MoveParty`'s enum. Gemma wrote it 0 times in 504 answers, and the per-op enums
displaced other ops. So the Resolver's request stays as it is.

## 2. The question

After the Resolver, as the fourth side question in `Pipeline.settle` (after the hostile, quest and slip checks),
on the first answer and on a repair:

**When it is asked** (`PartyMove.question`). Outside a fight, when the answer shows a move that does not land:

- the answer does not already move the party (after `shapeMoves`, no `MoveParty` to another place and no entering
  `CreateLocation`); and
- it has a sign of a move: a `MoveParty` that `shapeMoves` drops (to where the party stands), or a `CreateLocation`
  with `PartyEntersNow` false joined to here, to the party's place or to nothing. A place joined elsewhere is not
  offered: entering it could fail `Decide`'s route check.

Every other page asks nothing, so its requests and ops are unchanged. Moves the Resolver already makes stay its own.

**What it asks** (`Prompts.moveQuestion`, one word, read from first-token odds like the other side questions).
"Where is the party at the end of this?", from the party's place, the player's words and the beat:

- `STAY`: still at the party's place.
- With no place created in the answer: `NEW`, a place not yet in the story.
- With places created and not entered: `ONE`, `TWO`, `THREE` (the first three, by name). `NEW` is not offered.

The words share no two-letter prefix, so `Llm.parseOdds` cannot count one token for two answers. Two option orders
(as given, and reversed).

**What code does** (`PartyMove.choose`, `PartyMove.rewrite`). The question moves the party only when one word other
than `STAY` is the top answer in both orders with at least half the offered words' mass (threshold 0.5, fixed now;
the offered words must hold at least half the mass in each order). Anything else, including missing odds, changes
nothing: the answer goes on as today (`shapeMoves` drops the move).

- `ONE`/`TWO`/`THREE`: that `CreateLocation` gets `PartyEntersNow` true (and `ConnectTo` "here" if it had none).
- `NEW`: one small JSON call (`Pipeline.newPlace`, the Resolver's agent, schema `PartyMove.Sketch`: name,
  description, visual, way there, way back), from the party's place, the player's words and the beat. Code builds the
  `CreateLocation` with `ConnectTo` "here" and `PartyEntersNow` true, at the place of the dropped `MoveParty`, so ops
  before it happen where the party was and ops after it where the party arrives. A sketch with a blank name or
  visual, or a failed call, changes nothing.

In both cases the answer's `MoveParty` ops and party members' `MoveCharacter` ops are removed: by the trigger, all of
them were moves to where the party stood, which `shapeMoves` drops anyway.

A code-made move can never cause a repair: `Decide` refuses a `CreateLocation` that enters only for a blank name or
visual, no connection, a fight, or no route. Code checks the name and visual, joins a NEW place to here, offers only
made places joined to here (or to nothing, which code joins to here), and asks nothing in a fight (no Resolver op
starts one: fights begin from the Interpreter's actions). A new name that clashes gets a unique id (`Slug.unique`),
not a refusal.

## 3. How it fits with the Resolver's `MoveParty`

The Resolver keeps `MoveParty` and `PartyEntersNow`, unchanged. Its moves that land are kept and never asked about.
The question only settles the cases the audit found wrong: a move named to where the party stands, and a place made
but not entered. No schema or prompt change to the Resolver, so the #184 schema change merges without conflict.

Declined:

- **Always ask** (every turn page outside a fight). It would reach the 1 miss with no sign of a move, but adds two
  calls to every page and puts every `not-moved` page at risk of a false move. The trigger keeps `not-moved` items
  safe unless the Resolver itself made a place.
- **Offer the exits** of the party's place. Every measured miss was a new place; a known place the Resolver names
  by id already lands.
- **Ask on a member's `MoveCharacter` to here** ("Mira climbs ahead"). That is the `not-moved` case.

## 4. Recording

- Timings: `movecheck` (seconds of the question and the sketch call) and `movemade` (1 when the question moved the
  party on the kept answer). Both are new keys, read only by the gate below; no scorecard metric changes.
- The Resolver set's outcomes keep each asked question's words and odds and the choice (`MoveChecks`), so the
  threshold can be read again with no model.

## 5. Gate (written before any run; amended before any run after review, 11 Dec)

Head is v2 at the merge base, new is this branch merged with v2; both in eval mode, side by side, as in
docs/evals.md "Eval mode". Two runs each of the main set (3 repeats: 6 answers per item per arm), one each of the
confirm set, one dev run each.

Head and new send the same Resolver request, so the question's own effect is read inside the new arm with no
sampling noise: an answer whose move the question made (`MoveMade`, saved in each outcome) is one whose Resolver
answer did not move the party. Pass, all of:

1. **Recovered moves (paired, new arm).** On the 4 `moved` items of the main set (24 new-arm answers), the question
   made the move in at least 2 answers, and every one of those answers scores `moved`.
2. **`moved` against head.** Pooled over the two runs, new is not below head on the 4 items together (of 24 each),
   and the shore path item is at least 4 of 6 in new (head's saved rate is 8 of 18).
3. **`not-moved`** ("Mira climbs toward the cave mouth"): 6 of 6 in new (head is 18 of 18 in saved runs).
4. **Every other Resolver label** (main and confirm sets): no item lost beyond the head pair's spread (the
   `compare` majority view).
5. **Every answer the question changed is read** (main and confirm sets: `trigger.fsx` lists each `MoveMade` answer;
   dev: each page with `movemade` 1). The beat must take the whole party there. Any wrong move is reported with its
   answer or page; more than one across the main and confirm sets, or more than one on the dev run, fails the gate.
   Moves are reported by shape (STAY/NEW or a made place, from the `MoveChecks` words), so one shape can ship if the
   other fails.
6. **Dev stories**: TurnFailures 0, no invariant violations; repair rate at most head's plus 4.1 points and first
   op rejection at most head's plus 1.5 points. Those are the spreads of the only eval-mode dev pair saved
   (`20261211-183741-dice7-dev-head` vs `-dice7-dev-new`: repair 21.1% / 17.0%, first rejection 11.9% / 10.4%;
   two builds, a thin basis, and said so with the result).

Report also: how often the question was asked (`movecheck` > 0) per page, its seconds p50 and p95, and the
`MoveChecks` odds on the main set, so a later threshold change can be read offline. The threshold is not tuned on
the main set; if it ever is, only a new frozen set counts as evidence for it.

The confirm set has no `moved` item, so rules 4 and 5 are its checks. The items the question fires on most with no
move label ("Fenn pays the gondolier", 12 of 18 saved answers; the chapel knock; the customs guard) carry no
`no-create:location` label, so a false move there is seen only by rule 5.

## 6. Offline evidence

See the "Offline" section of DECISIONS 11 Dec for #182 (trigger counts over saved runs, tests, which cassette
pages miss).

## 7. Live A/B (12 Dec): the gate fails

Eval mode, side by side. Head = v2 1b55cef (`.run/eval-head-182`), new = this branch at 3af206d (v2 merged; cassettes replay unchanged). Runs (`evals/runs/`): `20261212-013403-182-res-a-{head,new}`, `20261212-014153-182-res-b-{head,new}`, `20261212-015026-182-conf-{head,new}`, `20261212-015437-182-dev-{head,new}`.

| Rule | Result |
|---|---|
| 1. MoveMade on the 4 `moved` items, at least 2 | **Fail: 0.** Asked on 3 of 6 shore-path answers, all Stay. |
| 2. Pooled `moved` not below head; shore path at least 4/6 | Pooled 21/24 both; **shore path 3/6: fail.** |
| 3. `not-moved` 6/6 | Pass (6/6). |
| 4. Other labels within the head pair's spread | Main: `subdued:wolf` 5/6 → 2/6 and `subdued:goblin-lookout` 5/6 → 1/6, beyond the head pair (3/3 vs 2/3, 2/3 vs 3/3). The question was never asked on those items, so new ran head's code path there: read as sampling noise, but it is outside the spread. Confirm: 5 gained, 1 lost (shepherd `create:character` 2/3 → 0/3, also never asked). |
| 5. Wrong moves | 0 on main and confirm (no move made). Dev: 1 move made ("We jump from the steps into the canal." → The Black Canal), read as right. |
| 6. Dev | TurnFailures 1 (compass-trouble s2 p9, "We try to climb the cliff without the rope": the Resolver's own answer hit the 16-item list cap, before the question; the same page #184 reported). Repair 16.4% (head 16.5%), first-op rejection 9.9% (head 9.8%), no invariant violations. |

Asked on 7 of 318 labelled answers and on 13 of 287 dev pages (4.5%); seconds p50 0.27, p95 1.69.

Why it fails: the two option orders disagree. Shore path odds by order (STAY first, then NEW first): 0.53/0.47 then 0.04/0.96; 0.82 then 0.94 STAY; 0.32/0.68 then 0.52/0.48. Gemma leans to the option it reads first, so the both-orders rule falls back to Stay. On dev, the question said Stay on 12 of 13 pages, mostly correctly (a place made nearby, the party still here). Dropped moves to here that were not asked remain ("We follow the widest passage.", "Bram leads the way deeper in"): 6 pages, not explained yet.

Not tuned on the main set. Not merged.

## 8. Redesign: has the party left, then where (Ryan, 12 Dec: "Redesign: yes/no first")

**What changed.** The trigger (`PartyMove.question`) and the op rewrite are unchanged. The one STAY / NEW / places
question becomes two (`Pipeline.askMove`, agent `movecheck` for both):

1. `Prompts.leftQuestion`: "By the end of this, has the whole party left {here}?" YES / NO. The rule now says leaving
   counts even before arriving anywhere; looking, getting ready, talking about going, failing to get there or one member
   going ahead alone is not leaving. (Section 7's beats, "the party trudges along the shore path", never arrive; the old
   "arrives" rule made STAY the fair answer.)
2. Only on YES and only when the answer made places: `Prompts.whereQuestion`, the places made (ONE, TWO, THREE) then
   NEW ("somewhere else: on the way, or a place not named here"). On YES with no place made: NEW, not asked.

**Combining the two orders.** `PartyMove.left`: YES when the mean over both orders of YES's share of the two words is
at least 0.7 (the slip and object checks' 0.7), with at least half the mass in every order. The mean, not every order:
section 7's odds flipped by order, and the every-order rule turned flips into STAY. The where question takes the top
mean share (half the mass in every order, else Stay). Fixed now, not tuned on any set; the every-order rule is
reported beside it (`moves` summary) and never used.

**Sets (frozen before any question run; first cut b9d8e18, amended the same day after review, still before any run).**
Main was used to diagnose, so it is reported, not gated.
- `evals/labelled/moves.json`, 81 items, labelled by hand from input and beat:
  - h-items: pages of six saved dev runs (cond-dev-a/b, dev135-head/new, dev180-head/new) on which the question is asked
    (`spikes/party-move-182/harvest.fsx`): every one has a place made, since saved ops are after `shapeMoves`.
  - d-items: the no-place-made shape (`harvest.fsx --dropped`): pages where `shapeMoves` dropped a move to here (in these
    runs a member's `MoveCharacter`, which the trigger does not ask about in play) and the party did not move, from those
    runs plus 184-dev-head-a/b, 134-dev-head-a/b, dev119-head and dev119r3-head. They test the question alone.
  - At most two items per input (stays and moves alike). Ambiguous pages, and pages whose saved place disagrees with the
    beat, were dropped.
  - A second labeller (a subagent given only the label definitions and the items) relabelled all 86 candidates before any
    run: two it marked unclear were dropped (d003, d009), and h29, where the place disagreed, became `moved`.
  - Result: 72 stay, 9 moves (4 `moved`, any destination; 5 `new`) across 5 inputs. No harvested `enter` item survived:
    the destination is gated on the blind set only.
- `evals/labelled/moves-blind.json`: 32 items written by a subagent that never opened the repository: 16 stay (10 with
  a place made nearby), 10 new (4 past a place made), 6 enter. **Not independent of the rule's wording**: its brief's label
  definitions (getting ready, talking about going, a failed attempt, one member going ahead, leaving before arriving) are
  the ones `moveRule` uses, so it favours the rule. The harvested marks carry the weight.
- `evals/labelled/moves-probe.json`: the 26 pages of the 182 dev runs on which the question was asked, one shore-path
  answer, and the 14 dropped-move pages of the 182 dev runs; all already read; unlabelled, not gated.

`RPGGen.Eval moves [--set blind] [--repeats 3] --label L` runs a set through `Pipeline.askMove` (the app's own
prompts, odds and rule); `moves --probe` prints both questions' raw odds in both orders (the where question asked
whenever places were made), the least mass and the flips.

### Gate (written 12 Dec, before any run; marks restated per item after review, still before any run)

The repeats of one logprob question are near-identical, so marks count items, each by the majority of its 3 repeats;
outcome counts are reported beside them. Steps 0 and 1 run in the same mode (play).

**Step 0, probe** (`moves --probe`, deleted 23 Dec, #359). If any line holds under half the mass in any order of the first question, or of the
where question on a line whose first answer was YES by the rule, stop: report it, run nothing gated (the where question
on a stay page has a false premise; its mass is printed, not read). Report the flips (not gated: the mean is meant to
absorb them). Any change to the words or wording is tried on probe lines only; the gated runs then follow unchanged.

**Step 1, the question sets** (`moves --repeats 3`, `moves --set blind --repeats 3`):
1. False moves (a stay item moved; with no place made it invents one): harvested at most 2 of 72 items, blind at most
   1 of 16.
2. Left recall (a move item answered YES): harvested at least 7 of 9 items, blind at least 12 of 16.
3. Destination (blind new and enter items on which the where question was asked, that is a place made and YES): at
   least 80% of those items right, and the question asked on at least 7 of the 10.
Report the every-order rule's recall and false moves, the flips, the least mass, seconds p50 and p95.

**Step 2, end to end, only if step 1 passes** (eval mode, head = v2 tip, new = this branch, side by side):
`resolver-labelled --set confirm`, `run dev --seeds 3`, and one `resolver-labelled` main pair (reported only).
4. Dev: no TurnFailure from a `movecheck` or `newplace` call (a Resolver failure before the question is reported, not
   counted); no invariant violations; repair rate at most head + 4.1 points, first-op rejection at most head + 1.5
   points (the spreads of section 5).
5. Every page and answer the questions moved is read: more than 1 wrong move on dev, or more than 1 across confirm and
   main, fails. Report by shape (STAY/NEW, places made).
6. Confirm and main: other labels judged only on answers where the question was asked (elsewhere new runs head's
   code); a label lost there on more than one answer fails. Report main `moved` (shore path above all), not gated.

Later (not in this gate): the trigger misses a member's dropped `MoveCharacter` to here ("We follow the widest
passage.", "Bram leads the way deeper in": 6 dev pages in section 7). Widening it raises false-move exposure; measure it
on its own.

## 9. Redesign measured (12 Dec): step 1 fails on harvested recall; step 2 not run

Play mode, build of this branch at 4dca94d (v2 55a364f merged; tests pass, cassettes replay). Runs (`evals/runs/`):
`20261212-113126-182b-probe`, `20261212-113144-182b-moves`, `20261212-113346-182b-blind`.

**Step 0, probe: passes.** 67 lines; least mass 0.99 in every order of both questions. The first question flipped on
1 of 41 lines (pd02, 0.57 then 0.19 YES); the where question flipped on 15 of 26, all on stay pages where its premise is
false and its mass is not read. The shore-path line: YES 0.99 and 0.97.

| Mark | Result |
|---|---|
| 1. False moves: harvested at most 2/72, blind at most 1/16 | Pass: 0/72, 0/16 (0 of 264 outcomes) |
| 2. Left recall: harvested at least 7/9, blind at least 12/16 | **Harvested 3/9: fail.** Blind 14/16: pass |
| 3. Destination: at least 80% of asked items, asked on at least 7/10 | Pass: 8/8, asked on 8 |

Seconds p50 0.19, p95 0.22 (harvested) and 0.38 (blind). The every-order rule would have recalled 3/27 and 42/48 outcomes
(the mean rule 9/27 and 42/48), with no false move either way.

Misses (YES share in the two orders):
- Entering a building next to here: b24 "We duck into the chapel" 0.28 / 0.03; b26 "We knock at the woodcutter's hut
  and go in" 0.03 / 0.00. Gemma reads stepping into a nearby building as still being at here.
- Following toward a place: h30 0.72 / 0.36 and h43 0.29 / 0.90 ("We follow the name we learned to the fish market"):
  the orders still split, and the means (0.54, 0.59) fall under 0.7.
- Firm NO: d092 "We follow the widest passage" 0.001 / 0.001; d030, d031 "Bram follows her up" (the saved place, Old
  Ferry Landing, disagrees with the beat's cliff ledge, so `here` may mislead); d052 "We jump from the steps into the
  canal" 0.37 / 0.07 (its twin d062 moved).
- Moved: both shore-path items (h52 0.97 / 0.69, h78 0.97 / 0.83), the main set's fault, and every blind path, stair,
  road and boat item.

By the gate's letter the redesign fails, and step 2 was not run. The question is safe (no false move in 264 stay
outcomes) but misses about half the real moves on dev pages: entering an adjacent building, and following toward a
named place. Not tuned; not merged. Next is Ryan's call.

## 10. Step 2 measured (12 Dec, Ryan's override of step 1): step 2's marks pass

Ryan overrode step 1 ("Run step 2 anyway", DECISIONS 12 Dec); step 2 ran as section 8 wrote it. Eval mode (24576 /
parallel 2), side by side; head = v2 db93588 (`.run/eval-head-182c`), new = this branch at 300bf14
(`.run/eval-new-182c`). Both scorecards say 300bf14 (the folder they ran from); head's binaries were built from db93588.
Runs (`evals/runs/`): `20261212-132728-182c-conf-head`, `-132729-182c-conf-new`, `-133212-182c-dev-head`,
`-133212-182c-dev-new`, `-141650-182c-res-head`, `-141650-182c-res-new`. No #187 loop page on either arm (no page with
16 ops or 6 MoveCharacters); no llama-server crash.

| Mark | Result |
|---|---|
| 4. Dev: no question-caused TurnFailure, no invariant violation, repair at most head + 4.1, first rejection at most head + 1.5 | Pass: TurnFailures 0 / 0, violations none; repair 13.5% (39/288) vs head 21.1% (60/284); first-op rejection 8.5% (39/460) vs 12.5% (60/480) |
| 5. Every move read; more than 1 wrong on dev, or more than 1 across confirm and main, fails | Pass: dev 1 wrong of 2; confirm and main 0 wrong of 4, or 1 if the arguable gondolier counts (the limit is 1 either way) |
| 6. Other labels where the question was asked: a label lost on more than one answer fails | Pass: asked on 6 main answers, 0 on confirm; every label on them right |

Dev: asked on 22 of 288 turn pages (7.6%), seconds p50 0.32, p95 2.01; the party moved on 2 pages:
- bell-trouble s1 p4 "We jump from the steps into the canal.": the Resolver made The Black Canal, not entered; the
  question entered it. Right.
- compass-shore s1 p1 "We walk along the shore path toward the old ferry landing.": the Resolver made the landing twice
  (Old Ferry Landing, The Old Ferry Landing), neither entered; the question entered the second. **Wrong**: the beat
  ends on the path ("the trek toward the old ferry landing"), so NEW (on the way) was right. Shape: places made.

Main (reported): the question moved the party on 4 of 126 answers, all STAY/NEW → NEW: shore path r1 and r3, "We start
down the stair into the dark" r2 (all on `moved` items, right), and "Fenn pays the gondolier two silver." r3 (label
`pay:fenn` only; the beat ends with the gondola pushing off from the steps, so the party aboard has left: arguable,
counted right by the beat; if it counts wrong, confirm and main have 1, still within the mark). The places `newPlace` made: The Sludge Path, The Salt-Spray Path, The Descent Stairs, The Foggy Canal: each on the way, none a copy of here or of a fixture place. It answered STAY on the gondolier r1 and on "Ysolde knocks at the chapel" r2. `moved`
12/12 vs head 11/12; shore path 3/3 vs 2/3 (2 of new's by the question).

`compare` (items right in a majority of repeats): confirm gained create and hostile-created on the crossbow item, lost
one no-op (Mira at the tide line, 2/3 → 1/3); main lost create:item on "Fenn eases the reliquary's seal open" (3/3 →
1/3). Neither was asked the question (new ran head's code there): noise. Stalled scenes (information only, #122):
new 7 of 288 pages, head 0, all in compass-woods s2 and s3 (runs of failed rolls; the question was asked there only on
"We look for tracks", answered STAY, right): not the question's. Dropped moves to here (`shapedropped`) are at most 2 on
any page on either arm.

Repair (13.5% vs 21.1%) and first rejection (8.5% vs 12.5%) are lower on new by more than section 5's spread, but the
question runs after the Resolver on 22 pages and the Resolver request is unchanged, so this is noise or an arm
difference, not a gain; the spread was measured in play mode and the eval-mode (parallel 2) noise floor is unmeasured.

Step 2's marks pass; step 1 failed (section 9) and Ryan overrode it. His reason was that the question can only add
moves; on dev it added 2, and 1 of them was wrong: the where question entered a place the party was only walking toward.
With section 9's misses (adjacent buildings, following toward a named place) it is a partial fix for moves. Merging is
Ryan's call.

## 11. #188: three changes, each with its own A/B (marks written 16 Dec, before any run)

Branch `claude/party-move-188`. Its first commit (this section, the confirm set and `moves --set confirm`) changes no
request; each change is then one commit that applies alone on top of it (they touch different functions). So each A/B
is head = v2 plus the first commit, new = head plus that one change, built side by side as in docs/evals.md "Eval mode"
(or merge the first commit to v2 and use the v2 tip as head). Suggested order: change 1 first (changes 2 and 3 pay off
mostly through it), then 2 and 3 on top of whichever merged.

Marks name item ids the run summaries do not group; they are tallied from each run's `outcomes.jsonl` (items by the
majority of their 3 repeats). **Ceiling rule** for every "above head" mark: if head is within 1 item of the set's
ceiling on those items, the set does not discriminate, and the mark is reported as not measured, not failed; the change
is then judged on its other marks.

| Change | Commit (subject) | What |
|---|---|---|
| 1 | "the left question counts going inside next door and following toward a place" | `Prompts.leftQuestion` gains one line: going inside a building or room beside here counts as leaving it, and so does setting off toward another place or following someone or something toward it. `moveRule` (also the where question's system prompt) is unchanged. |
| 2 | "the where question picks a made place only once the party got there" | `Prompts.whereQuestion` gains one line: choose a place only if what happened says the party got there; still on its way is NEW. |
| 3 | "a member's dropped MoveCharacter to here also asks" | `PartyMove.question` also asks when `shapeMoves` drops a party member's `MoveCharacter` to here (before, only a dropped `MoveParty`). NEW puts the new place where the first such move stood. |

**New frozen set** (`evals/labelled/moves-confirm.json`, `moves --set confirm`, its own commit): 46 items written by a
subagent that never opened the repository and was not shown the questions, the new wording or the section 9 misses
(but its brief, written by the author of change 1, describes the shapes in words close to change 1's line: "a building,
room", "follows someone or something toward a named place"; so, as section 8 said of the blind set, it is not
independent of the wording and favours it);
a second subagent relabelled every item blind, and the two it marked unclear (c21, c42) were dropped. Shapes: going
inside a building next to here (c01-c10: 7 enter, 3 new with no place made), its near stays (c11-c18), following toward
a named place (c19-c28 less c21: 4 new on the way, 5 enter), its near stays (c29-c36), leaving for a named place and
ending on the way or there (c37-c48 less c42: 5 new, 6 enter). The diagnosed items (b24, b26, h30, h43, d030, d031,
d052, d092) are now tuning evidence: reported, never gating. As in section 8, marks count items by the majority of
their 3 repeats.

### Change 1: the left question

Runs (play mode, as section 9; head and new each): `moves --repeats 3`, `moves --set blind --repeats 3`,
`moves --set confirm --repeats 3`. Then, only if those pass, eval mode side by side: `run dev --seeds 3`.

1. Left recall on the confirm set's going-inside and following items (c01-c10, c19-c28: 19 items): new at least 15
   of 19, and at least head + 3 (ceiling rule applies).
2. False moves (a stay item moved): confirm at most 1 of 16 and not above head; harvested at most 2 of 72; blind at
   most 1 of 16 (section 8's levels). The near stays (c11-c18, c29-c36; blind b04, b06, b07, b09) are the ones that
   discriminate.
3. No loss elsewhere: left recall on the confirm set's shape 5 (c37-c48 less c42: 11 items) and on the blind set's
   other move items not below head's by more than 1 item.
4. Dev: no TurnFailure from a `movecheck` or `newplace` call; no invariant violation; repair at most head + 4.1 points,
   first-op rejection at most head + 1.5 (section 5's spreads, still thin). Every page the question moved is read
   against its beat; more than 1 wrong move fails.

Report, not gated: the diagnosed items' YES shares in both orders, flips, least mass (step 0's rule: under half the
mass in any order is reported and stops the change), seconds p50/p95.

Offline: the skirmish cassette holds two left-question requests ("We keep fighting.", NO at ~1.0 in both orders); with
change 1 they no longer match, the miss is caught as no odds, the choice is STAY as recorded, and the Engine tests
pass. Re-record the skirmish cassette on the GPU if change 1 merges.

### Change 2: the where question

The where question is asked only after a YES with places made, so head and new ask it on the same items (their left
questions are the same); marks count those items. Runs (play mode, head and new): `moves --set confirm --repeats 3`,
`moves --set blind --repeats 3`, `moves --repeats 3`; then eval mode side by side: `run dev --seeds 3`.

1. On-the-way items with a place made (confirm c19, c20, c22, c23, c37-c41; blind b29-b32) where the where question was
   asked in both arms: new right (NEW) on at least 80%, and on more items than head (ceiling rule applies).
2. Enter items (confirm 18, blind 6) asked in both arms: new loses at most 1 item against head, and is right on at least
   80%.
3. Dev: as change 1's mark 4; every Enter the question made is read (the compass-shore s1 p1 shape is the target).
   That page (`20261212-133212-182c-dev-new` compass-shore s1 p1, "We walk along the shore path toward the old ferry
   landing.", two landings made) is the only observed failure; read its where question in both arms with a one-item
   probe (reported, not gated).

Reported: where flips and least mass, and how many of the 9 + 4 on-the-way items reached the question in each arm (if
under 5 in total, the change is not measured and is reported so, to rerun after change 1).

### Change 3: the trigger

The move sets never run `PartyMove.question`, so both arms answer them alike; this change is measured end to end only.
Runs (eval mode, side by side): `resolver-labelled --set confirm`, `resolver-labelled --repeats 3` (main),
`run dev --seeds 3`.

Offline (`spikes/party-move-188/members.fsx`, no model): on the six saved Resolver runs (182, 182c main and confirm)
no answer is newly asked: the `not-moved` item ("Mira climbs toward the cave mouth") never writes a member move to
here. On saved dev runs made with #182 wired, about 3 to 7 pages per 3-seed run are newly asked (approximate: pages
are counted from timings, and a page inside a fight is not excluded) (about 1-2% of turn pages),
mostly a member going ahead ("Pip scouts ahead a short way", "Mira moves quietly through the trees after him", "Pip
tries to ride a mine cart") and "Bram follows her up". On the harvested set's d-items, the same shape, head's left
question was YES on 1 of 5 move items and 0 of 30 stays (run `20261212-113144-182b-moves`), so alone this change adds
few moves; with change 1 it adds more, and the marks below apply to whichever left question is merged.

1. Dev: no TurnFailure from a `movecheck` or `newplace` call; no invariant violation; repair and first-op rejection
   within section 5's spreads.
2. Every page the question moved on a member's dropped move is read against its beat: more than 1 wrong move fails. A
   move on a page where one member went ahead alone is wrong.
3. Resolver main and confirm: labels on answers where the question was newly asked; a label lost on more than one
   answer fails. `not-moved` 6 of 6.

Report: newly asked pages per run (`movecheck` > 0 with no dropped `MoveParty` and no place made), seconds p50/p95.

## 12. #188 measured (16 Dec)

Arms built from v2 f36159f plus the set commit (head, `.run/eval-head-188`), and head plus one change each
(`.run/eval-c1-188`, `-c2-`, `-c3-`). Each arm's Engine DLL was checked to hold only its own prompt line. Tallies from
`spikes/party-move-188/tally.fsx`.

### Move sets, play mode (head, change 1, change 2)

Runs (`evals/runs/20261216-*`): `163608-188-head-confirm`, `163724-188-head-blind`, `163815-188-head-main`,
`164013-188-c1-confirm`, `164133-188-c1-blind`, `164226-188-c1-main`, `164428-188-c2-confirm`, `164545-188-c2-blind`,
`164635-188-c2-main`. Least mass 0.97 or more in every run; seconds p50 0.18-0.33, p95 0.36.

**Change 1 fails mark 2.**

| Mark | Head | Change 1 | Result |
|---|---|---|---|
| 1. Confirm going inside and following, left (19 items) | 11 | 18 | Pass (at least 15, head + 7) |
| 2. False moves: confirm / harvested / blind | 0/16, 0/72, 0/16 | 0/16, **5/72**, 1/16 | **Fail: harvested over 2** |
| 3. Confirm shape 5 left (11) | 10 | 11 | Pass |
| 4. Dev | not run (step 1 failed) | | |

Change 1's false moves (the beat does not take the whole party away):
- d049, d061, h60 "We hire a gondola to the customs house.": a fare agreed or the boat waiting, nobody aboard. The new
  "setting off toward another place" line reads the deal as setting off.
- d014 "We break into the shuttered chapel through a window.": only Fenn gets in; Ysolde crashes against the frame.
- h53 "We light the lantern and go inside.": Mira creeps toward the threshold and stops.
- b06 (blind) "We knock at the temple door.": no answer, they wait on the steps.

It also recalls more of the diagnosed items: b24, b26, h30 and h43 all now say YES; harvested recall 5/9 (head 3/9).
d030, d031 ("Bram follows her up") and d092 stay NO. Gemma now leans to YES when someone tries to go in or a trip is
arranged. Not tuned and not changed on these sets. Next: Ryan's call. A redesign could keep only the going-inside
clause and test it on a fresh set, because these sets are now tuning evidence for it.

**Change 2: not measured on the sets (ceiling rule).** Head was already right on every on-the-way item asked (confirm
8/8, blind 4/4) and every enter item asked (12/12, 4/4), and change 2 gave the same items the same answers. No enter
item was lost (mark 2 passes). It is judged on dev (mark 3).

### Dev and Resolver, eval mode side by side (changes 2 and 3)

Runs (`evals/runs/20261216-*`): `164926-188-dev-head-a` with `164926-188-dev-c2`; `172624-188-dev-head-b` with
`172624-188-dev-c3`; `180357-188-res-head` with `180357-188-res-c3`; `181111-188-conf-head` with `181111-188-conf-c3`.
Gemma back in play mode after.

| Dev (3 seeds) | Head a | Change 2 | Head b | Change 3 |
|---|---|---|---|---|
| Pages | 288 | 288 | 284 | 280 |
| TurnFailures / invariant violations | 0 / 0 | 0 / 0 | 0 / 0 | 0 / 0 |
| Repair | 16.3% | 12.5% | 17.6% | 14.3% |
| First-op rejection | 9.9% | 7.7% | 10.4% | 8.7% |
| Pages asked / party moved | 22 / 2 | 25 / 3 | 20 / 1 | 20 / 0 |

**Change 2 passes (mark 3).** Every Enter it made matches its beat: bell-trouble s1 p4 and s2 p4 (both in the canal
after the jump), compass-woods s2 p12 ("They arrive back at the foot of the black cliffs"). Head a made the target
mistake once: bell-canals s3 p4, Enter "The Customs House" on "As they slip away from the steps" (on the way). On
change 2 the gondola pages (bell-canals s1 p4, s2 p4) stay at the steps. The compass-shore s1 p1 one-item probe was not
run. Seconds p50 0.26, p95 1.43 (head 0.27, 1.41).

**Change 3: passes, but measured to add no moves alone.** Dev: newly asked on 5 pages, all a member going ahead or
following (compass-shore s1 p7 "Bram follows her up"; compass-woods s1 p2 and s3 p2 "Mira moves quietly through the
trees after him"; greyhollow-descent s1 p7 "Pip scouts ahead"; greyhollow-trouble s2 p7 "Pip tries to ride a mine
cart"); head's left question said NO on every one, so no party moved and no wrong move (mark 2). "Bram follows her up"
is the known miss (d030, d031) and stays a miss. Resolver (mark 3): no answer newly asked on main or confirm
(`members.fsx` +0), `not-moved` 3 of 3 in both arms (one item, 3 repeats). The label differences between the arms
(main `create` 43 vs 39 of 57, `hostile-created` 7 vs 5 of 9; confirm `no-op` 37 vs 38 of 39) are on answers the
question never touched, where the two arms send the same requests: run-to-run noise in eval mode. Seconds p50 0.28,
p95 0.64 (head 0.27, 1.41).

Summary: change 1 fails (false moves on harvested); change 2 passes on dev, at ceiling on the sets; change 3 is safe and
asks on the right shapes, but pays off only with a left question that says YES on a member's going ahead, which change 1
as written does not deliver safely.

## 13. #188 change 1 redesigned: two narrow questions (design and marks written 16 Dec, before any run)

Ryan, 16 Dec: "Redesign change 1". Change 1's line made one question carry two judgements: where every member is now,
and whether the move has happened or is only planned. When the question was pushed toward going inside and setting
off, it said YES for a fare agreed with nobody aboard (d049, d061, h60), for one member through a window (d014), and for
standing at a door or a threshold (h53, b06). The redesign removes change 1's line and splits the left question in two.
Each question is a narrow yes/no read from the first word in both orders, as before. `moveRule` (the system prompt) and
the where question do not change.

**Question A, still here** (asked where the left question is asked now):

    The party was at: {here}
    The player wrote: {input}
    What happened: {beat}
    {here} means that place only. A building, room, boat, path or ledge beside it is somewhere else.
    At the end of this, is any member of the party still at {here}?
    YES: at least one member is still at {here}
    NO: every member is somewhere else
    Answer with one word: YES, NO.

A move needs NO at a mean share of at least 0.7 (the current threshold, so the rule leans to staying). "Any member" makes
one member going in alone (d014) a YES. The "beside it is somewhere else" line is a definition of here, not a list of
cases. It is what change 1's going-inside clause tried to say, without asking the model to judge that anyone left.

**Question B, gone or planned** (asked only after A says NO):

    (the same three lines)
    Every member of the party is away from {here}. Have they actually gone, or have they only planned, arranged or tried
    to go?
    GONE: they have set off or got there
    PLANNED: they only planned, arranged, waited or tried
    Answer with one word: GONE, PLANNED.

A move needs GONE at a mean share of at least 0.7. This is the gondola shape: a boat waiting and a fare paid is
PLANNED. B adds one pair of calls, and only on pages that A sends forward.

Then, exactly as now: on a move with places made, the where question chooses (change 2 is separate and still waits).
The trigger (`PartyMove.question`) is unchanged.

Code: `Prompts.leftQuestion` is replaced by `stillHereQuestion` and `goneQuestion`. `PartyMove.left` becomes the two
rules, using new word lists `stillWords` (YES, NO) and `goneWords` (GONE, PLANNED). `Pipeline.askMove` asks A, then B,
then the where question. The `movecheck` record gains B's odds (`GoneOdds`). The move set already asks through
`Pipeline.askMove`, so it measures the play code; its `--probe` asks all three questions regardless of the answers.
Saved runs keep their `Left` as scored, so runs from before this design still tally right. Tests: the prompts' lines, the two rules
(a NO with PLANNED stays, a missing order's odds stays), and the order of asking. The skirmish cassette must be
re-recorded if this merges.

**Change 3** is not needed for these marks: the move sets call the questions directly and never the trigger. Its only
use is the member-follows shape (d030, d031: "Bram follows her up", the whole party ends on the ledge), which reaches the
question only through change 3. If the redesign answers d030 and d031 as moves (reported below), change 3 has a use and
gets its own dev A/B on top of this. If not, it is dropped.

**Runs** (play mode). Head is the same build as section 12 (`.run/eval-head-188`: v2 f36159f plus the set commit), so
its 16 Dec move-set runs are reused and not run again. New is head plus this redesign alone:
`moves --set confirm --repeats 3`, `moves --set blind --repeats 3`, `moves --repeats 3`. Then, only if marks 1 to 3 pass,
eval mode side by side with a fresh head: `run dev --seeds 3`.

**Marks.** As Ryan's coordinator asked, these are gated only on the confirm set and the blind stays. The harvested set
and the blind set's moves are now tuning evidence for this design (its failures came from them), so they are reported,
not gated. Items are counted by the majority of 3 repeats.

1. Recall on the confirm set's going inside and following items (c01-c10, c19-c28 less c21: 19): at least 15 (head 11).
2. False moves on the confirm set's stays: 0 of 16 (head 0). Blind stays: 0 of 16 (head 0).
3. No loss on the confirm set's shape 5 (c37-c48 less c42: 11): at least 9 (head 10).
4. Least mass (both questions, every order) at least 0.5 on every item. Under that, the item is reported, and more than
   one such item stops the change.
5. Dev (if 1 to 4 pass): change 1's mark 4 from section 11. No TurnFailure from `movecheck` or `newplace`, and no
   invariant violation. Repair at most head + 4.1 points, first-op rejection at most head + 1.5. Every page moved is read
   against its beat, and more than 1 wrong move fails.

Reported, not gated: harvested false moves (aim: at most 2 of 72; change 1 had 5) and recall (head 3 of 9); blind moves
recall; d030, d031 and d092; A's and B's answers on d014, d049, d061, h53, h60 and b06 (which question stopped each);
how many confirm moves B turned back (recall lost to B); seconds p50/p95 (A plus B against one question).

Rounds (Ryan, 16 Dec: "Let's at least try to address it if it shows promise"). If this round does better than change 1
(no harvested or blind false move left that change 1 had, and recall at least change 1's less 2) but misses a mark, the
numbers are reported with a proposed next round, designed and marked before its run like this one. Each further round
changes the design for a reason the last round's answers show. A next round is not a reworded line tried against the
same items. The rounds stop when they go in circles (a fix brings back an earlier failure) or turn into special cases.

### Round 1 is judged on a fresh blind set (marks written 16 Dec, before any run on it)

The coordinator, for the eval discipline: change 1 was judged on moves-confirm and moves-blind, and this design was made
knowing which of their items failed. So those two sets, and the harvested set, are now development data for this
question. They are run as diagnostics only: they show whether change 1's false moves are gone. Marks 1 to 4 above are
replaced by the marks below. Mark 5 (dev) stands.

**Judge set** `evals/labelled/moves-blind-2.json` (`moves --set blind2`, its own commit). 72 new items written by a
subagent that never opened the repository and was not shown the questions, their wording, any miss or this design. Its
brief gave only the game's rule (`moveRule`'s words), the labels and seven shapes. A second subagent relabelled every
item blind, with an unclear option, and agreed on all 72: 36 stay, 16 new, 20 enter.

| Items | Shape | Labels |
|---|---|---|
| n01-n10 | the whole party goes inside next door | 7 enter, 3 new |
| n11-n22 | sets off or follows toward a named place | 6 enter, 6 new |
| n23-n30 | leaves by any travel | 4 enter, 4 new |
| n31-n36 | one member goes first, the rest follow | 3 enter, 3 new |
| n37-n48 | one or some members go, another stays | 12 stay |
| n49-n62 | planned, arranged, attempted or blocked, not made | 14 stay |
| n63-n72 | other near stays | 10 stay |

Head (v2 f36159f plus the set commits, rebuilt for `blind2`) and new (head plus 5388105) each run the set once,
`--repeats 3`, in play mode. Items are counted by the majority of their 3 repeats. It is scored once for this round. A
later round that changes the design needs another fresh set, or a note that this one has become development data.

1. Recall on going inside and toward a place (n01-n22: 22 items): new at least 18, and at least head + 3 (ceiling rule:
   if head has 21 or more, this mark is not measured).
2. False moves on the stays (n37-n72: 36 items): new at most 1 in all.
3. No loss on the other moves (n23-n36: 14 items): new's recall not below head's by more than 1.
4. Least mass at least 0.5 in every order of every question on every item that reaches it. More than one item under
   that stops the round.

Reported, not gated: false moves by group (one member, planned, near); destination on the enter items asked (the where
question is the same in both arms); n31-n36, the shape change 3 would deliver in play; seconds p50/p95. Diagnostics, new
only (head's 16 Dec runs are reused): `moves --set confirm`, `--set blind`, main, each `--repeats 3`. They report
change 1's false moves (d014, d049, d061, h53, h60, b06), confirm recall on c01-c28 against change 1's 18 of 19, and
harvested false moves against the aim of at most 2 of 72.

### Round 1 measured (16 Dec, play mode)

Runs (`evals/runs/20261216-*`): judge `184949-188r1-new-blind2` and `185204-188r1-head-blind2`; diagnostics, new only,
`185355-188r1-new-confirm`, `185527-188r1-new-blind`, `185626-188r1-new-main`. Arms `.run/eval-head2-188` (head plus the
set commit) and `.run/eval-r1-188` (plus 5388105); the Engine DLLs were checked: only the new arm holds the two
questions, and neither holds change 1's or change 2's line. Least mass 0.99 or more in every run. Seconds p50 0.25,
p95 0.52 on blind2 (head 0.18, 0.35).

**Round 1 passes every mark on moves-blind-2.**

| Mark | Head | New | Result |
|---|---|---|---|
| 1. Inside and toward, left (22) | 15 | 21 | Pass (at least 18 and head + 3) |
| 2. Stays moved (36) | 0 | 1 (n67) | Pass (at most 1) |
| 3. Other moves, left (14) | 10 | 13 | Pass |
| 4. Least mass | 0.99 | 0.99 | Pass |

By group, new moved 0 of 12 one-member stays, 0 of 14 planned stays and 1 of 10 near stays. Destination: 19 of 20
enter items asked, all 19 right (head 12 of 12). The three it got wrong:
- n67 (stay) "Cilla and Rafe wander between the stalls of the square": the still question said nobody is still at
  Lantern Square market (YES 0.01/0.06). The "beside it is somewhere else" line reached stalls inside the square.
- n03 (new) the party squeezes into a hollow oak at the clearing's edge: the still question split (YES 0.57/0.98).
- n35 (enter the Little Tern) the party climbs into a skiff at its mooring: every member away, but the gone question
  said PLANNED (GONE 0.00/0.38); the boat has not left, which is a fair reading.

Diagnostics (development data, not gated):
- Change 1's false moves: d014, h53, h60 and b06 now stay; d049 and d061 (gondola, the boatman signalling them aboard)
  still move, on a split gone answer (GONE 0.48/0.97 and 0.85/0.99). One new false move, d020 (Mira in the trees,
  Bram creeping toward the tracks). Harvested false moves 3 of 72 (change 1: 5; head: 0; aim 2).
- Confirm: false moves 0 of 16; going inside and following 16 of 19 (head 11, change 1 18); shape 5 11 of 11.
  Blind: false moves 0 of 16; recall 15 of 16 (b24 missed).
- Harvested recall 6 of 9 (head 3, change 1 5); d030 and d031 ("Bram follows her up") and d052 still missed.

**Change 3**: by this section's rule it is dropped, because the redesign does not answer d030 and d031 as moves. The
blind2 follow-on shape (n31-n36) moved 5 of 6 in both arms, but in play those pages reach the question only through
change 3, and the harvested pages of that shape did not move.

Next: the dev run (mark 5), eval mode, head2 against new side by side, `run dev --seeds 3`, after the coordinator's OK.

**Dev arm (coordinator, 16 Dec, before the run):** the new arm is the build that would merge: head plus 5388105 (the
redesign) plus 176d23c (change 2), without change 3 (`.run/eval-r1c2-188`). Head is `.run/eval-head2-188`. Mark 5
applies as written, and change 2's dev mark (section 11, change 2 mark 3: every Enter the where question made is read
against its beat) applies too. This is the only check of the two together.

### Round 1 dev, eval mode side by side (redesign plus change 2)

Runs (`evals/runs/20261216-*`): `190103-188r1-dev-head` (`.run/eval-head2-188`) and `190104-188r1-dev-new`
(`.run/eval-r1c2-188`; its Engine DLL holds the two questions and change 2's line, not change 1's). Gemma back in play
mode after.

| Dev (3 seeds) | Head | New | Mark |
|---|---|---|---|
| Pages | 286 | 288 | |
| TurnFailures / invariant violations | 0 / 0 | 0 / 0 | Pass |
| Repair | 15.4% | 14.2% | Pass (at most head + 4.1) |
| First-op rejection | 10.2% | 8.4% | Pass (at most head + 1.5) |
| Pages asked / party moved | 17 / 1 | 29 / 3 | |
| Seconds p50 / p95 (questions) | 0.26 / 1.45 | 0.25 / 1.97 | |

**Mark 5 passes: 1 wrong move of 3 (more than 1 fails).**
- bell-trouble s1 p4 and s2 p4, ENTER The Black Canal: both members are in the water at the end. Right.
- compass-shore s3 p1, ENTER The Old Ferry Landing on "We walk along the shore path toward the old ferry landing."
  The beat ("The party trudges along the narrow shingle path ... making the walk to the landing feel longer than it
  is") does not say they got there. Leaving was right; the destination should be NEW. This is the section 10 shape
  that change 2's line targets, so change 2 does not fix it every time. Here the beat is borderline.

Head's one move (compass-woods s3 p12, The Shingle Path on "In the morning we head back toward the beach") is a
whole-party move toward the beach.

Summary for merging: the redesign (5388105) plus change 2 (176d23c), without change 1 (reverted) and without change 3
(dropped). The skirmish cassette must be re-recorded on merge, because its left-question requests no longer match.
