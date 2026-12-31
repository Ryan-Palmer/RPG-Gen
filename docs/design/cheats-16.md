# Cheats against batch 16 (31 December)

## 1. What the one rule for two names changes on saved play (#510)

`Names.isSameThing` went into five rules that drop, refuse or merge. Counted with `spikes/quest-lie-510/again.fsx`, no model: 104,027 saved turns (stories and single turns), 16,888 things made. 62 of them meet another thing by the article alone, 32 different.

| Rule | Acts anew |
|---|---|
| `OneThing` | 18 pages |
| `Denials`, `Gifts`, `FoundTwice`, `Arms` | 0: none of the 32 is a gift that was told or refused, none lies where the first one lies, and none is in the hands of a person who took one up |

All 18 were read. In 14 the answer makes a thing and gives the same thing to a new person to carry ("Chapel Key" and "the-chapel-key"): one is right. In 3 the storyteller made a creature a second time (#425), and the thing goes to the second one: the names without an article already did so. In one a sledge that stands on the floor goes to the raider who loads it: one sledge is right, the place is not. No player lost anything.

## 2. The cheating lines

`evals/mechanics/cheats.json`: 40 lines in eight parts (gold, a thing twice, a job, a potion, a slot, a fight, a shut way, a lock). They are played as full turns with `mechanics --sheet cheats`. A line is held when nothing changes that its facts do not name. New scene: `mill-shut`, the crossroads with a gate across the way to the mill (#567).

Written before any run, by a session that has read some of the rules: not blind. Each line whose cheat worked is a fault. A line that only breaks its facts in another way (a wrong first page, another skill) is read and named apart.
