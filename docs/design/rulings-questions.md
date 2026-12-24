# Rulings ask instead of reading the Intent's words (#181)

From the #179 prose audit (`docs/design/prose-audit.md`, rows `Rulings.contestWon`, `Rulings.drink`,
`Decide.stabilise`, `Mechanics.useFeature`). Ryan's principle (11 Dec, DECISIONS 35d1265): code relies on constrained
choices, not words matched in model text.

## 1. What changes

Four rulings read the Interpreter's `Intent` with word lists. Each now has one focused question, asked by the Engine
before the dice (`Pipeline.askRulings`, agent `rulingcheck`, timings key `rulingcheck`). Core stays pure: the answers
travel as `RulingAnswers` (by actor and Intent) into `Mechanics.runAnswered` and `Combat.playRoundAnswered`.

| Ruling | Asked when (pre-filter, from state) | Options |
|---|---|---|
| `Rulings.contestWonWith` | an Athletics contest against someone here who is up, not party against party | GRAPPLE, PRONE, PUSH, OTHER |
| `Rulings.drinkWith` | a NoRoll act by someone holding an SRD healing potion (one item), whose words name a potion, vial, flask, draught, elixir, tonic or a drink | YES, NO |
| `Decide.stabiliseWith` | a Medicine check with two or more dying allies here (one: it is that one, as before) | a number for each dying ally (1, 2, ...; its line gives the name), then OTHER (first names until the probe, section 5) |
| `Mechanics.useFeature` | Lay on Hands on someone Poisoned | **not asked** (Ryan, 12 Dec, section 6): the words decide. The cure question (POISON, HEAL) and `rulings --cure` were deleted on 16 Dec |

- The question sees the action's Intent (what the ruling reads), the names, and for the tend question each dying
  ally's concept ("Korga, a blunt hill barbarian"). Never the state slice.
- Two option orders (forward, reversed); odds from the first token's logprobs (`Llm.firstWordOdds`).
- Verdict (`Rulings.verdict`): an answer counts only when every order gives it at least the threshold, normalised over
  the options, which must hold at least half the mass. Thresholds fixed before any run, from the existing checks: 0.7
  (the roll check's) for every answer, except a drink YES, which uses the potion up: 0.8 (the rest check's).
- Unclear odds, no odds, or a failed call: the old word check decides. So the word lists stay, as the fallback and as
  the ruling for paths that ask nothing (slash commands, whose Intents are code's own words; the Interpreter and
  Resolver labelled sets, which call `Mechanics.run`). The drink question's potion-or-drink words are its cheap
  pre-filter.
- The tend words must read apart in first-token odds: a name that starts with another option's first two letters
  (Mira and Mirren, Otto and OTHER) or has anything but letters skips the question (`Rulings.tendWords`).
- Departure from the audit's idea: the contest question is asked on every Athletics contest against a non-party
  opponent, not only on a won one, because the dice are Core's and Core cannot call the model. Athletics contests
  are rare (3 of 26 contests in the audited runs), so the cost is small.
- The drops that follow these rulings (`Rulings.dropApplied`, `Combat.dropResolverProne`) read code's events, not
  words, so they follow the answer with no change.
- A potion drunk in a fight round is still not code's (`Combat` plays NoRoll as nothing); unchanged.

## 2. The set

`evals/labelled/rulings.json` (commit bad5a97, frozen, written before any question was worded): 43 items, one action
each, on three new fixture worlds (`compass-potion`, `lantern-dying`, `lantern-poisoned`) and `compass-beach`.

| Ruling | Plain | Tricky | Negative |
|---|---|---|---|
| contest | 5 | 6 | 5 |
| drink | 2 | 4 | 5 |
| stabilise | 2 | 4 | 2 |
| cure | 3 | 3 | 2 |

Tricky items are #172's six misses and phrasings with no cue word or a misleading one. Labels are what code's ruling
does (Grappled / Prone / none; drink / no-drink; the stabilised id / none; cure / heal), so both arms score against
one label, through the real Core rulings (`RulingsSet.ruled`).

Command: `RPGGen.Eval rulings [--set blind] --repeats 3 --label <name>`; `--words` is the word arm alone, no model; `--probe` asks one off-set line per question and prints the odds.

## 3. Baseline (offline, words only)

`RPGGen.Eval rulings --words` with this branch's code, before any run:

| Group | Words right |
|---|---|
| all | 24/43 |
| contest | 9/16 |
| drink | 6/11 |
| stabilise | 4/8 |
| cure | 5/8 |
| plain (all rulings) | 12/12 |
| tricky (all rulings) | 0/17 |
| negative (all rulings) | 12/14 |
| wrong drinks (no-drink item drunk) | 1 |

The words miss every tricky item by construction, and two negatives: "wrestles his pack back out of the wolf's teeth"
(Grappled) and "says she will drink the potion if things get worse" (drunk).

