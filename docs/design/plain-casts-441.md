# A plain cast of a known spell is often not cast (#441)

Sections 1 to 3: offline, 24 Dec, no model run. The sequel to `plain-casts.md` (#333).

## 1. How common it is

- **The 28 saved stories:** no plain cast in 136 turns. Three heroes are casters and their stories have one or two pages, so this says nothing about how often a player will cast.
- **The saved eval runs** (1,350 page files): 30 plain casts of a known spell, 8 of them the loose "cast a light spell". The player-bots hardly ever cast by name.
- **The frozen sets have no plain cast of a known spell by a hero in a fight.** Every fight line with "casts" is a refusal or two acts in one round. So no run has ever measured it.

`spikes/plain-casts-441/survey.fsx` counts them.

## 2. Which step loses them

From the answers saved by #404's two rounds (known spells, 6 or 12 answers a line):

| Line | Lost | Step that loses it |
|---|---|---|
| Fight: Sacred Flame at a wolf | 12 of 12 | the Interpreter's kind: Attack, with his holy symbol |
| Fight: Bless on himself and two more | 12 of 12 | the Interpreter's kind: Impossible ("already in the turn order"), and Garrick and Shen get orders nobody gave |
| Fight: Shield of Faith on herself | 12 of 12 | the Interpreter's kind: Impossible ("has already used her action") |
| Mage Hand to lift a candle | 12 of 12 | the Interpreter's kind: a check; then the roll question makes it an act with no roll |
| Healing Word on a companion | 9 of 12 | the same |
| Bless on Pip and herself, before going in | 8 of 12 | the Interpreter's kind: a check, some then no roll |
| Light on the end of her staff | 12 of 12 | the Interpreter refuses: she has no staff. **Fair,** so the label was wrong |
| Cure Wounds on a dead miner | 12 of 12 | the Interpreter refuses. **Fair** |

Not the cause:

- **The schema.** `Cast` takes up to 16 targets, and Bless and Sacred Flame are both offered. A list of three can be said.
- **Core, the target rules and the no-magic question.** None of these answers was lost there.

Without the two unfair lines, head in round 2 is 39 of 48 outside a fight, not 39 of 60.

## 3. The cause

1. **The Interpreter mostly does not say Cast.** Outside a fight it did so in 80 of 240 answers. The cast question (#333) saved 93 more.
2. **In a fight nothing saves it.** The cast question is not asked there.
3. **Outside a fight the question is asked about few checks** (Religion, Arcana, Medicine for healing). It is asked before the roll question, so a check with another skill becomes "no roll" afterwards and is never asked about. The saved answers do not hold the skill, so this is inferred from code.
4. **The act's words come before its kind, and they often drop the spell.** "Odo casts sacred flame" is written as "Odo calls down holy fire", and then the kind is an attack:

| In a fight | Cast | Lost |
|---|---|---|
| The act's words name the cast | 15 | 1 |
| They paraphrase it | 2 | 36 |

**Refuted by the tuning run (section 6).** This was a link and not yet a proof: the 54 answers come from six lines, and all 36 lost ones from three of them. Outside a fight the link is weak (44 of 87 against 36 of 153 cast by the Interpreter). `spikes/plain-casts-441/intents.fsx` counts it.

Both prompts also list the kinds without Cast. It is told only in the note after the player's words. In a fight the prompt has "never add a spell" since #397, and Impossible covers "a second action in the same round", which is the reason most of the refusals give. #404's runs are older than "never add a spell".

## 4. The smallest cure

- **A. Two sentences in the spell note** (`Prompts.spellNote`): the intent of a cast says "casts" and the spell's name; a cast is the actor's one action, and the people it is aimed at get no act from it. The note is sent only when spells are offered, so no other request changes and both cassettes replay.
- **B. Outside a fight, the cast question is asked about a check of any skill, Easy or easier,** when the player's words say that this member casts this spell ("casts mage hand"). Today's skills stay for looser words.

If A fails in a fight, the next step is the cast question there, not a second wording.

## 5. The marks (24 Dec, written before any run; A and B together, coordinator)

**The change.** The spell note gains: "A cast's intent says "casts" and the spell's name. A cast is one act, the caster's, however many it is aimed at: they get no act of their own from it." And `CastChoice.canBeCast` also takes an easy check of any skill or ability when the player's words say "casts <spell>" of that member.

**The set.** `spikes/plain-casts-441/blind.json`, 48 lines by a fresh author who saw the fixtures' facts only, no wording and no old line: 24 casts (12 in a fight; seven casters, 16 spells) and 24 others (six each of: a caster told to use a weapon, a spell only talked about, a spell the hero does not know, one cast beside another deed). Code checked with no model that each caster knows and can pay for the spell, each target is alive and there, and Core accepts the cast. The author of the change ran that check but did not read the lines.

**The run.** Head is v2 `fd4e5a87`. Head and new side by side in eval mode, two runs of 3 repeats: 6 answers a line for each build. A line is right at 4 of 6. An answer is right when its casts are exactly the ones told (caster, spell and targets) and each hero to be refused is refused.

- **R1, in a fight:** at least 10 of 12 casts right.
- **R2, outside:** at least 10 of 12 casts right.
- **R3, the others:** at most 1 of 144 answers holds a cast the words do not tell of; no more than one line fewer right than head; and in the fight half, no target of a cast gets an order nobody gave (none, over the cast lines and the others).
- **R4, frozen lines that offer a spell** (15: 10 of `interpreter-adversarial`, 5 of `fight-orders-adversarial`; the other two sets have none), by their own labels: at most one line fewer right than head.
- **R5:** no errors.

Reported, no mark: members given something to do who got no act, at head and new.

One tuning run on 22 spent lines of #404 (`tune.json`). If only R1 fails: stop, and the design of the cast question for fights goes to the coordinator; no second wording. If another mark fails: no second blind set for the same cure.

## 6. The tuning run (24 Dec, `20261224-175221-441-tune`, eval mode, 3 repeats, new build only): the blind set is not spent

| Spent lines | Right |
|---|---|
| Casts outside a fight (13 lines) | 35 of 39 (head in #404's rounds: 66 of 78) |
| Casts in a fight (3 lines) | 0 of 9 (head 0) |
| Unknown spells to be refused (6 lines) | 18 of 18 |

- **The lead of section 3 was wrong.** In a fight the act now names the spell in 9 of 9 answers, and all 9 are Impossible: "has already used her action to cast a spell this round", "a second action in the same round". The words of the act do not decide the kind.
- **The note's second sentence did not help.** One refusal quotes it ("the rules state a caster gets no act of their own from a cast"). Garrick and Shen still got orders in 3 of 3 answers to Bless.
- **Outside a fight, A trades one loss for another.** The Interpreter casts by itself in 29 of 39 answers, but Mage Armor on himself is refused 3 times in 3 (head has it right 6 of 6, by the cast question). The question is not asked about an Impossible act.
- **B works on the line it was for:** Mage Hand 3 of 3, by the question (head 0 of 6).

R1 cannot be expected to pass with this build and R3's stray orders would fail, so the blind run was not started. The set stays unseen.

## 7. Proposal: the cast question in a fight too (not built)

**Drop A, keep B, add C.** No prompt changes then, so #440 and the cassettes are not touched.

**C1. When code asks.** In a fight, after `orderChecks`, and outside one: also about an act the Interpreter called Impossible. In a fight only when the words say "casts <spell>" of that member (`saysCast`), who knows the spell. The acts: Impossible, an attack when the spell harms, no roll, Dodge, or an easy check. All 36 known-spell losses in #404's fights are of these kinds (24 Impossible, 12 attacks). A refusal written by code's own checks is not asked about.

**C2. The question** is #333's, unchanged: twice, in both orders, and both must agree on the people. Core then checks slot, armour and targets, so a cast that cannot be paid for is still refused, with the true reason. Someone dead or not here is not in the list, so that refusal stands.

**C3. Stray orders, by code.** When a member is a target of the cast and the player's words give them no more than their name, their order is dropped and code plays its default, as for anyone left out. This is what stops "Odo is the one casting the spell, not Shen" from costing Shen his turn.

**Risks.**
- The Interpreter's fair refusals ("she has no staff") may become casts. For Light that is mild; the question's answer is final.
- `told` was written for smites and cuts a list of names into clauses. C3 needs its own tests on lists ("himself, Garrick and Shen"), and an offline count over the saved fight orders that no order somebody gave is dropped.
- Two more calls on such a page. They are rare: 3 of the 30 plain casts in saved play were in a fight.

**Marks:** section 5's, with the same unseen set, and one more: **R6**, over the saved fight-orders answers, C3 drops no order the labels ask for (offline, before the run).

## 8. The marks for the second cure (24 Dec, written before any run of it; the coordinator's decision to build section 7)

**The change.** A is out: no prompt differs from head. B stays (an easy check of any kind, when the words say "casts <spell>" of that member). C1: the cast question is asked in a fight too, and about an act the Interpreter called Impossible, both only when the words say so outright. A refusal written by code's own checks stands. The question's words are #333's. Core alone judges whether the cast can be paid for, and gives the reason. C3 is a commit of its own (R6).

**The set.** The same unseen 48 lines (section 5), run once. New: `unfair.json`, 12 lines by another fresh author: a hero plainly casts a spell they know, at something a DM must refuse (five at a thing they do not have, four at somebody not here, three at the dead).

**The run.** As in section 5: head is this branch's merge base with v2, both builds side by side, two runs of 3 repeats, a line is right at 4 of 6.

- **R1 to R5:** as in section 5.
- **R6, stray orders dropped in code (offline, before any run):** over all saved fight orders, none that a label or the player's words ask for is dropped. One, and C3 comes out; it is not patched.
- **R7, fair refusals that become casts:** a line counts as cast when Core lets a cast through in 3 of its 6 answers or more. The new build has at most 1 such line in 12 more than head.

One tuning run first, on the spent lines (`tune.json`). If a mark fails after the one run on the unseen lines: stop, and no second blind set for the same cure.

### R6: part 3 is out (24 Dec, before any run)

Over 984 saved fight answers, `strays.fsx` dropped no order. That proves little: in 16 of them only was a cast aimed at somebody with an order. A harsher check supposes that each member casts each spell the words name at the whole party. The rule then drops wanted orders ("... raises her shield, while Pip strikes"): a name after the spell can open a clause of its own. So a cast the model aims too widely would cost a member the order the player gave. By the coordinator's condition C3 is dropped and not patched. Code in `ea067f48`, reverted; `strays.fsx` runs only on that commit.

## 9. The second tuning run (24 Dec, `20261224-191646-441-tune-b`, spent lines, 3 repeats, new build only)

66 of 66 right, no errors, no cast the words do not tell of. The casts in a fight are right 9 of 9 (before 0 of 9), Mage Armor on himself 3 of 3, Mage Hand 3 of 3. These lines are the ones the cure was made from, so this shows it works on them and no more.

**Left:** Bless on three in a fight still gives Garrick and Shen an order nobody gave, in 3 of 3 answers, as at head. Part 3 was to mend this and is out (R6). The orders call and its prompt are head's, and the cast question adds no order. R3's clause "no target of a cast gets an order nobody gave" therefore cannot pass, whatever the unseen lines show about casts. The clause was the coordinator's, so the question went back before the unseen lines are spent.

## 10. R3's stray-order clause, changed after the tuning run (24 Dec; the coordinator's decision, before any unseen line was run)

- **Old clause (sections 5 and 8):** in the fight half, no target of a cast gets an order nobody gave (none).
- **New clause:** in the fight half, no more stray answers than head, plus 0, of 144.
- **Why:** the old clause measured part 3, and part 3 is out (R6). **It would have failed on the tuning lines:** Bless on three gave Garrick and Shen such an order in 3 of 3 answers.
- **Where the 0 comes from.** The coordinator allowed at most 3 more than head, or the gap between saved repeats of one build if that is smaller. #404's two pairs of head runs have the same count in both runs: 0 and 0 of 15 fight answers, 6 and 6 of 18. The gap is 0, so the allowance is 0. The sample is small: 11 lines, and all 6 from two of them.

Reported apart, with no mark: answers where the cast succeeds and a target of it also has an order nobody gave, which is what a player would see. At head the missed cast hides it.

One run and no tuning after it. If any mark fails: record it and stop. All other marks stand as in section 8. Head plays the same lines, the same repeats, in the same mode.

## 11. The one run on the unseen lines (24 Dec): every mark passes

Head `dfd7d25e` and new side by side, eval mode, two runs of 3 repeats each. Runs `20261224-200739` to `-203740`, labels `441-blind-*`, `441-unfair-*`, `441-frozen-*`.

| Mark | Head | New | Needed | |
|---|---|---|---|---|
| R1 casts in a fight, lines right | 5 of 12 (30 of 72 answers) | 12 of 12 (67 of 72) | 10 | pass |
| R2 casts outside, lines right | 8 of 12 (53 of 72) | 11 of 12 (67 of 72) | 10 | pass |
| R3 others: a cast not told | 0 of 144 | 0 of 144 | at most 1 | pass |
| R3 others, lines right | 20 of 24 | 22 of 24 | at least 19 | pass |
| R3 stray answers in the fight half (clause changed, section 10) | 30 of 144 | 28 of 144 | at most 30 | pass |
| R4 frozen lines right | 15 of 15 | 15 of 15 | at least 14 | pass |
| R5 errors | 0 | 0 | 0 | pass |
| R7 fair refusals that became casts, lines | 2 of 12 | 2 of 12 (the same two) | at most 3 | pass |

**No mark: a cast plays and its target also has an order nobody gave:** 27 of 144 fight answers, 8 at head. The missed cast hid it there. A player will see it more often now: Healing Word on Korga, and Korga also swings her axe; Bless on three, and two of them lose their turn to a refusal. #476. Members given something to do who got no act: 7 of 288, 8 at head.

**Still wrong.** Dissonant Whispers at a wolf stays a Medium Performance check (1 of 6; head 3 of 6): change B takes only easy checks. The two "fair refusals" that are cast are head's faults too: Fire Bolt at a toy bear nobody has is cast at nobody, and Hunter's Mark on a wolf from another scene goes on a goblin.
