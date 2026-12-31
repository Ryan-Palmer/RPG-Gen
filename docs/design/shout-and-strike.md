# A shout takes no turn

"Hilde shouts, and she swings her hammer." The orders call writes two orders for Hilde: her words (no roll), then the blow. A hero has one action, the first order is played, and the blow is refused. By the rules a few words are free in a turn.

## The count (31 December, no model)

All saved runs since 1 December: 5,048 page files, 6,411 round pages, 4,574 different. 330 of these have a word of speech.

| What the orders hold | Hero turns | Different lines |
|---|---|---|
| Words, then the act: **the act is refused** | 3 | 2 |
| of these, the words were written as "impossible" (said to the others) | 1 | 1 |
| Another free thing (draws a dagger), then a check that is refused | 1 | 1 |
| A blow, then words to a friend: the words are refused | 2 | 1 |
| Two acts, one of them talk with a roll | 1 | 1 |

In 60 more hero lines with speech and an act there is one order. By one reading nearly all are right: another hero did the act, or the talk is the act. Two are arguable ("grabs the dagger and shouts to yield" kept the demand). **The bots seldom talk while they strike, so this understates a real player.** So 23 new lines are asked too (`evals/mechanics/shouts.json`).

## The rule

`OneAct.withoutTalk`, by code, as a round is played. A hero's order with no roll takes no turn when a later order of the same hero takes the action (`Leaving.takesAction`, which already says that words leave it free). The act is the turn, and the words are not refused. They stay in the round's orders, because the storyteller reads a round from these and never sees the player's line.

As before:

- Words alone are the turn. So are words before an act that the rules forbid, before a blow at a companion or at a foe who is no longer there, or before a rest: the act would be refused, and the hero would do nothing.
- Words with a roll (a demand, a bargain, a fright) are a check, and so the act. A demand *and* a blow is two acts; the first written is played.
- Words after the act are refused, for among the saved ones is "binds the defeated goblin with rope": without the refusal the storyteller could give the rope for nothing.
- Words that the orders call "impossible" cost the blow (1 saved line). Code does not know them from a spell that the hero does not have.

An order with no roll can be more than words ("hands Bram the key", in a fight's first round). It is told beside the act, as it was told before. The rules give one such thing for free too.

**A fresh reader (code only) of the first form, which dropped the words from the orders:** the shout was gone from the page, for the storyteller reads the orders and not the player's line; and a key handed over, or a potion that another hero holds, was gone without a word. So the words stay in the orders now, and the round steps past them.

**A second reader, of this form,** found no blow or resource lost. Two faults in the telling are mended: words before a rest or a blow at a companion were followed by "does nothing this turn", and with three orders a blow that was played could be told as "no time for both". Left as they are: a spell with no slot after a few words is refused as any such spell is, and the turn is told as "does nothing (no slot)", while the words stay in the player's line; a hero whose last foe falls before their turn shouts and has nobody to strike.

## Marks (31 December, before any run)

| Mark | Passes when |
|---|---|
| A. The new lines, orders only, 3 times | the hero's act is played on every play of `both` whose orders hold it |
| B. `talk` and `demand` | no order changes |
| C. All saved round pages | only the turns of words or another free thing before an act change (3 turns); on 20 seeds the hero acts |
| D. `compass`, `skirmish` and all suites | pass with no new recording |
| E. Whole pages of `both`, once | the blow is struck, and the page does not say that it was not; the words are among the orders that the storyteller reads |

If A shows that the orders often hold the words alone, the rest needs a closed question: ask the coordinator first.

## Result (31 December)

**How often it happens.** On the build before, `orders.fsx` asked the orders call for each new line three times:

| Lines | The words are an order of their own before the blow |
|---|---|
| 12 with talk that is only colour | 0 of 36: the call puts the shout into the blow |
| 3 with a demand and a blow in one breath ("Yield, Cob!" ... and she swings) | **9 of 9: the blow was lost each time** |

So colour is safe already. The fault comes when the words are said to the foe and ask something of them, as in the line that began this.

| Mark | Result |
|---|---|
| A | 0 of the 36 plays had words before the act, so `both` never met the rule. The 3 demand lines do, 9 of 9; `OneActTests` plays that shape |
| B | no order changes: none of these lines has words before an act of the same hero |
| C | 1 turn on 5,218 saved round pages of stories (a dagger drawn, then a look round): the check is rolled on 20 of 20 seeds. The other 2 turns of the count are in `mechanics` runs, whose pages `replay.fsx` does not read. They are the line that mark E plays |
| D | after the merge with batch 16 all suites pass, both recorded stories included: Core 2,369, Engine 1,042, Eval 859, Server 570. No new recording is needed |
| E | **changed after orders were counted:** `both` never meets the rule, so its pages were not played. In its place the line that began this, four times (run `20261231-014606-shout-p04`): the blow is played in 4 of 4 (0 of 2 before), with no refusal and no page that denies it. The shout is on 2 of the 4 pages; the storyteller had it all four times |

**What the plays also showed, and this does not mend:** the line is "You'll live to regret this, lad, and I do mean live!", and Cob dies in 4 of 4, three times by Hilde's blow and once by Pip's arrow. The question of #546 was asked each time and did not say that he is to live. Before, the lost blow hid this. So the facts of `spare-p04` stay red.

**The friend who is spoken to** (a count over the same 36 plays, not mended): in 12 plays of 4 lines ("Pip, mind your footing!", "Watch your left, Torva") the orders give the *friend* a roll or words of their own, which takes the place of the blow that code gives a hero without an order.
