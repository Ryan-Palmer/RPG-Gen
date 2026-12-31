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

## Read again with the three mends beside it (31 December)

Right targets, spells by name, spells that keep their promises and real monsters, read together by somebody who wrote none of them. Each fault below fails in a test without its mend (`FightReadTests`, `BlowTests`, `CastQuestionTests`, `FakeFightTests`). No model was run.

| Fault | Now |
|---|---|
| Haste, Sanctuary, Magic Weapon or Invisibility on a friend, when the answer names the caster or nobody, went to the caster | to the friend it is cast on, as Shield of Faith did; Heroism too |
| A ward "on herself as the wolf closes in", with the wolf in the answer: refused, or laid on the wolf | on herself |
| In a fight, a spell at one who gave up, with a foe of the same name there, burned the one who gave up | the foe takes it; with no such foe the question of rule 2 is asked, in a fight too |
| A spell that the cast question made could pick the prisoner after rule 1 had run | rule 1 runs after that question as well |
| Of two with one name, a friend and a foe, the blow could fall on the friend | on the foe |
| "Shoots the captain on the far bank while Mira holds the bandit off": the blow fell on Mira's bandit | it stays at the captain, and is refused |
| "Cuts off the dead bandit's head" struck a living bandit of the same name | it stays at the dead one |
| A blow moved to another kept the prisoner's name in its words, from which the page is told | the words name whom it goes to |
| A burst "at them" was refused when the answer listed one who is dead or away too | those here are struck. Only for a spell with an area: Hold Person on somebody away is still refused |
| "Threatens to tie him up", "asks Old Tam to tie him up" tied him | it does not |
| A Sleep that was not cast took away another hero's knock-out of the same man | it does not |
| When a ward was over, the foe's save on old pages moved to another turn's badges | it stays |

Over 54,585 saved turns (3,283 in a fight; 3,134 with a blow or a cast) no blow of the Interpreter's saved answers moves (`spikes/fight-read/count.fsx`). They hold few prisoners and hardly any of these four spells, so that shows no harm, and no more.

**New in a fight:** the question of rule 2, for a harmful spell alone. A NO costs the hero the turn, and no model has answered it there yet.

**Left:** in a fight "cuts the prisoner's throat" or "strikes the man he tied up" can only become a blow at a foe who fights, for the orders offer nobody else. With the prisoner's name in the line it is refused.

## The rest of the list (31 December, `claude/fight-left`)

Each has a test in `FightLeftTests` that failed first. No model was run.

- **A prisoner in a fight.** The orders offer the beaten and bound who are here, for blows and spells, only when the player's words mean one: their name, or "the prisoner", "the man he tied up" (`RightTarget.spentMeant`). On any other line the request is as it was. A blow, a Flurry of Blows or a searing Divine Spark at one whom the words do not name is asked about, as rule 2 says; one whom they name is struck. A prisoner who was hit and lives can be struck again.
- **A true refusal.** In a fight only those who fight counted as here. A blow meant for a prisoner or an onlooker, but written at another, is now refused with "Kael Dorn takes no part in the fight, and no blow is made at them".
- **A burst.** A friend or a companion whom the answer lists beside a foe is left out, unless the player aims it at them ("at the thugs and Old Tam", "even if it burns Tam"). A companion in the list had the whole spell refused. "At the guards" strikes every guard in the list. "At the thug beside Old Tam" is not aimed at Tam.
- **A friend of a foe's name** is struck when the words say so: "the friendly guard". Nothing else tells them apart.
- **A first name in small letters** ("stabs kael") is a name, but not after "the" or "his", nor a word for a kind of person or a common verb. Of 54,585 saved turns 7 are newly named, five of them by a true first name or title; the other two match a word of a description, and neither of those people is beaten.

The 13 saved turns that struck somebody who was no enemy and whom the line does not name, through this build's rules: six are at somebody beaten, and code now asks the question first (read from the rules, not played); three are at a creature that only the encounter budget calmed, where a blow lands on purpose (#529), if the strike question, which was not run, takes the words for a blow; four stand as they were. Three of those mean the creature ("keeps shooting", "the creature's flank", "the empty visor"); the fourth lunges "toward the shadows", and the strike question, which play now asks, is for it.

The order of all the rules that choose a target, and what they did to each other: [targets-together.md](targets-together.md).
