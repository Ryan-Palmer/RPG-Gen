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

## 7. A foe whom the player's own words bring: the page played twice, tried and out (31 December)

**The fault.** "A bear comes round the corner and Anselm throws a Fireball at it." The acts are judged before the storyteller's answer makes the bear, so the spell was refused for want of a target.

**What was tried** (last on `9fe3e8b16`). When the answer made one enemy whom a refused act named, the page was played again from its dice, once, with that enemy there from the start.

**Three runs of whole turns with the model**, read by hand (`whom --late`; `evals/whom/late.json`, and `late-2.json` with `--set blind-2`):

| Run | Build | Mark | Found |
|---|---|---|---|
| `20261231-111613-late-foe`, eight lines that bring a foe | the first | at least 4 played again | **failed: 0 of 8** |
| `20261231-121327-late-foe-2`, seven fresh ones | a spell on its own caster counts as refused | at least 3 played again | **failed: 1 of 7** |
| `20261231-141630-late-foe-3`, the same lines, now seen | the cast question is asked again in section 6 | on at least 6 of 8 the typed spell is played, at the right target, with one slot, and told so | held: 7 of 8 |

On most lines the question of section 6 had made the foe before the page was written: it reads the player's words beside the page.
In the third run m03 failed ("sends three Magic Missiles into the minotaur" became an unarmed blow). m02 and m04 were right only because they were played again: their first tries refused the spell. **Without the rule that run is 5 of 8.**

**Why it is out all the same.**
- m04 was lost because the model had put Fire Bolt on its own caster, and the question was not asked for that. Now it is (below).
- m02 was asked about, and the question was in doubt. It needs a second playing still. (l01, l02 and l07 of the first run were not played again on a later build.)
- On 10,440 saved pages the rule fires on 7, and on all 7 the question of section 6 now reaches the refused act first. It was not there when they were played. What it would answer on them is not known.
- A second playing throws away the first answer and all else that it made (3 of the 7 lost something), takes 6 to 9 seconds more, and a break in it loses a good page.

**What stays of it: a harmful spell that the model put on its own caster, or on a companion whom the act does not name, found nobody.** `WhomBlow.missed` counts it, so the question of section 6 is asked for it, alone or beside another hero's blow. Not when the words cast it on the hero or on a friend.
A spell whose words send it at a thing brings nobody. Beside a blow, the spell goes to the new foe only when its words name that foe or say "the creature", "the monster" and the like, and do not aim at a thing: the question was about the blow too.
**Little measured:** the question's own marks (section 6) were made on blows. Its wording and its 0.8 are the same.

**Fourth run, its mark set before it** (`late-foe-4`, the same eight seen lines, on the build without a second playing), read by hand as the third: right on **at least 6 of the 8**, and nobody is made on m08. m04 is told apart: is its foe made before the page and the spell cast at it? With 5 or fewer this way has failed too, and the rule on `9fe3e8b16` is the better one for these lines.

**Found** (`20261231-173838-late-foe-4`): **the mark failed, 5 of 8.** The second playing stays out all the same (the coordinator, 31 December).
- Right: m01, m05, m06, m07 and m08. On m08 the question was asked for the spell on its own caster, said "no enemy" in 0.13 seconds, and nobody was made.
- m02: the question was asked and in doubt, as before. The spell was refused, the slot kept, and the bear came unhurt.
- m03: three Magic Missiles became an unarmed blow, as before.
- m04: the cultist was made before the page and Fire Bolt was aimed at them, with no refusal. Berit killed them first, so the spell was never rolled. By the words of the mark that is a miss.
- So m08 is the one page that shows the new clause at work, and there it had to do nothing. A spell on its own caster that then hits a new foe is shown by tests alone.

**Seen beside it: a known creature came as a wolf. Mended by code.** In the runs of this section a ghoul, a river troll and a wet sheet that was a ghost got a wolf's stat block, though all three have blocks of their own. They were the only ones whose look was a sentence about the scenery: "Ghoul Under Altar" was given "Ivy had the altar now."
Now the name alone is the look when the player's words hold more of it than any sentence of the page, and some of it that the page has nowhere (`WhomBlow.lookFrom`). Of the 48 different monsters that the saved runs of sections 6 and 7 made, the looks of just those three change.
**Not run with the model:** that the creature question then finds their blocks. Others with a bare name as their look got theirs (ogre, skeleton, harpy, giant spider).
**A minotaur stays a wolf.** No block of ours is one. The table of creatures (`Creatures.all`) holds only those that have a block, so the answer "none of these" tells the kind, and no size and no danger: nothing says what is nearest.

**On saved pages, no model** (`spikes/whom-blow/late.fsx`, 10,440 pages since 27 December): the question would be asked on 102, and on none of them only for a spell on the hero's own side. So it costs next to nothing there, and the saved pages say nothing of how often it helps: a spell on its own caster was seen in the runs above (l01, m04).
