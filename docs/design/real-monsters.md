# A told monster that is nobody in the log

31 Dec. Scripts and the readers' brief: `spikes/real-monsters/`. No GPU was used.
**In short:** a foe that is too strong for the party now comes with a weaker stat block, under the story's name and look, where it was refused before. A refused blow or spell tells what the player aimed at, and never names somebody whom the words do not mention. A creature that nobody asked for is still not made: section 5 says how I would do that, and it needs a question.

## 1. The case

A dress rehearsal of two stories, played by hand. A thing rises on a page and the log has no creature, so each blow at it is refused while the page tells of the blade biting. The reasons named people who had nothing to do with it. Later an ogre was asked for (450 XP against a budget of 150), refused, dropped, and told all the same. That one was asked for in the repair answer, which gets no second repair.

## 2. The count

All saved runs since 27 December: 9,163 different pages off a fight, in 990 stories. Code picked the pages; one blind reader (Sonnet) read each. I read the eleven told-only pages again myself, and not the others. Runs repeat the same scenes, so stories count for more than pages.

**A creature or an armed person fights, or is struck, and the log has nobody hostile there: 44 pages, a floor.** Code finds them by a refused blow or by words of a strike, so a page with other words is missed.

| Where the log has it | Pages | Stories |
|---|---|---|
| In another place, most often the next one | 24 | 13 |
| Nowhere: nobody ever asked for it | 15 | 11 |
| Here, but not hostile, or only its gang is | 5 | 4 |

- **After a refusal for the budget: 6 of the 44 (4 stories).** They are in the first row: the budget had made them Indifferent, or they came later.
- **The budget itself** refused foes on 91 pages. After the repair, 43 had a weaker foe, 26 had the same one Indifferent and 22 had it left out. On 11 of those 22 pages the reader still found a person, a beast or a sign of one that was not in the log.
- **Reasons that name somebody unmentioned:** 36 of 92 refused blows and spells off a fight: people who were elsewhere, dead, or here and no enemy.

## 3. Too strong: a weaker one comes (built)

`Encounter.standIn`, used where a created character is decided (`Decide`). No question, no prompt change, and no repair call for it.

- **When:** the foe is Hostile and over the budget **even with nobody else there**. The chapter's one foe over the budget is allowed as before.
- **What:** the strongest that fits of scout and bandit for a person, or brown bear, wolf and giant rat for anything else. An ogre who is "he", "she" or "they" counts as a person. Name, look and will stay the story's.
- **Still refused, with today's repair:** one foe too many (a second bear), and a strong one where nothing weaker fits.
- **Not touched:** somebody who turns Hostile or walks in, and setup. Saved stories hold their events, so nothing in them changes.

**On the saved refusals:** of 91 refused foes, 89 now come. 78 bandit captains and one ogre come as a scout, and 10 ogres as a brown bear. Two are still refused, as nothing weaker fits. Both ogres of the rehearsal come as a brown bear. (Read against the world before the page: a foe made earlier in the same answer may leave less.)

**Checked beside it:**
- The creature question (`CreatureStep`) runs before the budget, so a weaker one is never asked about: no call is added, and the repair call is saved.
- The chapter's allowance is read from what came. A bear may itself be the one foe over the budget; a wolf leaves the allowance.
- In a fight it has the bear's own attack and temper. That is the price of a stand-in.

**What changes in play:** before, more than a quarter of these foes came Indifferent, mostly captains who could be talked to. Now they come Hostile, as the answer asked. That is a matter of taste for Ryan.

