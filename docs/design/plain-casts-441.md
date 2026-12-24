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

This is a link and not yet a proof: the 54 answers come from six lines, and all 36 lost ones from three of them. Outside a fight the link is weak (44 of 87 against 36 of 153 cast by the Interpreter). `spikes/plain-casts-441/intents.fsx` counts it.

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
