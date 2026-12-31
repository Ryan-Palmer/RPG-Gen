# Whom a blow is meant for (#582)

31 December 2026. From a second evening played by hand: finds 1, 3 and 8. Code only; nothing here has been tried with the model.

## The rules

1. **A free foe goes first.** A hero's blow or harmful spell aimed at somebody dead, away, beaten or tied up goes to an enemy who is here, alive and free, if that enemy has the same name, or shares a word of it ("bandit") and the player's words name that enemy and not the other. Not when the words speak of a prisoner. A foe whom a page made next door keeps the blow: he comes to it (`next-door.md`). In `RightTarget.settle`, a check of the Interpreter's answer.
2. **Somebody beaten or tied up is struck only when the player means them.** The Interpreter's rewording does not count: it names whoever is here. If the player's words give the name, the blow falls. If not, the question of `plain-powers.md` section 3 is asked, with its words and its bar as they were; now for harmful spells too. In doubt nobody is struck.
3. **The attack question cannot turn a blow onto the prisoner.** It offers only those who are here. If the blow was at somebody away, it stays at them: refused, or drawing in one who stands next door.
4. **No blow, no hit told.** When every blow of the page is refused because its target is away or nobody, the Resolver is told that this blow finds nobody, not only the storyteller: the hits were already in its beat. A cut at a corpse here is done, and is not such a blow.
5. **A stamp that also grapples stays a contest.** The kick question had made it a blow, and it killed a man with 1 hit point.
6. **Roped by the answer:** a beaten foe, an enemy again, whom the answer makes Restrained is asked about as a prisoner, when the player's line ties somebody.
7. **A tying that the plan lost** is an act again: the line has a hero tie up the one beaten person here ("ties him up", "ties the one who gave up", "ties the bandit"), and no act speaks of it. Not with "if" or "not", nor of a wound or a horse.

## What it changes

| | |
|---|---|
| 50,041 saved turns outside a fight (`spikes/right-target/count.fsx`) | |
| a blow moved to another (rule 1) | 0; only 3 had both a target out of reach and an enemy here |
| the question newly asked (rule 2) | 7 |
| a lost tying given back (rule 7) | 0; a beaten person was there on 188 |
| "no blow lands" newly told to the Resolver (rule 4) | 133 |

The saved stories hold few prisoners, so these numbers say that the rules do little harm, not that they help. The evening's own pages, with their saved answers:

| Page | Now |
|---|---|
| 1st story, 12 | the prisoner is asked about, for the blow and for the spell; not struck without a yes |
| 16 | the free bandit next door takes the blow; the prisoner is not struck |
| 17 | the blow stays at the one who is away; the prisoner is not struck |
| 31, 45, 47; 2nd story, 13 | still refused; the Resolver is told that no blow lands |
| 40 | the first line is gone from the log; its case (a spell at a man just let go) is a test |
| 42 | the kick question is not asked; the contest stands |
| 25 | the thug is asked about |
| 51 | "Nim ties up Fleeing Bandit" is an act |
| 2nd story, 20 | the shot goes to the goblin who stands there |

## Not in it

- A walk and a blow in one line ("up the stairs, and hits the nearest bandit"): the party still does not move, and the blow is refused.
- Whether the question answers well on these lines, and whether the Resolver heeds the new note: both need the model.
- An "if" in the player's line is not read.
- Features at a beaten person (Flurry of Blows, Divine Spark), and orders inside a fight.
