# Chained checks (#262)

**Parked 22 Dec: marks 2 and 3 failed on the blind set (section 9).** The code is not in v2; it is on branch
`claude/chained-checks-262-f37789` (b5c458f1). Both sets are now seen. The redesign is #273.

**The redesign (#273) is parked too, 24 Dec: marks 2 and 3 failed on its blind set (section 10).** It reads chained lines well, but
it also splits ordinary ones. Its code is on `claude/plan-steps-273-ec0901` (68097cdf) and is not in v2. `folds-blind` is spent.

Written 21 Dec, before any code; sections 2 to 6 corrected the same day to match the code, and the marks (section 8)
added, before any run. Branch `claude/chained-checks-262-f37789`, from v2 b81a7e80.

**Limit: a plan inside a running fight is not chained.** A round gives each member one action. "Creeps up and stabs him"
also starts a round, so it plays as before.

A plan often holds two rolls, and the second depends on the first. Two examples from a real table (Ryan, 21 Dec):

1. Bump a friend into the rich pedestrian, then pick his pocket in the commotion.
2. Throw the oil lamp over the enemies' heads, then shoot it with a fire arrow.

## 1. What happens today (read from the code and saved runs)

- `Mechanics.runAnswered` folds the actions in order. Each action sees the **world** the earlier ones left, but not
  their **rolls**. No roll changes a later roll. The Resolver works out the link in prose.
- Saved runs since 1 Dec: 479 of 16826 answers hold two or more rolls. 33 of the 479 give one member both rolls, and
  nearly all of those are "creeps up behind X and stabs him". The other 446 are two members acting side by side, mostly
  Perception. So most pairs of rolls are not chains, and a link must be judged, never assumed.
- The Interpreter's prompt asks for "one action per party member (usually just one)", so it may fold a two-step plan
  into one roll.
- An attack on a thing is not possible. The attack question (#180) answers NOBODY and the act is refused, or, with a
  hostile creature here, the forced target is struck instead. Example 2 therefore fails today at its second step.

## 2. The links

A step can link only to **the roll just before it** in the same turn. A plan of three steps is two links. The
model never writes a step number: code keeps each link by the two steps' places in the page's actions.

| Answer word | Meaning | Offered when the later step is | Stored as |
|---|---|---|---|
| `HELPED` | The first step makes this one easier. It can still be tried if the first fails. | a check or a contest | `Helps` |
| `REQUIRES` | This step can only be tried if the first one works. | a check or a contest | `Needs` |
| `THING` | This strike is at the thing the first step threw, dropped or moved. | an attack | `Needs` |
| `APART` | Two separate acts. | always | no link |

`THING` also turns the attack into a check to hit the thing (section 4).

## 3. What the first roll does to the later one

| First step | `Helps` | `Needs` |
|---|---|---|
| succeeds | Advantage | no change |
| narrowly misses | no change | Disadvantage (it half worked: the lamp is off target) |
| fails | Disadvantage (the mark is on guard) | not tried, no dice |
| was refused by the rules | no change | not tried, no dice |

- **Narrow miss:** a check or contest missed by 1 to 4. A tied contest is a miss by 0 and counts as narrow.
- Code combines the effect with the sheet's own sources (`Rules.combine`), so Advantage and Disadvantage cancel.
- On a `Helps` step, code first drops an Advantage the Interpreter wrote: it was given for the help before the dice were
  known. Its Disadvantage (darkness) stays.
- A first step that needed no roll makes no link.
- **A linked step always rolls.** Both ends of a link skip the "does this need a roll" question and the very-easy rule,
  or the plan would lose the dice it is about.
- **In a contest** the effect falls on the other side's roll, reversed: a mark who is distracted rolls Perception at
  Disadvantage. A contest has no field for the actor's Advantage, and the odds are the same.
- On Gentle, the check to hit a thing gets the usual easier DC. Kept, for simplicity.

Example 1 worked: Bram bumps Mira into the merchant (Athletics, DC 10, rolls 14: worked). `HELPED`, so the merchant's
Perception is rolled at Disadvantage against Mira's Sleight of Hand. Had the bump failed by 5 or more, he would roll at
Advantage.

### The rules it rests on (SRD 5.2.1)

- **Help:** an ally's assistance gives Advantage on the next ability check. That is `Helps` on a success.
- **Advantage/Disadvantage:** any number of sources cancel to a plain roll.
- **Fail by 5 or more** is the SRD's own mark of a bad failure (several stat blocks and spells), so 1 to 4 is narrow.
- **Breaking Objects:** glass has AC 13, and the GM may let a fragile object break with the Attack action.
- House rules, not SRD: Disadvantage after a failed `Helps`, and Disadvantage after a narrow miss on `Needs`. Ryan's ticket
  asks for both. They go in `docs/rules-cuts.md`.

## 4. Who decides what

- **The Interpreter** writes each step as its own action, and mostly does so already. Its prompt does not change (a
  sentence asking for it was tried and dropped, section 9). Its schema does not change either: an extra field there shifted its roll choices (DECISIONS, 8 Dec).
- **The link question** (agent `linkcheck`, first-word odds in two option orders, as the rulings of #181) picks from the
  offered links. It sees the player's words and the two intents. A link counts only at 0.7 or more in both orders.
  Otherwise there is no link and the turn plays as today. No question on a turn with fewer than two rolls.
- It is asked after the answer checks and before the attack question, so a `THING` strike never gets a creature as its
  target.
- **A `THING` strike** becomes a check: Dexterity with a ranged weapon, Strength with any other, at Easy (DC 10). An attack
  adds proficiency and a check does not, so DC 10 stands in for glass's AC 13 at low levels.
- **Core** applies the table. The links are kept in `Page.Interpreted` (`InterpreterTrace.Links`).

**Round pages have no links.** A round gives each member one action, and a passing attack on a creature starts a round. So
"creeps up and stabs him" plays as today. That is a follow-up if Ryan wants it.

## 5. What the page shows

A new roll result, `Chained(actor, link, first step's outcome)`, stands between the two rolls in `Page.Rolls`. The page
shows it as a small mark between the two seals: "after the first step: worked, so Advantage". A step not tried shows the
mark and no seal. The Resolver reads the same line in its dice, so it need not work the link out. Old logs are unaffected.

## 6. "Are there oil lamps by the fire?"

Checked offline (`spikes/chained-262/today.fsx`, no model):

- **Asked at the table** (#120): the DM's answer stores a fact, and the fact is in the Interpreter's slice on the next
  turn. "Throws an oil lamp" and "throws a lamp" are allowed. "His oil lamp" is refused, because nobody holds one.
- **Asked inside a turn** ("Mira looks for a lamp by the fire and throws it at the hay"): a Perception check, then a step
  that `REQUIRES` it.
- With a hostile creature here, a shot at the lamp becomes an attack on that creature today, whatever the attack question
  says. That is why `THING` exists.

## 7. Not done

Links between turns, links to a step other than the one before, links from a cast or a class feature, and round pages.

## 8. Marks (written before any run)

Sets: `interpreter-chains` (31 lines: 17 chained, 14 not) and its blind half `interpreter-chains-blind` (36: 18 and 18,
written by an agent that saw no wording and no design). 3 repeats each, eval mode. "Head" is v2 without this branch.

**Run 0, the probe** (`spikes/chained-262/probe.fsx`, 10 lines in neither set). No mark. It shows whether the answer
words take the first token and which way they lean. The question's wording may change after it, before any set run.

**Run 1, is the prompt sentence needed?** `chains` on the build without the Interpreter's new sentence. If `Unsplit` is 10% or
less, the sentence is dropped: simpler, and no cassette changes. If it is more, the sentence stays.

| # | Mark | Set |
|---|---|---|
| 1 | Chained lines right: at least 36 of 51. Unchained lines with no link: at least 38 of 42 | `chains` |
| 2 | Chained lines right: at least 33 of 54. Unchained lines with no link: at least 46 of 54 | `chains-blind`, run once |
| 3 | No lawful attack turned into a strike at a thing: `FalseThing` 0 | every run of the new build |
| 4 | Accuracy no lower than the weaker of two head runs by more than 3 points | main, `adversarial`, `confirm` |
| 5 | At most 3 items lost by majority against both head runs, on each set | main, `adversarial`, `confirm` |

Also reported, with no mark: `FalseLink` on the three existing sets (each one read), and the time the question adds.

If mark 1 fails, the wording may change once, on `chains` only. If mark 2 fails, that is the result: the blind set
is not run again. A failed mark is recorded and not moved.

## 9. Results

**Run 0, the probe (22 Dec, 01:23).** The first wording's answer word `EASIER` could not be read: Gemma answered it with
0.99, but its first token is the single letter `E`, which `Llm.firstWordOdds` does not count. So the word is now `HELPED`
(first token `HELP`). Nothing else in the question changed. Probed again: the answer words hold all of the first token on
every line; 8 of 10 lines right, and the 2 others (both `APART`) are unclear between the two orders, so they make no link.

**Run 1, `chains` (22 Dec, eval mode, 3 repeats).**

| | without the sentence, `20261222-012551-262-chains-plain` | with it, `20261222-013056-262-chains-new` |
|---|---|---|
| Chained lines right (mark: 36 of 51) | 28 | 32: **mark 1 FAILS** |
| Unchained lines with no link (mark: 38 of 42) | 42 | 42: passes |
| `FalseThing` (mark: 0) | 0 | 0: passes so far |
| `Unsplit` | 8 of 51 (16%) | 7 of 51 (14%) |

All six `chain:helps` lines were right on every repeat in both runs, the pickpocket included, and so was the oil lamp shot
with a fire arrow. The misses, line by line:

- **The question (four lines).** Both steps roll, but the answer is `HELPED` or unclear: the reliquary, the lever, the clay
  jar, the barrel. The Interpreter wrote the shot at the jar as a check, not an attack, so `THING` was never offered, and
  `REQUIRES` did not say that the second step acts on what the first one threw or found.
- **No roll on the first step (one line).** Tossing a bottle needed no roll, so there is nothing to link.
- **One step (one line).** The wine bottle, thrown and struck by the same person, stays one check with or without the
  sentence.
- **No roll on the second step (one line, some repeats).** Throwing the found lamp often needs no roll.
- **Unclear (the canal line, without the sentence only).**

`Unsplit` counts steps that roll, so it also counted split plans with a step that needs no roll. Plans that really came
back as one step are 3 of 51 in each run, and the sentence did not split them.

**The one wording change** (allowed by section 8). It was made after reading these misses, so `chains` is now a seen set and
`chains-blind` is the real check. `REQUIRES` now reads "it acts on something the first step finds, frees, throws or reaches,
so if the first step fails there is nothing to try".
**The prompt sentence is dropped, against the rule set in advance** (22 Dec, coordinator: "Yes, drop the Interpreter
sentence"). Section 8 kept it when `Unsplit` was over 10%, and it was 16%. Why depart: `Unsplit` turned out to count split
plans with a step that needs no roll; plans that came back as one step were 3 of 51 with and without the sentence; and 4
more lines right of 51 is within noise. Dropping it leaves the Interpreter's prompt as head has it, so this claims nothing
for the feature. Mark 1 stays failed for this round.

**Round 2, the new `REQUIRES`, no prompt sentence (22 Dec, `20261222-022513-262-chains-plain-2`).** The probe first: 12 of
14 lines right, 2 unclear, which make no link. Then `chains`, 3 repeats:

- Chained lines right: 37 of 51 (mark: 36). Unchained lines with no link: 42 of 42 (mark: 38). **Mark 1 passes, by one.**
- `FalseThing` 0, `FalseLink` 0 of 42.
- `chains` was read before the wording changed, so this pass is weak evidence. `chains-blind` decides.
- The wording won five lines (canal, reliquary, barrel, clay jar, lever) and lost two that were right before: boosting a
  friend up the rock, and climbing the cliff to leap from its top. Both are now unclear, so they make no link.

| Why the 14 misses missed | Misses |
|---|---|
| Split into two rolls, no clear link (the boost, the cliff leap) | 6 |
| Split, but one step needed no roll (the tossed bottle, the found lamp) | 5 |
| One step (the wine bottle) | 3 |

The wording is now final. Mark 2 runs next, before marks 4 and 5: it is the shortest run and it can stop the rest.

**The blind set, once (22 Dec, `20261222-024231-262-blind`): the final result. Marks 2 and 3 FAIL.** Main,
`adversarial` and `confirm` were not run, so marks 4 and 5 are unmeasured.

- Chained lines right: **27 of 54** (mark: 33). Helps 9 of 18, needs 12 of 18, strikes at a thing 6 of 18.
- Unchained lines with no link: 53 of 54 (mark: 46).
- `FalseThing`: **1** (mark: 0). "Mira hurls a rock at the wolf and then throws her dagger at it": the dagger became a strike
  at the rock, on one repeat of three.

| Why the 27 misses missed | Misses | Lines (each missed on all 3 repeats) |
|---|---|---|
| One step: the Interpreter folded the plan into one action | 18 | 6, and in every one a single character does both steps |
| Split, but the second step needed no roll | 6 | 2 (the rowboat, the satchel) |
| Split into two rolls, no clear link | 3 | 1 (the shield banged to draw the wolf) |

**What this says.** The link question works once it is asked: where the plan came back as two rolls, 27 of 30 were linked
rightly. The fault is the step before it. When one character does both acts, the Interpreter often writes only the last
one ("smashes the bottle in mid-air"). The `chains` set hid this: it has one such line that folds, against six here. So a
redesign must change how a plan is split, not how steps are linked. The dropped prompt sentence is no evidence either way
on these lines: it was never run on them, and on `chains` it did not split the one line that folds.

A redesign would start from a narrow question, before the dice, on a turn where one member has one action: does the
player's line hold an earlier act that this one depends on, and which words are it? That needs a new unseen set, since both sets
are now read.

## 10. The redesign (#273): a folded plan is split before the dice

Written 23 Dec, on v2 e4a9fbd8 with #314 (`blow-at-thing.md`) merged in. Sections 2 to 5 hold, with two changes.

**Links are found after the attack step.** #314 already plays a blow at a thing as a check, so the answer `THING` and its code
are deleted. A link joins checks and contests only. An attack on a creature is never asked about, neither for a link nor for a
split, so no lawful attack can become something else here: the code has no path to it.

**A folded plan is split.** Asked only when the whole turn is one check or contest:

1. The two-tries question (agent `triescheck`, first-word odds, one call): does the line need two rolls or one? At 0.6 or more
   for two, the plan is split. "TWO" is listed first, and the rule has five examples.
2. The Interpreter is asked again (agent `splitter`) with the same prompt and a note that names the hero. The schema has a first
   and a second try, each a check, a contest or an attack, and **no actor**: code fills in the hero whose plan it is. The code
   checks and the attack step run on both as on any answer.
3. The link question reads the two steps. Only if it links them do they replace the one action. Any other answer, any
   failure and any doubt keeps the action as it was.

So an ordinary act is split only if two different questions are both wrong. A turn with two or more actions, no roll, an
attack or a fight makes no new call for a split.

**What it is compared with** (`spikes/plan-steps-273/probe.fsx`, seen lines only, no mark):

- **The Interpreter's own odds.** When it closes the first action, how likely was a second? This costs no call. If the odds
  separate folded plans from ordinary lines, they can replace the question or decide when to ask it.
- **An earlier step in the schema.** Each action gets an optional `EarlierStep` before its intent. This costs a few tokens on
  every turn and changes every request, so the main set also shows what it moves.
- **Another wording**, which shows the listed act and asks if a different act was left out.

The choice is made on the seen lines: `interpreter-folds` (written for this, before the wording), both #262 sets and the
main set.

### Marks (written before any run of #273)

Set: `interpreter-folds-blind`, 141 lines, 3 repeats, eval mode, run once with the wording frozen, head (v2 with #314) beside it.
It has 36 chained lines (24 by one hero, 12 by two), 90 with no chain (81 one try, 9 apart) and 15 lawful attacks. It first had
90 lines; 51 one-try lines by a third author were added on 23 Dec, before any run of it, so that mark 2 rests on enough lines.

| # | Mark |
|---|---|
| 1 | Chained lines with the right link: at least 75 of 108, and at least 48 of the 72 by one hero |
| 2 | One-try lines: at most 2 of the 81 linked on any repeat (1 in 40; before the 51 were added: at most 2 of 90 repeats, none on two repeats of a line). Apart lines: at most 3 of 27 repeats |
| 3 | Lawful attacks: 0 of 45 linked or turned into something else by the new steps. An attack line wrong here and right on head is read |
| 4 | Main, `adversarial` and `confirm` sets, head beside new: no link on any line, and no item lost through a new question |
| 5 | Play mode, main set: a turn with one check takes at most 0.2 s longer at the median, and any other turn makes no new call |

Each wrong link kind (helps for needs) counts as a miss under mark 1 and is reported apart.

A reader asked only "how many rolls would you ask for?" said one for 10 of the 24 chained lines by one hero, 8 of them blows at a
thrown thing. So part of mark 1 is taste. The mark stays, and its result is given by label.

### The first probe (23 Dec, `evals/runs/20261223-273-probe-1`, seen lines, eval mode)

On turns where the Interpreter gave one action: 21 folded plans, and 81 ordinary lines with one check or contest. AUC is the
chance that a folded plan scores above an ordinary line.

| Way | Result |
|---|---|
| The Interpreter's own odds of a second action | AUC 0.43: no use |
| `EarlierStep` in the schema | filled for 0 of the 21; it was filled only on plans already split. On the main set 10 of 60 answers changed kind (5 to 7 between two plain runs) |
| The two-tries question, "TWO" listed first | AUC 0.97 |
| The same, "ONE" listed first | says ONE to nearly everything |

So the question stays, in one order. It leans on position, so its threshold is set on the seen lines, and the link question
is the second check. Asked again for two actions, the Interpreter mostly gave the second to the hero standing by; the link
question turned most of those down, and 5 of 21 plans were linked.

### The second probe (23 Dec, `evals/runs/20261223-273-probe-2`, the same seen lines, eval mode)

Four wordings of the question, one call each, "TWO" first. Of 21 folded plans and 81 ordinary lines, those at or above:

| Wording | AUC | At 0.15 | At 0.6 |
|---|---|---|---|
| 1. "How many rolls does this need?" | 0.976 | 18 and 1 | 7 and 0 |
| **2. The same, with five examples in the rule** | **0.991** | 20 and 9 | **20 and 2** |
| 3. "How many acts in this line could go wrong?" | 0.975 | 21 and 36 | 19 and 14 |
| 4. The same, with the examples | 0.989 | 21 and 36 | 21 and 16 |

Wording 2 at 0.6 is chosen. Its two ordinary lines ("bids the guard good evening and then tries ...") are not linked later. The
nearest others are 0.56 (ordinary) and 0.65 (folded). **Known risk:** the threshold sits in this narrow gap. It is frozen here,
before `folds-blind` is read; if the blind set fails, no new threshold is taken from its lines.

Two ways to ask for the tries, on all 21 folded plans and on 35 one-try lines split by force:

| Way | Folded plans linked | One-try lines linked |
|---|---|---|
| **No actor, code fills it in** | **21** (20 with the right link) | 14 of 35 |
| An actor on each try | 16 | 14 of 35 |

So the link question is a weak guard: once a line is told as two steps, it often links them. Mark 2 rests on the first question.

### Run 1 on the seen lines, and a slip in the wording (24 Dec, `evals/runs/20261224-000500-273-folds-new`)

`interpreter-folds`, one repeat, eval mode, the build of f73b2d0d. Chained 11 of 16 (aims 4 of 4, needs 6 of 6, helps 1 of 6),
none of 36 one-try lines linked, 10 of 10 attacks right. Two of the five misses had been split and linked in the second probe.
The cause to mend: the app's question ended "TWO, ONE" and the probe's "TWO or ONE", so the threshold had been set for another text.
The app now asks the probe's text word for word, with a test that holds it. No wording is new, the threshold and the marks stay, and
`folds-blind` has not been run. Run 1 is made again on the mended build, with v2 f219c41d merged in.

### Run 1 again, on the mended build (24 Dec, `evals/runs/20261224-060710-273-folds-new2`)

Seen lines, one repeat: chained 13 of 16, no link on 36 one-try lines, 10 of 10 attacks right. The condition for the blind run was met.

### The blind set: failed (24 Dec, `20261224-060956-273-folds-blind-new`, head `20261224-060951-273-folds-blind-head`)

141 lines, 3 repeats, eval mode, both builds from 945289b4. Head has no links, so it scores 0 on every chained line.

| # | Mark | Result | |
|---|---|---|---|
| 1 | Chained right: 75 of 108, 48 of 72 by one hero | 82 of 108, 58 of 72. No wrong link kind | passed |
| 2 | One-try lines linked: at most 2 of 81 on any repeat | **10, 9 and 11** (14 different lines). Apart lines: 0 of 27 | **failed** |
| 3 | Lawful attacks linked or changed: 0 of 45 | **3 of 45**, one line on all repeats | **failed** |
| 4, 5 | Main, `adversarial`, `confirm`; play mode | not played, since the blind set failed | |

Mark 1 by label: aims 26 of 36, helps 29 of 36, needs 27 of 36. No label fails alone, and dropping one would not mend mark 2.

**Mark 2.** The false splits are ordinary lead-ins told as a try of their own: "bids the harbourmaster good evening and tries to
persuade him", "sets her mace down, takes hold of a shutter", "takes off her shield and boots ... tries to swim". The second
probe had two lines of this kind above the threshold, but the link question had not joined them, so they were let pass. Here it did
join them: it is as weak a guard as that probe warned. The threshold had been fitted to the seen lines.

**Mark 3.** "Pip tosses a rusted helmet down the stair so the goblin turns to look, then shoots it": on both builds, on all repeats,
the Interpreter answered with an attack on the goblin but wrote "shoot the falling helmet" as its intent, and #314's attack step
then made it a check to strike a thing. That fault is in v2 (#428). The link makes it worse: when the toss fails, the shot is
not tried at all. So "the code has no path to it" above holds only for an attack that is still one after the attack step.
The two other attack lines that were wrong are wrong in the same way on head, with no link.

**The links and the split, apart.** This was counted after the run, so it is a finding and not a mark. A line counts as split when
head gave one action for the same line and repeat. The two builds are separate runs, so a few lines may be in the wrong row:

| | Chained lines right | One-try or apart lines linked | Attack lines linked |
|---|---|---|---|
| Links between actions the Interpreter gave itself | 66 | 0 | 3 |
| Added by the split | 16 | 30 | 0 |

So the split breaks about two ordinary lines for each chained line it gains. Head folded 23 of the 108 chained repeats into one
action, all by one hero. Every two-hero line came back with two heroes.

### Decision (24 Dec): parked, and the split is dropped

Two ordinary lines broken for each chained line gained is a bad trade, and a wrong split costs an honest player a second roll, or
the act itself when the lead-in fails. The links alone are not started: they have passed nothing (66 of 108 is below mark 1, and
mark 3 failed on them). To try them, first mend the attack read as a check, then write new marks and a new blind set by fresh authors.
