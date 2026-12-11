# Focused check questions (#178, spike)

Ryan's idea (11 Dec): take the check decision out of the Interpreter's answer and ask it as small choices. This
spike measures that on the frozen labelled Interpreter sets. It is an eval path only. Play does not change.

Base: #135's branch (`claude/sticky-dcs-14e51c`, merged here at b8a80a7 with its no-narrowing change, 14cab95), which
has the target question (`Pipeline.askTarget`) and stored DCs. The target question offers everything here except the
actor: things, visible exits, the place itself, and the people and creatures, plus none. Only things, exits and the
place keep a DC, per thing and kind of check. A check against a person or a creature gets a fresh DC every time, so
its DC question is always asked. #135 is not merged into v2 yet.

## 1. The flow under test

The Interpreter keeps the action split, the actor and the kind. For each action that it returns as a skill or
ability check, or as NoRoll (an "open" action):

1. **Roll or not.** The roll question that play asks for Easy checks (`Prompts.rollRule`, `rollQuestion`). Both
   option orders, odds from logprobs. It sees the player's words (or the intent when the page has more than one
   action), as in play.
2. **If ROLL, which skill.** A new question. Its answer is one of an enum: the 18 skills and the 6 abilities. There is
   no saving throw. The coverage lines are copied from the Interpreter's prompt. There is no reason field.
3. **Which thing.** #135's target question, unchanged (anything here but the actor, or none). Its check line shows the intent as the reason, because a
   NoRoll that becomes a check has no check reason.
4. **The DC.** If a DC is stored for that thing and that kind of check, it wins and no question is asked.
   Otherwise a new question asks for one rung of the Interpreter's ladder (VeryEasy 5 to NearlyImpossible 30). It
   sees the player's words, the intent, the skill and the label of the thing it is made against. It does not see
   the state slice, which keeps it short.

Then, as in play: `Obstacles.settle` over the page (stored DCs, and one DC for two tries at one thing on one page),
`Mechanics.settleTrivial` (a VeryEasy check needs no roll) and the rest verdict.

Kept as the Interpreter gave them: saving throws, contests, attacks, casts, features, rests and refusals. The dying's
Medicine check is also kept, because code owns it. A focused question never overrides a refusal.

Details:
- **The roll rule** was written before any run, and it is play's rule (`Mechanics.settleByOdds`, threshold 0.7).
  The answer is NO only when every order gives p(NO) of at least 0.7, normalised over ROLL and NO, and those two
  answers hold at least half of the probability. In every other case the action rolls, including when odds are
  missing. Play asks only about Easy checks, and it never asks about Stealth. This flow asks about every open
  action. The Stealth slice and the Medium-or-harder slice are reported on their own.
- **A NO** turns a check into NoRoll. An Interpreter NoRoll stays as it was.
- **A ROLL** gives a check with the asked skill, the thing, and the stored or asked DC. Its advantage is the
  Interpreter's when the Interpreter gave a check, otherwise Normal. If the skill question or the DC question
  fails, the Interpreter's own field is used. With no field to fall back on, the action stays as it was.
- **For the offline sweep**, the run asks the skill, target and DC questions for every open action, whatever the
  roll answer. The cost counts only the calls that the flow would make: 2 for NO, and up to 5 for ROLL (2 for the
  roll orders, plus skill, plus target when something is here, plus DC when no DC is stored).

Code: `src/RPGGen.Eval/FocusedChecks.fs` (the decision is pure; the model calls are thin) and the tests in
`tests/RPGGen.Eval.Tests/FocusedChecksTests.fs`. The Engine change is a refactor only: `interpret` is split into
public steps (`interpretAnswer`, `settleChecks`, `checkObjects`, `rollChecks`, `askRoll`, `askRest`), with the same
calls in the same order. The Engine tests pass 221/221 on #135's re-recorded cassettes, so play's requests are
unchanged.

## 2. The arms (paired)

Each item gets one Interpreter answer per repeat. The object check and the rest question run once and are shared:
the object check reads only an Attack's kind, and the rest question reads only the player's words. Three arms are
scored on the same answer, with `Labelled.score` and the rules at seed 11, as `labelled` scores:

| Arm | Check decision |
|---|---|
| `interp` | The Interpreter's own fields (VeryEasy needs no roll, as code always reads it) |
| `play` | Today: the target question, stored DCs, VeryEasy, the roll question for Easy checks |
| `focused` | The flow above |

Because the arms share the answer, Interpreter noise cancels. Each arm is written as a labelled run, so
`RPGGen.Eval compare <label>-play <label>-focused` reads it item by item.

Run: `RPGGen.Eval focused [--set confirm|adversarial] --repeats 3 --label <name>` writes
`evals/runs/<stamp>-<name>-interp`, `-play` and `-focused`. The focused folder holds `focused.jsonl` (every
answer, written as each item ends), `report.json` and `set.txt`. To rebuild the arms and the report with no model
(at another roll threshold if given): `RPGGen.Eval focused-report <run> [--threshold P] [--label L]`.