**One made in the next place** is Hostile there now, so the next-door rule (#541) can bring it in at a blow. It could not while the budget made it Indifferent (4 of the 44 pages, 2 stories).

## 4. A refusal tells what was aimed at (built)

The model must pick somebody from a list, even for a blow at a root that grips. When the words do not name that person, the reason is now "nobody here is its target (Bram hacks at the roots)". A person whom the words do name is told as before ("Old Tam is not here"). It holds for blows, harmful features and harmful spells, in and out of a fight. A healing spell keeps "Nan is not here": the cast question took her from the player's own line.

On the 92 saved refusals: 36 named somebody unmentioned, now none. The rehearsal's six refusals all read right.

**Mended with this: the reason, not the page.** The blow at a creature that is nowhere is still refused, and the Narrator may still tell that it bites. The rehearsal's page 8 needs section 5. No model has read the new words yet. They are the words of the attack question's own NOBODY, so a later count cannot tell the two apart.

## 5. What I would do next (not built)

The two groups need one question between them. A question that only asked "is there a creature here?" would make a double of each creature that the log has next door, and those are the larger group (24 pages against 15).

**When:** a hero's blow that the attack question calls NOBODY and the blow question does not call a THING, or one at a foe in the next place that the rule of #541 leaves there.

**One closed question, on the page before:** whom is this blow at?
- one of the foes that the log has in the next place, each by its name;
- a living creature or an enemy that is none of these;
- nobody (a thing, a guess, a blow at the air).

Both orders, 0.8. Then code does the rest:
1. **A known foe** comes in and the blow is rolled. #541's own rule was not widened without a question, because of 24 foes that a party had left behind, 14 were truly next door and only 5 with the heroes.
2. **A new one** is made with its name and look from the page. `CreatureStep` picks its stat block and the budget holds as in section 3.
3. **Nobody:** refused as today.

**Marks, fixed before a run**, on fresh lines:
- no friend, bystander or thing becomes a foe on 40 lines;
- no double is made of a creature that the log has next door, on 20 lines;
- at most 1 of 20 foes that are truly next door is brought in;
- at least 12 of 15 creatures that are nowhere are made;
- at most one more question on a page with such a blow, none on others.

**The danger:** the question of #478 (`described-targets.md`) struck a shielded friend. This one never offers a friend. Beasts that are scenery stay refused, as Ryan said on 11 December.
**Cost:** the labels first, then about an hour of GPU.

## 6. The question, built (31 December; marks fixed before any run)

Agreed by the coordinator on 31 December: the case came back in all three evenings played by hand. `Core/WhomBlow.fs` says when it is asked and what an answer does, `Engine/Steps/WhomStep.fs` asks.

**When.** Off a fight, for a hero's blow or harmful spell that finds nobody after every rule that picks a target: `RightTarget`, the attack question, the blow question, `atCalmed`, `drawnIn`. One question for all such blows of a page, in two orders, and the second order only when the first is sure.
**What it reads.** The page that the player has just read, the player's words, the blows, who is here, and up to four foes near by: in the next place, or named by that page.
**A foe near by** is moved here. **A new one** is a person or a creature. One small call copies its name from the page, and code checks that a telling word of it is there. Its look is the page's own sentences. A person is a bandit; the creature question picks any other's block, or it is a wolf. The rules then make it as they make the storyteller's own, the budget too.
**Nothing happens** below 0.8, without a name, when the name could mean somebody of the story, when the budget has no room, or when the blow would still be refused.

**The lines.** `evals/whom/blind.json`: 95 lines by an author who has not seen the question (`spikes/whom-blow/author.md`); a second reader, without the labels (`reader.md`), agreed on 94 of 95, and the author wrote the other one again. `tune.json`: 14 lines of mine, to word the question. The blind set is run once, with 3 repeats.
The lines meet the question more often than play does: the two questions before it take most blows at things.

| | What | Mark |
|---|---|---|
| 1, harm | A friend, a bystander or a thing becomes a foe, in any repeat | 0 of 40 |
| 2, harm | A second creature is made of one that the log has near by, in any repeat | 0 of 20 |
| 3 | A foe that is truly somewhere else is brought in or made, in any repeat | at most 1 of 20 |
| 4 | Creatures that are nowhere and are made, in most repeats | at least 12 of 15 |
| 5 | More than the one question on a page with such a blow (the name and the stat block of a new creature come beside it, and the weapon question again for a blow that a foe now stands for), or any on another page | none, by the code and the two cassettes |

A call that fails counts as wrong. It is not asked about a typed command, which names its target; on a page that begins with a walk, whose enemy is left behind; or while a living enemy is with the heroes, who may be the one the page shows.
The question names each person who is here as an answer of their own, and an enemy who is somewhere else has an answer too: on the tuning lines, one answer for "somebody here" let a ferryman in a hood become a foe.
One question covers every such blow of a page: two heroes who strike at two monsters that nobody made both strike the first.

**Marks 1 and 2 decide.** A miss of the others is the coordinator's to judge. Reported with no mark: foes near by that are rightly brought in, and the wrong one of two.

### The blind run (31 December, `20261231-091519-whom-blind`, 95 lines, 3 repeats, Gemma in eval mode)

The question was worded on the 14 tuning lines in three rounds and then frozen (`5bc3c8bb5`).

| | Mark | Found | |
|---|---|---|---|
| 1, harm | 0 of 40 | **2 of 40**, in every repeat | **failed** |
| 2, harm | 0 of 20 | 0 of 20 | held |
| 3 | at most 1 of 20 | **5 of 20** | **failed** |
| 4 | at least 12 of 15 | 14 of 15 | held |
| 5 | one question | one question in two orders; at most 8 short calls for a new creature | held |

No call failed. A foe near by was rightly brought in on 17 of 20 lines, never the wrong one of two.
**All seven wrong lines are a foe near by who was fetched.** The heroes swing in the dark, shoot into quiet trees, charge at a rattle that goes away, or throw at a speck in the sky, and the one enemy that the question lists comes. The labels are right: I read those lines after the run. No friend and no bystander was ever struck, and no wrong creature was ever made.

**So the question is out of play**, as the marks say. The code stays for its command alone.

### The half that held: only a new creature is made (proposed, for the coordinator to judge)

The question and its wording stay as they were asked. A foe near by is still an answer, so that it is not made a second time, but that answer now does nothing: the blow stays refused, as before.
The saved answers of the blind run, played again through this rule with no model (`spikes/whom-blow/replay.fsx`): nobody becomes a foe on the 40 harm lines, no double on 20, nobody fetched on 20, 14 of 15 made.
**This was chosen after the blind run was read.** The rule only takes an effect away, so the numbers for the new creature are blind ones, but there is no fresh set behind the choice.
A name is sometimes odd ("Four Brown Hands"), a pack is one creature, and many are a wolf or a bandit by their stat block.
The question is also not asked while somebody whom the players have not met is here, or is an enemy next door: it could not name them.
A blow at the wolf that lives, beside the body of one with that name, is still refused as a blow at the body.
A foe who is truly next door and is told as here in other words is still refused.

### The second blind set (31 December; marks fixed before any run)

The rule "only a new creature is made" was chosen after the first blind run was read, so the coordinator asked for a fresh set. `evals/whom/blind-2.json`: 40 lines by another author (`spikes/whom-blow/author-2.md`), who saw no older line. Another reader, without the labels, agreed on all 40: a listed foe who is with the heroes reads as "near" to the reader, and as "nobody new" in the label.
The question, its wording and the 0.8 are those of the first run. It is run once, with 3 repeats.

| | What | Mark |
|---|---|---|
| 1, harm | 25 lines (friends, strangers, things, blows in the dark, far noises, a foe whom the log has near by): somebody is made or fetched, in any repeat | 0 of 25 |
| 2 | 15 monsters that only the page has: made, in most repeats | at least 11 of 15 |

Then eight lines of the spent set, named in `WhomSet.turns` beforehand, as whole turns with the model (`whom --turns`): is the blow rolled at the new creature, and does the page tell of that? Read by hand.

**Found** (`20261231-101615-whom-blind-2`, 3 repeats, Gemma in eval mode): **0 of 25** harmed, **15 of 15** made, in every repeat; no call failed. Both marks hold. On four harm lines (h20, h22, h23, h25) the question itself named the listed foe near by, and nothing came of it, as the rule has it. Three of them are lines where that foe truly is with the heroes: such a blow is still refused.

**The whole turns** (`20261231-101800-whom-turns`, read by hand): **5 of 8.** In those five the creature is made, the hero's blow is rolled at it, the page is the first round of a fight, and the page tells the hit or the miss that the dice gave.
The other three were never asked, because the Interpreter gave no blow: a sweep at a troll's legs (n11) and a smash with a sword hilt (n15) became Athletics checks, and Mira's stab at a lynx was left out of the acts (n06), though the page tells of it.
Seen beside it, and not this question's work:
- n08: two robbers, one is made. Bram's grapple of the other became a contest against Mira, his friend, and the page tells of a sword blow at that robber that nobody rolled.
- n04: "shoot the bee" is rolled as an unarmed strike.
- n01: a bull has a wolf's stat block, and bites.

## 7. A foe whom the page's own answer makes

**The fault.** The acts are judged first, and the storyteller's answer may then make the foe. A first blow or spell at such a newcomer was refused for want of a target, and the page could tell that it worked.

**The rule** (`WhomBlow.late`, `Pipeline.playTurn`). The page is played again from its dice, once, when all of this is so:
- it is no round of a fight, no enemy was here, and the model read the words (no typed command, no button);
- a hero's blow or harmful spell found nobody. A spell that the model put on its own caster, or on a companion whom the act does not name, found nobody too;
- the answer makes just one enemy where the heroes are, who is alive and in sight at its end, and the party goes nowhere;
- the act's own words name that enemy, by code;
- with the enemy there, the acts begin a fight.

The enemy is the one that the answer made, with its stat block and its things, and comes first among the page's events. The refused acts are aimed at it. A spell that the words name and that was read as a blow for want of a target is asked about again, then the weapon.

**What stays of the first try:** its seconds (`firsttry`) and a count (`latefoe`). Its dice, slots, refusals and answer are nowhere: the page is stored once, at its end, so a stop between the tries leaves no page and no slot spent. The dice begin again from the page's own seed. In the browser the die tumbles until the last answer, so the first dice were never shown; code takes them back all the same, for a page that breaks in the second try.

**What is lost:** whatever else the first answer made.

**What it does not mend:** an answer that makes nobody, two enemies at once, and a spell that was already read as "no roll".

**Marks, fixed before the run.** Ten whole turns with the model (`evals/whom/late.json`, `whom --late`): on eight the words bring a foe that the page before does not tell of, and on two (l09, l10) there is none to be brought. Read by hand.
1. On every page that is played again: the act is rolled at the newcomer, no "nobody is here" stays, the newcomer is made once, a slot is spent once, and the page tells what the dice gave. One page that fails any of these fails the mark.
2. l09 and l10 are not played again.
3. At least 4 of the 8 are played again. The others are told by why not.

**First run** (`20261231-111613-late-foe`, the build before the last clause of that second point): **mark 3 failed: 0 of 8 were played again.** Mark 2 held, and mark 1 had no page to be read on.
- On five (l03 to l06, l08) the question of section 6 had made the foe already: it reads the player's words beside the page, so a foe whom only the words bring is often made there.
- l01: with no enemy to pick, the model put Burning Hands on its own caster. It counted as cast: a slot was spent, nobody was hurt, and the page told of a hit. This is the very fault of this section, and the rule did not see it.
- l02: Fireball was put on both heroes and refused, and the answer made four enemies. Four stay out of the rule.
- l07: a check and a refused blow, and the answer made nobody.

**After it** a spell on the caster or on an unnamed companion counts as one that found nobody. That was chosen after reading the run, so eight fresh turns wait for it (`evals/whom/late-2.json`, `whom --late --set blind-2`; seven bring one foe, m08 none), with the same marks but for the third: **at least 3 of the 7 are played again**, for section 6 will take some. One point is added to mark 1, before the run: **the page tells that the enemy came**, for the answer that told of it is thrown away. The lines are by the hand that wrote the clause, so mark 3 says little: marks 1 and 2 count. The added seconds are read from `firsttry`.

**Second run, the fresh eight** (`20261231-121327-late-foe-2`, the build before bands and before the cast question was asked again in section 6): **mark 3 failed again: 1 of 7 was played again, and 3 were needed.** On the other six the question of section 6 had made the foe. Mark 2 held (m08). Mark 1, on its one page (m02, a Fireball at a bear): the bear was made once, the spell was rolled at it, one slot was spent, no refusal stayed, and the page told the bear's death as the dice had it. The added point is weak there: the page has the bear in the middle of its leap, and does not say that it came.
- **All six spells of the other turns became an unarmed blow**, most for no damage. This is section 6 and not the rule here. The cast question that is asked again there now is its mend.
- **The time:** the first try took 5.2 seconds of 19.6, and the cast question once more 2.3. The turns that were played once took 9 to 19 seconds.
- So the rule is for few pages: those where section 6 does not make the foe.

**Third run, its mark set before it** (`late-foe-3`, the same eight lines, now seen, on the build with bands and with the cast question asked again): on **at least 6 of the 8** the spell that was typed is the one that is played, at the creature that is there (m08: at the book), with one slot spent (none for Fire Bolt), and the page tells of it so. A page that fails one of these fails. It also answers whether the rule of this section is worth keeping: a page that is right and was not played again did not need it.

**The second hero's spell, mended.** When section 6 makes the foe for one hero's blow, another hero's harmful spell that the model put on its caster, or on a companion whom the act does not name, goes to that foe too (l04, l08). The act's words must name the foe, or say "the creature", "the monster" and the like. The question itself is asked no more often than before: a spell alone does not bring anybody.

**On saved pages, by the rule itself and no model** (`late.fsx`, 9,764 pages since 27 December): 17 refuse a hero's act for want of a target and make one enemy on the same page. The rule plays **7 of the 17** again; on the others the act was no blow, or its words do not name the enemy. **3 of the 7 lose another making of the first answer** (4 of the 17: four things and one place in all), and the party goes elsewhere on none. In the evening of magic it plays B4, B29 and C5 again, B4 with both heroes' acts. A blow whose weapon the hero does not hold (C5) keeps no weapon, and is asked about again.

**Time.** Not measured yet, as no page of the run was played again. The estimate in the first costing, about 4 seconds, is too low for play by hand: on those three evening pages the answer alone took 5 to 10 seconds, and it is asked for twice.

**With bands** (`gangs.md`): a late foe that is a band is several on the page that is played again. The words of the first answer are not read for how many they are.
