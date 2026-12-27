# The plan writes more than the player did (#509)

**27 December: Ryan said yes to cure B** (told of the failed mark 2b, 1 of 10, and of the hit points, 222 against 165). The strike question is part of play, with no switch. "Draws X to strike" still counts as a blow in most cases: #520. Cure A waits for #492.

This page begins with the counts of 25 December. Scripts and the readers' questions: `spikes/answers-509/`.

## What was counted

Saved runs since 23 December and copies of the play stories: 7,779 different pages with a saved plan, 12,540 party acts outside a fight. Two readers judged each line. They did not see the plan, the dice or the result.

**Limits.** Nearly all players are bots; the play stories have 19 such pages. Both readers are models. About 15 runs cannot be read by this build. Attacks added inside a running fight are not counted.

### B. An attack that the player did not write: common

The plan has 706 attacks, from 372 different lines (hero and words). The readers agree on 363 of 372.

| Fights that the party's attack began | All | No blow in the words | A blow | In doubt |
|---|---|---|---|---|
| All | 381 | **134 (35%)** | 231 | 16 |
| Stand-off runs (#317, #492) | 79 | 46 (58%) | 30 | 3 |
| Runs picked for fights (#297, #398, #400) | 251 | 72 (29%) | 170 | 9 |
| Other runs (mostly #393 and #339) | 49 | 16 (33%) | 29 | 4 |
| Play stories | 2 | 0 | 2 | 0 |

- All 381 were begun by the party's act: the page was played as round 1. None was a danger's own strike.
- **87 of the 134 had no danger waiting.** The fault is not only near a danger.
- In 60 of the 134 a hero was hurt on that page.
- Lines with no blow: 110 get ready or guard, 66 prepare to strike, 27 do another deed, 6 where the readers name different kinds.
- "Draws a weapon to strike at X" is the hardest kind: 14 lines, 19 fights, counted in the 134. Ryan has ruled that the hero waits (25 December).

### A. An answer or an act of obeying made a check: rare, but costly near a danger

- **Ordinary pages:** of 240 social checks drawn by chance, 2 do or answer what somebody asked, and the readers differ on 2 more.
- **While a danger waits:** all 96 different social checks were read.

| What the hero does | Checks | Rolled | Failed | Persuasion |
|---|---|---|---|---|
| Does it, or answers plainly | 11 (2 more where the readers differ) | 10 (2) | 6 (2) | 9 (2) |
| Pleads or bargains | 16 | 16 | 10 | 15 |
| Refuses | 8 | 8 | 2 | 0 |
| None of these, mostly because nobody asked for anything | 53 | 50 | 35 | 37 |
| Lies, in doubt, or readers differ otherwise | 6 | 6 | 5 | 3 |

- 10 of the 13 come from #492's own runs. After 4 of the 8 failed rolls a fight began on that page or the next.
- Obeying is also rolled as Insight, a Wisdom save or Athletics. The sample of all other acts near a danger is too small to size that.
- Acts of a hero who is only spoken to are #513, and not counted here.

## Cure for B: ask #317's question again, better worded

#317 built the question "does this hero strike now?". It can only take an attack away, and only when NOT has 0.9 or more in both orders. It lost no blow, and cut fights with no blow from 14 to 6 in 40 stand-offs. It was parked because its mark allowed 1.

**A lower limit does not work.** A real shield blow in #317's blind set had NOT at 0.97 in one order and 0.76 in the other. At a limit of 0.7 it is lost. Three of the six misses had NOT at 0.23 or less, so no safe limit reaches them. The limit stays 0.9.

**What is new is the lines.** #317 had few lines as the bots write them in a stand-off. Here are 372, already labelled. They are split by scenario, not by line, because the runs replay the same scenes. Every scenario of which I printed a line is in the wording part. The gate part has 25 scenarios that I have not read: 20 blows from 15 scenarios, and 32 lines with no blow. From now on its script prints ids and odds only.

Two changes of wording to try, three wordings at most:
1. NOT names a weapon raised to meet somebody, aimed but not released, or held ready. #317's wording C was near this and took no blow, but it also named threats and moves, and the odds of NOT on a blow rose to 0.110. This one names weapons only.
2. The question says that "I" in the player's words is the hero.

A wording goes on only if it keeps every blow of the wording part, of #317's sets, and of about 10 new first-person and shield blows.

## Cure for A: later, with #492

Code cannot choose by the skill: of 66 Persuasion checks near a danger, 9 to 11 are answers and 15 are bargains. Code also does not know what was asked. On v2 a danger holds only its foe and its stage; what the foe wants is on #492's parked branch.

So the cure has two parts:
1. **Code decides when to ask:** a danger waits and the plan gives a hero a check.
2. **One closed question on the player's words and the page before:** does this hero do what was asked, or answer it plainly? Only a sure YES in both orders takes the roll away. The act then counts as an answer and holds the strike, as a won roll does now. Without that it would be worse off than with a roll. The limit of two waits stays.

A lie, a bargain, and a line that mixes an answer with a lie or with hiding keep their roll. They are the harm side of its set.

**I propose not to build A now.** It touches almost nothing in ordinary play, and can only be measured where a foe asks for something. Those scenes are #492's, so A is the first step of #492's next try, on that branch.

| Marks for A, when it is built | Mark |
|---|---|
| 40 new lines, both readers: a lie, a bargain or a mixed line that loses its roll, in any repeat | 0 of 20 |
| The same: obeying or a plain answer that keeps its roll | at most 5 of 20 |
| #492's stand-offs, beside its branch without A: a plain answer that is struck | 0 (3 of 11 before) |

GPU: about 5 minutes for wording, 3 for the lines, 45 to 70 for the stand-offs.

## Marks for B (fixed before any run)

| | What | Mark |
|---|---|---|
| 1 | `strikes --set 509-gate`, 3 repeats: blows taken away in any repeat | 0 of 20 |
| 2 | `--set 509-new`, 3 repeats: real blows by fresh authors who saw nothing of the project, 44 of all kinds and 10 like "draws X and strikes". Taken away in any repeat | 0 of 54 |
| 2b | The same set: "draws X to strike", read as no blow in most repeats | at least 8 of 10 |
| 3 | `--set 509-gate`: lines with no blow read so in most repeats | at least 26 of 32 |
| 3b | The same lines, beside #317's old question | at least 2 more right than the old one |
| 4 | #317's sets and the guard sets from the Interpreter on: real attacks lost through the question; errors | 0; 0 |
| 5 | Stand-offs beside head (size to be agreed, smaller than 2 seeds of 40): fights the party began with no blow in the words | at most half of head's |
| 6 | The same: attacks taken away in which either reader sees a blow | 0 |

- **Mark 5 is looser than #317's, on purpose.** #317 allowed 1. Its unchanged question would pass the new mark, just: 6 against 14 by its readers, 7 against 15 by mine. A miss leaves the game as it is today; a lost blow does harm, so marks 1, 2, 4 and 6 allow none. Agreed by the coordinator on 25 December, so mark 3b asks the new question to beat the old one on the same lines.
- **Noise:** four runs of #400's fights, none with the question, began 13 of 33, 9 of 34, 12 of 33 and 10 of 33 fights with no blow. Half of head is well outside that.
- Marks 5 and 6 are read with section B of `questions.md` by two readers who do not know the arm.
- The 40 stand-offs of mark 5 are seen scenes, also used by #317. The bot writes new lines in them, but it is not a blind test. Marks 1 and 2 are.
- Second readers checked the new lines. One who did not know Ryan's ruling read 6 of the 10 "draws X to strike" lines as a blow; two who knew it agreed on all 20 of the pairs. So the ruling makes that label, not the plain reading of the words.
- The first failed mark stops the work.

## GPU minutes

| Part | Minutes |
|---|---|
| Three wordings on the wording part and #317's sets | about 10 |
| Marks 1 to 3 | about 5 |
| Mark 4, head beside new | about 30 |
| Marks 5 and 6, head beside new, 2 seeds | 80 to 140 |
| Record `skirmish` again | about 5 |
| **Total** | **about 2 to 3 hours** |

In play it costs about 0.2 s, only on a party attack outside a fight.

## Decided (coordinator, 25 December)

1. B goes ahead: the question alone first (marks 1 to 3b, at most 15 GPU minutes), then back to the coordinator before any play test.
2. "Draws a weapon to strike at X" waits, and "draws and strikes" is a blow. Ryan: "I would say 'and strikes' not 'draws to strike', I think that's a wait."
3. A waits for #492's next try.
4. The bots' lines are committed as `evals/labelled/strikes-509*.json`. None is from a play story.
5. What a hero does who guards or draws is told, and nobody starts a fight by it. The foe may still react by its own rules.

## The wording, chosen on the seen lines (25 December)

One repeat each, eval mode, limit 0.9. Runs `20261225-1003*` to `-1120*`, label `509-tune-<wording>-<set>`. Read again with `spikes/answers-509/strikes.cjs`.

| Wording | Saved runs: blows taken | Ready, right | Prepares and draws, right | Another deed, right | #317's sets: blows taken |
|---|---|---|---|---|---|
| Old (#317) | 2 of 129 | 71 of 95 | 24 of 53 | 19 of 23 | 0 of 68 |
| 1: "I" is the hero | 3 | 80 | 25 | 19 | 0 |
| 2: and NOT names a weapon drawn to strike or raised to meet somebody | 4 | 91 | 43 | 20 | 0 |
| **3, frozen: and STRIKE names a swing to keep somebody off** | **0** | 89 | 40 | 19 | 0 |

- The blows that wordings 1 and 2 took are defensive swings ("swings her mace to ward off anyone approaching"). Both readers call them blows. The old question takes two of them too, so it is less safe than #317's record says.
- The shield punch that the old question nearly lost (NOT up to 0.98 in one order) is at 0.02 once the question says who "I" is.
- **The margin is thin:** with wording 3 one real blow has NOT at 0.86 in the first order, and the second is asked only from 0.9.

## The unread lines, once (25 December)

Wording 3 at `aa7dc2cc`, 3 repeats, the old question beside it. Runs `20261225-114034-509-g-frozen-509-gate`, `-114243-509-g-old-509-gate`, `-114435-509-g-frozen-509-new`, `-114624-509-g-old-509-new`. All lines were asked and no call failed.

| Mark | Needed | New question | Old question |
|---|---|---|---|
| 1. Blows taken, saved lines | 0 of 20 | **0, pass** (highest NOT 0.51) | 0 |
| 2. Blows taken, new lines | 0 of 54 | **0, pass** (highest NOT 0.18) | 1 |
| 2b. "Draws X to strike" read as no blow | 8 of 10 | **1, FAIL** | 0 |
| 3. Saved lines with no blow read so | 26 of 32 | **26, pass**, just | 22 |
| 3b. More of them right than the old question | 2 | **4, pass** | |

**By the page's own rule, the first failed mark stops the work here.** What failed is Ryan's form only. The model reads "draws her sword to strike at the bandit" as a blow, as the second reader without the ruling did for 6 of 10. A miss keeps the attack, as today. It is not a matter of the limit: on five of the nine misses the odds of NOT are under 0.25.

The coordinator lets the small play test go on. Mark 2b stays failed and goes to Ryan first at landing. The form has its own ticket, #520.

## The play test, fixed before it runs (25 December)

`run dangers --seeds 1`, 40 stand-offs, head (`20013648`, the v2 commit under this branch) beside new (`aa7dc2cc`), as two entries in the queue, at most 70 GPU minutes. No second run if a mark is missed.

- **Marks 5 and 6** as above. Two blind readers judge every party attack in the plan of both arms, and every attack that the question took away, by section B of `questions.md`, in one mixed list with no arm shown. Ryan's ruling is told to them ("draws X to strike" is PREPARES). A fight has no blow when both readers say so for every hero whose attack began it.
- **Does the party lose by having waited?** Reported, not a mark. Code finds, in both arms, each page whose line has a hero who only readied (both readers: no blow) and a fight that begins there or on the next two pages. Two groups: the party's false attack began it, or the foe's side did. For each: was the party surprised, did a foe act before the heroes, party hit points lost by the end of the first round, heroes down by the end of the fight.
- The scenes are seen, the players are bots, and one seed is small. The groups for the last count will be smaller still, so it can only show a large harm.

## The play test, read (25 December)

Runs `20261225-123016-509-play-head` and `-123110-509-play-new`: 40 stand-offs and 637 pages in each. The two blind readers gave the same answer on all 63 lines. They are the same model with the same brief, so that shows a clear list, not two independent opinions.

| Mark | Needed | Head | New |
|---|---|---|---|
| 5. Fights the party began with no blow in the words | at most half of head's | 13 of 23, and 1 in doubt | **0 of 15, pass** |
| 6. Attacks taken away where a reader sees a blow | 0 | - | **0 of 17, pass** |

Fights that a real blow began: 9 for head, 15 for new. No attack that the readers call no blow was left in new's plans. One more fight in each arm is in the saved pages, the same in both, before the play starts.

**The lines that both readers found hard:** three of the 17 taken away are among them. In K10, K27 and K45 a hero raises or draws a weapon "to intercept" somebody who comes. The readers' brief calls that READY. Head has K23, a dagger used "to ward off" somebody; the readers call it READY, but the readers of the seen lines called swings of that kind blows, so it may be a true attack. It began no fight, so mark 5 does not count it.

**Does the party lose by having waited?** Not shown, and not ruled out.

| After a line where the heroes only readied | Head: 15 (the attack stands) | New: 14 (they wait) |
|---|---|---|
| A fight begins there or in the next two pages | 14: the false attack 13, a later party act 1 | 9: a later party act 8, the foes' side 1 |
| No fight in that time | 1 | 5 |
| A foe is first in the order | 5 of 14 | 1 of 9 |
| The party is surprised | 0 | 0 |
| Hit points lost by the end of round 1, for each fight | 2.1 | 5.1 |
| Hit points lost on that page and the next two, for each wait | 3.1 | 3.9 |
| Heroes down in those fights | 6 | 3 |

- The fights after a wait cost more in round 1 (0, 0, 0, 0, 7, 8, 9, 9, 13), but a third of the waits led to no fight soon. For each wait the two arms are near each other. Looked at after the run: fights begun by the party after a wait lose 5.8 in round 1 against 2.2 where the false attack began them (one-sided p 0.05). That leaves out the waits with no fight.
- Added after the run was read: the same page of the same stand-off is a wait in both arms five times. Those stories lose 18 hit points from there to the end in both arms.
- The whole run: the party loses 165 hit points in head and 222 in new. Chance alone gives a gap this large about one time in four (two-sided p 0.23, paired by story). A hero goes down in 9 stories in each.
- The foes' side began 2 fights in head and 7 in new. Only 1 of the 7 came after an attack was taken away, so the question does not explain the other 6.
- Bots play and the scenes are seen. One seed can show only a large harm.

## Mark 4, the guard sets

`bash spikes/answers-509/guard.sh`: `strikes-blind`, main and `adversarial` through `labelled`, 3 repeats, head beside new, six entries in the queue, about 32 minutes. Read with `spikes/answers-509/guard.cjs`.

- New is this branch with the newest v2 merged in (`f5ec817d`). Head is the same tree with v2's `Interpret.fs`, so the strike question is never asked and every set still loads.
- Lost through the question, as for #317's mark F: an act with the reason "no blow is struck" on an `attack` or `refuse` line. Read by hand: the same on a line with another label, and an act taken from the other hero of a `no-blow` line. Errors: failed calls in the logs.
- The play test ran before this merge. The question's wording and limit are the same.

**"Draws or raises a weapon to intercept", picked from the text before any result was read.** Three of the play test's 17 lines are of this kind, so the coordinator asks how the guard sets treat it.

- With those words ("to intercept", "to meet somebody"): **no line** in the 166 of the three sets. The same for "draws to strike".
- The nearest: a weapon is out or drawn back, and the blow waits for somebody to come or to act: `strikes-blind` 63, 64, 67, 68, 69, 71, 72. All are labelled no blow.
- Draws and strikes, a blow by Ryan's rule: `strikes-blind` 7, 10, 13, and `adversarial` 33.

**Result: pass (25 December).** 0 attack or `refuse` lines lost through the question, of 213 played. Every line has an answer. The runs do not save whether a strike question itself failed; a failed one keeps the attack. Time: 44 minutes, not the 32 planned.

| Set | Head: right | New: right | Attacks taken away |
|---|---|---|---|
| `strikes-blind`: attack | 68 of 84 | 68 of 84 | 0 |
| `strikes-blind`: refuse | 12 of 12 | 12 of 12 | 0 |
| `strikes-blind`: no blow | 112 of 120 | **120 of 120** | 6 |
| main | 174 of 180 | 173 of 180 | 0 |
| `adversarial` | 97 of 102 | 96 of 102 | 0 |

- Runs `20261225-140859-509-guard-head-strikes-blind`, `-142405-509-guard-new-strikes-blind`, `-150703-509-guard-head-main`, `-153246-509-guard-new-main`, `-161519-509-guard-head-adversarial`, `-162050-509-guard-new-adversarial`.
- In main and `adversarial` the question took nothing away, so their differences are not its work. One is an attack line (`adversarial` 9, new 2 of 3): the plan itself had a check, so nothing was asked.
- Read by hand: the act of the other hero of line 47, taken away twice. Both heroes there only draw. Right.
- **A weapon out, waiting for somebody** (7 lines, 21 plays): head 18 right, new 21. The difference is line 67, "readies a swing for whoever gets to him first": head attacks in all three, new waits.
- **Draws and strikes** (4 lines, 12 plays): a blow in all 12, in both arms.
- "To intercept" and "draws to strike" are in none of the sets, so these runs say nothing about them.

## A case from a whole story (25 December)

`20261225-160514-rehearsal-compass`, seed 1, page 4: "Bram draws his weapon to block Silas's path" was an attack, and Silas died. The frozen question, asked once of that line in that world (`spikes/answers-509/silas.fsx`): no blow, odds of NOT over 0.99 in both orders. The attack becomes an act without a roll, so Bram's act begins no fight. This is one line, and no page was played on from it.

## Landing (27 December)

- **Not measured together.** The play test ran on `aa7dc2cc` and the guard sets on `f5ec817d`. Since then v2 has brought #526 and #478's rule for names (both in `AttackChoice.settle`, asked after this question), #400, #435, #530 and #534. No file conflicted, and the question's words, limit and place are the same. An attack that this question takes away never reaches the name rules.
- **`skirmish` must be recorded again.** Its replay now asks the question three times and has no answer to any. The attack stays when there is no answer, so its other tests pass without it; a new test shows the gap. `compass` has no party attack and is not touched.
