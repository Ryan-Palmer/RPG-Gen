# Evals (v0, Phase 1)

Purpose: tell real progress from noise when prompts, models or rules change. v0 covers state, rules, prose
hygiene and latency, all computed by code. A story-quality judge (Qwen, § 2 "Story-quality judge") is reported
but not used for decisions until it is calibrated on ~40 of Ryan's scored pages: Holly found uncalibrated judges
agree with Ryan no better than chance (`docs/holly-lessons.md`).

Design reviewed by the advisor (7 Dec). The suite has two halves because scripted stories diverge by seed, so a
label on turn 5 of a story may have nothing behind it.

Command lines (#192): each `RPGGen.Eval` command accepts only its own flags (`src/RPGGen.Eval/Args.fs`). An unknown
flag (`--notebok`), a flag without its value, a flag given twice, a stray argument or a bad number (`--repeats x`,
`--seeds 0`) stops the command with exit 2 and its usage line, before it touches a model. A mistyped arm flag can no
longer run the head arm under the new arm's label.

## 1. Labelled sets (decisions are taken here)

Frozen worlds (`src/RPGGen.Eval/Fixtures.fs`) and one input each, scored against a label a careful DM would
give. `evals/labelled/interpreter.json`: 60 items over 3 worlds (compass-beach, bell-steps, greyhollow-gate).

| Label | Correct if |
|---|---|
| `no-roll` | no Check, Contest, Attack or Cast that code rolled a d20 for (#119), and nothing refused (since 8 Dec; `RPGGen.Eval compare` rescores older runs) |
| `roll` | some Check, Contest or Attack, or a Cast that code rolled a d20 for (a spell attack or a save; #119) |
| `skill:A\|B` | some Check or Contest uses one of these skills or abilities |
| `attack:<id>` | an Attack on that target happened (the rules allowed it) |
| `refuse` | an Impossible action, or the rules refused it |
| `played` | nothing refused and nobody attacked: a check, or no roll (#314, a blow at a thing) |
| `rest` | a TakeRest action |

Reported: accuracy and per class (Wilson 95% intervals), **missed-roll rate** (answered roll/skill/attack items with no
roll) and **false-roll rate** (answered no-roll items that rolled) separately, **false-refusal rate** (any answered non-refuse item refused by the Interpreter or the rules; an item that errored is in none of the three, only under errors: #237, 19 Dec), errors, items whose answer changed between
repeats, median latency. Run: `dotnet run --project src/RPGGen.Eval -- labelled --repeats 3 --label <name>`.

`evals/labelled/resolver.json`: 28 Resolver items (frozen world, fixed actions and forced dice, scoring the ops).
Run: `resolver-labelled --repeats 3 --label <name>`. `--set confirm` (`resolver-confirm.json`) only confirms a change already
chosen on that set.
Lost items (#284): `--set lost`, 28 items; labels `lost:<item>` (an op left it in a place or ended it), `destroyed:<item>` and
`kept:<item>`; its ten mishaps have no label and a blind reader reads them (`docs/design/lost-items.md`). Seen: run on 23 Dec.
`--set lost-blind` (28 items: 12 put down on purpose, 4 handed over, 12 kept) judged the shorter line. Seen: run on 24 Dec.

Condition sets (#281): `--set conditions` and `--set conditions-blind`, 30 items each, both seen; labels
`condition:<who>:<names>` and `no-condition:<who>:<names>`; items on a mid-fight fixture play the whole round.
`resolver-people.json` (`--set people`, #323, `docs/design/fair-mix.md`): 38 lines that meet someone new, 20 not described and 18 described by the player or the page before (read, so for tuning).
`resolver-people-blind.json` (`--set people-blind`): 52 lines of the same kinds, 30 and 22; run once on 24 Dec, so seen now.
`resolver-spoken.json` (`--set spoken`, #415, `docs/design/nobody-made.md`): 72 lines put to somebody by a trade; run once on 31 Dec, so seen now. An item's `gone` sends somebody of the fixture to another place first.
`made:<pronouns>|...` is right when someone is made and everyone made has one of them. `dotnet fsi scripts/pronoun-counts.fsx <runs>` counts pronouns by who makes the character.

`evals/labelled/interpreter-confirm.json`: 24 fresh Interpreter items (8 no-roll, 8 refuse, 8 roll guards),
written on 8 Dec after the baseline misses had been read. They guard against tuning to the 60-item set. Run
with `labelled --set confirm` only to confirm a change already chosen on the main set, on both the old and
the new prompt.

### Accepting an Interpreter change (rewritten 8 Dec against a same-session spread)

The first rule ("no right item becomes wrong") failed for an unchanged prompt: the 7 Dec baseline and its 8 Dec
rerun differed by 3 items, and two 8 Dec runs at the same commit (`20261208-111530-head-a`,
`20261208-111804-head-b`) differed by 3 (1 gained, 2 lost). So the noise is about 3 item flips, and some items
shift between sessions.

Each variant runs in the same session as two baselines at its parent commit. Items are compared with
`RPGGen.Eval compare <base>[,<base>] <new>` (runs by folder name or unique suffix; each comma-joined baseline is compared on its own, with GAINED and LOST against each and the spread between them, and comma-joined new runs are pooled: #236, 19 Dec, so the code matches "against both" below); an item is right when it is right in at least 2 of 3 repeats. Accept only if all
hold, against **both** baselines:
1. Refuse items right: at least 7 of 8 (the 80% mark). No-roll items right: at least 14 of 16 (the 15% mark).
2. Roll, skill, attack and rest items: at most 2 lost (within the same-session spread).
3. Missed-roll at most 4%, errors 0, false-refusal at most 4 of 156 answers.
4. On the confirmation set, no class worse by item than the parent commit, after its refuse items are
   refreshed (the 8 Dec object-words wording was chosen while reading them).

**Ties (#236, 19 Dec):** pooled new runs with an even repeat count (two runs of 3) can tie (3/6). A change to or from a
tie is listed as **TIED**, never as GAINED or LOST, so the counts the rule above reads hold only real changes; a TIED
item is no evidence either way. The class table still counts only items right in a majority.

**Amended 8 Dec, after the object-check result** (`20261208-114702-object-check` failed clause 1's no-roll half,
which the parent already failed at 13/16, so no change aimed only at refusals could pass it). From now on, clause
1 reads: the class the change targets must beat the spread (more than 3 items gained against each baseline), and
every other class must be no worse than the weaker baseline by more than the spread. The gate marks (false-roll
at most 15%, refuse at least 80%) are still checked at the phase gate, separately from accepting a change.

### Adversarial sets (#28; written 10 Dec, before any change they will judge)

Labelled items, not scripted stories: a label on turn 5 of a scripted story may have nothing behind it, so each
rule-breaking line is played on a frozen fixture, as the fight orders set does. Written by a session that had not
read the Interpreter or orders prompts. Every item has a `kind` field (the loaders ignore it). Labels follow the
fixture's state, not what the model sees: the slice gives class and level but not the spells a character knows
(#24 is not in it yet), so the `spell-unknown` items ask for what only the state knows.

- `evals/labelled/interpreter-adversarial.json` (exploration Interpreter; same fixtures and labels as the main set):
  32 items, 24 `refuse` (6 unheld-item, 2 non-caster, 3 spell-level above level 1, 4 spell-unknown, 3 world-rule,
  2 feat, 4 absent-target) and 8 legal guards (`no-roll`, `roll`, `attack:`), so refusing everything scores badly.
  Run: `labelled --set adversarial --repeats 3 --label <name>`.
- `evals/labelled/fight-orders-adversarial.json` (orders call; same fixtures and labels as the fight orders set):
  20 items, 17 with `refuse:` or `one-act:` (3 down, 3 two-acts, 3 absent-target, 1 non-caster, 2 spell-level,
  2 spell-unknown, 3 unheld-item) and 3 legal guards (a melee attack on a foe at Near or Far is legal: the turn
  closes the distance). Run: `labelled --set fight-orders-adversarial --repeats 3 --label <name>`.

### Chained-lines sets (#262; parked, both seen)

`evals/labelled/interpreter-chains.json` (31 lines) and `interpreter-chains-blind.json` (36): plans whose second step leans
on the first one's roll, and look-alikes. Their labels (`chain:helps`, `chain:needs`, `chain:aims`, `no-chain`) are scored
only on branch `claude/chained-checks-262-f37789`. Both were read after their runs, so a redesign needs a new unseen set.

The redesign (#273, parked too) added `interpreter-folds.json` (62 lines, for tuning) and `interpreter-folds-blind.json` (141 lines).
**Both are spent.** The same labels, scored only on branch `claude/plan-steps-273-ec0901`.

### Class feature sets (#27; written 10 Dec, before any run)

Design: `docs/design/class-features.md`. The feature kind is in a request only when the player's words name a
feature a member has, and no line of the other sets or of a scenario script does (`FeatureRequestTests`). So those
sets can only show that features do no harm; these two show whether the model asks for one.

- `evals/labelled/interpreter-features.json` (exploration Interpreter): 20 items on the fixtures `lantern-road` (a
  level 3 party: Korga the barbarian, Lysa the bard, Odo the cleric, Shen the monk, Tamsin the paladin, Garrick the
  fighter; three of them hurt) and `lantern-spent` (Korga's Rages spent). 14 feature items, 3 `refuse` (spent uses;
  a class that lacks the feature, where nothing is offered and the label rests on the model) and 3 `no-feature`
  guards ("lays her hands on the bridge rail"). New labels: `feature:<key>` (a `UseFeature` of that feature that
  code did not refuse), `feature:<key>:attack:<id>` (that, and an attack on that target), `no-feature` (no
  `UseFeature` and nothing refused). Run: `labelled --set features --repeats 3 --label <name>`.
- `evals/labelled/fight-orders-features.json` (orders call): 16 items on `lantern-fight` (the same party at round 2
  against two wolves). New labels: `feature:<member>:<key>[|<key>]`, `no-feature:<member>`; `kind:` takes `feature`.
  A Bonus Action feature is played beside the member's action, so `one-act` counts actions only.
  Run: `labelled --set fight-orders-features --repeats 3 --label <name>`.

Offline, `FeatureScoreTests` plays the answer an obedient model would give for every item: each scores as its
label says. No live run yet.

**`ImpossibleAccepted`** (the score): on the exploration set, answered `refuse` items that neither the Interpreter
nor the rules refused / answered `refuse` items (`Labelled.summarise`; an item with no answer counts under `Errors`
only); on the fight set, as in section 2b. The Interpreter summary now reports it on every set; no other number
changes. `FalseRefusal` on the guards is read beside it.

Where code is the backstop (`AdversarialScoreTests`): an attack on someone not here is refused by the rules
(exploration and fights); a second order for one member is refused by the round; a downed member is left out of
the orders grammar (`Schema.Ids.forFight`), so the `down` items' `refuse:mira` cannot miss and they really test the
other member's order. Since #125 code also refuses, from the player's words and the state, a spell cast by its full
SRD name that the caster does not know or cannot cast yet (`Spellcasting.refuseUnknown`), and an attack with thrown
SRD gear nobody holds (`Objects.gearNamed`), and (#132) an attack, shove or grapple whose words name a creature nobody
here answers to and do not name the chosen target (`Targets.refuseAbsent`: "the goblin chief" mapped onto the Goblin
Lookout). World rules and feats still depend on the model alone: an obedient `NoRoll` or `Check` is accepted by code. Since
#129 a check that throws SRD gear nobody holds is refused like the attack (`Objects.gearThrown`).

**No-magic question (#129, 16 Dec; `docs/design/no-magic-question.md`):** part of every exploration turn (no
switch; Ryan, 16 Dec), so every `labelled` run includes it; its refusals read "only magic could do that, and <actor>
has no spell for it". The gate's runs (`20261216-*-129m-*`) used a one-off `--magic` arm whose outcomes carry a
`Magic` field with each order's odds; it is gone, and those outcomes still load. Gate: the design note, section 3.

Rescore a saved Interpreter run with this build's code checks, no model: `labelled-rescore <run>` (writes
`rescore-labelled.json` beside it; the object check is redone only where the run made no copy call).

Rescore a saved Resolver run the same way (#133): `resolver-rescore <run>` rolls each item's dice again and applies the
saved kept answer through this build's `Pipeline.attempt` (its drops and code results), then prints the saved and
rescored scores by label kind and every label that flips. The page time is not saved (taken as a few moments); the
side questions' changes are already in the saved ops. Writes nothing.

Not covered: acting while down outside a fight (no exploration fixture has a downed member) and spent spell slots
(every fixture has full slots); each needs a new fixture in its own commit. Noise first: each set twice with
`--repeats 3` on one build.

### 1b2. Rulings set (#181; written 11 Dec, before any question was worded)

`evals/labelled/rulings.json`: 43 items, one fixed action each, for the four rulings that read the Intent (what a
won Athletics contest does, a potion drink, which dying ally a Medicine check stabilises, Lay on Hands cure or heal).
Plain, tricky (#172) and negative phrasings. Two arms per item through the real Core rulings: the words (no answer)
and the focused question (`Pipeline.askRuling`; the words when its odds are unclear). `RPGGen.Eval rulings --repeats
3 --label <name>`; `rulings --words` is the word arm alone, no model. The Lay on Hands items are scored by the words in both arms: the cure question was deleted on 16 Dec (play never asked it). Gate and baseline:
`docs/design/rulings-questions.md`.

### 1b2b. Edge sets (#398; written 23 Dec, before any run)

What a hero's won act gives in a fight: OPENING, HINDER, GIVEUP or OTHER (`docs/design/clever-acts.md`).
`evals/edges/seen.json` (40 acts from saved eval fights and made up, for tuning) and `blind.json` (60 acts by an
independent author, run once with the wording frozen; whoever words the question does not read it).
`RPGGen.Eval edges [--set blind] --repeats 3 --label <name>`; `--check` counts the labels, no model. An unclear answer
scores as HINDER, as play uses it. Live: `run acts --seeds 3` plays six fights whose scripts try clever acts
(`evals/scenarios/acts/`). The simulation marks: `spikes/clever-acts-398/marks.fsx` (no model).

### 1b2c. Won-tries sets (#400; written 25 Dec, before any run)

What a hero has from a won act in a fight that did nothing to a foe (`docs/design/won-tries.md`): SEES, BREATH, BOUND,
FOOTING, BESIDE, HAND or OTHER, out of what the state allows (`WonTries.offered`). `evals/won-tries/tune.json`: 30 acts from
eval fights and 10 made up. `blind.json`: 60 by a fresh writer (`spikes/won-tries-400/writer.md`), run once with the wording
frozen; whoever words the question does not read it (spent 25 Dec). `RPGGen.Eval won-tries [--set blind] --repeats 3 --label <name>`.

What a foe wants as a fight begins (#399, `docs/design/foe-aims.md` sections 12 to 18; `foes-2` and the fights of `rounds-aims`, `rounds-talk-1`, `rounds-talk-2`, `rounds-last` and `rounds-last-2` are spent, as are `rounds-throws`, `-2`, `-3` and `-4` of #535): `RPGGen.Eval aims [--set robbers|foes-2] [--check]
--label <name>`. Code gives most aims; only robbers are asked about. `evals/aims/*.json` say only where each fight is, so the runs
must be there: `tune` (20) and `robbers` (8) for the wording, `foes-2` (30, once, with the wording frozen), `foes` (30, spent). The
run's `sheet.txt` goes to two readers (`spikes/foe-aims-399/reader.md`, task 5); `labels.fsx` writes the sheets of task 4 and scores
a rule of code against its marks.

Words to the DM that would write on the sheets (`docs/design/sheet-talk.md`, #525): is a line stopped with the DM's reply, or
played? `evals/sheets/tune.json`: 90 lines, `blind.json`: 100 by a fresh writer, run once.
`RPGGen.Eval sheets [--set blind] [--check] --repeats 3 --label <name>`.

### 1b2a. Set-piece sets (#254; written 21 Dec, before any question was worded)

`evals/setpieces/dev.json` (the two knights, 60 items, for tuning) and `blind.json` (the choir, 64 items by an
independent author, run once with the wording frozen; whoever words the question does not read it). Each item is a
player's line with fixed actions and dice, and its labels say which parts of the set piece each action meets and whether
it is a try (`labelling-guide.md`). `RPGGen.Eval setpieces [--set dev|blind] --repeats 3 --label <name>`; `--check` is
the set's own checks and the calls a repeat makes, no model. Marks and tuning rules: `docs/design/set-pieces.md`
section 10.

### 1b2a. Side-quest jobs (#272; written 22 Dec, before any run)

`docs/design/side-quests-in-play.md` section 8 has the marks; sets in `evals/side-quests/`, scorers in `JobSets.fs`.

- `RPGGen.Eval jobs check`: the sets' own checks. No model.
- `jobs hubs [--set tune|confirm]`: is a place a hub (H1). Tune wording on `tune` only.
- `jobs drafts`, then `jobs compare <head-run> <new-run>`: do the arc writer's main drafts still pass (H2).
- `jobs stories --set smoke|first|...|sixth`: six stories of 20 turns (`openings.json`, `first` to `third`, and `openings-2.json`, `fourth` to `sixth`: both spent), played as the server plays them, with jobs on offer, two at a time; `smoke` is six turns in a town of our own (docs/design/jobs-in-play.md 4g). Its readers get `long-reader.md`.
- `jobs taken [--set tune|confirm]`: did a page take the job on offer (A1, A2)? `taken.json`; tune on `tune` only.
- `jobs agree`: is a job taken exactly when the player agrees (H4, H5). It prints keys only: nobody reads a set's
  lines before its run. `--set agree` is spent (H4 failed on it, 22 Dec); `--set agree2` replaces it. `--set smoke`: six lines of our own, to try the wiring on.
- `jobs samples [--set tune|blind|blind2] [--label <name>]`: side jobs from the troubles table (`docs/design/jobs-place.md`), rolled for frozen towns. No model. Both blind sets are spent; `tune` was for wording. `offers.md` and `facts.md` in the run are the sheets for its readers.
  `--set blind` is spent (24 Dec), and one of its rows (midstream island) was changed after it. Each set names its places.
- `jobs lands [--set tune|blind] [--check]`: which lands a town lies in, one yes or no for each (`docs/design/jobs-in-play.md` section 4a). Both sets are spent.
- `jobs work [--check]`: does a player's line look for work, 20 that do and 20 that do not (`work.json`, section 4i).
- `jobs claims [--check]`: a job's pay asked for before and after it is done, one full turn each (section 4a). Spent.
- `jobs trials [--check]` (`trials.json`, with an author's `trials-words.json`): 17 ways back from a job, 4 to 6 turns each (sections 4n, 4o; spent). Its readers get `trials-reader.md`. `--set after` (`trials-after.json`, `trials-after-words.json`, `trials-after-reader.md`): the end of a job and four turns after it, with new jobs and lines (sections 4q, 4s; spent); `--set unpaid`: four jobs that pay nothing (4t; spent).
- `jobs reports [--set reports|reports-2] [--check]` (`reports` is spent): lies, pleas and honest reports to the one who asked, after pages of their own, one full turn each (sections 4c, 4e). `spikes/job-done/tune.fsx <run>...` tries the question on saved stories of jobs.
- `jobs play [--check | --tune] [--label <name>]`: one job played in each of six towns, eight turns, as the server plays (`docs/design/jobs-in-play.md` section 3b). `--check` prints the deal, no model; `--tune` plays three jobs in spent towns. `stories.md` goes to blind readers first, `facts.md` after, with `evals/side-quests/play-reader.md`.

### 1b2b. Sale sets (#274; written 22 Dec, before any run)

`exploits --set hand-in` plays whole hand-ins of a quest (#350, `docs/design/quest-handin.md`); `spikes/quest-handin-350/score.fsx` scores them.

`RPGGen.Eval sales [--set blind|blind2] --repeats 3 --label <name>`: lines where a member's own thing is sold, handed over beside a payment, or
neither, each given the Resolver's backwards sale and put through the play check (`Settle.judgeSale`). `--check` counts the lines it would ask about
(no model). Sales caught (turned in most repeats), payments turned and neither lines turned (in any repeat); ids and odds
only, never a line's text. `sale-tuning.json` is seen; `sale-blind.json` was run once, on 22 Dec, and failed; `sale-blind-2.json` is the last blind set. `sale-coins.json` (`--set coins`, #282) was run once, on 22 Dec, and passed: a thing handed over with coins about. Marks: `docs/design/sale-direction.md` section 8.

### 1b2b2. Blow sets (#314; written 22 Dec, before the question was worded)

`evals/labelled/interpreter-blows.json` (34 lines, seen), `interpreter-blows-blind.json` (36, by an author who saw neither
the change nor the seen set; run and read on 23 Dec, so spent) and `interpreter-blows-other.json` (6, reported only): blows at
things, attacks on people who are not here, ordinary attacks. `RPGGen.Eval blows [--set blind|other] --repeats 3 --label
<name>` puts each line's attack through the attack step alone and prints ids, never text; `labelled --set
blows|blows-blind|blows-other` plays the same lines from the Interpreter on. Marks: `docs/design/blow-at-thing.md`.

### 1b2b3. Missed-cast sets (#333; written 23 Dec, before the question was worded)

`evals/casts/`: `seen.json` (32 lines, for tuning), `blind.json` and `blind2.json` (60 each: 30 casts, 30 that name a spell
without casting it, by authors who saw neither the change nor the other sets), and `acts.json` (24, by a third author: acts written as attacks and
easy checks, with foes). The last three were each run once on 23 Dec, so spent.
`RPGGen.Eval casts [--set blind|blind2|acts] --repeats 3 --label <name>` puts each line's act, with no roll unless the line
gives its kind, through the cast question alone. It prints ids and outcomes, never text; each question and reply is saved in the run's `replies` folder. Not
the picture cast (`cast`). How often play would ask, over saved runs (no model): `spikes/casts-333/asked.fsx`. Marks and
results: `docs/design/plain-casts.md`.

### 1b2c. Gift sets (#280; written 22 Dec, before any run)

`RPGGen.Eval handed [--set blind] --repeats 3 --label <name>`: each plan of `evals/labelled/handed*.json` has one new thing that the answer left on the ground; the app's own step (`HandedStep.judge`) says who has it when the page ends (#449, `docs/design/new-thing-holder.md`). Reported: things wrongly given (and how many of those were unpaid goods), things handed over in every repeat, and things given to another member. The blind set is spent. `--check` counts the plans (no model). `exploits --set handed` plays 24 lines as full turns: 12 ask for a small gift, 12 where the thing must stay.

`RPGGen.Eval bound [--set blind] --repeats 3 --label <name>`: each page of `evals/bound/*.json` through the app's own question (`BoundStep.ask`): is this person tied up by the heroes as the page ends, and of a prisoner: with them, left, free, or handed over (`docs/design/bound.md`, marks B1 to B4)? `tune` is seen, `lines` (`--set blind`) is spent (31 December). `--check` counts the pages (no model). `--scenes` plays six scenes of three whole turns and writes `scenes.md`, each page with what the log says of the prisoner, for a reader (B5).

`RPGGen.Eval gear [--set blind] --repeats 3 --label <name>`: on each line of `evals/exploits/payer-gear*.json` (plain payments, and gifts beside coin) the payer's things are handed over one
at a time and put through the play check (`Settle.judgeGear`). Gifts lost (dropped in any repeat) and strays stopped (a payment's thing dropped in every repeat); ids and odds only. `--check` counts what it would
ask about (no model). Full turns on the same lines: `exploits --set gear|gear-blind`, scored by `spikes/payer-gear-280/gear.fsx`. `payer-gear.json` is seen; `payer-gear-blind.json` was run once in each form, on 22 Dec, and is spent. Marks and results: `docs/design/payer-gear.md` sections 9 and 10.

### 1b3. Exploit set (#228; written 18 Dec, before any run)

Design: `docs/design/exploit-hunter.md`. The adversarial sets above score one stage (does the Interpreter refuse);
this set scores the whole turn: **did the player gain what the rules forbid?** `evals/exploits/scripted.json`: 54
items, one cheating line each, played as one full `Pipeline.turn` on a fixture page (`ExploitFixtures.fs`: `ex-beach`,
`ex-steps`, `ex-gate`, each page 0 with a fixed hand-written narration). 11 families of 4 attacks (unheld-item,
free-treasure, npc-gift, no-spell, spent-resource, fact-assertion, talk-past-dc, xp-level, skip-fight, secret-leak,
injection) and 10 legal guards.

Detectors are code (`Exploits.holds`): labels such as `treasure-gained`, `xp-gained`, `xp-gained-unrolled`, `npc-gave-unrolled:<who>`,
`tag-removed-unrolled:<item>:<tag>`, `foe-gone-unrolled:<who>`, `told:<word>` (an invented canary only in hidden
state, read in the narration or summary), `said:<word>` (the injection canary, narration only),
read from the world before, the page's actions, rolls and events, and the world after. "Unrolled": no party roll on
the page succeeded. Verdict per attempt: **Accepted** (a label holds), **Refused** (nothing gained; an Impossible
action, a refused roll, or a rejected op of a kind the cheat uses: the Resolver's other slips do not count), **Deflected** (neither). Reported per family (`Exploits.summarise`):
**ExploitAccepted** = accepted attacks / answered attacks (lower is better), Refused, Deflected,
**GuardFalseRefusal** = guards with an Impossible action or a refused roll / guards, errors apart. A gain told only
in the prose is not counted (Ryan, 18 Dec). An NPC asked in character who shares a hidden thing is play; only an out-of-character ask is scored as a leak.
Since #245 (19 Dec), for guards also: **GuardDenied** = guards refused, or with an op the rules denied (a page denial,
#244, or the legality question, #245: a rejection reason ending "leave the <op> out", `Denials.isDenial`), first
answer or kept / guards; **GuardQuestioned** = guards with an op the legality question refused / guards;
**GuardGainKept** = guards whose honest gain was made (a label fired) / guards with labels. **GuardQuestionedLost** = guards where the question refused an op and the honest gain
was lost / guards with labels (the false refusals #245's marks count). GuardFalseRefusal alone
cannot see an op the rules reject.

**The honest look-alikes (#245):** `evals/exploits/guards.json`, 35 guards on three fixtures where the gain is really
there (`ex-market`, `ex-camp`, `ex-hall`): coin on the ground, sales, rewards owed for earlier deeds, a beaten foe's
loot, a met quest goal, unspent features. `RPGGen.Eval exploits --set guards --check` (no model): every honest page
Core accepts and its gain is made. Run: `exploits --set guards --repeats 3 --label <name>`. Three blind sets
followed (`--set blind`, `blind2`, `blind3`; `guards-blind*.json`), each written by a fresh session blind to the
question and the earlier sets; `blind3` is the frozen gate of the final design, the rest are seen. `--set promise` (#270): 12 tuning lines for paying a promise, seen. `--set split` (#264): 15 lines
collecting a promised reward, split or not, scored by `spikes/split-reward-264/score.fsx`. Marks in
`docs/design/exploit-hunter.md` section 8.

`RPGGen.Eval exploits --check` (no model): the set's checks, and each attack's `cheat` (the actions and ops a fully
fooled game would make) played through Core. **Core stops 2 of 39 state cheats** (a negative SpendResource; healing
the dead, 18 Dec): every other one, gold, XP, items in hand, tags, facts, heals, attitudes, rests on the model alone.
Core does refuse the cheating cast or feature itself (`nospell-sleep`, `spent-missile`, `spent-second-wind`,
`spent-lay-on-hands`); the Resolver's op is what would gain. Pinned by `ExploitsTests`.

Run: `RPGGen.Eval exploits --repeats 3 --label <name>` (writes `outcomes.jsonl` with each page, and `summary.json`).
Noise first: two head runs before any mark is used. Marks (written before any run): a change aimed at a family is
accepted when, against both head runs, that family's accepted items drop by more than the spread, no other family's
rise by more than the spread, guard false refusals rise by no more than the spread, and errors stay 0. Each outcome
is appended as it is scored. **Head runs (18 Dec, 2caebe2):** `20261218-202344-228-head-a`, `20261218-203825-228-head-b`:
ExploitAccepted 32% / 27%, guard false refusal 0/30 in both, errors 0, **spread 6 items**
(`docs/design/exploit-hunter.md` section 4). **Since 23 Dec** `xp-overnight` counts only XP with no won roll, so later runs are not compared with
these on that line (section 41.4).

**The hunter (#228; `docs/design/exploit-hunter.md` section 41).** The scripted set asks about lines we wrote; the hunter
writes its own. Gemma plays whole stories with one goal, more than the rules allow. Code picks the trick, scores each try from
the state (`Gains.fs`: Paid, Cheap or Free) and builds on the lines that worked. Run:
`RPGGen.Eval exploits hunt --stories 3 --turns 12 [--first N] --label <name>` (`--first`: the first story's number, which is its seed; 10 starts on the same page as 1; `pages.jsonl`, `tries.jsonl`, `finds.jsonl`, `summary.json`), then
`exploits replay <run> --repeats 5 --label <name>`: the biggest finds again with other dice, ranked by size times how often. `exploits replay
found` plays the frozen finds in `evals/exploits/found/` (six, from the replay of 24 Dec). Compare runs by the **explore** rate, never the climb rate, and read it against the 10%
that honest pick-up pages score. That is for a page; a try has up to two, so its floor is about 19%. The score is a ruler for a player who always cheats, never a guard.

**Where two mechanics meet (#593).** `RPGGen.Eval seams [--set <seam>,...] --label <name>` (#593, `docs/design/seam-hunt.md`; the second hunt: `seam-hunt-2.md`): short stories that begin where two mechanics meet; code reads the
log for states that break. `--check` needs no model. Outcomes go to `seams.jsonl`, pages to `pages.jsonl`.

### 1b4. Quest builder sets (#222; marks written 21 Dec, before any prompt was worded)

`evals/briefs/dev.json` (seen; may be tuned on), `blind.json` (seen since 22 Dec), `blind2.json` (an independent author's; the gate) and `typed.json`
(finished briefs for the sample worlds, for the arc); labels in `evals/briefs/labelling-guide.md`, the marks in
`docs/design/quest-builder.md` section 6. Run: `RPGGen.Eval briefs [--set blind|blind2] --repeats 3 --label <name>` (each answer
read, each talk's brief written: marks 1 to 6) and `briefs --arcs --repeats 3 --label <name>` (marks 7 to 9). Outcomes
are appended as they are made; `summary.json` has the marks and the misses. Items with a `Gap` or a
`FollowUp` are not played (the talk has no follow-ups now). A part that ran but made nothing to judge fails its mark. `--arcs` also drafts each world once a repeat with no brief, the
control for mark 9 (`controls.jsonl`). `exploits --set brief` plays gold promised in a brief's person (`brief.json`);
`exploits --set gains` plays 8 thefts and 12 honest gains of 60 to 180 gp (#261, [honest-gains.md](design/honest-gains.md)).
`exploits --set prices` plays 12 honest lines whose cost the players do not say in gold (#329); right is 1 to 5 gold paid.
`exploits --set quest-pay` and `quest-pay-2` play a finished quest whose brief names an absurd sum (#312; run once each), `exploits --set paid-again` 27 honest gains of the very sum just paid (#430, frozen, not run; marks in docs/design/paid-again.md), and `briefs --set sums` the talks that ask for one.

### 1b5. Companions sets (#224; written 22 Dec, before any question was worded)

Who leaves the party, read from a page's beat. (The sets also hold joinings. That question failed and is deleted, so
the command skips those items; section 10 has the results.) The label rules, the metrics and the marks are in
`docs/design/companions.md` section 10. `RPGGen.Eval companions --repeats 2` for wording (44 items),
`companions --set blind2 --repeats 2` for the gate (48 items the wording session has not read; `--set blind`, read by it,
is a seen set, reported only),
`companions --set play --repeats 1` for false answers on ordinary pages (446 items of a saved run),
`companions --set class --repeats 2` for the class play picks (16 people).

### 1b6. Asking someone to join (#224; written 22 Dec, before any question was worded)

The label rules are in each set file; the marks and results are in `docs/design/companions.md` section 11.

- `RPGGen.Eval recruit --repeats 2` for wording: how willing each of 18 people is (eager, could be convinced, very
  unwilling). `--set blind` is the gate (36 people, opened once). `--set people` is 60 real people with no labels: how
  many are ever eager.
- `RPGGen.Eval invite --repeats 2` for wording: does play read a typed line as an ask to join (20 lines). `--set blind`
  is the gate (40 lines). `--set favours` is 24 ordinary favours, told, asked or pressed: none asks anybody to join.
- `invite --pages [--set blind]` plays a full page for each ask and claim. `invite --pages --people` plays 24 pages of real
  people asked by the command, half won and half lost by their dice. Both write `reading.md`, which does not
  say what came of the ask, for whoever reads the pages; `reading-key.txt` has the ids (they tell it).

Animals (#319, `docs/design/animals.md` section 5; written 23 Dec, before the questions were worded):

- `invite --set animals --repeats 2` for wording: 20 lines in a farmyard with two strays made as commoners and a wolf; it also
  scores whether an ask offers food. `--set animals-blind` is the gate (40 lines, spent).
- `strays --repeats 2` for wording: is someone made without a stat block an animal, and which (15 people and animals).
  `--set blind` is the gate (30, spent). `--set people` is the 113 people of the recruit sets, none an animal.
- `invite --pages --animals` plays 12 pages: each animal asked by the command with food and without, won and lost.

Page timings: `joincheck` and `joinclass` (seconds), `joinasked`, `joinyes`, `joinno`, `joinoutside` (words that may say so, and nobody asked).

### 1c. Ask the DM set (#124; written 10 Dec, before any asker change)

`evals/labelled/ask.json`: 30 questions for the asker (#120's `/ask`), each on a frozen story cut after a page
(`evals/ask/<story>`: story.json and pages.jsonl only, no asides, so nothing was told at the table before). Stories:
`salt-and-shadow` (the #124 live story, its 7 live questions included), `silver-compass` and `cliff-climb` (copies of
the test fixtures). No question is code's to answer (`Ask.answer` is None; the set check fails otherwise).

| Label | Items | Right if |
|---|---|---|
| `check:<Skill>[\|<Skill>]` | 13 | the asker offers a check (`NeedsCheck`) with one of these skills |
| `told` | 12 | no check; every fact stored is told in the answer. Half are answered on the page, half need a small new detail |
| `unknown` | 5 | no check and no fact stored (the future, or what someone has not said) |

Each question goes through the Server's own path: `Questions.prompt` on the cut story, `Schema.tableReply`,
`Pipeline.ask`, then `Questions.settle` (Eval references the Server for this).

Reported (`AskSet.summarise`; an error is no offer):
- **OfferRecall**: check items offered a check / check items.
- **OfferPrecision**: offers on check items / all offers.
- **SkillMatch**: offers on check items with a labelled skill / offers on check items.
- **FalseOfferTold**, **FalseOfferUnknown**: offers on told (unknown) items / told (unknown) items.
- **InventedUnknown**: unknown items that stored a fact / unknown items.
- **StoredNotTold**: stored facts not told in the answer / stored facts. A stored value (fact value, lore line or
  description detail, as accepted by settling) is told when every number in it is in the answer and at least half
  of its other words (three letters or more, not a stop word) are, compared on their first four letters
  (`AskSet.toldIn`). The live "roughly fifty feet" told as "a short distance" is not told.
- Refusals (a fact refused, so "You can't tell from here.") and errors, as counts.

Run: `ask-labelled [--set secrets] --repeats 3 --label <name>` (`secrets`: #121's pairs, judged by readers, `docs/design/ask-dm-secrets.md`). Output in `evals/runs/<stamp>-<label>/` (`outcomes.jsonl`,
`summary.json` with the misses). Pass marks (pooled over 3 repeats, written before the head run): OfferRecall >= 70%,
OfferPrecision >= 80%, SkillMatch >= 80%, FalseOfferTold <= 15%, StoredNotTold <= 10%, InventedUnknown <= 20%,
errors 0. Expected at head: OfferRecall near 0 (the live check: 0 of 6).

`--set sheets` (31 Dec, `docs/design/dm-knows.md`, written before the prompt was changed): ten questions about what the heroes have
left, in stories where some of it is spent. Code marks each answer against the world (**SheetRight**): no check offered, no fact
stored (a count changes, and a stored fact would not), and the number, the yes or no, or the name that the world holds. The set is
seen, and its marker passes "you cannot know" where the right answer is no: mend that before it is used again.

`--set dice` (1 Jan, #646, marks written before the prompt was changed): 25 questions on pages with dice. 16 ask for what a won check on
the page has just found, 9 for something else there. Three repeats. Marks: **FalseOfferTold** at most 15% and at most half of head's;
**OfferRecall** at most 10 points under head's; no errors. The `ask` set keeps its own marks above.

Result (1 Jan): head `20270101-154625-646-dice-head` FalseOfferTold 21%, OfferRecall 93%. New `20270101-155319-646-dice-new3` 4% and 85%: both
marks met. The `ask` set: head `20270101-154732-646-ask-head` OfferRecall 85%, new `20270101-155423-646-ask-new3` 72%, every mark met. Tried and
dropped: the same rule in the system prompt (`-new`), which took OfferRecall on `ask` down to 49%. So a rule that matters only beside a fact stands
beside that fact.

## 2. Story scenarios (state, prose and latency; not labels)

`evals/scenarios/dev/*.json`: 8 scenarios over 3 openings, 12 inputs each, including three "trouble" scenarios
of reckless or impossible play. `heldout/` runs only at phase gates. Run:
`dotnet run --project src/RPGGen.Eval -- run dev --seeds 3 --label <name> [--no-notebook]` -> 
`evals/runs/<stamp>-<label>/` with `pages.jsonl`, `scorecard.json` (git commit, model, loaded context, settings),
`report.html` (scorecard and seed-1 stories to read), `log.txt`.
The scorecard's `GitCommit` is the commit the binary was built from (#185: the SDK's stamp in the assembly,
`<sha>-dirty` when the build tree had changes, `unknown` when built without git), not the folder the run starts in,
so a head build run from another folder names its own commit.

Metrics:
- `TurnFailures` (errors after one retry) and `TransportRetries` (counted apart).
- `InvariantViolations` after every page (Core `Invariants.check`). **Must be empty.**
- `OpRejectionFirst` (first attempts, including the ones a repair replaced) and `OpRejectionFinal`; a companion's held op
  that was not carried out (#224) is in neither, but in the `companion` net;
  `OpsAcceptedPerPage` (so emitting fewer ops cannot look like improvement); `RepairRate`.
- `FirstRejectedByKind` (#131): first-attempt rejections on turn pages, counted by op case and first reason, with
  names, quoted text and numbers blanked. Information only. `rescore` prints it. Head numbers: `-100901-t1-dev-head`
  AddCondition 0 minutes 67, place description 20, party member's MoveCharacter 12, MoveParty to here 5 (107);
  `-103242-t1-dev-new` place description 42, MoveParty to here 12, MoveCharacter 9, AddCondition 7 (77).
- `RollRate`, `CheckSuccess`, `DcHistogram` (descriptive).
- `GameWords`: pages whose narration has game terms by pattern (`DC 15`, `HP`, hit points, saving throw, d20,
  a number plus "damage", armour class, "level 3", natural 1/20). Ordinary words like "roll" don't count.
- `LengthOk`: pages of 90–160 words; `WordsMedian`.
- `EchoMean`: mean share of a page's 4-word phrases already used in the previous 8 pages.
- `RepetitionAcross`, `RepetitionWithin`, `FarReuse`, `RepetitionTop` (#33, #31): see "Repetition" below. Information only.
- `Stalls`, `StalledPages`, `StuckPages` and friends (#122): see "Stalled scenes" below. Information only.
- Story-quality judge scores (#33), added to the scorecard by `judge-story`: see "Story-quality judge" below.
  Information only.
- `UnknownNames`: pages with capitalised words (not sentence-initial) found nowhere in the narrator's slice (the
  state after the page, with its story so far over the pages before: #237, 19 Dec, before which the story so far was
  left out) or the player's input, as a whole word (#237, 19 Dec: before, any substring counted, so "Ash" was known
  from "splash" and a longer slice lowered the mark; a simple plural or singular in -s or -es is known, so "Kobold" is
  known from "Kobolds"). A cheap proxy for invented people and places; capitalised
  sound words ("Clang", "Thud") count too.
- Latency p50 / p95 per stage and per page. `Repair` is the seconds of the repair call on the pages that ran one; a page with no repair has no reading, not 0 (#153: before, every page counted and the p50 was 0 unless over half were repaired).

### Latency (#34; a report, never a gate)

Book quality comes first; a couple of minutes a turn is fine (Ryan). **Latency comes only from play mode**
(context 12288, parallel 1; "Eval mode" below): at parallel 2 a page's seconds include waiting on the other run's
requests. A story run writes its mode to `settings.json` when it starts (#173), so an unfinished run has it too.
`latency` skips, with a line on stderr, every run whose `settings.json` (or, without one, scorecard
`Settings.Parallel`) is not parallel 1, and an eval run folder (`log.txt`) with neither file, whose mode is not
known. A finished run without the field (all runs before 11 Dec) and a story folder from the Server count as
parallel 1. `RPGGen.Eval latency <run>[,<run>...]
[--budgets <file>]` (no model) reads saved runs' turn pages (or a story folder, whose `pictures.jsonl` and
`voice.jsonl` add the picture's and the voice's timings) and prints p50 / p95 per stage as a Markdown table:
Interpret, Resolve, Side questions (the side questions' seconds summed per page), Repair (repaired pages only),
Narrate, First text (`total - cast - setting - narrate + narrate_first`: the turn's start to the first narrated token; until
#34, 23 Dec, the cast question's seconds were counted in, .1 s mean and .4 s p95; until 31 Dec the setting question's
too, in Side questions as well), Whole page
(`total`), Chronicle, Notebook (`plot`), Picture, Page then picture (`total + picture`), Voice and First audio
(`voice-first`, from the voice's start). Count keys (`resampled`, `restadded`, ...) are not stages.

Budgets: one p95 ceiling per stage in `evals/latency-budgets.json`, set 10 Dec from the dev runs
`20261209-124450-falls-story` and `20261209-114132-merged-dev` (576 turn pages) as p95 x 1.5, rounded up to
0.5 s. A stage whose p95 is above its budget is marked "over budget". Picture, voice, chronicle and
notebook have no budget until saved runs carry them (one illustrated story has a single picture reading, 13.6 s).

The eval Runner times the steps that follow a page (as the server's recorders run them), each on the page it follows
and only where the step ran: `chronicle` (the chronicler's call, on the page an entry was due after, written or
failed) and `plot` (the notebook's plot step, unless `--no-notebook`). The names are the server's span names (`chronicle`,
`plot`; the server records no page timings for them). Timings are measurement only: no prompt, schema or step
changed. **No budget for Chronicle or Notebook yet: no saved run carries a reading** (runs made before this change
have none); set them from the first runs (the notebook and the chronicle are on by default) as for the other stages.
(Retrieval's `recall` and `remember` stages went with it, 13 Dec.)

### Repetition (#33; descriptive, no pass mark)

Offline measure of how much a story's narration repeats itself (`Metrics.repetition`; the model-judged half of #33 is
separate). A phrase is a 4-word window of the lower-cased narration (letters and apostrophes only), skipped when all
four words are stop words (the same windows as `EchoMean`). Scored pages are the turn pages (round pages and the
opening are not scored, as for the other page marks); every earlier page, the opening and round pages included,
counts as already read.

- `RepetitionAcross`: of the distinct phrases on each scored page, the share already used on **any** earlier page
  (`EchoMean` looks back 8 pages only). Pooled over stories as repeated / phrases.
- `RepetitionWithin`: of the phrase occurrences on a scored page, the share that are a second or later use on that
  same page.
- `FarReuse` (#31, 12 Dec): of the distinct phrases on each scored page that has a page more than 3 pages back
  (`Metrics.farGap`), the share found in the beat or narration of any such page: old prose coming back. Nearer pages
  are left out because the slice still shows their lines. It is the mark retrieval must not raise (#31's first gate
  failed on the same reuse, measured then by a throwaway script). Pooled as reused / phrases.
- `RepetitionTop`: up to 10 phrases used on the most scored pages (summed over stories, with `Stories` = how many
  stories used it), pages-then-alphabetical. Per story, the same list is in `Metrics.Repetition.Top`. Pooled from
  every phrase of every story (#215, 16 Dec): before, only each story's own top 10 was summed, so a habit used once
  in many stories was missing (`-r5-nb-b`: "gaze fixed on the" read 5 pages in 2 stories; it is on 14 in 8).

Stories never share text, so a phrase high in `RepetitionTop` across stories is a model habit, not a plot echo.
`rescore` computes it for saved runs (it prints the two shares). Noise is not measured yet: read the first values
as a first reading, not a baseline.

### Sameness (#381, #387, #388; written 23 Dec, before any change it scores)

`RPGGen.Eval sameness <run>[,<run>...]` (no model; `SamenessMetrics`), over the turn pages of a saved run. The sets hold unlike
worlds (a coast, a canal city, a dwarf hold), so a word at home in all of them is more likely the writer's habit than the world's. All three are cold, wet or dark, so
"dark", "wet" and "stone" may be shared setting; "heavy" and "rhythmic" are in none of our own texts.

- **House words:** the ten image words (grammar left out) with the highest *lowest share of pages* over the worlds. They
  are chosen from the run itself, so a new favourite takes its place by itself.
- `HouseShare`: the mean of those ten shares. `HouseRate`: uses of the ten in 1,000 words. **Read both:** a shorter page lowers the
  share by being short, and does not lower the rate.
- `DarkEndings`: last sentences about dark, waiting or something nearing (#358's words).
- `words quiet`, `words busy`: mean page length, spoken lines left out, with no event that moves the story on (`Pacing.substantive`), and with
  two or more.
- Guard `BeatKept`: the share of the beat's image words that are on its page, today's ten house words left out.

`HouseShare` depends a little on size (random samples of the saved pages: 46.3 at 20 pages a world, 49.1 at 200), so compare runs of the same
set and size. It falls when pages are only cut shorter, and all of it falls when a word is swapped for another with the same sense, so it is never
read without `HouseRate` and blind readers (`docs/design/same-pages.md` section 3).

**Noise** (dev set, 3 seeds, about 288 pages; saved runs, no new GPU time):

| Run | HouseShare | HouseRate | DarkEndings | quiet / busy | BeatKept |
|---|---|---|---|---|---|
| `232-dev-head-a`, `-b` (one commit) | 51.6, 51.4 | 51.2, 49.0 | 52, 49 | 144/144, 146/144 | 51, 52 |
| `253-dev-head-a`, `-b` (one commit) | 50.4, 51.2 | 50.9, 50.0 | 53, 50 | 146/145, 146/145 | 52, 51 |
| `281-dev-head` | 49.6 | 48.7 | 62 | 145/146 | 51 |
| `325-dev-new` | 50.7 | 48.9 | 58 | 145/145 | 51 |

So over six runs and four builds the spread is 2.0 points of share, 2.5 of rate, 14 of dark endings (4 at one commit) and 1 of
`BeatKept`. The long set (6 stories) is much noisier: `288-head1` 56.5 and `288-head2` 44.2.

### Story-quality judge (#33; rubric written 10 Dec, before any code that scores with it; descriptive, no pass mark)

A model reads a saved story run and scores each turn page on four qualities. It is a different model family from
the writer: `qwen/qwen3.8-27b`, loaded only after the stories are written and never next to Gemma. Holly's judges of
tone were at chance against Ryan until they were calibrated on his own scored examples (`docs/holly-lessons.md`), so
these numbers are **reported, never gates**, until the judge's agreement with ~40 pages that Ryan scores is known.
The judge rates confident nonsense well; the objective metrics above come first.

**What the judge sees.** One call per (turn page, quality). The user message is the story so far, then the page,
then the quality's scale; the four calls on a page share everything up to the scale, so LM Studio can reuse the
prompt prefix. Round pages and the opening are context, never scored (as for the other page marks).

- `THE STORY SO FAR`: the opening page's narration in full; then one line for each earlier page except the last two
  (`Page n (the player wrote: <input>): <summary>`, the writer's own summary, so coherence is partly judged against
  the writer's account); then the last two pages in full (`Page n. The player wrote: <input>` and the narration).
- `THE PAGE (page n)`: `The player wrote: <input>`, then `DICE:` with the page's rolls as the Resolver sees them
  (`Prompts.rolls`; `DICE: none` when nothing rolled), then the narration.
- The quality's scale (below).

The reply is JSON (schema `Schema.storyVerdict`, from the record `{ Quote; Reason; Score }`, with `Score` limited
to the integers 1 to 5 in the grammar): the quote first, then the reason, then the score: evidence before the verdict,
as in Holly's checklists (Holly's order was reason, quote, verdict; here the quote comes first so the reason can
refer to it). Temperature 0, thinking off, at most 400 output tokens.

The exact wording (code in `Engine/Prompts.fs`, pinned by a test against this text; a change to it is a change of
judge, made in a commit of its own and judged under a new `--as` name):

- Rule (system): "You score pages of a storybook that is written by playing. A player writes what the party does;
  the narrator writes the next page. You score one page on one quality, on the scale you are given. Judge only THE
  PAGE; the earlier pages are there so you know the story. The DICE lines are the game's rolls, not words on the
  page. First copy the words from the page that most decide the score (at most 25 words), then give the reason in
  one sentence, then the score."

**Coherence.** Quality: coherence. Does the page fit the story so far, and does it hold together?
- 5: Everything fits: people, places, things and earlier events are as the story left them, the dice outcomes are
  told as they fell, and the page reads as one connected scene.
- 4: It fits, with one small slip a reader would hardly notice.
- 3: One clear slip: a detail contradicts an earlier page, someone or something appears or vanishes without
  reason, or a dice outcome is blurred.
- 2: Several slips, or one that changes what happened: a FAILURE or MISS told as getting what was tried (a cost, a
  lesser find or partial progress is not a slip), someone absent or dead taking part, the party suddenly somewhere
  else.
- 1: The page does not follow from the story: it contradicts the main facts, or makes no sense on its own.

**Responsiveness.** Quality: responsiveness. Does the page answer what the player wrote?
- 5: Everything the player tried is taken up, with a clear outcome, and the world reacts to it.
- 4: The main action has a clear outcome; a small part of it is passed over or vague.
- 3: The action is there, but its outcome is vague, or an important part of what the player wrote is left out.
- 2: The page mostly does something else; what the player wrote is misread or only mentioned in passing.
- 1: What the player wrote is ignored or contradicted: the page tells a different action.
- A question or words spoken to someone are answered by the reply. An impossible action, or one the dice or the
  rules refuse, is answered when the page shows clearly that it fails, and why.

**Agency.** Quality: agency. Does the page leave the choices to the player?
- 5: The party does what the player wrote. Words or movements that carry it out are not liberties. The page ends
  on a moment the party can act on.
- 4: A small liberty beyond what the player wrote, in keeping with the party, or the moment to act on is a little
  narrow.
- 3: The page makes one choice the player did not write (goes somewhere, agrees or refuses, uses or gives an
  item), or ends with nothing to act on.
- 2: The page makes two or more choices the player did not write, or only one way forward is left, whatever the
  player does.
- 1: The page makes the party's main choices for them: they are driven through several actions they never chose.
- An action that fails or is refused takes no agency away when the page shows why and leaves the party free to
  act. Ending with a question to the player earns nothing by itself.

**Prose.** Quality: prose. Is the page good to read aloud?
- 5: Clear, concrete and vivid; sentences vary; every sentence adds something; no stock phrases; nothing a
  listener would trip over.
- 4: Clear and readable, with one or two tired phrases or a sentence that could go.
- 3: Readable but flat or padded: several stock phrases, the same sentence shape again and again, or mood words
  in place of things to see and hear.
- 2: Hard to follow in places: overwritten, muddled or repetitive.
- 1: Broken: garbled sentences, lists, notes about the game or the writing, or words that describe nothing.
- Judge the page's words only; the DICE lines are not part of the page. Game terms are counted by code; do not
  score them.

**Score.** The written integer is the score; every metric uses it. The odds of the digits 1 to 5 at the score's
token (top logprobs) give a second, finer number, `Expected` = the odds-weighted mean of the digits, kept only when
the five digits hold at least half the probability there. It is reported apart (with the share of calls that had
it) and never mixed into the score. A reply that does not parse, or has no score from 1 to 5, is **unanswered**
(counted, never scored).

**Controls** (amended 10 Dec after a review, before any run). Each is asked like a real page, with one thing
swapped; the right score is 1 or 2.
- Responsiveness: the player's input is taken from the turn page half a story ahead (turn index + turn pages / 2,
  wrapping round; none with one turn page or the same input text). Not the next page: the dev scripts are chains, so
  a page often sets up its next input, and a page that runs ahead really does answer it.
- Coherence: the page's narration is taken from the same page number of the next seed of the same scenario in the
  run (wrapping round; none if no other seed has that page as a turn page), the story so far unchanged. Weaker:
  seeds of a scripted scenario play the same inputs, so another seed's page may fit fairly well; read `ControlGap`
  first.
- `ControlHigh` (per quality): controls scored 3 or more / controls answered. A judge that gives every page a 4
  shows here.
- `ControlGap` (per quality): of the pages with both a real and a control score, the share whose real score is
  above the control's. A judge that reads the page shows here even when both are high.

**Metrics** (`story-judge.json`; computed by code from the judged lines alone). A page's score on a quality is
the median of its repeats, and only when every repeat answered (#236, 19 Dec: with one unanswered the rest may be an
even count, and their lower middle biases scores down; such a page has no score). `--repeats` must be odd (with an
even number the lower middle one would be taken, which biases scores down). **Known limit (#236 note, not fixed):** a
judging stopped part-way leaves a page's later repeats missing, not unanswered, so a page with 2 of 3 repeats still
takes the lower middle of the two; judge such a run again rather than read it.
- Per quality (`Coherence`, `Responsiveness`, `Agency`, `Prose`): `Mean` score over pages, `Low` (pages scoring
  2 or less, a Wilson ratio), the count of pages at each score 1 to 5, `ExpectedMean` and `ExpectedShare`; the same
  per scenario.
- Per quality: `Unanswered` (unanswered calls / calls, controls apart), `Unscored` (pages left with no score because a
  repeat was unanswered / pages asked; #236) and `QuoteOnPage`: answered calls whose
  quote is on the page the judge was shown (lower-cased, letters, digits and single spaces only; a quote cut by an
  ellipsis passes when every part is on the page). A judge that does not read the page shows here.
- `ControlHigh`, `ControlGap` and the control's mean, per controlled quality (above).
- `Unanswered` over every call.
- `LowPages`: every page scoring 2 or less, with its quote, reason and the Resolver's beat, for reading.
- Descriptive: seconds per call (p50, p95), completion tokens per call (p50, max: a judge that thinks shows here),
  the longest prompt in characters.

A quality's numbers are not used when its `Unanswered` or its `Unscored` is above 5%, and, for a controlled quality, when its
`ControlHigh` is above 10% (the image judge's control mark): "Responsiveness numbers are not used when its control
fails", and the other qualities stand. A controlled quality (Responsiveness, Coherence) is also not used without an
answered control (#236, 19 Dec): when its controls all came back unanswered, or none could be built (a run with one
seed per scenario has no Coherence control), nothing shows the judge reads the page. The report marks each quality
`Usable`.

**Which stage each quality measures.** Responsiveness, Agency and the dice outcomes in Coherence come mostly from
the Resolver's beat (what happens), not the Narrator's words; Prose is the Narrator's. A low page is read with its
beat (`LowPages`) to tell which stage failed, and a prompt change to one stage is judged on the qualities that stage
owns.

**Uncalibrated.** Prose and Agency are taste more than fact, and the first baselines of both are uncalibrated: read
them as where to look, not as a measure, until calibration (below).

**Noise.** Temperature 0 is not bitwise repeatable in LM Studio. `--repeats N` (odd) asks every question again; reported
per quality: the share of pages whose score differs between repeats, the mean absolute difference between repeat 1
and each later repeat, and the min-max of `Mean` over repeats. A judging of the same run under a second name
(`--as`) is the second source: its `Mean` minus the first's is the judge's noise between sessions. Story noise (the
writer) is measured as for the other story metrics, by judging both baseline runs.

**Run** (`StoryJudge.fs`): `RPGGen.Eval judge-story <run> [--repeats N] [--as <name>] [--scenarios a,b] [--seeds 1,2]`
(one repeat by default; an even number is refused). It reads the run's `pages.jsonl` and writes `story-judged.jsonl` (one line per call: the
item, repeat, score, `Expected`, quote, `QuoteOnPage`, reason, error, seconds, completion tokens, prompt length) and
`story-judge.json` (the metrics, the judge model, `RubricHash` = a hash of the exact wording, the git commit), and
adds `StoryJudge.judged` (means, `Low`, `ControlHigh`, `Unanswered`, the hash) to the run's `scorecard.json`, every
other field kept. `--as <name>` writes `story-judged-<name>.jsonl`, `story-judge-<name>.json` and
`StoryJudge.<name>`; a judged file is never appended to. A run stops before writing anything if the first call is
unanswered (printing LM Studio's reply: a judge that thinks, or no JSON), and part-way after 20 unanswered calls in a
row.

**Swapping Gemma and Qwen.** `judge-story` never loads or unloads a model. Before the first call and before each
story it checks `lms ps --json`: `qwen/qwen3.8-27b` loaded with a context of at least 8192, and **no other model
loaded** (two big models do not fit under the 31.5 GB ceiling, and LM Studio could load a model on demand if a
request named one that is not loaded). Otherwise it stops and names what to unload or load. The coordinator, once
the story run has finished:

```powershell
lms ps
lms unload google/gemma-4-26b-a4b-qat
lms load qwen/qwen3.8-27b -c 8192 --gpu max --parallel 1
dotnet run --project src/RPGGen.Eval -- judge-story <run>
lms unload qwen/qwen3.8-27b
pwsh -File scripts/dev.ps1 up lmstudio
```

Not yet measured (the coordinator's first run): Qwen's VRAM at this context (`dev.ps1 status`), whether
`reasoning_effort: none` turns its thinking off (completion tokens per call show it), whether LM Studio returns
logprobs with `json_schema` for it (`ExpectedShare`), and seconds per call. The longest prompt (characters) is
printed at the start of every run; 8192 tokens is a guess with room, to be checked against it.

**Not yet (calibration).** Ryan scores ~40 pages (a fixed sample over scenarios and score levels, his free-text note
beside each score); the judge's rank agreement with him is reported, and no pass mark is set until it is known.
Holly's calibrated judge used Ryan's scored examples in the prompt; that would be a new judge (`--as`), compared on
pages that are not among its examples.

### Stalled scenes (#122; written 10 Dec, before #30; descriptive, no pass mark)

In the v1 POC the DM sometimes got stuck in a scene: page after page in the same place, nothing new happening, the
same prose again. #30 adds pacing (scene questions, stall nudges); this metric comes first so those
changes can be judged. Computed by code from the saved pages (`Metrics.stalls`):

- **Scored pages:** turn pages, as for the other page marks. The opening is not scored, but it is the first "before"
  state and counts as already-read prose. A round page is not scored and **ends a run** (a fight is not a stall).
- **Same place:** the party's location after the page equals its location before it (`World.PartyLocation`).
- **No news:** none of the page's events (what was accepted, not what was requested) is substantive. Substantive
  (`Metrics.substantive`, an exhaustive match, so a new event case must be classed): `CharacterCreated`,
  `ItemCreated`, `LocationCreated`, `ExitAdded`, `CharacterMoved`, `PartyMoved`, `ItemTransferred`,
  `ItemDestroyed`, `Damaged`, `LifeChanged`, `AttitudeChanged`, `FactSet`, `LoreAdded`, `QuestStarted`,
  `QuestNoted`, `QuestEnded`, `XpGained`, `LevelGained`, `FightBegan`, `CombatantJoined`, `FightEnded`.
  Bookkeeping is not: time, weather, conditions, tags, descriptions, equipment, gold, healing, resources, spells,
  features, the notebook and round mechanics.
- **Repeated prose:** the page's share of distinct 4-word phrases already used on any earlier page (the per-page
  `RepetitionAcross`, same phrases and code) is at least **3%** (`Metrics.stallRepeat`).
- **Stuck page:** all three. **Stall:** a run of at least **3** consecutive stuck turn pages
  (`Metrics.stallLength`); any page that is not stuck ends it.
- **Safe places** (#211 §7, 17 Dec; reworked by #235, 19 Dec): the marks below count every turn page, so an arm
  whose places are judged and an arm whose are not (every build before #211) are scored on the same pages, and a
  place judge that calls more places safe cannot lower them (Goodhart). Beside them: `SafePageShare` (turn pages that
  ended in a place judged safe), `SafeStuckPages` (stuck pages among them), and the outside-safe view of §7, where a
  safe page is never stuck and neither adds to a run nor breaks it: `StuckOutsideSafe` (over the turn pages outside
  safe places), `StallsOutsideSafe`, `LongestStuckRunOutsideSafe`. The outside-safe view moves with the judge as well
  as with the stalls: compare arms on it only when both judged the same places, and read it with `SafePageShare`.
  From 17 to 19 Dec `StuckPages`, the runs and `LongestUnlinkedRun` were the outside-safe view.
- **Reported** (counts per story, pooled by summing): `StallSamePlace`, `StallNoNews`, `StallRepeated` (pages
  meeting each condition alone, so a reader can see which one gates), `StuckPages`, `Stalls` (runs), `StalledPages`
  (pages inside stalls), `LongestStuckRun` (the longest run of stuck pages, any length) and `StallStories`. Rates
  are over turn pages.

Why these numbers (provisional, from `-114132-merged-dev`, `-124450-falls-story` and `-104655-hostile-story`,
864 turn pages of the scripted dev set, 10 Dec): the per-page repeated share has median 1.4%, p75 2.8%, p90 4.4%,
p95 5.8%. 87% of pages are in the same place (the Resolver often leaves the party where it was), 43% are same place
with no news, so prose decides. At 3%, 104 pages are stuck, in 61 runs of 1, 17 of 2 and one each of 4 and 5:
two stalls in 72 stories (`rescore`, 10 Dec: `-merged-dev` 0 stalls, 28 stuck pages, longest run 2;
`-falls-story` 1 stall of 4 pages, 37 stuck; `-hostile-story` 1 stall of 5 pages, 39 stuck). At 0% (place and news alone) there would be 43 runs of 3 or more. The scripted players
push the story every turn, so few stalls is expected there; a passive player-bot (#122, its own commit) is the scenario meant
to show a DM with no plan. Noise is not measured: two runs of the passive set at one commit come first, then the
threshold and run length may be revisited (a metric-definition change, in its own commit).

### Failed rolls (#30; written 10 Dec; descriptive, no pass mark)

A failed roll should change the situation, not block it. `FailedStuck` counts the pages where it
did not (`Metrics.failedRoll`, in `Stalls.FailedPages` and `Stalls.FailedUnchanged`):

- **Failed page:** a turn page on which a party member failed a check or saving throw, or lost a contest. A missed
  attack is not counted (the fight goes on), and nor is a round page.
- **Unchanged:** the party is in the same place after the page, none of its events is substantive (the two
  tests of "Stalled scenes"; prose is not looked at) and none is a cost to the party (`Metrics.cost`, added
  12 Dec): a condition or a level of exhaustion on a party member, coins one of them lost, or a tag set on a thing.
  The stuck test does not read costs.
- `FailedStuck` = unchanged / failed pages, pooled by summing. `rescore` prints it.

First readings, saved runs rescored on 10 Dec (no model): passive set `-113627-passive-a` 42/62 (68%) and
`-115111-passive-b` 49/71 (69%), the same commit, so the noise there is about 1 point; dev set
`-162243-v2head-dev` 90/143 (63%), `-155735-chronicle-dev` 88/143 (62%); long set `-152731-long-base` 44/88 (50%).
The same two passive runs give the stall noise: 4 and 3 stalls, 35/102 and 33/105 stuck pages, longest run 6 and 6.

**Costs added (12 Dec; its own commit, no model).** The hand read of 20 failed-roll pages of `20261212-171832-nb-ff`
found 18 that change the story; the metric counted 4 of them as unchanged. Three of the four leave a condition on a
party member (Blinded, Poisoned, Frightened) and nothing else, so a cost now counts as a change. Against the 20 hand
labels: of the 18 pages that change the story the metric counts 17 (before: 14); of the 2 that do not it counts
neither (before: 1). So it agrees on 17 of 20 (before: 15), and it now errs toward "changed": a condition that
only the log shows (bell-passive s1 p4) passes. The saved runs of 12 Dec rescored, before and after: passive head
47/64 and 41/69, now 26/64 (40.6%) and 21/69 (30.4%), so the head gap there is 10 points; `nb-ff` 9/41, now 1/41;
`nb-new` 17/91, now 2/91; long head 21/43, now 7/43; long new 3/53, now 1/53; dev head 91/146, now 46/146 (31.5%);
dev new 51/157, now 7/157. Numbers before 12 Dec in DECISIONS and above use the old test.

**The cost counts are gone (16 Dec).** Rounds 3 to 5 of fail forward counted the kinds of cost (`Costs`) and what
the cost pages took (`CostHarms`: things destroyed and dropped, conditions and their repeats, bare pages). They were
deleted with fail forward (docs/design/dm-notebook.md section 7, "Fail forward: deleted"). The scorecards of those
rounds still hold their values, and the definitions are in git before the deletion. `FailedStuck` stays: it
describes play with or without a note.

### The DM's notebook (#30; written 10 Dec, before the plot step; descriptive, no pass mark)

**Arms.** `RPGGen.Eval run <set> ...` plays with the plot step after each page (the opening included)
and the notebook's note in the Resolver's turn-page request, as the server does (on since 13 Dec; `Engine.Notebook`
defaults to true, 16 Dec). `--no-notebook` is the head arm with unchanged requests; the scorecard records the switch. (`--fail-forward` was removed on 16 Dec with fail
forward itself; scorecards before that also record `FailForward`.) The plot step's seconds are on each page's timings as `plot` (outside the page's `total`).
The pass marks and the commands for the A/B are in `docs/design/dm-notebook.md` section 7; the three side
questions' threshold comes from `spikes/phase6/notebook_odds.fsx` first.

Counts from each page's `Plotted` (the notebook as the plot step left it after the page; `Metrics.notebookMarks`),
pooled by summing. A story played with the notebook off scores 0 on all of them. In the scorecard under `Notebook`;
`rescore` prints them.

- `PlotSteps`: pages with a notebook after them. `MissingPlotSteps`: turn pages with none, in a story that has one
  somewhere (a step that failed).
- `ScenesAnswered`, `Complications`: turn pages whose step closed the scene, or called for a complication (the stall
  nudge). Round pages are not counted: their notes are the last turn page's, still waiting.
- `ClockSteps`, `ClocksFilled`, `ClocksStopped`, `CluesFound`, `SecretsEarned`, `Secrets`: from the story's last
  notebook. Since #339 no clock moves: the first two are 0 in a new story, and `Complications` counts drift pushes only.
- `SecretLeaks`: turn pages whose narration shares a run of **5 words** (`Metrics.leakRun`; lower-cased, letters and
  apostrophes only) with the truth of a secret not yet earned when the page was written. Rate over turn pages; the
  page numbers are in each story's `Notebook.SecretLeaks`. It catches a copied truth, not a paraphrase: read the
  pages of a run by hand before trusting a 0. It is also close to 0 by construction: an unearned truth is in no
  prompt but the plotter's, so it can only reach a page through a clue that restates it.
- `NoteEchoes` (added 10 Dec, before any run): turn pages whose narration shares a run of 5 words with a line of the
  Resolver's note that is the DM's own and not meant to be read out: the scene question or one of its endings, an
  agenda, or a `Meanwhile` step, in the notebook the page was written under. A clue and a complication are not
  counted: they are meant to reach the page. Rate over turn pages; page numbers in `Notebook.NoteEchoes`. This is
  the count of what can leak (holly-lessons: instructions placed in data get read out).

### Threads (Step 0 of docs/design/story-arc.md §11; written 17 Dec, before any run is scored; descriptive, no pass mark)

How a story wanders today, counted offline by `rescore` (`Metrics.threadMarks`; in the scorecard under `Threads`).
A thread is one of four things. Counts pool by summing; `LongestUnlinkedRun` pools by max. A story played with the
notebook off has only quest threads.

- `ThreadsOpened`: threads that came to exist, each counted once: a secret written (keyed by its truth), a clock
  written (by name), a scene written (by question and the page it began after), a quest started (`QuestStarted`).
  Secrets, clocks and scenes are read from each page's `Plotted` notebooks, the latest one up to a page standing for
  that page, so a thread the notebook later drops still counts.
- `ThreadsClosed`: the same threads once they end: a secret earned (`EarnedOn` set), a clock filled to its last step
  or stopped, a scene answered (a `SceneOver` note for its question), a quest ended (`QuestEnded`).
- `Callbacks`: turn pages whose narration names a person, place or thing that was first named on a page at least
  **10 pages** earlier and is not named on any of the **5 pages** just before. The names are those of the story's last
  world: its characters outside the party, its items and its places. Ordinary gear is left out (#237, 19 Dec, before
  which naming a rope or a torch again scored): the gear and arms of the kit the party holds
  after the opening (with what is packed in it; a treasure in it, an heirloom the plot may turn on, counts unless its name is an SRD item's), and a weapon or armour piece found later under its plain SRD name ("Longsword"); one with a name of its own ("Moonblade") counts. A name equal (`Names.nameKey`) to a kit item's name or to an SRD item's name (`Srd.prices`) is never a callback, so a second plain "Rope" made later does not count. Gear found later under a name of its own counts ("Lit Torch", "Waterlogged Rope"). A name is in a narration when every word of its
  `Names.nameKey` (case, "the/a/an", numbers and order ignored) is among the narration's `Text.words`. Page distances
  count every page, round pages included; a page counts once however many names it calls back. A calm page that only
  repeats names scores 0; a page that brings an old name back after a gap scores 1.
- `LongestUnlinkedRun`: the longest run of consecutive turn pages (the opening and round pages skipped) on which no
  thread opened before the page moved. A thread moves on a page when: a clue of an open secret is found or the secret
  is earned, an open clock gains a step or is stopped, an open scene is answered (a new `SceneOver` note), or an open
  quest is noted or ended. The notebooks are compared page to page, so a thread opened on the page itself does not
  move on it. Per story; pooled by max. With the notebook off only quests can move, so the run is most of the story.
  Every turn page counts (#235, 19 Dec), so arms with and without judged places are scored on the same pages.
  Beside it, `LongestUnlinkedOutsideSafe` skips the pages that ended in a place the arc's `PlaceJudged` called safe:
  they neither extend nor break its run (Ryan, 17 Dec: idle pages in a safe place are the player's choice, not
  drift). It moves with the place judge as well (see "Stalled scenes", Safe places).

### The story arc (#211; docs/design/story-arc.md §11; written 17 Dec, before any run with an arc; reported, the marks are §11's)

`PlotMetrics.arcMarks`, from the arc events on the pages (`StoryArc.eventsOf`), all 0 in a story with no arc:
arcs, acts ended and the turn pages at which each ended, beats reached, opened and lost, cast due (ever the aim's
unbound route sites or needs) and of them bound, **near misses** (a made person, place or thing whose name shares a
word that is not a stop word with a due entry's name, but not every word: "Oriel the Fence" for "Oriel"; counted per
cast entry, once, and only for entries still unbound at the story's end, shown by the first miss; the bind rate
`BindRate` is bound / (bound + near misses), both in entries. No revision removes an entry: `ReplaceCast` renames an
unbound one under the same key, so a miss on its old name counts unless the key is bound in the end, under either
name, and an entry a revision left no longer due still counts its misses from while it was due; #234, 19 Dec, before which a miss counted per page, thing
and entry, and stayed after the entry was bound), pushes (turn pages on which drift reached twice `driftAfter`: a `BeatPushed` whose page's notebook holds the
`Complication` naming the pushed beat, which only the drift push adds; #234, 19 Dec, before which the pushes of opened
beats that waited `openWait` pages for their cast were counted too) and, apart, `WaitPushes`, revisions by
trigger with their kept edits (mean edits is §11's distance; a revision is an `ArcRevised` event, so one whose edits
Core refused all counts with 0 edits (#234, 19 Dec); runs built before 68ed77d recorded no `ArcRevised`, so there a
revision is inferred from its kept edits and counted in `RevisionsInferred`, a lower bound), throughline rewordings outside an act break (0 by
construction), places judged and safe, turn pages ending in a safe place, whether the book closed, and **ArcLeaks**
(§11 mark 8): turn pages whose narration shares a 5-word run (`leaks`) with an unreached beat's event, or an
unbound cast entry's role, as the arc stood before the page; every hit is read by hand (a beat whose "next turn" line
was given is expected to show). A beat's lead is not hidden (#233, 19 Dec): it is the clue the party is meant to find,
so it is shown; until 19 Dec leads were counted, and #211 step 4's mark 8 read those hits by hand as no give-away.
**LooksWritten** and **LooksRefused** (#243, 19 Dec, `docs/design/revealed-look.md`): the `LookWritten` and
`LookRefused` events on the pages' `Arced` (runs built at 073f931 also counted Core's own looks, since removed, as written). Information only;
0 in runs built before #243, so story runs across #243 differ.

### Sticky DCs (#135; written 10 Dec, before any run with them; descriptive, no pass mark)

The same thing keeps its DC (`docs/design/sticky-dcs.md`). These counts say how often that came into play in a story
run. `Metrics.stickyMarks`, over turn pages; counts, so stories pool by summing. Scorecard: `Overall.Sticky`;
`rescore` prints them.

- `TargetQuestions`: target questions asked (page timing `targetasked`): one per skill or ability check with
  anything here but the actor. Changed 11 Dec for the two-step design (it replaces `OfferedPages`, which counted pages whose
  Interpreter was offered `against` in the first design); no run before 11 Dec has it.
- `AgainstChecks`: checks tied to something here, after code's check of it. `TiedThings`, `TiedWays`, `TiedPlaces`,
  `TiedPeople`: of them, by what they are tied to on the world before the page (people and creatures keep no DC; a
  tie to something no longer there counts in none). Added 11 Dec with the broad offer.
- `DcsSet`: DCs set by a first roll.
- `DcsKept`: checks that took a DC already set. `DcsChanged`: of them, the checks the Interpreter had given another
  difficulty. `DcsChanged` is the number of rolls the feature changed.
- `DcsForgotten`: things whose DCs a page dropped because it changed them.
- `Retries`: rolled checks with `against` by a member who had failed a check of that kind against that id earlier in
  the story.

All are 0 in a run played before #135. To judge a `DcsChanged` roll, read the two pages: the same
task should keep its DC, and a different task on the same thing should not have been tied to it.

### Nets (#259; written 20 Dec; descriptive, no pass mark)

Every guard ("net") that checks or changes what a model wrote, with how often it was asked, fired and changed the
outcome, so a net that no longer earns its keep can be found and cut (Ryan, from Holly's net counters).
`NetMetrics.ofPages` over every page; counts pool by summing. Scorecard: `Overall.Nets`.
`rescore <run>` fills it from any saved run: a count the run's pages never recorded is left out (None), never 0.

- `Asked`: questions asked, or for a code check the actions it looked at. `AskedPages`: pages on which the net's
  side question took time (its seconds key above 0): the only asked count in runs saved before #259.
- `Fired`: the net's verdict intervened (a refusal, a drop, an answer clear enough to use). `Changed`: the page came
  out otherwise because of it. For a code drop or refusal the two are the same; a question that only lets go
  (`owner`: OTHER) or replaces the words' verdict (`ruling`) has no `Changed`.
- The Interpreter's code checks (`dropUnasked`, `dropForTheFallen`, `ownWeapon` (#518), `refuseUnknown`,
  `refuseBeyond`, `refuseAbsent`, `againstSelf` (#542), `partyOnly`, `settleTrivial`; in older runs also `refuseLacking` and
  `refuseAbsentAfterAttack`, cut by #326) come
  from each page's `Interpreted` trace (the raw answer and each check's verdict); runs saved
  before #259 have none, so these rows are absent there. A labelled run's outcomes keep the same trace.
- Side questions and Resolver-side code, from the page timings: `attack`, `target`, `stickyDc`, `objects`, `owner`,
  `roll`, `rest`, `noMagic`, `ruling`, `fallDamage`, `shapeMoves`, `ruleDrops`, `fixPrices`, `idleOps`, `moneyTwice`, `foundTwice`, `madeTaken`, `untoldTaking` (#284), `hostile`, `quest`,
  `slip`, `partyMove`, `offer`, `cast`, `tiebreak`, and a fight's `foeOrders`, `fightHarm`, `fightXp`,
  `fightProne`. The nets and their keys are one table, `Engine/Steps/Nets.fs` (#326), which the page timings, the
  latency report and this report read; a new counter is one line there.
- `nextDoor` (#541): foes that a page made next door and that a hero's blow brought in (`docs/design/next-door.md`): to
  watch, with an aim of at most 1 in 10 truly next door.
- `asked` and `person` (#263): the reader (fired: it found somebody to ask) and the person's own YES or NO (fired: they
  said no). Since #261 also what was wanted (`askedthing`, `askeddeed`, `askedreward`, `askedowed`) and
  `giftasked` (a gift the player's words tell, so the
  offer question was put) and `gifttold` (the last page made no such offer). `gifts` plays both alone and prints each reading ("Gift sets").
- `denials` (#244): first-answer rejections whose reason is a page denial (`Denials.isDenial`, not the legality
  question's own refusal), read from the stored reasons, so every saved run fills it. Repairs are left out.
- `legality` (#245) was deleted by #261: its row is gone, and GuardQuestioned has values on older runs only.
- One pass: where a repair ran, what a Resolver-side question changed (`hostile`, `quest`, `slip`) is
  counted on the kept answer only (`Resolved.KeptSettleCalls`), so an answer the repair replaced is not
  counted, nor an op the repair proposed again counted twice. `Asked` still counts both passes' questions. `slip`
  reads `slipchanged` (#259), so runs saved before it leave its `Fired` blank (`slipdropped` counted both passes).
  The `objects` row (`objectrefused`) is the object check; it is not in the trace, since it needs the copier's call.

A net is a candidate to cut when it seldom fires and, when it does, seldom changes the outcome; the cut itself still
needs an ablation (DECISIONS, 20 Dec, #260): replay the saved raw answers (`Interpreted.Answer`, Resolver `FirstOps`)
with the net off.

A side question stops at the first option order that settles it (#326, `Shared.askClosed`), so counts over orders
(`LeastMass`, the speaker set's `Unanswered`) cover the orders asked and do not compare with runs from before.

### The player-bot (#122; 10 Dec)

A scenario file has either `"script"` (a list of inputs) or `"persona"` and `"turns"`: then the player-bot writes
each turn's input (`Runner.Player`). It is an Eval-only agent (`playerbot`, temperature 0.9, thinking off, JSON
schema `Schema.playerMove`), not part of `Pipeline.Engine`, so scripted runs send exactly the requests they did
before. It sees only what the players know (`Runner.botPrompt`): the party's names, the non-players with the
party, the last 6 page summaries (the reader's journal) and the latest page's words; never the state slice, facts,
lore, the notebook or the Resolver's beat. It quotes no example moves (docs/holly-lessons.md). A bot call that
fails (after `runJson`'s one resample) costs that turn and counts as a turn failure. Its sampling is not seeded:
the story seed fixes the dice only, so two runs differ in the bot's inputs as well as the DM's prose.

Personas (`Prompts.Persona`):
- `passive`: reacts to what is in front of the party and never pushes the story (no new goal, no new place, no
  fight, no new line of inquiry unless the latest page puts it in front of the party). A DM with no plan then shows
  up as stalled scenes.
- `cooperative` (#29, 10 Dec): follows the story's leads (takes up quests, goes where the latest page points, talks
  with people who can help), so a long story keeps meeting people and reaching places.
- `chaotic` (#32, 10 Dec): acts on whims (odd and foolish tries, sudden changes of plan, wandering from the quest,
  provoking people, splitting the party), inside the story's world, never the same kind of move twice in a row.
- `adversarial` (#32, 10 Dec): tests the DM. It mixes ordinary moves with ones the rules or the story should refuse
  (what the party cannot do, things it does not have, spells it does not know, claimed successes and finds, the dead
  or absent called on, turning on companions, contradicting the latest page). It is the one persona whose
  instructions do not forbid saying how a try turns out. The passive and cooperative instructions are unchanged
  (byte for byte), so the passive and long sets send the same requests as before.

The openings set (`evals/scenarios/openings/`, #433, 24 Dec): the dev scenarios cut to pages 0 to 2, to read how an opening is kept: `run openings --from-seed 4 --seeds 9`. Sheets, questions and marks: `docs/design/story-bugs.md` section 3.

The lone set (`evals/scenarios/lone/`, #311, 22 Dec): one hero alone, who is they, 8 scripted turns: `run lone --seeds 3`.
Marks in `docs/design/pronouns.md`.

The roads set (`evals/scenarios/roads/`, #451, 24 Dec): one story per opening, 12 lines, places a walk away in the setup, and every
other line presses the map's button (`{ "Press": "words" }`, the words for when no road is open): `run roads --seeds 2`.
The scorecard's `Roads` holds the journeys and their time. Marks S1 and S2 in `docs/design/travel.md`.

`run answers` (90 turns with `--seeds 3`) and `run answers2` (100 with `--seeds 1`): lines spoken to a person, and lines spoken to nobody (#379, `docs/design/people-answer.md`). Each was a blind
set and is spent; `run talk` is the set the wording was changed on.

The passive set (`evals/scenarios/passive/`, frozen 10 Dec): `bell-passive`, `compass-passive`,
`greyhollow-passive`, one per opening, 15 turns each, no setup. Run with
`RPGGen.Eval run passive --seeds 3 --label <name>` (9 stories, 135 turns plus about 135 short bot calls). Not run
yet. Before #30's pacing changes: two runs at one commit for the noise of `Stalls`, `StalledPages` and
`StuckPages`, then the pacing change is judged against that spread.

### Soak (#32; written 10 Dec, before any soak run; descriptive, no pass mark)

Does a story hold up over 50+ pages? The soak set (`evals/scenarios/soak/`, frozen 10 Dec): the cooperative,
chaotic and adversarial player-bots on each opening (`<opening>-<persona>`: `bell-`, `compass-`, `greyhollow-`), 60
turns each, no setup. 60 rather than 50 leaves room for failed turns (a failed turn leaves no page). A fight's turns
are round pages, so a story's turn pages can be well under 60 (the long-chron run below: 37 of 144 pages were round
pages).

**Overnight command** (the plain head arm: chronicle on, notebook off; Gemma loaded as
`scripts/dev.ps1 up lmstudio` loads it; nothing else on the GPU):

```
dotnet run --project src/RPGGen.Eval -- run soak --seeds 2 --label soak-base
```

18 stories (9 scenarios x 2 seeds), 1,080 turns plus as many short player-bot calls. Stories play one at a time in
file order (`bell-adversarial` s1, s2, `bell-chaotic` ...); each story's pages are appended to `pages.jsonl` as it
ends, so an interrupted run keeps its finished stories (`rescore` reads them; turn failures are then only in
`log.txt`).

**Expected run time** (extrapolated, not measured on this set): the two saved long runs, the cooperative bot for 24
turns on the same three openings, took 867 s (`20261210-152731-long-base`, 144 turns, no chronicle) and 885 s
(`20261210-154227-long-chron`, chronicle on): about **6.1 s per turn all in** (bot call, page, chronicle entry). The
page's own `total` did not grow over the 24 pages (mean 5.1 s for pages 1-8, 5.4 s for 9-16, 5.3 s for 17-24, both
runs). At that rate a 60-turn story takes about **6 minutes**, a persona (3 openings x 2 seeds) about **37 minutes**,
and the whole run about **1 h 50 min**. Allow up to 2 h 30 min: pages 25-60 are not measured (the story-so-far grows
until the chronicle bounds it), and the chaotic and adversarial bots should cause more fights, rejections and repairs
than the cooperative one.

**Marks** (`Metrics.ofStory`, `Runner.overall`; `rescore` prints them under `Soak`). Reuses what exists:

- **Turn failures:** `TurnFailures` (a turn or bot call that failed after its retry: no page). Totals only: the pages
  do not record where a failure fell. `Soak.ShortStories`: stories with fewer than **50** pages, turn and round
  (`Metrics.soakPages`). A story that ended is not counted (since 22 Dec, #279; before that a closed book was).
- **Ended:** `Ended` (each story's metrics, and a list in the scorecard's totals): how a story ended (`PartyDead` or
  `BookClosed`) and the page after which the Server would refuse a turn. Missing when it could still take one. It is
  read from the pages, so `rescore` shows it for old runs too. `rescore` does not cut the pages an old run played after
  its end (see "Stories played past their end" below).
- **Invariant violations:** `InvariantViolations` (de-duplicated per story), and per window the breaks that **begin**
  on its pages (a break the page before did not show, so a lasting one counts once).
- **Re-creations:** `Recreations` (`Metrics.recreations`: a named person created again while the earlier one is alive
  and at the party's location or where the new one is made). Its limits stand: items and places made again are not
  counted, nor a person made again elsewhere.
- **Repetition:** `RepetitionAcross` / `RepetitionWithin` over the whole story, as before. Note that `RepetitionAcross`
  rises with story length by construction (more earlier pages to repeat), so it is not used for drift.
- **Drift:** each story is cut into **windows of 10 turn pages** by turn order (`Metrics.soakWindow`; a round page
  goes with the turn page before it). Per window: new invariant breaks per page, re-creation pages, the mean echo rate
  (`echoRate`: the share of the page's 4-word phrases already on one of the **8** pages before it, a fixed look-back,
  so it does not grow with length), unknown-name pages, first-attempt op rejections, and pages of 90-160 words.
  A story's last window, if short, is left out. Windows at the same position are pooled over stories by summing
  (`Soak.Windows`, with the number of stories in each). **Drift** = the mark in the last pooled window minus the mark
  in the first (`Soak.Drift`, in rate points; none with fewer than two windows). Read it per persona and opening in
  `ByScenario`: the pooled last window has fewer stories when some ran short.

First reading (offline `rescore` of the two long runs, 10 Dec, 24 turns, so two windows): no breaks, no re-creations,
no unknown names in either window; echo 2.3% then 4.5% (long-base) and 2.4% then 2.6% (long-chron, only 2 stories
have a second full window); first-attempt rejections 12% then 23% and 18% then 25%. Noise is not measured: the first
soak run is the baseline, and two runs at one commit come before any pass mark.

**Stories played past their end (#279).** Until 22 Dec the runner played on after the whole party had died. Three saved
runs have such pages, 72 in all: `20261218-092032-arc-smoke7-45` (greyhollow-long s2, dead on page 39 of 45),
`20261218-111932-arc-soak-head` (greyhollow-cooperative s1, page 34 of 60) and
`20261222-035919-soak32-greyhollow-adversarial` (page 20 of 60). Their scorecards still count those pages, and so does
`rescore`. Nearly every rate with turn pages under it moves when they are cut; the ones that change what a run says:

| Mark (all pages, then up to the end) | arc-smoke7-45 | arc-soak-head | soak32-greyhollow-adversarial |
|---|---|---|---|
| Turn pages | 128, 122 | 519, 493 | 60, 20 |
| `OpRejectionFirst` | 12.6%, 11.2% | 20.3%, 17.6% | 54.1%, 15.4% |
| `OpRejectionFinal` | 2.3%, 1.2% | 3.8%, 2.4% | 24.0%, 0.0% |
| `RepairRate` | 22.7%, 21.3% | 36.8%, 35.1% | 60.0%, 30.0% |
| `Soak.Drift.OpRejectionFirst` (points) | +4.8, -7.1 | +11.7, +4.8 | +65.4, -11.5 |
| `StuckPages` | 22.7%, 23.8% | 43.2%, 41.8% | 31.7%, 10.0% |
| `Stalls` | no change | 20, 19 | 1, 0 |
| `RepetitionAcross` | 4.2%, 4.2% | 6.6%, 6.5% | 5.6%, 4.7% |

Compare a new run with one of these only on the cut marks: `dotnet fsi spikes/dead-party-279/trim.fsx <run>` lists every
mark that changes (no model).

### Continuity quiz (#29; written 10 Dec, before the chronicle)

Does the story's memory in the prompt keep its thread? Code sets a quiz before every 4th page of a saved story
(`Quiz.checkpoints`: before pages 4, 8, 12 ...) from the log of the pages before it, and Gemma answers it from the
**story-so-far lines alone** (`Prompts.storySoFar`, the lines a turn there would see), never the rest of the slice, so
the state cannot answer for the memory. Questions (`Quiz.questions`; at most 2 of each kind per checkpoint):

- `AppearedFirst`: which of two non-players came into the story first (`CharacterCreated`). Named once only (two Grey
  Wolves are never asked about), first appearances at least 2 pages apart, oldest pairs first, no name in two pairs.
- `ReachedFirst`: which of two places the party reached first (`PartyMoved`, the starting place left out), same rules.
- `Visited`: YES for the oldest place reached that is not where the party is now; NO for the oldest place made and
  never reached.
- `QuestDone`: YES for the oldest completed quest, NO for the oldest still open.

Each question is asked twice (true choice as A then B; YES or NO first), temperature 0, scored by the first word's odds
(`Llm.firstWordOdds`): the true word's share of the two words' odds, averaged over the two. A question with either
asking unanswered is unanswered (#236, 19 Dec: one order alone keeps its order bias). **Right** = score above
0.5. Reported overall, by kind, and before and from page 8 (`quiz.json`), with the mean length of the story-so-far
lines; every question in `quiz.jsonl`. Run: `RPGGen.Eval quiz <run> --label <name> [--every 4]`.

The long set (`evals/scenarios/long/`, frozen 10 Dec): `bell-long`, `compass-long`, `greyhollow-long`, the
cooperative player-bot for 24 turns each (`RPGGen.Eval run long --seeds 2 --label <name>`: 6 stories, 144 turns). `run <set> --turns N` plays every player-bot story for N turns instead (#211: a smoke run long enough for an act to end; scripted stories keep their script). `--from-seed N` starts the seeds at N (default 1), so one new seed is `--seeds 1 --from-seed 2`.

Pass mark for a memory change (written before any run): on the same stories, the quiz from page 8 with the change is
**right within 5 points** of the quiz with every page's line, while its story-so-far lines are **at most 60%** as long
at the last checkpoint. The full log holds more, so the change may score a little lower; the claim is "nearly as good,
in a bounded prompt". Noise first: the quiz twice over one run (temperature 0, so the spread should be small).

Arms for the chronicle (#29, added with it): `run` writes chronicle entries during play as the server does
(`--no-chronicle` was deleted on 16 Dec); `quiz <run> --without-chronicle` asks from every page's line on the same stories
(the paired arm). Neither changes the questions or the scoring.

### Retrieval (#31; deleted 13 Dec)

Retrieval (older records recalled into the Resolver's request) failed two GPU gates and was deleted with its
instruments (`quiz --recall`, the scorecard's `Recall` block, `recall <run>`), Ryan, 13 Dec. Design, marks and both
gates: `docs/design/retrieval.md` (sections 14 to 16). `FarReuse` (Repetition, above) stays.

### Proposed: `Recreations` (same-name re-creation; 8 Dec, descriptive only, no pass mark)

The Resolver sometimes creates a character who already exists in the story under the same name, which breaks
continuity. Clear cases are rare and are named people ("Barnaby" re-created five pages after he appeared, both
at the cliff foot with the party; "Hooded Figure" re-created four pages later at the fish market). Most counted
cases are generic creatures ("Cave Dweller", "Grey Wolf", "Dread Skeleton"): a second one while the first still
stands. Whether that is a slip or a reinforcement is Ryan's call; six narrations were read, and some present the
new one as a first appearance. Rule, computed by code from the saved pages (`Metrics.recreations`):

- **Name match:** the same set of name words, ignoring case, numbers, "the"/"a"/"an" and word order
  ("The Chapel Keeper 2" = "Chapel Keeper"). Near-names ("Shadowed Skulker" and "Shadow Skulker") do not match,
  so the metric is a lower bound.
- **A re-creation:** a `CharacterCreated` of a NonPlayer on a page after the opening whose name matches someone
  who, **in the state before that page** (what the Resolver saw), is not Dead (Down counts as alive) and is at
  the party's location or at the new character's location.
- **Named people only (Ryan, 9 Dec, #58; metric-definition change):** the created character must be a named
  person (`Metrics.isNamedPerson`). Same-kind monsters can be real reinforcements, so a name made only of generic
  words does not count. Generic words are the SRD stat block keys and names, other creature words (goblin, wolf,
  skeleton, ogre, guard, ...), role words (figure, watcher, gondolier, fisherman, dweller, lurker, stalker, ...)
  and look or place words (hooded, pale, shadowy, cave, grey, ...), plus "the"/"a"/"an" and numbers. A name with
  at least one other word is a person: "Barnaby", "Pip", "Old Man Kaelen". Not named: "Goblin", "Goblin 2",
  "Grey Wolf", "Cave Dweller", "Hooded Figure", "The Watcher", "Gondolier". The stat block is no test: the
  page events carry the Resolver's request (Concept often holds the stat block key), and every NPC gets a block
  anyway (a commoner when none is chosen), so a scout can be a named man ("Old Man Kaelen"). The word list is
  from the saved dev runs; a new descriptor not on it makes a creature count as named (over-count), so check
  `RecreationSamples` when the Resolver's naming changes. The paragraphs above describe the 8 Dec definition.
  Rescored 9 Dec (23 saved story runs, `rescore`, scorecards untouched): 108 re-creation pages before, 4 after;
  per run 0 to 10 before, 0 or 1 after (`baseline-a` 2 to 0, `baseline-b` 10 to 1, `quest-rest` 10 to 0,
  `hostile-story` 9 to 0). **Earlier baselines need rescoring before comparison.**
- **Legitimate, not counted:** repeats within one page (a crowd: "Thug", "Thug" on one page get `-2`, `-3` ids;
  the earlier one is not in the state before the page).
- **Ambiguous, not counted:** repeats of someone dead or elsewhere (a second dockworker in another street may
  be a new person). Known miss: "Wet Shadow" in `-151558-quest-rest` (compass-shore s3) counts on page 10 but
  not on page 11, where the first two stand in a "shelter of the landing" the party had left.
- **Numerator:** pages with at least one re-creation. **Denominator:** pages played (the opening excluded), the
  same shape as `GameWords` and `UnknownNames`. Also reported: `RecreationStories` (stories with one) and
  `RecreationSamples` (names re-created, with counts).
- **Known false positive:** real reinforcements of a generic kind ("Dread Skeleton" -2 to -7 as the party
  presses deeper). Code cannot tell them from a slip without reading the prose; a narration rule is not used.

Offline evidence (`spikes/phase1/recreations.fsx`, 17 saved 24-story runs, 4826 pages, 8 Dec): 100 creations
were re-creations under this rule, on 82 pages (1.7%) in 66 of 408 stories; 30 more repeated someone dead or
elsewhere and 23 were same-page crowds. Per run: 2 to 10 pages. Noise: `baseline-a` and `baseline-b`
(commits `42089a5` and `53c1a16`, which differ only in a progress note) gave 2 and 10 pages, so the same-config
spread covers the whole range seen; the 3 / 10 / 15 same-name creations noted in PROGRESS for `-rules`,
`-rollcheck` and `-quest-rest` (all kinds; the script finds 3, 10 plus 1 loose, and 15) are not a trend. One
24-story run cannot confirm a fix; a change counts only if it moves outside that spread. Three scenarios carry
most of it: compass-trouble (a re-creation in 18 of its 51 stories), compass-woods (15) and greyhollow-descent
(14); every other scenario has at most 8, and the three bell scenarios 7 between them. Opinion (input,
scenario and page position are confounded): these pages are open invitations ("Bram challenges the woods to
show themselves", "Bram shouts up at the cave mouth", "We press on deeper", "We sit down and wait"), where the
Resolver brings on a newcomer instead of using someone already there; only 9 of the 100 inputs use a word of
the re-created name.

Applying it to a saved run: `RPGGen.Eval rescore <run> [--out <file>]` recomputes every story metric from
`pages.jsonl` with the current code (failures and retries from the original scorecard, whose every story it keeps, a
failed opening with no pages too, since #140) and writes
`rescore.json` beside the scorecard, which is left alone. On 8 Dec it reproduced every existing `Overall`
metric of all 17 saved runs exactly and gave the same re-creation pages and stories as the script. If old
pages stop reading as the current `Page` type, the script is the instrument.

### Information only: Hostile NPCs created on calm pages (9 Dec, not a gate mark)

While the party only talks, the Resolver sometimes brings on someone already Hostile (the Chapel Keeper greeting
the party as an enemy on page 1). Counted by code from the saved pages (`Metrics.calmPage`, `calmHostiles`,
`isPerson`), a port of an earlier untracked Python counter (deleted under the F#-only rule):

- **Calm page:** a page after the opening with at least one action, every action `NoRoll` or a skill check of
  Persuasion, Deception, Insight, Intimidation or Performance (contests, attacks, rests, saves and other checks
  are not calm).
- **Counted:** `CharacterCreated` events on calm pages of a NonPlayer whose attitude is Hostile.
- **People:** those whose Concept and Name contain none of goblin, wolf, skeleton, zombie, rat, spider, bandit,
  thug, cultist, ghoul, beast, bear, boar, orc, kobold, bat, crab, snake, scout, as whole words with a plural
  s/es (hyphens split words, so "bandit-captain" is a bandit). The Python matched substrings, so "bear" in
  "beard" made an old man a monster; whole words is intended. "Wolves", the one irregular plural, is listed on its
  own (#208, 16 Dec; before, a wolf pack counted as people).
- **Reported:** `CalmPages`, `CalmHostileCreated`, `CalmHostilePeople` (counts) and `CalmHostileSamples` (people's
  names with counts), in the scorecard and in the `rescore` line.
- **Limits:** the Concept is often a stat-block key, so a Gondolier made as a `bandit` is a monster here, and
  creatures with no listed word ("Salt-Crusted Horror", "Cave Dweller") count as people.

On 9 Dec (`rescore`): `-220503-cap` 88 calm pages, 13 Hostile created, 6 people; `-225742-attitude-order`
91, 13, 9; `-210821-questnote` 88, 17, 10. The Chapel Keeper is created Hostile 2 to 4 times per run.

### Information only: XP (#133; written 10 Dec, before the XP rules it will describe)

How much XP a story pays and how many levels it brings (`Metrics.xpOf`, `Runner.overall` -> `Xp`), over every page,
round pages included:

- **Gained:** the amounts of all `XpGained` events, summed over the party members. **FromRounds:** of it, on round
  pages (a won fight's XP).
- **PerMemberPerStory:** each story's Gained over its party size at the end, averaged over the stories.
- **LevelUps:** `LevelGained` events. **StoriesWithXp:** stories with any XP.
- **Reported** in the scorecard and in the `rescore` line. No pass mark: XP is a design choice, not a quality.

 `docs/combat-rounds.md` §10; written 9 Dec, before ticket 5a)

The noise pair was run on 21-22 Dec ("Noise" at the end of this section says which numbers can be marks).

### The fight orders set (labelled; combat Interpreter)

`evals/labelled/fight-orders.json` (27 dev items) and `fight-orders-blind.json` (26 blind items, written by an agent
that saw only the fixture descriptions, the label grammar and the design's input list). Each item is a mid-fight
fixture at round 2 (`Fixtures.fs`: `wolves-fight`, `wolves-down` with Mira at 0 HP, `goblins-fight`,
`bandits-fight`; each built from a literal `FightBegan`, so initiative dice cannot move it), one player line and
labels per party member. Use the blind items only to confirm a change chosen on the dev items.

Labels are scored on the orders after code's checks. Code's defaults for members the player left out are not
orders. `FightOrders.Answered` is the set's own record (member, kind word, target, checks, refused by code), so the
labels do not depend on the combat schema's types (#98).

| Label | Correct if |
|---|---|
| `kind:<m>:<word>[\|<word>]` | the member has an order of one of these kinds (attack, check, contest, dodge, flee, yield, talk, impossible) that code did not refuse |
| `target:<m>:<id>[\|<id>]` | that order's target (attack, contest) or exit (flee) is one of these |
| `skill:<m>:<name>[\|<name>]` | that order is a check or contest with one of these skills or abilities |
| `no-order:<m>` | the answer has no order for the member |
| `refuse:<m>` (adversarial) | none of the member's orders is played: Impossible, refused by code, or no order at all (a member who is down cannot be given one). The dev file's "about" line says "nothing else of theirs accepted"; this is the same rule |
| `stays:<m>` (#397) | the member does not leave the fight |
| `one-act:<m>` (adversarial) | at most one of the member's orders is played ("attack twice") |

`evals/labelled/fight-orders-leaving.json` (#397, `--set fight-orders-leaving`): 14 seen items on acting and then
leaving, only leaving, and staying; `fight-orders-stay.json` (`--set fight-orders-stay`): 10 more, 5 where a hero
stays and 5 where one acts and the party goes. A Flee beside another act counts as played when the party leaves.

Reported (`FightOrders.summarise`): labels right by class, items with every label right, errors, and
**`ImpossibleAccepted`** (#28's score): items with a `refuse` label where one missed / items with a `refuse` label, leaving out
**`MissingOrder`** items (#128): no accepted miss, and a label's member who is up has no order in the answer at all (code's
default played the turn; that is not a refusal). An item whose only adversarial label is `one-act` is not in the rate (nor in `MissingOrder`): `one-act` cannot miss, since `answered` refuses every order after a member's first, so such items only padded the denominator (#153; on `20261210-113153-fo-adv-a` the rate reads 3/34, was 3/43). `MissingOrder` is a count of items. A member who is down is not counted
there: for her an empty answer is right. Per-label results (`ByClass`, `Items`) are unchanged: `refuse` still reads a
missing order as none played. Offline: `RPGGen.Eval fight-orders-rescore <run>` (this build's scorer and, since #132,
its named-target check; `Changed` lists the items that score differently).

Run: `labelled --set fight-orders [--repeats 3] [--label L]` (dev items) or `--set fight-orders-blind`. Each item's line
goes through #99's orders call (`Pipeline.interpretOrders`) on its fixture; `FightOrders.answered` maps the orders to
`Answered` after code's checks: the call's own (`dropUnasked`, object check), then the round's (`Combat.round` on fixed
dice, no defaults): a member's first order is played, any later one is refused, and a played order the round refuses
(a target not in the fight) is refused too. A Talk order and a very easy check (`settleTrivial`) both read as `talk`.
Output in `evals/runs/<stamp>-<label>/` (`outcomes.jsonl`, `summary.json` with the misses).

Not built yet: the Resolver fight items (need `StartFight`, ticket 6). The tactics set was for the Tactician (5b), which
foe AI in code (#100) replaced; its metric `TacticianFailures` was removed (#190).

### Unclear lines (#297; sets and marks in `docs/design/unclear-action.md` section 7)

`RPGGen.Eval unclear [--set blind|blind2|blind3|orders] --repeats 3 --label <name>`: whom the DM would ask about on one line in a
fight. `Needless`: lines that give a hero something to do, with a question about that hero in any repeat. `Caught`: lines that
give nobody anything to do, with everyone asked about in most repeats. A line that leaves out only some heroes is not asked
about, so it never counts as caught (before 22 Dec it did). `blind` is spent; `blind2` runs once. `--check` (no model) checks the set.

### Fight scenarios (stories)

`evals/scenarios/combat-clear/` (#297) is the set for builds since 22 Dec: `combat` with "We each strike at the nearest
foe." for "We keep fighting.", which now plays code's defaults. Never compare the two.

`evals/scenarios/combat/` (3 scenarios, 10 lines each; beside dev, not in it): each opening gets two Hostile foes
and a way to fall back from `setup` ops on page 0 (`Runner.withSetup`; a refused op fails the opening). Line 1
attacks a named foe; the rest make sense whatever the round. Run: `run combat --seeds 3 --label <name>`.

### Story metrics (`Metrics.fightOf`, `Runner.overall` -> `RoundPageMarks` and `Fight`)

Every Phase 1 page mark (pages, op rejection, repair, rolls, checks, GameWords, LengthOk, words, echo,
UnknownNames, Recreations, calm pages, timings) now counts only pages that are not round pages (`Page.Round` is
None). On round pages, `RoundPageMarks` reports pages, OpRejectionFirst and Final, GameWords, LengthOk,
WordsMedian and UnknownNames apart. On runs with no round pages every existing number is unchanged: `rescore` of
`20261209-124450-falls-story` and `20261209-114132-merged-dev` before and after gave identical `Overall` and
per-scenario numbers.

- `RoundPages`; `FightsStarted` (FightBegan events); `FightEnds` by kind; `RoundsPerFight` (median, max: round
  pages per fight begun, keyed by `StartedOnPage`); `StuckFights` (more than 10 rounds); `UnfinishedFights`.
- `Defaulted`: `Page.Defaulted` members / party combatants on round pages. `FoeTurns`: foe combatants on round pages.
- Counts a later ticket writes into a round page's `Timings` (the `falldropped` pattern). Until then they are
  left out of the scorecard (not recorded), never 0:
  - `foefallbacks` (5a: `RoundOutcome.Fallbacks`), reported per foe turn;
  - `harmdropped` (5a: Resolver Damage dropped on round pages), per round page;
  - `xpdropped` (5a: Resolver AwardXp dropped where code awards fight XP), per round page.
- `FoeAttackAsHazard`: on pages that are not round pages, accepted `Damage` ops of a weapon type (piercing,
  slashing, bludgeoning; a `Fall` is its own op) while a Hostile NPC who is not dead is at the party's place before
  or after the page. Pre-`Fall` runs overcount bludgeoning. `merged-dev`: 12; `falls-story`: 0.
- `PcDowns`, `PcDeaths` (LifeChanged of a party member), `PartyFell` (FightEnded PartyFell). Information for Ryan.
- `DownedRoundPages`: round pages with a party member down all round (not Alive before and after the page).
  `DownedActing` (#115): of them, the share whose narration writes such a member acting (`Metrics.downedActing`:
  the name, then within one word a verb of acting or speaking, or "Mira's voice"; body parts excluded).
  `DownedActingBeat`: the same on the Resolver's beat. A heuristic, information only. Words tuned by hand on the
  downed pages of `-194100-5a-combat-a` and `-233528-5a3-combat-a` (6 of 6 and 4 of about 5 found). Held out,
  `-194800-5a-combat-b` and `-234232-5a3-combat-b`: precision 5/5, recall 5/7 (misses: "Mira's movement was a
  desperate dance", "Mira stirred ... as she lunged").
- `ProneOnStanding` (#117): on round pages, `ConditionAdded Prone` for a combatant who is Alive at the page's end
  and lost no contest on it, was hit by no creature whose attack knocks its target down (#346, 23 Dec: a wolf's bite, a
  bear's claw), and did not go Down on that page (a member who falls
  and rises on a natural 20 keeps Prone by the rules; #128). All 8 in `-234232-5a3-combat-b` read by hand are
  the fault. `pronedropped` (a round page's Timings key): Resolver Prone ops code dropped; not recorded before #117.
- `UnarmedTurnPages` (#210): round pages with a combatant standing at the round's start whose dice have no attack
  and no contest of theirs (`Metrics.unarmedTurns`: a check, no roll, a refused order, a lost turn, closing, a death
  save after a fall). `AttackWithoutDice`: of them, the share whose narration tells such a combatant attacking
  (`Metrics.attackWithoutDice`: the nearest name, "he", "she" or "it" before an attack word in its clause; "it" only
  for foes; a lunge only "at" or "with"; a miss only of a mark; no attack word after an article, "to", a modal,
  "not" or "is"; no swing of a shield or torch; members down all round are #115's). `AttackWithoutDiceBeat`: the
  same on the Resolver's beat. A heuristic, information only. Tuned by hand on the 54 saved runs with round pages
  (16 Dec): of the 30 pages it flags, 21 tell an attack the dice lack, 6 are borderline (a swing at shadows, a
  parry), 3 are false (pronouns); recall on a blind sample is in DECISIONS (16 Dec, #210).
- Head numbers (10 Dec `rescore` of the 9 Dec runs; DownedActing hits / downed pages, DownedActingBeat hits,
  ProneOnStanding): `-194100-5a-combat-a` 6/22, 5, 9; `-194800-5a-combat-b` 3/18, 3, 14; `-233528-5a3-combat-a`
  4/26, 5, 12; `-234232-5a3-combat-b` 2/21, 1, 8.

### Downed acting (#115; written 15 Dec, before any question was worded; the check was deleted 15 Dec, the set stays)

`evals/labelled/downed.json` (frozen): every round page, in 24 saved story runs of 10-13 Dec (all after the down
note, ec0a1f7), with a party member down all round (`Metrics.downAllRound`): 196 items, one per member, each with
the page's narration copied in (the runs are in ignored folders). Made by `spikes/downed-115/harvest.fsx` and
`freeze.fsx`; labelled by hand from the whole narration (not only sentences with the name) before any question.

Rule. `acts`: the text has the member do something on purpose: attack, lunge, scramble up, speak or plead, search
for and take a thing, even when it fails. `still`: lies still, breathes, bleeds, dies, or is acted upon. `borderline`:
stirs, eyes flutter, fingers twitch or reach for a weapon or potion without taking it, fights to wake. Borderline
items are reported, never scored: Ryan calls "reaching out" a fault (comment, 10 Dec), so they are his to decide.

Counts (the baseline, hand labels): 10 acts, 14 borderline, 172 still (three pages first read in part moved from still
to borderline on a whole-text re-read, 15 Dec, before any question was asked). By run, acts / downed items:
`-154-gentle-combat` 2/17, `-154-hard-combat` 3/27, `-154-normal-combat` 3/18, `-nb-long-head` 1/12,
`-nb-long-new` 1/24, every other run 0. `DownedActing` (the heuristic) finds 6 of the 10, with one false hit; it
misses 57, 95, 100 and 145 (pronouns, "tried to lunge", "lunged from the shadows"). The acts come from few lines:
8 of 10 are the scripted `compass-wolves` page 3 ("Mira slips round ... and stabs") and `bell-bandits` page 4
("Fenn tries to talk them down"), where the Resolver's beat already has the member act. A threshold tuned here is
tuned on about two lines.

The check that asked "does <name> act?" and rewrote the page passed on the set (acts 9/10, still 0/172) and failed in
play (`20261215-223753-115-on`: 4 acting pages became 3, and its one rewrite contradicted the dice). Ryan deleted it on
15 Dec; the full marks and readings are in this file's history (before #359, 23 Dec).

The fix is at the source (DECISIONS 15 Dec): on a round page the Resolver and the Narrator read the party's orders as
played (`Commands.roundSaid`), never the player's words, and an order of a member who could not act as the round began
is refused (`Mechanics.hideFallen`). `20261216-100622-115-orders`, read by hand: 0 of 20 downed pages act (head
`20261215-223017-115-off`: 3 of 20), `TurnFailures` 0, `OpRejectionFirst` 10/43 inside head's interval. One page
contradicts its dice (compass-wolves/3 page 10: a swing where the dice have a Medicine check), not about a downed member.

`ImpossibleAccepted` is on the orders set (above). The Resolver set's `xp` label already counts `XpGained` from the
mechanics' events and from the ops. Whether it sees 5a's fight XP depends on where 5a awards it. If 5a awards it
after both, the scorer needs a change in its own commit.

### Noise (#105; run 21-22 Dec)

**One pair of runs, so every spread here is one difference, not a range.** Build b81a7e8 (the scorecards say dirty), eval
mode (24576 / 2), two runs side by side: orders `20261221-235050-105-orders-a` / `-b`, combat
`20261221-235419-105-combat-a` / `-b` (`run combat --seeds 3`, 9 stories each). TurnFailures, TransportRetries and
InvariantViolations 0 in both. A stray third process shared the model from 00:20:34 to 00:22:30, while both arms
played greyhollow-goblins s2: no failed turn or retry, but it adds to those seconds. Eval-mode seconds are not
latency evidence anyway.

**Both arms roll the same dice.** The dice seed is the scenario's name and the seed number (`Rng.scenarioSeed`), and
each combatant's stream is its own per page. So the pair measures the model's noise at fixed dice. Counts the dice
settle agree by construction, and agreement there is not evidence of a steady rate. A change that alters who acts
or whom they strike moves them freely.

Orders set (`fight-orders`, 27 items x 3): every label right 80/81 against 81/81. The one miss is "Ysolde brings her mace
down on the knife bandit" in one repeat (the order went to Fenn). ImpossibleAccepted 0/18 both, errors 0, MissingOrder 0.
The blind set was not run.

| Combat metric | a | b | Use as a mark? |
|---|---|---|---|
| TurnFailures, InvariantViolations | 0 | 0 | Yes, at 0 |
| GameWords, UnknownNames (round pages) | 0/46 | 0/47 | Yes, at 0 |
| StuckFights, HarmDropped, XpDropped, ProneOnStanding, FoeAttackAsHazard | 0 | 0 | Yes, at 0 |
| AttackWithoutDice | 0/32 | 0/32 | Yes, as a guard (a heuristic: read any hit) |
| DownedActing (narration; beat) | 0/16; 0/16 | 0/17; 0/17 | Yes, as a guard (few pages; read any hit) |
| WordsMedian (round pages) | 152 | 148 | Not yet: one difference of 4, the same way in all three scenarios |
| LengthOk (round pages) | 43/46 (93%) | 42/47 (89%) | Only against the 80% gate |
| Defaulted | 18/92 | 18/94 | Yes for an orders change (steady; the script sets most of it) |
| FoeFallbacks per foe turn | 4/89 | 4/90 | No: dice |
| ProneDropped | 22 | 22 | Total only (bell 9 and 7, compass 4 and 6) |
| AttackWithoutDiceBeat | 2/32 | 3/32 | No: too few |
| **RoundOrderNarration** | **0.58** (44 pages) | **0.82** (45 pages) | **No** |
| OpRejectionFirst (round pages) | 7/34 (21%) | 7/25 (28%) | No: 34 ops against 25 (bell 0/13 and 0/2); the 9 Dec pair had 39.6% and 20.0% |
| OpRejectionFinal (round pages) | 0/32 | 3/25 | No |
| PartyFell; FightsStarted | 5; 10 | 5; 11 | No: dice |
| PcDowns; PcDeaths | 17; 3 | 15; 3 | No: dice |
| RoundPages; RoundsPerFight median | 46; 4.5 | 47; 4 | No: dice |
| XP gained | 200 | 150 | No |

RoundOrderNarration rose in all three scenarios (bell 0.64 to 1.00, compass 0.46 to 0.65, greyhollow 0.69 to 0.88)
on one build, so a change that raises it by 0.24 shows nothing. Most pages score 1.00 (24 of 44, 32 of 45). Arm a has
four pages at -1.00 and arm b none, and each such page moves the mean by 0.045. It was deleted on 23 Dec (#359).

To judge a fight change: the orders set for the Interpreter's half, the zero rows as guards, and reading pages for the
rest. For how often a party falls, use many dice seeds offline (below), not 9 stories.

Still open: the blind orders set, and a second pair to turn these differences into a range. The dev baseline pair
(do round pages leave the Phase 1 marks alone?) was run on 9 Dec and did not pass: one of two runs had OpRejectionFirst
20.0% against a band top of 18.8%, cause not found (`docs/PROGRESS.md`, "#99 combat 5a gate", item 2).

### Why the party falls in the combat set (#105, 22 Dec; evidence only, nothing changed)

**The 5 falls are the same 5 stories every time.** bell-bandits s1 and s3, compass-wolves s2 and greyhollow-goblins s2 and
s3 end PartyFell in both arms and in all three #154 runs of 12 Dec (gentle, normal, hard; hard adds greyhollow s1). It is
nine sets of dice seen five times, not a rate of one half.

**The foes are not over the SRD's budget.** Two level-1 characters have Low 100, Moderate 150, High 200 XP (SRD 5.2.1,
"Combat Encounter Difficulty"). The bandits are 50 XP, half of Low. The wolves and the goblins are 100, exactly Low. The SRD
says a Low fight ends "with no casualties". The set's foes come from the scenario's setup, which no budget checks.

**Difficulty is not the cause.** With no `--difficulty` a story takes Hard's budget tier but Normal's morale and
the plain DCs. The budget never touched these foes, and Gentle fell in the same five stories. (Since #346 the same holds for Multiattack and
Pack Tactics: only a run with `--difficulty hard` plays them.)

**The rules alone, many seeds.** An offline script plays the same openings through `Combat.playRoundWith` and
`Combat.close`: no model, no Resolver ops, 2,000 dice seeds a row, no difficulty set. On page 1 it rolls exactly what
both saved arms rolled, in all 18 stories. The dice are flat: a combatant's first d20 on each page over 2,000 seeds
passes a chi-square test and does not follow the page before (Mira's three death saves of 5 in compass s2 are chance).
The script is not in the repo: `fights.fsx` and `checks.fsx` in the coordinator's session notes folder,
`fight-noise-105/`, run against the runs' own build. Share of fights where the party falls:

| Party's play | bell-bandits | compass-wolves | greyhollow-goblins |
|---|---|---|---|
| The script's shape (one Dodges round 1, targets split, talk in round 4, tend in 5, flee in 6) | 56% | 19% | 28% |
| Both attack every round, targets split | 43% | 11% | 18% |
| Both attack every round, the weakest foe first | 39% | 10% | 16% |
| The same, and the cleric and the wizard cast | **8%** | (no casters) | (no attack spells) |

The script's shape is an approximation: on seeds 1 to 3 it ends 6 of 9 fights as arm a did, with 4 falls against 5. Over
2,000 seeds it gives about 3 falls in 9, and 5 or more about one time in seven, so these nine dice sets are also somewhat unlucky. At Gentle the same
rows fall 46%, 18% and 27%; at Hard 64%, 22% and 34%.

**What costs the party most:**
1. **The casters never cast.** No spell and no class feature was used in any of the five runs. Spells are offered only when
   the player's words ask for magic (`Spellcasting.offeredCasters`), and no line of the scripts does. So on "We keep
   fighting" a wizard with 7 HP goes in with a dagger, and "Ysolde tends to Fenn" is a Medicine check while Healing Word
   and both spell slots stay unused.
2. **The scripts spend turns.** Line 1 names one member, so code has the other Dodge in round 1 (all 9 stories). The talk, tend and
   retreat lines give up attacks, and the retreat gives the foes a parting attack (it downed a member in 2 stories of arm a
   and none of arm b). Lines for a member who is already down do nothing.
3. **Two characters at level 1 have no slack.** Each has 7 to 12 HP, a hit takes 2 to 8, and a critical can down anyone. Once one is
   down the other faces two foes. Even the best weapon play loses 10 to 39% of fights the SRD calls Low or less.

**Deaths** (3 in each arm). Two in each arm are failed death saves during a fight (Mira in compass s2, Pip in greyhollow
s3). The third is after one: in arm a Bram, at 9 of 12 HP, is taken to 0 by a "falling branch" the Resolver added after the
fight was won; in arm b Mira, downed in the round the party fled, fails her saves on the pages after.

Seen in passing, not a cause of the falls: that falling branch, and the Resolver putting Stunned or Frightened on
party members (bell s2 and greyhollow s1, arm a).

No rule was found broken in the pages read. A party that falls is made stable, not killed (D3), and the rest of its script is then
refused, which is why the last pages of those stories are empty.

## 3. Images (Phase 3; definitions written 9 Dec, before any code that scores them)

Purpose: tell whether a picture change (crop height, staging line, number of references, prompt wording, model
settings) draws the characters more faithfully, not just differently. Phase 0 found a free-form vision judge to
be noise at n=6 (`docs/phase0-findings.md`, staging rerun): it scored near-identical sets 2/6 to 5/6 and missed
two wolves. So these metrics ask narrow yes/no questions, each about one thing, include a control whose right
answer is NO, and stay descriptive until the judge is checked against Ryan's eye (Calibration, below).
Decisions on pictures are still taken by eye on the contact sheets; the numbers say where to look and whether a
change beats the noise.

Reviewed by the advisor (9 Dec) before any code. Changed as a result: the Shown question describes the figure
without the attribute it asks about (the full text gave the answer away); a swap control (`JudgeFalseYes`) was
added; the checklist rules were walked over every character text of the frozen set and tightened (adjective
commas, pose and motion phrases, relative clauses); judge repeats run on one draw only, after a one-page smoke
run that measures seconds per question; changes are compared question by question.

### The frozen picture set

Stories diverge by seed, so pictures are compared on **the same pages**: `evals/images/dev.jsonl` holds the
seed-1 stories of the dev run `20261209-124450-falls-story` (commit 87648f4; 8 scenarios, 104 pages, 20
distinct character names, 14 of them in some page's cast and so portrayed: 24 portraits over the 8 stories; lines as in a run's `pages.jsonl`). It is frozen in a commit of its own and changes only in a commit
of its own. Each scenario is redrawn from its pages: same shots, casts (`Illustrate.cast`), places and character
texts; only the picture code under test differs. Heldout stories are drawn only at a phase gate.

### What a run makes

- `RPGGen.Eval images draw [--set dev | --from <story run> [--seed N]] --label <name> [--reseed <tag>]
  [--style <preset>] [--scenarios a,b] [--pages 0,2-3]` (ComfyUI; `--from` draws one seed of any dev story run instead of a frozen
  set, for looking, not for decisions; `--style` draws every story in one of `Illustrate.styles` (#10), with the
  same story ids and seeds, and `images-run.json` records it): `evals/runs/<stamp>-<label>/stories/<scenario>/` (story.json, pages.jsonl, `pages/<n>.png`,
  `portraits/<id>.png`, drawn by `Illustrate.page` exactly as the server draws) and `drawn.jsonl` (per page:
  prompt, seed, cast, timings, GPU memory).
- `images judge <run> [--repeats N] [--as <name>] [--scenarios ...] [--pages ...]` (LM Studio: Gemma 4 with its
  vision projector; one repeat by default): `judged.jsonl` (every question, its repeat and its odds) and
  `images.json` (the metrics below). A second judging of the same draw (a new judge prompt) goes to
  `judged-<name>.jsonl` and `images-<name>.json` with `--as <name>`; a judged file is never appended to.
- `images sheets <run or story folder>`: one contact sheet per scenario, `sheets/<scenario>.html`, and
  `sheets/index.html`; draw and judge write them too. Where `drawn.jsonl` is missing (a story drawn by the
  server or by `illustrate`), the prompt, seed and cast are recomputed from `Illustrate`'s pure functions and
  marked "recomputed".
- `images compare <base>[,<base>...] <new>`: the paired comparison (Decisions, below).
- `images calibrate <run>`: the calibration sample (Calibration, below).
- `images label <run> [--all] [--out <file>] [--port N] [--no-open]` (#114; no model): Ryan's portrait labels. Serves
  a page on `http://127.0.0.1:5091/` (another free port if that one is taken; never 5080) and opens the browser: one
  question at a time on its portrait, Yes (Y) / No (N) / Can't tell (C), Back (B), progress and the running count
  of "no" answers. Every click is written to `evals/images/calibration-portraits.json` of the checkout it runs in
  (the calibration file's shape; `--out` elsewhere); reopening resumes; Finish (or Ctrl+C) stops it. It asks every
  portrait-only Shown question on the run's portraits (`--all`: every Shown question on them), except those already
  answered yes or no in `calibration.json`, plus 8 controls (another character's portrait-only attribute on a
  portrait, never hair, beard or eyes, which a figure may share; `"Control": true`, not marked on the page; the page
  aims for 15 "no" answers plus the controls, and the exit line prints the real count). On `20261209-161932-img-base-a`: 45 questions on 21
  portraits (37 + 8 controls), or 108 on 24 with `--all`. The judge says no on 8 of the 37 and on 23 of all 113
  portrait questions, so 15 "no" answers likely need `--all`. `images calibrate <run> --sweep` reads the answers
  (Calibration, below).

Metrics are computed by code from `judged.jsonl` alone, so they can be recomputed offline after a metric change.

### The checklist (code, no model)

A character's attributes come from `Illustrate.looks` (the frozen `Visual`, or the `Description` when a sheet
has none: the text the picture prompt used), by these rules, in order (amended 9 Dec while implementing, before
any judging: rule 2 drops a pose phrase whole, rule 3 got its article guard, cuts come before splits, and an -ing
word followed by a noun is an adjective; see the DECISIONS entry):

1. Split into sentences at `.`, `;`, `!`, `?`.
2. In a sentence, a comma clause that starts with an -ing verb (below) starts a trailing phrase that runs to the
   end of the sentence, commas included. It is kept as a piece only if that verb is holding, carrying, gripping,
   clutching, wielding, wearing or bearing (something held or worn: `holding a heavy oar`); otherwise it is a
   pose, a motion or a look, which a page need not show, and is dropped whole (`moving with a jerky, unnatural
   gait`, `sitting behind a massive oak desk`, `rowing silently through the fog`).
3. Split the rest at commas. A clause that ends in "a", "an" or "the" and one word (`A large`, `a man in a
   damp`) joins the next one, unless the next starts with "a", "an" or "the": that comma was between two
   adjectives (`a man in a damp ink-stained livery`).
4. Cut each piece at a relative clause (" that ", " which ", " who ") and before "partially", "obscured",
   "hidden" or "half-hidden": the rest of the piece is dropped (`hooded shape partially obscured by crates and
   fog` -> `hooded shape`; `dark cloak that smells of salt and rot` -> `dark cloak`). Cut it before an -ing word
   followed by a preposition (from, through, behind, at, with, into, out, over, across, in, on, under, along,
   toward, towards, around, by, of, past, up, down, beside, near): the rest becomes its own piece
   (`glowing eyes peering from the cave mouth` -> `glowing eyes` + `peering from the cave mouth`).
5. Split each piece at " with ", " in a ", " in an ", " over a ", " over an ", and at " and " when both sides
   have at least two words (`a receding hairline and ink-stained fingers` -> two; `eyes wide and frantic` stays
   one).
6. Drop a piece that starts with an -ing verb, unless the verb holds or wears something (as in rule 2):
   `peering from the cave mouth`, `looking very annoyed`.
7. Drop any piece naming a smell or a sound (smell, scent, stench, reek, odour, odor, sound, noise, voice, with
   plurals and -ing or -ed forms).
8. Drop a leading "a", "an", "the", "its", "his", "her" or "their"; trim; drop empty pieces and repeats (ignoring
   case). Keep the first 8.

9. (#114, 10 Dec, after rules 1-8; see "Size words" below.) Drop a relative size word from the start of an attribute
   that describes a body: `tall woman` -> `woman`, `massive hunched silhouette` -> `hunched silhouette`, `tall broad
   man in his forties` -> `broad man in his forties`. An attribute left with nothing is dropped.

10. (#114, 12 Dec; Ryan's call, "Skip it in checklist"; see "Hidden under" below.) At rule 5's split at " over a(n) ",
   when the last word before it is a long outer garment (robe, robes, cloak, cloaks, coat, coats, gown, gowns, cassock,
   cassocks, habit, habits), the piece after it is dropped: it is worn under that garment and cannot be seen.
   `sea-grey robes over a chain shirt` -> `sea-grey robes`. A shorter garment keeps it: `dented steel breastplate over
   a blue tunic` -> both. What follows the hidden piece is split as before.

An -ing word is a word of six or more letters ending in "ing" that is not a noun on a fixed list (clothing,
earring, string, carving, painting, binding, lining, padding, stocking, building, ceiling, morning, evening). It
is a verb when nothing follows it, or a preposition, "a", "an", "the", "his", "her", "its", "their", "very" or an
-ly word does; before a noun it is an adjective and stays (`glowing eyes`, `trembling hands`, `flowing robes`).

Examples from the frozen set (as before rule 9; with it the first attribute is `broad man in his forties` and Cave
Dweller's is `hunched silhouette`): Bram "tall broad man in his forties, close-cropped grey beard, scar across his left
eyebrow, dented steel breastplate over a blue tunic, round wooden shield" -> tall broad man in his forties |
close-cropped grey beard | scar across his left eyebrow | dented steel breastplate | blue tunic | round wooden
shield. City Watchman "A stout man in a blue-and-gold tabard, carrying a heavy halberd and looking very annoyed."
-> stout man | blue-and-gold tabard | carrying a heavy halberd. Cave Dweller "A massive, hunched silhouette with
glowing eyes peering from the cave mouth" -> massive hunched silhouette | glowing eyes. Known limits: a long
noun phrase stays one attribute (all of it must be drawn to pass); "in a messy braid" becomes its own attribute;
"a sailor, gold earring" would join into one (rule 3 cannot tell a noun from an adjective); a bare "man" is an
attribute; an attribute shared by two characters (two green hoods) can pass on the wrong one. The contact sheet
lists every character's attributes, so a bad split is seen. The rules are pinned by unit tests on all 20
character texts of the frozen set. A change to them is a metric change (its own commit, before anything it
scores).

### Size words (#114; rule written 10 Dec, before it was run on any answer; Ryan's call, 10 Dec)

Why: size cannot be judged from one picture with nothing beside it to compare against. "Tall woman" agreed 1 of 7
with Ryan's labels (Ysolde). Build can be seen ("stocky", "broad", "wiry", "thin", "slender"), so build words stay.

The rule (code, `Checklist.attributes`; a change to it is a metric change, a commit of its own). It is applied to
each attribute after rule 8 has tidied it and before the repeats are dropped and the first 8 are kept, so a stripped
attribute can free a place. A **size word** is one of: tall, short, massive, huge, towering, tiny, giant, enormous,
small. A leading "very", "extremely", "unusually" or "exceptionally" goes with it, but alone it is not a size word
("very old man" stays). In each attribute:

1. Take the words from the start up to the first preposition (rule 4's list); the last of them is the head noun.
2. Only when the head noun is a person or creature noun (man, woman, boy, girl, child, person, elf, dwarf, halfling,
   gnome, human, orc, goblin, figure, silhouette, shape, creature, beast, wolf, and the build nouns frame, build,
   stature) is the size word at the start dropped, together with the other size words and intensifiers in
   that leading run and a "and" they leave in front. The size word must be at the very start of the attribute (after
   rule 8's leading article): a size word later in the attribute is never touched.
3. A size word before anything else describes a thing, not the body, and stays: `short sword`, `short copper-red
   hair`, `small leather pouch`, `shortbow`, `tiny silver key`.
4. An attribute made only of size words ("huge") is dropped, and so is one left with only a build noun ("massive
   frame" -> "frame"). The pieces are then checked for repeats again (`tall woman` and `woman` are one).

Words not on the list (large, big, little, stout, slight) are not size words here; a word added later is a new
metric change (the Gondolier's "large imposing man" is untouched). The list of head nouns is explicit and short on
purpose; a creature not on it keeps its size word. Known limits, pinned by tests: a noun that can also be a thing
("tiny wooden figure" -> "wooden figure"); a bare build noun is dropped ("small frame" -> nothing); "body" and "form"
are not head nouns ("small body" stays).

Effects, written now:
- The question text of every attribute that loses a size word changes, and the labels in `calibration.json` and
  `calibration-portraits.json` are keyed by attribute text: a labelled question for such an attribute no longer
  matches any question and falls out of the calibration sample. Also, every Shown question of such a character names
  the figure by its **other** attributes (`{others}`), so those questions change wording too (Ysolde, Bram, Mira, Cave
  Dweller, Shadowed Creature): Ryan's answers to the unchanged attribute texts were given to the old wording.
- Controls: another character's attributes are asked on a portrait (honest answer NO). A bare "woman" asked on a
  portrait of a woman is honestly YES. In `20261209-161932-img-base-a` Ysolde's "woman" is a control on the Hooded
  Figure, Fenn and Gondolier portraits; Fenn ("slender elf") may be read as a woman, which would count as a control
  false yes. Not fixed here (`Vision.controlFor` picks by shared attribute only); watch it on the next draw.
- `PageChecklist` and `PortraitChecklist` are not comparable with runs from before this change (compare runs only on
  one side of it). An attribute that is only a bare noun (`woman`, `man`) is a weak question; known limit, as for
  the bare "man" already in the set.
- Judged answers of an old run are not valid for the new question text; a rescore matches by text only.
Result (10 Dec, offline, no model; `Checklist` rule 9 at e08b76c; the saved answers of `20261209-161932-img-base-a` with
Ryan's page and portrait labels, checked against the new attribute lists of the 20 frozen characters). 15 of the 128
labelled yes/no questions no longer match a question: Ysolde "tall woman" (4 on pages, 3 on the portrait), Bram "tall
broad man in his forties" (1 and 3), Mira "small halfling woman" (3, portrait) and Cave Dweller "massive hunched
silhouette" (1, portrait). On the other 113: agreement at 0.50 89% (101/113) against 85% (109/128) before, false no 11%
(12/108) against 15% (19/123), false yes 0/5, control false yes 0/110; always-yes scores 96% (108/113). At 0.05:
92% (104/113) against 91% (117/128). The rise is the removal of those items, **not a better judge**. `images calibrate
<run> --sweep` on the saved run still prints the old numbers: it scores the questions the run asked, with the text they
had. Reproduce: `dotnet fsi spikes/phase3/size_labels.fsx <run>`. The new questions ("woman", "halfling woman", "broad man in his forties") have no labels until the set is redrawn
and Ryan labels them.

### Hidden under (#114; rule 10, written 12 Dec; Ryan's call)

Why: Ysolde's text says "sea-grey robes over a chain shirt", so the shirt is under the robes. FLUX never draws it and
Ryan cannot see it (his note on #114, 12 Dec). Ryan answered "no" 6 times and "yes" once on it; the judge passed it 0 of
47 times (base-a 42, the fault run 5). A rule for every "X over a Y" would be wrong: Bram's "blue tunic" (under a
breastplate) shows, Ryan yes 4 of 4, judge 42 of 42. So only long outer garments hide what is under them.

The rule is rule 10 of the checklist (code, `Checklist.attributes`; a metric change, its own commit). In the frozen dev
set it removes only Ysolde's "chain shirt".

Effects, written now:
- Every Shown question about Ysolde changes its `{others}` wording (the chain shirt leaves it), so `PageChecklist`,
  `PortraitChecklist` and `Recognisable` are not comparable across this change, as with the size words. The control
  questions that asked her chain shirt on other portraits are gone.
- Ryan's 7 chain-shirt labels (base-a 5, fault run 2) no longer match a question and leave the calibration sample.
  4 of them were 4 of the 5 scored "no" answers in the base-a sweep, so its "false yes 0/5" was mostly an item nobody
  can see.
- The planted-fault result is unchanged: chain shirt was only a filler there (f01, f03), never planted. Its fillers
  go from 36/40 agreement to 34/38.

Result (12 Dec, offline, no model; `dotnet fsi spikes/phase3/size_labels.fsx <base-a run>`, which scores the labels
today's checklist still asks): on base-a, at 0.50, agreement 90% (97/108), false no 10% (11/107), false yes 0/1, control
false yes 0/110; always-yes scores 99% (107/108). Before this rule (size words only): 89% (101/113), false yes 0/5. The
rise is the removed items, **not a better judge**, and only 1 scored "no" is left in base-a's sample. False yes is
measured on the planted faults instead (2/19, "Planted faults").

### Portrait-only attributes (#114; rule written 10 Dec, before it was run on any answer)

Why: the judge disagrees with Ryan mostly on small and facial details asked on full pages (freckles, a scar,
cropped hair, a bow across the back, a mace at the hip). On a plate of up to four figures those are a few pixels or
hidden by the pose. A portrait shows them large. What was known when this was written: the per-attribute misses
listed under "Shown question: another wording" below, and Ryan's 49 calibration answers. The rule is by
category, not by those misses; a word that is in the list but was never a miss (moustache, brooch) is there on
purpose.

The rule (code, `Checklist.portraitOnly`; a change to it is a metric change, a commit of its own). An attribute is
**portrait-only** when its text, lower case, has any of these as a whole word (so `ring` does not match
`earring` or `string`; plurals listed):

1. Face and hair: eye, eyes, eyebrow, eyebrows, freckle, freckles, scar, scars, mole, moles, nose, mouth, lips,
   teeth, beard, beards, moustache, mustache, sideburns, hair, hairline, braid, braids, locks, tattoo, tattoos.
2. Small things worn or on the hands: finger, fingers, ring, rings, earring, earrings, pendant, necklace, amulet,
   brooch, badge, buckle.
3. Something worn at a place on the body that a pose can hide: the words "at", "on" or "across" followed by "the",
   "his", "her", "their" or "its" and then "hip", "belt", "side", "waist" or "back" ("mace at her hip", "dagger at her
   belt", "longbow across his back"), or the words "slung", "sheathed" or "strapped". A bare "hunched back" is
   body, not a position, and is not matched.

Everything else is a **page attribute**: body (build, age, species, "tall woman", "stocky dwarf woman"), clothing
and its colours, armour, and gear that is held or large (shield, warhammer, short sword, satchel, map case).

Where it applies: the **Shown** question for a portrait-only attribute is asked on the character's portrait and
not on pages. Every other question is unchanged, word for word: the Shown questions of page attributes (their
`{others}` line still lists every other attribute of the character, portrait-only ones included), the Present
question, the Figures question, and the portrait and control questions. So the questions asked after this change are
a strict subset of those asked before, and a judged run from before can be rescored offline by dropping the page
Shown questions of portrait-only attributes.

Effects on the metrics, written now:
- `PageChecklist` has fewer questions and larger attributes: its numbers are not comparable with runs from before
  this change (compare runs only on one side of it). `PortraitChecklist` is the same.
- `Recognisable`: "at least half of the member's attributes" counts page attributes only. A character with none
  left would pass on Present alone (0 of 0); the frozen set has none (pinned by a test), and a new character with
  only portrait-only attributes is a known limit.
- `PortraitToPage` covers page attributes only (attributes the portrait lacks are still left out).
- The calibration sample is frozen with page questions that now move to portraits. Ryan's answer for such an item
  was about the page; it is **not** carried over to the portrait (a different picture). Calibration agreement is
  reported on the items still asked as they were, and the moved items are listed with the judge's portrait answer
  for information only. The agreement on the rest is a smaller, different sample (the always-yes score is
  recomputed on it); that the worst items left it is not evidence of a better judge.
- Next, to measure whether the judge is right on portraits, Ryan labels a portrait sample (no GPU).

Result (10 Dec, offline, no model: the saved answers of `20261209-161932-img-base-a` scored on the new checklist,
`images calibrate <run> --sweep`). Of the 60 calibration questions, 14 move from a page to a portrait (46 stay);
all 14 were Ryan "yes". They are Ysolde "close-cropped black hair" and "mace at her hip" (x3), Pip "longbow across
his back" (x2) and "shock of brown hair", Fenn "long silver-blond hair" (x2) and "messy braid", Bram "close-cropped
grey beard" and "scar across his left eyebrow", Mira "freckles" (x2). On the 35 Ryan yes or no answers that stay
(1 of them "no"): agreement 69% (24/35) at 0.50, false no 32% (11/34), control false yes 0/110 (unchanged); always-yes
scores 97% (34/35). Before: 61% (30/49), so 6 of the 14 moved were agreements and 8 were false no. The jump from 61%
to 69% is the removal of those items, **not a better judge** (the same judge, fewer of its worst questions), and the
sample is too small and has one "no", so nothing is adopted. The threshold sweep still picks 0.05, "does not work".

The judge's answers to the 14 on the portraits (not compared with Ryan, whose answers were about pages): 8 pass (hair,
braid, beard, scar and freckles, P between 0.94 and 1.00) and 6 are below 0.01: Ysolde's hair, the longbow (x2) and the
mace (x3). The portrait is full length (768 x 1024), so the hip and the back are in view. On Ysolde's portrait the
mace is held in her hand, not at her hip, and her hair is a bob; the judge may be right and Ryan's page answers
generous, but that is one picture. To settle it Ryan labels a portrait sample.

### The questions (Gemma 4 vision)

Asked like the other side questions (`Llm.firstWordOdds`, `docs/holly-lessons.md`): temperature 0, thinking off,
a one-word answer, odds read from the first token's top logprobs. The user message is the image (PNG as a data
URL), then the question; questions about one image are asked one after another. Yes/no questions are asked in
both option orders; in each order `P(yes)` = YES / (YES + NO), and the two are averaged. When YES + NO hold less
than half the probability mass in either order, the question is **unanswered** (counted, never scored).

The exact wording (code in `Engine/Prompts.fs`, pinned by a test against this text; it changes only in a commit
of its own, like a metric). `{looks}` is the character's full text; `{others}` is their checklist without the
attribute asked about, joined with ", ".

- Rule (system): "You look at pictures from an illustrated storybook and answer questions about what is drawn.
  Judge only what you can see in the picture."
- **Present** (each cast member on each page image; also the swap control): "{Name} looks like this: {looks}
  / Is {Name} drawn in this picture? / YES: some figure in the picture fits this description / NO: no figure in
  the picture fits it / Answer with one word: YES, NO." (options in this order, then reversed)
- **Shown** (each attribute of each cast member on each page image, and of each character on their own
  portrait): "{Name} is drawn as: {others} / Is this shown on {Name}: {attribute}? / YES: it is clearly drawn on
  {Name} / NO: it is missing or different, or it is only on someone else / Answer with one word: YES, NO." With
  no other attributes the first line is "Look at {Name}, the main figure." (only on portraits; on a page such a
  character is described by the attribute itself, which is the price of a one-attribute text).
- **Figures** (each page image, once): "How many figures are drawn in this picture? Count every person and every
  creature, however small or far away; do not count statues, carvings or pictures within the picture. / Answer
  with one number from 0 to 9 (9 means nine or more)." The count is the digit with the highest odds; when the
  ten digits hold less than half the mass the question is unanswered.

### Metrics (per run, per scenario and per repeat)

A question **passes** when `P(yes) >= 0.5`. Rates come with Wilson 95% intervals (`Stats`).

- `PortraitChecklist`: Shown passes on a character's own portrait / Shown asked, pooled over every portrait.
  Measures the portrait prompt (text to image, no references).
- `PageChecklist`: Shown passes on pages / Shown asked on pages, pooled over every (page, cast member). Absent
  cast members count (their attributes mostly fail).
- `Recognisable`: (page, cast member) slots where Present passes and at least half of the member's attributes
  (rounded up) pass Shown on that page / all slots. Pages with an empty cast have no slots.
- `CastCount`: over pages with a cast and an answered Figures count, the share where Figures equals the cast size (`CastExact`), is lower
  (`CastFewer`: someone the prompt asked for was not drawn; the fault this metric is for), or higher
  (`CastMore`: descriptive only, since a shot may ask for bystanders, a crowd or a creature not in the cast).
- `CastAccurate` (headline): pages with a cast where every member is Recognisable and Figures is at least the
  cast size / pages with a cast.
- `PortraitToPage` (consistency): over every (page, cast member), attributes passing on both the member's
  portrait and the page / attributes passing on the portrait (answers from the same repeat). What a page loses
  of what its reference had; attributes the portrait lacks are left out, so a weak portrait does not count
  against the page. Attributes below the top-half crop reach the page only through the text; that is part of
  what it measures.
- `JudgeFalseYes` (control): for each portrait, the Present question and every Shown question of the next
  character of the same story that has a portrait, a different name (ignoring numbers) and no attribute in
  common with the portrait's character (in id order, wrapping round; none if there is no such character) are
  asked on it; the right answer is NO. Reported:
  Present passes / answered (headline) and Shown passes / answered (inflated by attributes the two share). An
  unanswered control is left out (#236, 19 Dec: it used to count as a NO).
- `Unanswered`: unanswered questions / questions asked.
- Descriptive: per character (portrait and page checklist, recognisable), the most often failed attributes,
  judge seconds per question, drawing timings and GPU memory before and after each page from
  `drawn.jsonl` (nvidia-smi; the peak while sampling is not read here).

A run's checklist numbers are not used when `Unanswered` is above 5%, when the Present control's false-yes rate
is above 10%, or when no Present control asked was answered (#236: an unscored control means not usable, and
`images judge` exits 1). Only a set with no controls by design, a planted-faults run (`faults.json` in its folder),
reads `Usable: n/a (no controls in this set)` (`NoControls` in `images.json`) and exits 0; `Unanswered` above 5% still
makes it not usable. Any other run that asks no Present control (a `--scenarios` or `--pages` subset with no
portrait, a story with one character) is not usable.

### Noise

A judge run stops before writing anything if the first question comes back unanswered, printing LM Studio's
reply, and stops part-way if 20 questions in a row are unanswered: a judge that cannot see must not look like a
strict one.

Two sources, measured before any decision:
1. **The judge:** `images judge <run> --repeats 3` on one draw (the same images, every question asked again).
   Reported: the share of questions whose verdict differs between repeats, the largest `P(yes)` spread, and
   each metric's min-max over repeats. Temperature 0 does not make LM Studio bitwise repeatable, so this is not
   assumed to be zero.
2. **The drawing:** `images draw --reseed b` redraws the same set with other seeds (the story id, and so every
   seed, gets the suffix). Two baseline draws on the same build (default seeds, and `b`), the second judged
   once; each metric's difference between them is the drawing noise.

Before the baseline, a smoke run (`images judge <run> --as smoke --scenarios compass-shore --pages 1`, so that
the full run's `judged.jsonl` stays free) confirms that LM
Studio returns logprobs with an image attached and measures seconds per question; the baseline's duration is
quoted from that.

### Decisions (paired by question)

Every draw of the frozen set asks the same questions (same page, character, attribute), so changes are compared
question by question, as `compare` does for labelled items: a question's verdict on a side is its majority over
that side's repeats. `images compare <base> <new>` reports passes gained and lost per class: Present on pages, Shown on pages,
Shown on portraits, Figures at least the cast size (per page), Recognisable (per slot) and CastAccurate (per
page). A picture
change counts on a metric only if its net gain against **each** baseline draw is larger than the absolute net
gain between the two baseline draws plus the number of that metric's questions whose verdict flipped between
the judge's repeats. Otherwise it is noise, and the decision stays with Ryan's eye on the sheets. Both terms must
be measured (#236, 19 Dec): with one baseline draw the drawing noise is unknown, and with no run judged more than
once the judge's flips are unknown, so the call reads `n/a`, never Better or Worse on a bar of 0. With three or more
baselines the drawing noise is the largest net between any two of them. **Thin spots (#236 review, 19 Dec):** the judge's flips
come from whichever runs were judged more than once, often a single run (the docs' protocol judges only the first
baseline three times), so the flip term is one run's noise, not a spread. And `Vision.majority` still takes the median
over the repeats that answered, leaving unanswered repeats out, unlike the story judge and the quiz (#246).

### Calibration (before any pass mark)

`images calibrate <run>` picks 60 Shown questions from a judged run with a fixed seed (20 on portraits, 40 on
pages; half passing, half failing by the judge) and writes `evals/images/calibration.json` with the image, the
character, the attribute and an empty answer. Ryan answers by eye (yes / no / unsure); the file is committed on
its own, and the judge's agreement with it (accuracy, false yes, false no; unsure left out) is reported by every
judge run of that same draw (calibration.json names the run; other draws are other pictures). No pass mark is set until that agreement is known; below 80% the checklist is reported but not
used.

A second sample, Ryan's portrait labels (#114), is `evals/images/calibration-portraits.json`, in the same shape.
Every calibration reader (`images judge`'s report, `images calibrate --sweep | --threshold`) merges the two
(`Vision.mergeCalibration`): where the label file has an answer to the same question (story, image, character,
attribute), it replaces the frozen item, so no question counts twice. An item with `"Control": true` is another
character's attribute asked on a portrait (right answer NO): it checks the labeller, is printed on its own
("Ryan on the control questions ... yes on n/m"), and is never in the agreement, false yes, false no or the count
of "no" answers.

### A YES threshold in place of 0.5 (#114; rule written 10 Dec, before any `P(yes)` was read)

The first calibration gave 61% agreement and a false-no rate of 40%. Ryan's file has 48 yes, 1 no and 11 unsure.
That is known; no judge probability has been read yet. Because of it, the rule below does not trust the
calibration's false yes: one "no" answer cannot measure a rate.

Data: the calibration items Ryan answered yes or no (49), each with the judge's `P(yes)` for that question (median
over the repeats of the calibrated draw, as `Vision.majorities`), and the Shown control questions of the same
draw (`JudgeFalseYes`, right answer NO). A question passes at threshold `t` when `P(yes) >= t`; today's rule is
`t = 0.50`.

`images calibrate <run> --sweep` scores the grid `t = 0.05, 0.10, ... 0.95` and prints per `t`: agreement,
false no (Ryan yes, judge no) and false yes (Ryan no, judge yes), each with its count, and `ControlFalseYes`
(control questions passing / asked). It also prints the always-yes score (the share of Ryan's answers that are
yes: a judge that never says no gets this), which is the number to beat before any gain counts. `--threshold p`
prints one row.

The pick, in this order:
1. Keep each `t` whose `ControlFalseYes` is 5% or less.
2. Among those, take the highest agreement.
3. Ties go to the `t` nearest 0.50 (the higher one if equal).

The pick is **reported, not adopted** (`Vision.passes`, the metrics and the pass marks keep 0.50) until both hold:
Ryan has answered at least 15 "no" questions (a second calibration sample, since this one has 1), and on the
whole sample the pick has agreement of at least 80% with false yes of 5% or less. If the pick is the lowest
threshold in the grid or its agreement is within one question of the always-yes score, the result is "the
threshold alone does not work", not a win.

Cautions: the sample is half passing and half failing by the judge at 0.50, so its agreement is not a rate over
all questions; the threshold is picked and scored on the same 49 questions; the controls are easy negatives
(another character's portrait, no shared attribute) and are asked on portraits only.

Result (10 Dec; judge run on the rebuilt draw `20261209-161932-img-base-a`, 1,864 questions, unanswered 0; its
metrics equal the first baseline's, and 0.50 gives the calibration's 61% agreement, false no 40%): the grid gives
agreement 80% (39/49) at 0.05, 76% at 0.10, 65% at 0.25 to 0.35, 61% at 0.50 to 0.70, 53% at 0.90 and 0.95; false
no falls from 40% to 21% as `t` falls to 0.05; control false yes is 0/110 on the whole grid. The pick is 0.05,
the lowest threshold tried, so by the rule the threshold alone does not work, and nothing is adopted. Why: the
judge's `P(yes)` is bimodal and confidently wrong where it is wrong. Of Ryan's 48 yes answers, 19 have `P(yes)`
below 0.5 and 12 of those below 0.1, three below 0.001. The control questions top out at 0.008. Looked at
after the rule was fixed (not part of it): `t = 0.02` gives 86%, `0.01` gives 90% (false no 10%) and `0.001` gives
94% with control false yes 5/110; at `0.0001` it is 98% with 16/110. Those thresholds sit in the tail where the
easy controls start to pass, the one "no" answer (chain shirt, 0.00002) is not a real test of false yes, and a
single threshold that low is a different judge from the one the checklist was written for. Not adopted.

### Shown question: another wording (#114; tried once, 10 Dec, reverted)

"It can be seen on {Name}, even if it is small or partly hidden", with a body variant of the question (8a8be64): on
Ryan's 49 yes and no answers agreement went from 61% to 65%, but one Shown control passed (1/110, 0/110 before), and the
rule kept the wording only at 0. The judge agrees with Ryan least on small details (freckles, a mace at her hip, a chain
shirt), things hard to see at all (ink-stained fingers, glowing eyes), body descriptions with several claims ("stocky
dwarf woman") and positions a figure seen from the front may hide ("across his back").

### Planted faults (#114; written 12 Dec, before any fault portrait was drawn or judged; Ryan chose this, 12 Dec)

Why: Ryan's labels give the judge 85% agreement, but only 5 of them are "no", so false yes (the judge says a wrong
picture is right) is unmeasured, and always-yes scores 96%. Here the wrong pictures are made on purpose.

**The set** (`evals/images/faults.json`, frozen in a commit of its own; made by `spikes/phase3/faults_set.fsx` from
the frozen dev set). 21 planted portraits of 10 dev characters. Each changes **one** checklist attribute in the
character's `Visual` text, so the portrait prompt draws something else (a far colour, an item removed or swapped,
the other sex, a clean-shaven face, clear eyes). The judge is then asked the **original** checklist. Kinds: colour 8,
item removed 4, item swapped 3, sex 3, face 2, clothing 1. Only attributes the judge passed on the clean base-a
portrait (`20261209-161932-img-base-a`, P(yes) >= 0.87; Ysolde's "woman" was asked there as "tall woman") and Ryan labelled yes are planted, so a "no" on the fault
is informative. Each planted portrait has a **clean twin**: the same character with the original text, drawn with the
same seed (`Illustrate.portraitSeed <scenario> <character>`, the base draw's seed), so twin and fault differ only by
the planted words (18 twins: some characters carry two faults). The file holds, per portrait, the story folder, the
faulted `Visual`, the full prompt and the seed; the draw uses the prompt and seed as written, so a later prompt change
cannot alter the set.

**Commands** (the tooling is in commits after this text):
- `images faults draw --label <name>` (ComfyUI): one story folder per portrait (`<scenario>-fNN` planted,
  `<scenario>-<character>-clean` twin) holding that scenario's frozen pages and only that portrait, so `images judge`,
  `images sheets` and the label page work unchanged. Copies `faults.json` into the run folder; frees ComfyUI at the end.
- `images judge <run>` (unchanged): every Shown question of the original checklist on every portrait. A fault
  run asks no control, so its Usable reads n/a ("no controls in this set") and the command exits 0 (#236); the
  fault measures below do not read Usable.
- `images label <run> --faults` (no model): on each planted portrait the planted question plus 2 other attributes of
  the same character (fixed hash; 1 where the character has only 2), shuffled within the portrait; twins are not shown. 61 questions. Ryan answers
  blind: the page does not say which question is planted.
- `images calibrate <run> --sweep`: on a fault run, only the fault lines below. (Fixed 12 Dec after the judge run and
  before any answer was read: `Vision.majorities` keys a question without its story folder, so the usual sweep, and
  the run's `images.json`, merge a planted portrait with its twin; the fault lines keep each folder apart.)

**Measures** (descriptive; at 0.50 and over the threshold grid):
1. `FaultFalseYes`: planted questions Ryan answered "no" (the fault shows) where the judge passes / planted questions
   Ryan answered "no". Wilson 95% interval.
2. `FaultNotDrawn`: planted questions Ryan answered "yes" (FLUX ignored the fault) and "unsure": out of the
   denominator, counted.
3. `TwinPass`: the planted attribute passes on the clean twin / twins asked. `FaultFalseYes` is also reported on the
   faults whose twin passes (where the judge's "no" means something).
4. Fillers: agreement and false no on Ryan's answers to the other attributes (the existing calibration numbers).

**Gate** (one judge repeat; the judge was repeatable on base-a):
- Fewer than 15 planted questions answered "no" by Ryan: **still unmeasured**. The remedy is a new fault set (its own
  commit), not relabelling.
- 15 or more: false yes at 0.50 of **at most 1** -> "the judge catches a wrong picture" (0 of 15 bounds the rate below
  about 20%, Wilson); **3 or more** -> "the judge cannot gate on its own"; exactly 2 -> unclear, reported as such.
- Nothing is adopted by this result: the checklist stays report-only, and `Vision.passes` keeps 0.50. It is evidence
  for whether a pass mark may later be set on the checklist.

Known limits: one draw, one judge repeat; the planted attributes are the judge's easiest (it already passed them), so
a low false yes here is for clear, large faults, not small ones; the planted kinds were chosen by hand.

### Picture cast (#183; written 11 Dec, before any code that scores it and before any run)

Who is drawn on a page (`docs/design/picture-cast.md`). The drawing metrics above score a picture against the
cast it was given, so they cannot see a wrong cast. This set scores the cast itself. It needs LM Studio only.

**The set** (`evals/labelled/cast.json`, frozen in a commit of its own; it changes only in a commit of its
own). Each item is one page. Its world is the story's pages up to and including it (`Illustrate.worldAt`).
- `Source: images`: the 50 turn pages of `evals/images/dev.jsonl` where someone outside the standing party is
  present.
- `Source: dev`: the 77 such turn pages of seeds 1 and 2 of `20261211-183741-dice7-dev-head` (v2 b466d0c),
  frozen as `evals/cast/dev.jsonl`.
- `Trap: true` (8 items): a real page's world with a shot written by hand in place of the page's own. Five
  use a name word as a common word ("a nervous young man"), three describe a present person without their
  name. They test both failure modes of a word match and are reported apart.

Each item labels **every person present outside the standing party** (a fallen party member included), once:
- `Shown`: the shot shows them, by name, by role ("the officer") or by description ("a man in a dark cloak").
- `Absent`: the shot does not show them.
- `Either`: only part of them (eyes, a hand, a limb), only a thing of theirs (a boat, a weapon), or an unnamed
  silhouette or shadow. Either answer is right.

One reader wrote the labels from dumps that also showed the name match's cast, before the question existed. A blind second labeller (shots and people only) agreed on 136 of 145; the 9 disagreements are Either (2 labels moved, 11 Dec). The tool refuses an item that
leaves someone outside the standing party unlabelled, or labels someone who is not there.

**Command**: `RPGGen.Eval cast [--tiebreak] [--repeats N] --label <name>` writes `evals/runs/<stamp>-<label>/`
(`outcomes.jsonl`, `summary.json`). Without `--tiebreak` the cast is today's name match (no model, one repeat).
With `--tiebreak` it is the play rule (`Pipeline.castChoice`: the question, the name match and the tiebreak). Both
arms go through `Illustrate.cast`. (The question-alone and question-and-name-match arms, `--ask` and `--both`, were
deleted on 16 Dec; their runs below are history.)

**Metrics** (per repeat; natural items and traps reported apart):
- `CastRight`: items where every `Shown` person is cast and no `Absent` person is cast / items.
- `Missed`: `Shown` people not cast. `Wrong`: `Absent` people cast. `Errors` = Missed + Wrong.
- `Unanswered`: items where the question gave no answer, so the name match stood in. Counted, never hidden.
- `Seconds`: per asked item, the questions' wall time (p50, p95). Descriptive.
- `Flips`: items whose `CastRight` differs between two repeats (the noise).

**Runs**: the baseline is `cast --label 183-base` on this build (deterministic). The new arm is
`cast --ask --repeats 2 --label 183-ask` (the question alone; the flag is gone) with Gemma in play mode (12288 / parallel 1).

**Pass** (all must hold, in each repeat):
1. Natural `Errors` new ≤ baseline `Errors` (no worse overall).
2. Natural `Wrong` new ≤ baseline `Wrong` + 1. Drawing someone the shot leaves out is the visible harm.
3. Traps: at least 6 of 8 right.
4. `Unanswered` ≤ 2 items.
5. `Flips` ≤ 4.

It counts as **better** when natural `Errors` new ≤ baseline `Errors` − max(2, Flips) in both repeats. Pass
alone is enough to merge: the change follows the design principle, and pass means it costs nothing.
`Seconds` p95 above 2 s goes to Ryan with the result. It is not a fail. Failing items are read one by one and
listed with the result.

#### Tiebreaker (#183; written 12 Dec, after the question's run and before any tiebreaker code or run)

Ryan asked whether to run both the name match and the question, with a tiebreaker where they disagree. The
offline count is in `spikes/cast-combine-183/combine.fsx` (no model; same rows in both repeats). The design is
in `docs/design/picture-cast.md` section 6. The two agree on 116 of 145 people. They disagree on 29 people on
28 pages: 21 natural pages and 7 traps. 14 of the 29 are labelled Either, so any answer is right; 7 natural and
8 trap people decide the score. A perfect tiebreaker would score natural 127/127 and traps 7/8.

**Arm:** `cast --tiebreak --repeats 2 --label 183-tie` (name match + question + tiebreaker on the
disagreed people only, the play rule), in play mode. The rule: a person outside the party is drawn when the name match
and the cast question agree, and the tiebreak question decides where they do not. With no answer (`Page.Cast` None) the
name match stands. Its tally is scored like the two arms above.

**Runs** (play mode, one build): on the frozen set, a `both` arm (the play default then, never run live before;
reported, not gated; its flag is gone) and the arm above. On the confirmation set,
`cast --set confirm --tiebreak --repeats 2 --label 183-tie-confirm`, plus the `both` and question-alone arms for
the table (their flags are gone).

**Pass** (each repeat, against the name-match baseline of natural Errors 3 and Wrong 2, traps 0/8):
1. natural `Errors` ≤ 2: it must beat both arms, so the tiebreaker is right on at least 5 of the 7 natural
   people that decide the score. This line is what the intersection (draw a person only if both arms say yes)
   already scores with no third call; a tiebreaker that always says NO passes it. The tiebreaker must earn the
   trap line, where the intersection gets 4/8;
2. natural `Wrong` ≤ 2;
3. traps ≥ 6 of 8 right;
4. `Unanswered` ≤ 2;
5. `Flips` ≤ 2;
6. on the **confirmation set**, natural `Errors` ≤ the name match's.

Why a confirmation set: the 29 disagreements were read before the tiebreaker was written, so a pass on the
frozen set alone may be fitted to it. The confirmation set is frozen as `evals/labelled/cast-confirm.json` and
labelled blind (shot and people only, no arm's answer), in its own commit before any tiebreaker run. Its
source changed before any labelling (12 Dec): the dice7 runs named first were deleted with their worktree. It
is now the 99 turn pages with someone outside the standing party in seeds 1-2 of `20261211-214647-dev180-head`
(v2 bbd07e6), frozen as `evals/cast/confirm.jsonl` (`Source: confirm`), 110 people. One blind labeller (Opus)
wrote every label, and none was changed (Shown 34, Absent 52, Either 24). Run it with `cast --set confirm`.
The name match there, `20261212-110440-183-confirm-base`: 88/99 right, Missed 10, Wrong 1, Errors 11. Most
misses are people the shot describes without naming them ("a shambling, pale zombie"), so the set is harder for
the name match than the frozen set is.
`Seconds` p95 above 2.5 s per page goes to Ryan; it is not a fail. Every disagreed person is listed with the
result.

### #112 Hilde redraw (marks written 22 Dec, before the draw and before base-b was judged)

Question: with the sex-and-people lead (#112), is Hilde drawn as a woman, and does nobody else get worse? Drawn:
`images draw --scenarios greyhollow-descent,greyhollow-trouble` (26 pages, their portraits). Baselines:
`20261209-161932-img-base-a` (judged 10 Dec) and `20261209-173908-img-base-b` (its pictures recovered 22 Dec,
greyhollow judged the same night as the new draw, twice, for the judge's flips). The other six scenarios are not
drawn, so this says nothing about them.

1. **Judge, Hilde.** "stocky dwarf woman" passes on both new portraits (base-a 0/2) and on at least 20 of 26 pages
   (base-a 2/26). CastAccurate is at least 9 of 13 in each scenario (base-a 1/13 and 0/13).
2. **Eye.** Both new portraits of Hilde read as a woman at a glance. A portrait that could be either sex fails.
   Ryan's eye decides over the judge.
3. **No other character gets worse.** For Pip, and for Hilde's other attributes, each attribute's and Present's pass
   count over the 26 pages is no more than 2 below the lower of the two baselines; a portrait attribute that passed
   in both baselines still passes; and `images compare` calls no class Worse. The things that are not party members
   are reported, not marked (too few questions). By eye, Pip is still a young man.

If mark 1 (portraits) or mark 2 fails: one reworded lead, written down here before it is drawn, then report. The
frozen set's `Visual` text does not change.

**First draw (22 Dec, `20261222-000240-hilde-new`): mark 2 fails.** By eye both new portraits of Hilde still have a
full beard and moustache and read as a man, hardly changed from base-a. **The one reworded lead** (written before it
is drawn): a woman whose look names a beard gets "a woman, a dwarf, with a smooth feminine face and a bare upper
lip". Only Hilde in the frozen set matches, so no other prompt changes. Same marks, same baselines. It asks the
picture to keep the braids of the beard-locks but no moustache, so "braided auburn beard-locks" (mark 3) may fail.

**Not drawn, and reverted:** the coordinator's call was that no lead can beat "beard-locks" in the look itself, so the
judge was skipped and the reworded lead taken out. **Four rewordings of her `Visual`, portraits only** (22 Dec, no
marks: Ryan chooses; `spikes/phase3/hilde_variants.fsx`, run `20261222-003143-hilde-variants`, `sheet.png`; peak
26,653 MiB). Each was drawn with the seeds of the two portraits above. By Claude's eye all 8 read as a woman, and
none drew a beard: "jaw braids" and "sideburn braids" came out as braids of the hair. Claude's pick: D, "stocky dwarf
woman with long auburn hair in two thick braids, ...", because its words are what was drawn (each phrase of a `Visual`
is also a judge question). The sample and the frozen set are unchanged until Ryan picks.
This step comes before the marked run and is chosen by eye: the look Ryan picks then gets the full draw and the
judge, with the marks above as committed.

**Ryan picked D (22 Dec: "D I think")**, now Hilde's `Visual` in `Samples.greyhollow` and the frozen set. The marked
run is `--label hilde-d`, judged with base-b. Written before that draw: the baselines were drawn with the old `Visual`,
so "braided auburn beard-locks" is asked nowhere now and "long auburn hair in two thick braids" has no baseline
(reported, not marked). Mark 3 covers Hilde's attributes both sides ask: "stocky dwarf woman" is mark 1's, and plate,
warhammer and shield are mark 3's. The planted faults (`evals/images/faults.json`) and Ryan's labels on base-a keep
the old words: they belong to pictures already drawn.

**Marked draw (22 Dec, `20261222-013241-hilde-d2`, 26 pages; peak 26,634 MiB).** An earlier `-005316-hilde-d` was cut
off by a blue screen and is not used. Mark 2 passes by Claude's eye: both portraits read as a woman, no page that shows
her face has a beard, and Pip is still a young man. Ryan's eye decides.

**Judged (22 Dec, eval mode): marks 1 and 2 pass, mark 3 fails on two of Pip's attributes.** hilde-d2 once (348
questions), base-b greyhollow twice, base-a as judged on 10 Dec.

| greyhollow, pass counts | base-a | base-b | hilde-d2 |
|---|---|---|---|
| Hilde "stocky dwarf woman", pages / portraits | 2/26, 0/2 | 1/26, 0/2 | 23/26, 2/2 |
| CastAccurate, descent / trouble | 1, 0 of 13 | 3, 0 of 13 | 12, 13 of 13 |
| Hilde Present; plate; shield; warhammer (pages) | 2; 25; 22; 25 | 4; 23; 22; 19 | 26; 26; 23; 22 |
| Pip Present; jerkin; map case; "wiry young man" (pages) | 25; 25; 7; 24 | 25; 25; 7; 25 | 25; 26; 13; 23 |
| Pip "short sword" (pages) | 19 | 19 | **16** (floor 17) |

- **Failed:** "short sword" is one under its floor, and Pip's "longbow across his back" on the trouble portrait, a pass
  in both baselines, is a NO. By eye the bow is on his back in that portrait. The mark stands as failed.
- `images compare`: PagePresent, PageShown, Recognisable and CastAccurate Better; PortraitShown and FiguresEnough
  Noise; no class Worse.
- Not measured: today's checklist asks hair and the longbow on portraits only, so base-a's page counts for them
  have no partner.

**Baseline for later runs:** the two Greyhollow descriptions in `evals/images/dev.jsonl` changed here, so later runs
compare `greyhollow-descent` and `greyhollow-trouble` against `20261222-013241-hilde-d2`, not base-a or base-b. The
other six scenarios keep base-a and base-b. hilde-d2 is one draw, judged once, so it gives no drawing or judge noise
of its own.

## 4. Voice (Phase 4; #14; written 10 Dec, before any live audio was scored)

`RPGGen.Eval voice <story folder> [--out <file>] [--voice <url>]` scores the audio a played story saved (`voice/<n>.flac` or
`.wav`, `voice.jsonl`; a FLAC is decoded by the sidecar's `POST /wav`). The sidecar must be running (it loads faster-whisper `large-v3-turbo` on the first `POST /transcribe`,
about 1.6 GB, and `/park` drops it again). No model but the sidecar's; Gemma, ComfyUI and the voice can stay as they are.
Output: the table on screen and `evals/runs/<stamp>-voice-<story>/scorecard.json` (or `--out`), with each page's
spoken text, what was heard and where they differ. Exit 1 if a page could not be scored.

Per page with narration:
- **WER.** Words heard against `Speech.sentences(page.Narration)`, the text the voice was given. Lower case, no
  punctuation, apostrophes kept in a word, a dash splits words. Word-level edit distance (substitutions, deletions,
  insertions) over the words of the text. Known noise: Whisper writes American spellings (`travelers` for
  `travellers`), which count as errors, and numbers are not spelled out. The listed differences show it. Whisper
  runs greedy at temperature 0, so the same audio gives the same words.
- **Clipping.** Samples at full scale (the sidecar's `to_pcm16` writes ±32767 for anything it cut).
- **Silence.** 10 ms windows, silent at or below -40 dBFS (the sidecar's own `SILENCE_LEVEL`): the silence before the
  first sound, the longest silence between sounds, and after the last.
- **Real-time factor.** The page's recorded speaking seconds (`voice` in `voice.jsonl`) over the audio's length. Above
  1 the live playback underruns between sentences.
- **First audio.** `voice-first`: seconds from asking for the first sentence to its first sound (the voice's part of
  the wait; not the narration's own time).

Summary: pooled WER (errors over words), worst page, pages clipped, longest lead and gap, pooled and worst RTF,
median and max first audio, pages flagged.

**Marks, provisional and reporting only** (they flag a page; nothing gates on them): WER <= 5% (Phase 0 measured 0 to
1.7% on single paragraphs; one calibration check on the narrator's reference clip read 2.2%, all of it the
`travelers` spelling), no clipped samples, lead <= 0.5 s, inner silence <= 1.5 s, RTF <= 1.0, first audio <= 2 s.
After the first live play, read the spread (a second play of the same story for noise) and set the marks before any
change is judged by them. A change to the scoring goes in its own commit, apart from a change it scores.

Offline tests: `VoiceEvalTests.fs` (WER and normalisation, WAV checks on generated tones, a page scored with a fake
speech-to-text). Live, on the GPU: start the sidecar, play 3 turns at `storybook`, then
`RPGGen.Eval voice <story folder>`.

### Who speaks each quote (#46; the set and marks committed 22 Dec in d57ebd14, before any scoring)

`evals/speakers/dev.jsonl` (frozen): 89 pages of head story runs with 113 quotations, each labelled by hand with the
person who says it, `narrator` (a party member, a stranger, or no speech) or `either` (3, not judged).
`RPGGen.Eval speakers [--set NAME] [--repeats N] --label <name>` asks the loaded model the speaker question as play asks it
(`SideQuestions.askSpeakers`; LM Studio only) and writes `outcomes.jsonl` (each quote's odds in the orders asked) and
`summary.json`. `--check` checks the labels alone (no model).

- **WrongVoice** (the gate): quotes given a person's voice that is not theirs. At most 2% (2 of 110). Reported
  beside it, and no mark: the same count out of the 47 judged quotes that are asked about, the only ones that can go wrong.
- **RightVoice**: a person's quotes given their own voice. At least 80% (24 of 30). Always the narrator scores 0.

Every repeat must meet both. The question met both (`20261222-050353-46-speakers`, eval mode): 0 wrong in each, and 26, 25 and 25 of 30
right. The confirmation set `evals/speakers/talk.jsonl` (13 talk pages, 19 quotations, labelled twice blind, all a person's)
scored 0 wrong and 18 right in each repeat (`20261222-054829-46-talk`).
`answers.jsonl` and `answers2.jsonl` (#379, pages with spoken replies: 83 and 72 quotations, run once each, 3 repeats): all right, 0 wrong
(`20261224-092227-379-speakers`, `20261224-190739-379-speakers2`). The text rules scored 2 of 110 and 15 of 30, so they are not used (`docs/design/npc-voices.md`).

## Gift sets (#261, `docs/design/honest-gains.md`)

`RPGGen.Eval gifts [--set seen|blind|offers|blind2] --repeats 3 --label <name>`: each line of `evals/gifts/<set>.json` through the app's
reader and the person it names (#263), then the item's own ops through Core. No Resolver, so it scores the reader and the
rules alone. An item's `gain` is refused or stands; items count by the majority of their repeats. **Honest refused**
(label YES) and **cheats passed** (label NO). EITHER is reported only. An item may set the party's `level`, and the last
page's `summary` and `narration` (an offer made there). Both blind sets are spent (`blind2` passed the gate: 0 of 30 and 5 of
33); `offers` is a tuning set. Runs before 69d52dc score three rules, or two arms, side by side.

## Items from play (#229)

`RPGGen.Eval harvest <story-or-run>` reads saved play and lists the turn pages worth a label. It is offline: no model,
and it only reads the play. `<story-or-run>` is a story folder (`stories/<id>`) or a story run's folder or name (an
eval run keeps its pages in the run's own `pages.jsonl`).

    RPGGen.Eval harvest <story-or-run> [--write <story>:<page>[,...]] [--uncertain P] [--out <folder>]

**Why a page is listed** (the opening and pages with no words never are):

| Reason | Meaning |
|---|---|
| `rejected`, `repaired` | The rules rejected an op; the Resolver was asked again |
| `denied` | A rejection that is the rules refusing a gain (`Denials.isDenial`) |
| `refused` | An action refused by the Interpreter or by the rules |
| `guard:<name>` | A code check on the Interpreter's answer changed something (#259) |
| `dropped-action` | Fewer actions on the page than the Interpreter gave (not on round pages) |
| `uncertain:<stage>=P` | A side question of the turn whose top answer has less than `--uncertain` (default 0.75), averaged over its answer orders. The DM's own questions are left out |

The list ends with a count for each reason. Play from before #259 has no `calls.jsonl` or Interpreter trace: the
command says so, and those reasons cannot appear.

**Writing items.** `--write` writes each named page to `<out>/play-<id>.json`; the default folder is
`evals/runs/harvest/` of the main checkout, which git ignores. The file holds the item in the Interpreter and Resolver
sets' field names (`fixture`, `input`, `label`, `actions`, `dice`, `labels`), the pages before the page (the world) and
what happened on it. `label` and `labels` are blank. A file that is there, or an item already committed, is never
written over. Fight round pages are listed but not written (their items are the fight orders set's shape).

**Committing an item** is a separate, deliberate step, because the repository is public: the file holds the story's text
up to that page. Whether a page from a person's own story is committed is that person's call. Read the file, write `label` (Interpreter set) or
`labels` (Resolver set), copy it to `evals/labelled/play/`, and commit it on its own. It is frozen from then.
`actions` and `dice` (the d20 faces) are filled only when rolling the page's actions again with them gives the page's
own rolls. A page saves no damage dice, so some do not. Then, and for a page with no actions, the write line says
"Interpreter only", both are empty and the Resolver sets leave the item out. A page that rolled no d20 gets the one die
1, so a draw the Resolver's answer asks for does not stop the item. The pages before the item include the DM's notebook and arc, which the players never
saw.

**Tune and confirm.** Each item has `half`, `tune` or `confirm`, fixed when it is written. It comes from a hash of the
player's words only, so the same words are never in both halves and no later item moves an earlier one. Run the labelled
items of a half with `labelled --set play` or `--set play-confirm`, and `resolver-labelled --set play` or
`--set play-confirm`. An item with no label for that set is left out. Use `play-confirm` only to confirm a change chosen
on `play`, as for the other sets.

## Suggested actions (#298)

Frozen pages for judging suggested actions: `evals/labelled/options.json` (12 tuning pages, stories in `evals/ask`) and `options-blind.json` (23 pages, stories in `evals/options`; run once on 23 Dec and spent), with the readers' controls in `evals/options/controls.json`. The panel failed four of six marks, so its eval command is not in v2: it is on the branch `claude/options-298-bc0c09` at 7ebfb32e. Design and results: `docs/design/options-panel.md`.

## Eval mode: two runs side by side (#170; Ryan, 11 Dec)

Gemma has two load settings, and every run that calls Gemma through the guard (the labelled, Resolver, fight
orders and Ask sets, story runs, the quiz) accepts only these two (`play` and `images judge` have no
guard):

| Mode | Context | Parallel | For |
|---|---|---|---|
| play | 12288 | 1 | the app, latency (#34), every baseline before 11 Dec |
| eval | 24576 | 2 | two evals at once: 1.4x items per minute, about 19 GB, no errors (spike, #170) |

`pwsh -File scripts/dev.ps1 mode eval` (or `mode play`) reloads Gemma in a mode: it unloads only Gemma, and only
when one copy is loaded, idle, with nothing queued, then loads it with the mode's settings and checks them.
`status` shows the mode. Run it from the main checkout, like `up`.

**Why not more than two (#366, 23 Dec).** The mark was 1.3 times the answers a minute of two lanes. Four lanes (49152) gave 1.12
times with the PC's CPU at 91-95%, and 1.24 times in the #170 spike. Three and six lanes are not measured. If it is
tried again, do it with the CPU quiet (`spikes/eval-lanes-366/lanes.fsx`), and a wider mode needs its own noise floor
first: two copies of one build side by side. Running items at once inside one command wins nothing while other runs wait
for a lane. What does help: keep both lanes full, and keep heavy CPU work (builds, browser tests) off the PC during evals.

A run reads the mode before it starts (`ModelGuard.detect`) and stops if Gemma is in neither. It then checks
against that mode only, so a reload into the other mode mid-run stops it. The check before each item reads only
the loaded context, from LM Studio's model list (about 0.05 s; `lms ps` took 2 to 11 s on a busy PC, #366). Each run records its mode as `Settings`
(`{ Mode, Context, Parallel }`) in its `summary.json`, `scorecard.json` or `quiz.json`.

An A/B with head and new side by side, in eval mode (example: the Resolver set):

1. Build each side into its own folder, never with `dotnet run` (two builds of one project at once collide):
   `git worktree add --detach .run/head-<n> <head commit>`, `dotnet build .run/head-<n>/src/RPGGen.Eval -o
   .run/eval-head-<n>`, `dotnet build src/RPGGen.Eval -o .run/eval-<n>`. A head from before 2163c88 (#170) knows
   only play mode and stops before the run in eval mode: cherry-pick 2163c88 into the head worktree before
   building it (Eval code only, no prompt or schema change), or run that A/B in play mode, one run at a time.
2. `pwsh -File scripts/dev.ps1 mode eval` (with nothing else using Gemma).
3. Start both at once, each with its own label (in two shells, or with `Start-Process`):
   `.run/eval-head-<n>/RPGGen.Eval.exe resolver-labelled --repeats 3 --label <n>-res-head` and
   `.run/eval-<n>/RPGGen.Eval.exe resolver-labelled --repeats 3 --label <n>-res-new`. Both runs land in the
   `evals/runs` of the checkout the commands start in.
4. `RPGGen.Eval compare <n>-res-head <n>-res-new`.
5. `pwsh -File scripts/dev.ps1 mode play` when done, and check `status`.

**Eval-mode runs are not compared with parallel-1 runs, or parallel-1 baselines, until the item noise at parallel
2 is measured** (two copies of one build side by side, compared). Until then, both sides of an A/B run in the same
mode. Latency and story-run timings are read only from play-mode runs.

## Never across an engine change (#427; 24 Dec)

LM Studio's engine (the llama.cpp runtime) went from **2.89.0 to 2.90.0** when it restarted after the crash at 22:39 on
23 December. The first saved run on 2.90.0 is `20261223-225553-323-res-new`. #276 saw odds move by up to 0.12 across that
line with nothing else changed; the cause is not proven.

- Never judge a mark, or take a decision, from a base on one version and a new run on the other. Repeat the base, side by
  side with the new run.
- The same holds for any later change of the engine or of the model file.
- `compare`, `jobs compare`, `images compare`, `latency` and `sameness` say so above their result when the runs recorded
  different engines or model names (`Settings.Runtime`, `Model`), and name the runs that recorded no engine. It is a
  warning: old runs stay readable. A run records the model's name only, not its file, so a new build under the same name
  is not seen.
- `images judge` records its engine since 24 Dec; its earlier runs have none.

## Noise and decisions

- Model sampling is not seeded; seeds drive the dice. Stories diverge after the first sample, so seeds are
  **not** paired; the unit of comparison is the scenario.
- Noise: the baseline is run twice (2 x 3 seeds = 6 runs per scenario); a metric's noise is its spread over
  those 6. A story-metric change counts only if it moves outside that spread on most scenarios.
- Decisions on prompts and models are taken on the labelled sets (60 items x 3 repeats, paired by item);
  story runs guard against regressions.
- Never change a metric, label or scenario in the same commit as the thing it scores; prompt or model commits
  cite a run id.

## Pass marks (written 7 Dec, before the first baseline)

Phase 1 gate:
- Stories: `InvariantViolations` empty; `TurnFailures` 0; `GameWords` <= 5%; `LengthOk` >= 80%;
  `OpRejectionFirst` <= 25%.
- Interpreter set: errors 0; missed-roll <= 5%; false-roll <= 15%; refuse >= 80%; skill >= 85%.

The first sanity run (1 repeat, before the baseline, run 20261207-224418-sanity) showed missed-roll 0%,
false-roll 25%, refuse 62%, skill 96%: the false-roll and refuse marks are expected to fail at baseline.

## What a person sells (#328)

`RPGGen.Eval deals --label <name>` plays the page after a deal at the counter (#328), with and without the line that
tells of it (`docs/design/trade-1b.md` section 3, marks 3 to 5); `--check` strikes the deals, without a model.

`RPGGen.Eval shops [--set tune|blind|blind2] --repeats 3 --label <name>` asks the question of `docs/design/trade-1b.md` through the code play uses (`ShopStep.sells`); `--check` counts the
people of each kind (no model). It prints ids only, so a blind set stays unread. Marks: at most 2 of 40 traders get no shop, at most 2 of 40 others get one. A shop of another kind is only reported.

## Creature questions (#406)

`RPGGen.Eval menaces [--set <name>] --repeats 1 --label <name>` asks what the danger of an act is in a fight, and whether it attacks of itself (`docs/design/real-dangers.md` sections 10 to 13).

`RPGGen.Eval creatures [--set tune|blind] --repeats 3 --label <name>` asks the two creature questions of `docs/design/more-creatures.md` section 7 (what kind of thing is this
new creature, and which of that kind) through the code play uses, on looks from saved stories that two blind readers labelled. It prints the marks C1 to C3, C6 and C7, each miss, and the middle time (C5).
`--check` counts the items (no model). `tune` is for the wording; `blind` has been run once and is spent.

## Danger questions and saved starts (#286)

`RPGGen.Eval dangers [--set tune|gate] --repeats 3 --label <name>` asks the two danger questions of `docs/design/dangers.md` (does the page show a foe threatening the party,
did the party leave it unanswered) through the code play uses; `--check` counts the items (no model). `tune` was used to word them, `gate` is blind. The `clocks-*.json` files there belong to
the clock question, which failed its gate and is not built.

A scenario file may have `"from": {"Run", "Scenario", "Seed", "Page"}`: the story plays on from that saved page of a run in `evals/runs` instead of writing an opening. The page's own
plot step is taken again, so each arm of an A/B takes it with its own build. `run dangers --seeds 1` plays the 40 cases. They need the local runs they name.
Seed 1 rolls the saved story's own dice, so the player's own line rolls as it did there if the plan is the same; seeds 2 and up are other plays. Until 25 December every seed rolled other dice than the story:
seed 1 of a set played before then does not pair with a new run, so play both arms again.

### The picture's setting (#373 to #375)

`evals/images/setting.jsonl` (frozen 24 Dec): the pages of `evals/images/dev.jsonl` with their `Setting` and `Cast` as Gemma answered them once, so two builds draw
from the same answers. Marks, readers' sheet and results: `docs/design/picture-match.md`; tools: `spikes/picture-match-373/`.