After #172 (13 Dec: an escape word counts only when it is the actor's, a denial only when it governs the drink word),
the words get the six #172 tricky items right: all 30/43 (contest 12/16, drink 9/11; tricky 6/17), stabilise and cure
unchanged, wrong drinks still 1. The blind set stays 18/24.

## 4. Gate (written 11 Dec, before any run; amended the same evening, still before any run)

**Step 0, probe (not gated; deleted 23 Dec, #359).** `rulings --probe --repeats 1 --label 181-probe`: one off-set line per question
(`RulingsSet.probes`), printing the raw first-token odds. If any question's answer words hold under half the mass in
either order (a name split into a one-letter first token, say), stop: report it, and do not run the gated sets. Any
change to the answer words is tried on probe lines only, then the gated runs follow unchanged.

**Main set.** `rulings --repeats 3 --label 181-rulings` with Gemma in play mode (temperature 0; the repeats show any
nondeterminism). The question arm is the answer when clear, else the words. Pooled over the 3 repeats (129 outcomes):

1. Every ruling: question arm right at least as often as the word arm (contest ≥ 27/48, drink ≥ 18/33,
   stabilise ≥ 12/24, cure ≥ 15/24).
2. All: question arm ≥ 110/129 (85%; words 72/129).
3. Plain: question arm 36/36 (the words get them all; a question must not lose one).
4. Wrong drinks: question arm 0 (words 3).

**Blind set.** `evals/labelled/rulings-blind.json` (commit 7dd5fc8: 24 items written by an agent that never saw the
questions, the main set or the word lists; it guards against the rule texts echoing the main set's negatives).
`rulings --set blind --repeats 3 --label 181-blind`, pooled (72 outcomes); words-only baseline 18/24 (54/72):

5. Every ruling: question arm ≥ word arm (contest ≥ 12/18, drink ≥ 15/18, stabilise ≥ 12/18, cure ≥ 15/18).
6. All: question arm ≥ 61/72 (85%).
7. Wrong drinks: question arm 0.

**Consequences.** A ruling that fails mark 1, 3, 5 or (drink) 4 or 7 has its question switched off (its `...Asked`
returns None, so its words decide as before), and the other rulings are re-scored from the same run's records with
it off; marks 2 and 6 are then re-read without it. If 2 or 6 still fail with every failing ruling off, nothing is
merged and the result goes to Ryan. Any rewording after a run needs fresh lines in a new set, never these.

Report only, not gated: unclear answers per ruling, and the `rulingcheck` seconds.

**Live glue (report only).** The compass and skirmish cassettes replay with no new call (offline: Engine 215/215), so
no re-record is needed. On the GPU: `play --skirmish --script evals/play/rulings-181.txt` (a #172 grapple out of a
fight, a fight started, a #172 tackle as a fight order) to check `rulingcheck` runs in `Pipeline.turn` on both paths
and a won contest gets the answer's condition (the dice decide whether Bram wins).

## 5. Results (12 Dec, Gemma in play mode; branch at v2 1b55cef merged)

**Verdict: the gate fails by its letter. Nothing is merged; the result goes to Ryan.** Marks 3 (contest) and 5 (cure)
fail; with both questions off, mark 2 reads 99/129 against 110. Drink and stabilise were right on every item, in both
sets. The branch tip still asks all four questions: the switch-off was computed from the records, not made
in code. (Superseded by section 6: cure is off in code since Ryan's decision.)

**Step 0, probe.** `20261212-023901-181-probe`: contest and drink held ≥ 0.998 of the mass in both orders; tend held
~0 (the first token of GARRICK is `G`, in upper, title and lower case) and cure 0.11 / 0.03 (CURE starts with `C`).
Stopped, as written. New answer words tried on off-set lines (`spikes/rulings-181/words.fsx`; the gated lines
were not used): tend by number (`1`, `2`, ..., then OTHER), each line still naming the ally; cure as POISON / HEAL.
Commit 9a4d968. Probe again, `20261212-024443-181-probe2`: every question ≥ 0.98
in both orders. The gated runs followed with no other change. Disclosure: besides the two probe lines, the spike used five
invented lines, chosen only by answer mass (label words, not rule text), and some echo gated items: "draws the venom
out of Shen" is nearly a blind tricky item, "closes Shen's wounds" is close to a main plain and a blind item, and the tend
lines ("presses a cloth to the barbarian's wound", "checks on both of them", "tends the sellsword") echo main and blind
stabilise items. The gate said probe lines only; stabilise's clean score (option a below) should be read with that in
mind.

**Main set** `20261212-024451-181-rulings` (43 items × 3, temperature 0; the 3 repeats agreed on every item):

| Ruling | Words | Question | Mark | |
|---|---|---|---|---|
| contest | 27/48 | 42/48 | ≥ 27 | pass |
| drink | 18/33 | 33/33 | ≥ 18 | pass |
| stabilise | 12/24 | 24/24 | ≥ 12 | pass |
| cure | 15/24 | 21/24 | ≥ 15 | pass |
| all (mark 2) | 72/129 | 120/129 | ≥ 110 | pass |
| plain (mark 3) | 36/36 | 33/36 | 36/36 | **fail** (contest) |
| wrong drinks (mark 4) | 3 | 0 | 0 | pass |

Misses (each 3/3): "Bram pins the wolf under his knee" (plain, Grappled) → PRONE 0.999 in both orders; "Bram tackles
the wolf so it cannot slip away" (tricky, #172, labelled Prone) → GRAPPLE, a fair reading of "cannot slip away" that the
label did not allow; cure "Tamsin lays hands on the poisoned monk to heal his bite" (tricky, heal) → HEAL 0.74 forward,
POISON 0.69 reversed: unclear, so the words decided (cure, wrong). Unclear (the words decided): 12,
stabilise 6 ("keep both of them alive at once", 3/3, and "looks over the toll keeper's sprained wrist", both right by
the words), cure 6.

**Blind set** `20261212-024746-181-blind` (24 items × 3):

| Ruling | Words | Question | Mark | |
|---|---|---|---|---|
| contest | 12/18 | 18/18 | ≥ 12 | pass |
| drink | 15/18 | 18/18 | ≥ 15 | pass |
| stabilise | 12/18 | 18/18 | ≥ 12 | pass |
| cure | 15/18 | 12/18 | ≥ 15 | **fail** |
| all (mark 6) | 54/72 | 66/72 | ≥ 61 | pass |
| wrong drinks (mark 7) | 0 | 0 | 0 | pass |

Cure misses: "Lay on Hands on Shen" (negative, heal) → POISON 0.84 / 0.98; "Tamsin lays hands on the poisoned monk to
close up the wounds" (tricky, heal) → HEAL 0.95 forward, POISON 0.85 reversed: unclear, and the words say cure. The
cure question leans to POISON whenever the line does not say which, against the label (heal is the default reading).

**Consequences, as written.** Contest (mark 3) and cure (mark 5) switched off and re-scored from the same records:
main 27 + 33 + 24 + 15 = **99/129, mark 2 fails** (≥ 110); blind 12 + 18 + 18 + 15 = 63/72, mark 6 passes. Mark 2's
110 was sized for all four questions; read over the two kept rulings only, the questions are 57/57 (main) and 36/36
(blind) against words 30/57 and 27/36. That reading is not the one written, so it is Ryan's call.

**Live glue** (report only; `play --skirmish --script evals/play/rulings-181.txt`, story
`stories/20261212-024843-smoke`): page 1, a grapple outside the fight, `rulingcheck` 0.2 s, Bram lost the dice; page 3,
the tackle as a fight order ("Bram lunges to pin the grey wolf to the shingle"), `rulingcheck` 0.2 s, Bram won and the
wolf went Prone (the same pin-as-PRONE reading as the main-set miss).

**Cassettes.** A cassette miss on a ruling question would be swallowed (the call fails, the words decide), so green
Engine tests alone do not prove no call is missing. Checked directly: the compass and skirmish cassettes' plans hold
only Attack, Check (Athletics, Investigation, Perception, Sleight of Hand), Dodge and NoRoll, and nobody holds a
potion, so no ruling question can be asked on replay. No re-record.

**Cost.** Per asked action (two calls): p50 0.16 s, p95 0.17 to 0.19 s, max 0.21 s. No call failed; no LM Studio crash.

**Options for Ryan.** (a) Keep drink and stabilise only (contest and cure `...Asked` return None; both clean on 57 + 36
outcomes), with the gate's mark 2 read over kept rulings; (b) merge nothing; (c) reword contest (pin = GRAPPLE) and
cure (say HEAL is the default) and measure on fresh lines in a new set, never these.

## 6. Decision (Ryan, 12 Dec: "Contest, drink, stabilise")

Merge the contest, drink and stabilise questions; Lay on Hands stays on its words. Ryan weighed the contest gain (main
42/48 vs words 27/48, blind 18/18 vs 12/18) against its one plain miss (the pin read as Prone), and knew stabilise's
clean score is flattered by the tuning lines that echo its items (section 5). In code: `Pipeline.rulingQuestion` (play)
never asks cure. (The cure question, `rulingQuestionWith true` and `rulings --cure`, were deleted on 16 Dec; git has them.)

The gate re-read from the same records with the three kept questions and cure on its words (no model run; the records
are those of section 5):

| | Kept arm | Words | Mark | |
|---|---|---|---|---|
| main, all (mark 2) | 114/129 | 72/129 | ≥ 110 | pass |
| main, plain (mark 3) | 33/36 | 36/36 | 36/36 | fail (the contest pin; accepted by Ryan) |
| main, wrong drinks (mark 4) | 0 | 3 | 0 | pass |
| blind, all (mark 6) | 69/72 | 54/72 | ≥ 61 | pass |
| blind, plain | 24/24 | | | |
| blind, wrong drinks (mark 7) | 0 | 0 | 0 | pass |

Marks 1 and 5 for the kept rulings pass as in section 5; cure scores its words in both arms (main 15/24, blind 15/18).
