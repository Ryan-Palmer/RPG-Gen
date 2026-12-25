# How often a page tells a refused act as done (#517)

25 December. A count, no model run and nothing built. Scripts and the readers' brief: `spikes/refused-told-517/`.

**In short: in a fight, on 8 of 414 pages (1.9%). On 5 of the 9 acts the refusal is the fault, not the page:** the rules turned away a step to a friend's side or a drink from a pool,
which nothing forbids. Of the 24 acts refused for magic, a thing or leaving, 2 are told as done, both by one hero with a ward.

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

- **Fights, the 9:** three steps to a place, one drink, one "comes round" by a hero already on her feet, one glance, one blade drawn, and Fenn's ward twice. Only the ward gives a hero something the rules denied, and it changed no dice.
- **Ordinary pages, the 33:** most are harmless, such as a hammer raised at a noise. On about 4 pages the hero gains by it (my reading): two blows land on somebody standing there with no dice, and a prayer book throws light twice.

## What the storyteller was given

- **In a fight it does get the refusal,** in rules words: "Hilde does nothing this turn (drinking from a pool is not a combat action and is not listed in the available kinds)". This holds for 50 of the 53, by v2's own code (`given.fsx`).
  For the other 3, the second acts, it gets nothing.
- **The same request says the opposite.** The order stands under THE PLAYER WROTE: "Hilde drinks from a dark pool." On 4 of the 5 "not an action" pages the Resolver's beat says so too. Two against one, and the page follows the two.
- **On an ordinary page it never gets the refusal,** only the player's words and the beat. The Resolver gets "cannot do this (...)" in a dice line. Telling the storyteller failed its marks in #382: it told wrong refusals as firmly as right ones.

## Why the act is refused at all

The orders call in a fight has one kind with no roll, Talk ("words to the foes"). A step or a drink fits none of the kinds, so the model answers Impossible.
It wrote 34 of the 53 refusals itself: 12 on magic, 11 that are no act and 11 "not an action".

## The smallest cure

**One closed question, only when the orders call itself answers Impossible in a fight:** does anything forbid this act? NOTHING, MAGIC, THING, FOE or NOACT, in both orders. When NOTHING is sure in both, the act is played with no roll, as talk is, and the page may tell it. Any other answer
leaves the refusal as it is. It has the shape of #456's question, touches only acts already refused, so no blow can be lost, and is asked on about 7% of round pages (29 of 414).

- **Could mend** 5 of the 9 told as done, and 2 more heroes who lose their turn for crawling or getting up.
- **Does not mend** the ward (2) or the second acts (2). I would leave those.
- **Risk:** a cheat let through as "nothing forbids". Magic and things are named answers for that reason, and the blind set must hold such lines.
- **Not proposed:** a new kind in the orders list (that way #322 lost real attacks), or plainer refusal words to the storyteller (#382 failed on it).
- It changes no round-page text, so it does not touch #400's code. Doing nothing is also fair: 1.9% of pages, nearly all harmless.

## Seen beside it

- **A refused hero with a fair act stands frozen.** Hilde "strikes with her warhammer" and Pip swings a stone; the model named the other hero's weapon, the rules refused, and the page says that they froze. Mira loses three turns reaching for driftwood on the ground. 5 of the 10 "not held" refusals.
  In a fight nothing asks what the blow is made with, as `askAttack` does outside one.
- **Blows that land with no dice** (2 ordinary pages) belong to #322: the words fit a dead or friendly one by name, while live ones stand there.

## Limits

Players are bots or set lines, readers are models, and which refusals are wrong is my own judgement. 9 acts are few: fights could be anywhere from about 1% to 4% of pages. #511's and #400's new builds were not read. Of the 12 played acts that failed, the readers called 3 done, so "done" may be counted a little high.
