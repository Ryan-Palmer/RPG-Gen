# How often a page tells a refused act as done (#517)

25 December. A count, no model run and nothing built. Scripts and the readers' brief: `spikes/refused-told-517/`.

**In short:** in a fight, on 8 of 414 pages (1.9%), 9 acts. The storyteller had the refusal for 7 of the 9, but the sentence that the Resolver wrote for that turn told the act as done for 7 of the 9, and the page follows that sentence.
On 4 of the 9 the act was a harmless one (a step, a drink) that nothing forbids. Only one hero's ward, on two pages, tells more than the rules gave. **I would build nothing for this now.**

**27 December, second look: one kind of refusal is now told to the page's writer, in code.** It is a blow, hold, shove or spell refused *beside* another act: 3 of the 10 newer acts told as done. The other 7 stay as they were. See the last section.

## What was read

Head's runs since 24 December 17:00, after #456 changed what is refused. Only pages whose text is in no earlier run count. A refusal of a hero who was down when the page began is left out.

| | Fights | Ordinary pages |
|---|---|---|
| Fresh pages | 414 | 1,413 |
| Pages with a refusal | 46 (11%) | 82 (5.8%) |
| Refused acts | 53 | 91 |
| of them no act at all ("Mira lies unconscious") | 11 | 0 |

Two blind readers read all 144 and not a sample of 60, since fights had only 46 pages. 24 acts that were played were mixed in. The readers agreed on 164 of 168; a third settled four.
A blow that misses or a spell that fades is "tried", not "done".

| Told as | Fights (42) | Ordinary (91) |
|---|---|---|
| **Done** | **9** (21%), on 8 pages | **33** (36%), on 31 pages |
| Tried, comes to nothing | 17 | 51 |
| Not done | 13 | 4 |
| Not mentioned | 3 | 3 |

## By kind of refusal (the kinds are mine, set before the readers answered)