## 3. What these sets cannot measure

- **DC.** The labels give roll or no roll, skill, attack, refuse and rest, but no DC. DC results are agreement with
  the Interpreter and stability over repeats, not accuracy. No DC labels are added to the frozen sets.
- **Stored DCs.** No labelled fixture holds a DC. The branch where a stored DC wins is covered only by unit tests.
- **The target question.** It has no labels here, so only its fill rate is reported. #135's gate judges it.

## 4. The gate (written 11 Dec, before any run; amended the same evening, still before any run)

**Why it was amended.** The first gate needed a net gain of more than 3 items on the main set alone. Play has too
little headroom there. On the last saved main runs (`20261209-113335-merged-interp-head` and
`-113702-merged-interp-new`), play misses only 3 check-class items by item, all `skill`. So "better" could not be
shown on main alone. Confirm misses 3 (`20261208-220009-cap-iconfirm`, all `no-roll`), and adversarial misses 1 or 2
(`20261210-112517-adv-a`, `-112832-adv-b`, `no-roll`). Pooled over the three sets there are about 7 to 8 items to
gain, while the focused flow can lose on all 103 check-class items. The amended gate pools the sets for "better" and
also defines "no worse".

Runs, in play mode, one at a time, `--repeats 3`:
0. A smoke: `focused --limit 5 --repeats 1 --label 178-smoke`. Every focused question must answer, with no
   `ERRORS` on the log lines. If one fails, stop and fix before the full runs.
1. `focused --set adversarial --label 178-adv`
2. `focused --label 178-main-a`
3. `focused --set confirm --label 178-confirm`
4. `focused --label 178-main-b`. This run measures noise. If the queue is tight, drop it, and then N is 3.

**Terms.**
- An item is right when it is right in at least 2 of 3 repeats (the `compare` rule).
- The **check classes** are `skill`, `roll` and `no-roll`.
- The **other classes** are `attack`, `refuse`, `rest` and `no-rest`. The flow does not touch their kinds, so any
  flip there between `play` and `focused` must be explained, not counted as noise.
- **Net** is the items gained minus the items lost by `focused` against `play`, by item, in the check classes.
- **Pooled net** is the sum of the nets on main-a, confirm and adversarial.
- **N** is the number of check-class items whose focused result differs between main-a and main-b, and at least 3.
  It is whole-run noise: main-a and main-b also have different Interpreter answers. Inside one run the two arms
  share the answer, so N is deliberately conservative. Play and focused also each ask the roll question on Easy
  checks separately, which adds a little unpaired noise to those items.

**Better.** All of these must hold. A "better" result is a lead for a play change, which gets its own ticket and
its own A/B.
- B1. The pooled net is at least N + 1.
- B2. Main-b has a net of at least 0 (it does not reverse main-a).
- B3. No set has a net below -1.
- B4 = W5 and B5 = W6 below.

**No worse.** All of these must hold. Choices instead of the Interpreter's fields then cost nothing measurable in
accuracy, and adopting them is Ryan's design call. The report gives the cost and the DC numbers for that call.
- Every set has a net of at least -1. The pooled net is at least -2. Main-b has a net of at least -2.
- W5 and W6 below.

**Worse.** Any one of these:
- the pooled net is -N or lower;
- one set has a net of -3 or lower;
- W5 fails where the `play` arm passes it.

**Inconclusive.** Anything else. Then the flow is not adopted as it is.

**Shared marks.**
- W5. The focused arm on main-a, by answer: missed-roll at most 5%, false-roll at most 15% (the phase marks), no
  item errors, and focused-question errors on at most 1% of open actions.
- W6. Cost: the focused check step's median seconds per item is at most 1.5 s more than play's (play mode only).
  The calls per open action are reported. By design they are at most 5.

**Base.** #135 runs on the GPU first. If its turn changes the target question or merges v2, merge that tip into this
branch before the runs. Otherwise the `play` arm is not today's play.

**Reported only (no gate):**
- `focused` against `interp` (what the flow adds to the Interpreter's own fields), and `play` against `interp`.
- Roll and skill agreement with the Interpreter on open actions.
- The DC confusion matrix, exact and within-one agreement, the mean shift in rungs, and DC stability per side.
- The target fill.
- How often focused drops the roll on the Interpreter's Stealth checks and on its Medium-or-harder checks.
- Calls per open action and the median check-step seconds per arm.
- Sweeps from `focused-report --threshold 0.5|0.6|0.8|0.9`. A threshold chosen from a sweep counts only after a new
  confirm run.

## 5. Result (11 Dec)

No worse, not better: pooled net 0 against N = 3; no set below -1; W5 and W6 pass. Not adopted on this evidence; adoption is Ryan's call. Run ids, per-item gains and losses, cost and the threshold sweep are in DECISIONS (11 Dec).
