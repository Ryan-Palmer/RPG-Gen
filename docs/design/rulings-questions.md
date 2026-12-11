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
| `Decide.stabiliseWith` | a Medicine check with two or more dying allies here (one: it is that one, as before) | each dying ally's first name, then OTHER |
| `Mechanics.useFeatureWith` | Lay on Hands on someone Poisoned | CURE, HEAL |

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

Command: `RPGGen.Eval rulings --repeats 3 --label <name>`; `rulings --words` is the word arm alone, no model.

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

## 4. Gate (written 11 Dec, before any run)

Run: `rulings --repeats 3 --label 181-rulings` with Gemma in play mode (temperature 0; the repeats show any
nondeterminism). The question arm is the answer when clear, else the words. Pooled over the 3 repeats (129 outcomes):

1. Every ruling: question arm right at least as often as the word arm (contest ≥ 27/48, drink ≥ 18/33,
   stabilise ≥ 12/24, cure ≥ 15/24).
2. All: question arm ≥ 110/129 (85%; words 72/129).
3. Plain: question arm 36/36 (the words get them all; a question must not lose one).
4. Wrong drinks: question arm 0 (words 3).

Pass: the questions stay on (they are on in this branch). Fail on 3 or 4: the failing ruling's question is switched
off (its pre-filter returns None) and the rest are re-gated on this run's records; any rewording after a run needs
fresh lines in a new set, never this one.

Report only, not gated: unclear answers per ruling, and the `rulingcheck` seconds.

Also (report only): the compass and skirmish cassettes replay with no new call (checked offline: Engine 213/213), so
no re-record is needed; one `run combat --seeds 1` with this build to see the questions in a real fight page without
errors (counts of `rulingcheck` calls and seconds from the scorecard's timings).

## 5. Results

(After the GPU turn.)