| Refused because | Fights: done / all | Ordinary: done / all |
|---|---|---|
| "Not an action in a fight": a step, a drink, getting up, making camp | 5 / 11 | 0 / 2 |
| Second act of the round: a glance, drawing a blade | 2 / 3 | |
| Magic the hero does not have, or may not cast now | 2 / 13 | 2 / 29 |
| A thing not held | 0 / 10 | 8 / 13 |
| Nobody to aim at (#322) | 0 / 3 | **23 / 47** |
| A friend stays, so the party does not leave | 0 / 2 | |

- **Fights, the 9:** three steps to a place, one drink, one "comes round" by a hero already on her feet, one glance, one blade drawn (it really is in his hand afterwards), and Fenn's ward twice. No dice changed.
  Three of them come from two set lines in one story ("We split up to cover more ground", "Hilde drinks from a dark pool", the ticket's own).
- **Ordinary pages, the 33:** most are harmless, such as a hammer raised at a noise. On 5 pages the hero gains by it (my reading): two blows land on somebody standing there with no dice, a pouch is taken from a fallen foe and changes hands, and a prayer book throws light twice.

## What the storyteller was given

| Of the 9 acts told as done in a fight | |
|---|---|
| The order itself, under THE PLAYER WROTE | 9 |
| The refusal, in rules words | 7 (never for a second act of the round) |
| The Resolver's sentence for the turn tells it as done | 7 |

- An example of the refusal, from v2's own code (`given.fsx`): "Hilde does nothing this turn (drinking from a pool is not a combat action and is not listed in the available kinds)". Over all 53 refusals it is there for 50.
- **The page follows the Resolver's sentence.** Where that sentence says "does nothing" (12 acts), no page tells the act as done.
- **On an ordinary page the storyteller never gets the refusal,** only the player's words and the beat. The Resolver gets "cannot do this (...)" in a dice line. #382 tried to tell it there, and failed its marks; it left fights out.

## The two small cures

| | A. The page says that it did not happen | B. The act is let through |
|---|---|---|
| What | Code writes the turn's sentence for a refused order, as #400's branch does for a try ("Hilde does nothing this turn") | One closed question when the orders call itself answers Impossible: what forbids this act? NOTHING, MAGIC, THING, FOE, FIGHT (no room for it in a fight) or NOACT, in both orders. Only a sure NOTHING plays it, with no roll |
| Model calls | none | two short ones, on about 7% of round pages (29 of 414) |
| Mends | the page is true on 7 of the 9; the two second acts need a line of their own | 4 of the 9 (three steps, the drink), and perhaps 2 heroes who lose a turn for crawling or getting up |
| Against it | **It takes away the four harmless acts,** which the player gets on the page today | A cheat let through as NOTHING; needs a blind set and GPU time |
| Whose code | #400's, so a few lines after it lands | the orders step |

Why B's acts are refused at all: the orders call has one kind with no roll, Talk ("words to the foes"), so a step or a drink fits none and becomes Impossible. The model wrote 34 of the 53 refusals itself: 12 on magic, 11 that are no act, 11 "not an action".
A new kind in that list is not proposed: that way #322 lost real attacks.

**My advice: neither now.** A is the smaller, but alone it makes the harmless acts worse and mends only the ward. B is right for the player, but for 4 acts in 414 pages, 3 of them from set lines, it is not worth its test. If one is built, B first and A after it.

## Seen beside it

- **A refused hero with a fair act stands frozen.** Hilde "strikes with her warhammer" and Pip swings a stone; the model named a weapon they do not hold (for Hilde the foe's, for Pip Hilde's), the rules refused, and the page says that they froze. Mira loses three turns reaching for driftwood on the ground. That is 5 of the 10 "not held" refusals.
  In a fight nothing asks what the blow is made with, as `askAttack` does outside one. Mended by #518 (`wrong-weapon.md`).
- **Blows that land with no dice** (2 ordinary pages) belong to #322: the act is aimed at a dead or friendly one, while live ones stand there.

## Limits

- Players are bots or set lines, readers are models, and which refusals are needless is my own judgement, not blind.
- 9 acts are few: the true share in fights could be about 1% to 4% of pages.
- Of the 12 played acts that failed, the readers called 3 done, so "done" may be counted too high.
- "Head" goes by the run's name. The `end288` runs name no build; none of the 9 fight acts is theirs, but 8 of the 33 ordinary ones are.
- Every verdict, with no story text: `spikes/refused-told-517/verdicts.tsv`.

## Second look (27 December, v2 5d850e9f2)

#400's lines for a try are in play since 25 December, 12:37, so the count was made again (`rounds.fsx`), for every run and not head's alone.

| Fresh round pages since 24 December | Before #400's lines | After |
|---|---|---|
| Pages | 1,739 | 467 |
| Refused acts | 238 on 203 pages | 44 on 37 pages |
| The refusal is the hero's whole turn | 220 | 33 |
| It stands beside another act of the same hero | 18 | 11 |

Two blind readers read all 44 and 86 of the 238, drawn at random, with the first brief (the same verdict on 124 of 130; `verdicts-2.tsv`). 3 of the 44 are one scene that my script read wrongly: the act was played and its double refused. They are left out here.

| After #400's lines | Acts | Told as done, both readers | Is the page's writer told of the refusal? |
|---|---|---|---|
| The whole turn | 33 | 5 | **Yes, plainly,** all 33: "Mira does nothing this turn (...)" |
| Beside another act | 8 | 5 | **No.** Only the Resolver hears of it, and not on a turn that code tells itself |

**The whole turn, the 5:** a prayer, a blade drawn, sitting down, a swing at a dead man's hand, a dagger thrown at a dead bandit. No dice and no foe are touched. Of the 9 in the older sample most are of this kind too (three steps to a flank, a drink, a prayer, getting up). Code's own "does not do it" would take such acts away from the player, as the first look found. **Left as it is.**

**Beside another act, the 5:** two blows that "connected" with no roll, a hero shoved out of the way, a friend shielded, a question asked. The first three tell what the dice never gave.

**Why, for the blows:** "stands up and strikes the wolf" becomes two orders, a check and an attack. One act a round, so the attack is refused. But the check's own words hold the blow, and since #400 code says of a won check: "Mira manages to stand up *and strike the wolf*". The page follows that, though its dice line ends "Mira does not attack". (Examples here are the test's, not a run's.)

### Built

- **The try's line loses the refused blow:** "Mira manages to stand up." The part after an "and" goes when a verb opens it and it shares a word with the refused attack. This is only a match of words: "stands up to strike" keeps its blow, and the denial then follows it.
- **A sentence for what was refused:** "Mira strikes no blow at Wolf: there is no time for both", or "Mira has no time left for this, and does not do it: ...". It stands in code's line for a try, else in the dice lines that the page's writer reads.
- **Only for an attack, a hold or shove, and a spell.** A glance or a blade drawn stays untold: it is harmless. Not for the same act written twice, nor for an act that has its dice, nor for a hero who leaves or who fell before their turn.

On the 30 saved turns with a second act refused (`beside.fsx`) it speaks on 11, and each of the 11 is a blow or shove that was not made. No prompt changed; both recorded stories replay as they were.

**Not shown:** that the page now follows. The facts are right, but no page was written with them; that needs the model.

### Seen beside it

**The hero loses the blow that the player asked for.** In 7 of the 11 turns (5 scenes) the player asks for a blow and for a footing or a wound seen to, and the turn goes to the second; only one of those heroes lay on the ground. The rule here tells that truly, but the better cure is that the blow is the act. That changes play, so it needs a count and marks of its own.
