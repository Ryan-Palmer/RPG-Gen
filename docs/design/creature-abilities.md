# Creatures use their own abilities in a fight (#346)

Status: built, 23 Dec. `skirmish` is recorded again (its wolves now knock people down) and the full gate passes at dcafdbba.

A creature in a fight only makes one attack. Its SRD block often gives it more. Core should rule and roll that, and the storyteller should only tell it.

## 1. What fights really use

`spikes/creature-abilities-346/survey.fsx` read every saved run (104 with a fight, 3 unreadable). 471 fights; 137 of them are from the scripted combat scenarios, whose foes were
written by hand. The other 334:

| Creature | Fights with one | What its SRD block has that we do not play |
|---|---|---|
| Zombie | 96 | Undead Fortitude; immune to poison |
| Bandit | 73 | nothing |
| Skeleton | 64 | takes double Bludgeoning damage; immune to poison |
| Commoner | 34 | nothing |
| Wolf | 26 (and 51 scripted) | Pack Tactics; its bite knocks the target Prone |
| Goblin Warrior | 14 (and 42 scripted) | 1d4 more damage on a roll with Advantage; Nimble Escape |
| Guard | 13 | nothing |
| Giant Rat | 8 | Pack Tactics |
| Scout | 8 | two attacks |
| Brown Bear | 4 | two attacks; its claw knocks the target Prone |
| Bandit Captain | 4 | two attacks; Parry |
| Ogre | 4 | nothing |
| Cultist | 1 | 1 more Necrotic damage |
| Noble, Priest Acolyte | 0 | Parry; 1d4 more Radiant damage, Divine Aid |

- Every fight had two heroes of level 1, and 9 in 10 had one foe.
- **No block we have needs a saving throw from a hero, a recharge roll, a grapple, a paralysis or a poison.** The ghoul and the dragon of the ticket are not among our 15 blocks (section 7).
- The two-attack rule was already in the data and had a tested helper, but no fight called it.

## 2. One shape

`Srd.StatBlock` gets one list, `Traits`:

| Trait | Who | What code does |
|---|---|---|
| `PackTactics` | wolf, giant rat | Advantage on an attack while another able foe is Close to the party (**Hard only**, section 6) |
| `KnocksProne of line` | wolf (Bite), brown bear (Claw) | a hit with that line leaves a target who is still up Prone |
| `UndeadFortitude` | zombie | at 0 HP, a Constitution save (DC 5 + the damage taken) leaves it at 1 HP; not against Radiant damage or a Critical Hit (**Hard only**) |
| `Vulnerable of DamageType` | skeleton (Bludgeoning) | double damage |
| `Immune of DamageType` | skeleton, zombie (Poison) | no damage |

`Multiattack` stays the field it is, and the round now plays it, **at Hard only** (section 6).

- **Nothing is stored.** A trait is looked up by the character's stat-block key, as `Multiattack` and `Temperament` are. So saved stories open as before, and a wolf made last week bites as one made today.
- **Later kinds** are new cases of the same list: a rider with a save (a ghoul's claw), more damage of another type, an action with a recharge roll. They are not written until a block needs them.

## 3. When a creature uses one

Always, where the difficulty plays it. Every trait built here is a rule about an attack or a wound, so there is nothing to choose and no die for a choice. A creature with a Multiattack
makes all of it each turn at the one target `FoeAi` picked. It stops when that target falls: a second blow at a downed hero would be two failed death saves.

## 4. What the storyteller is told

Plain words, in the turn they belong to. Both the Resolver and the Narrator get them.

| | Told |
|---|---|
| Knocked Prone | "Wolf hits Mira with Bite, and Mira is on the ground" (true too when they already were) |
| Undead Fortitude held | "Zombie takes Slashing damage from Bram's Longsword, which should have felled it, and is badly hurt" |
| Vulnerable | "... from Bram's Mace, which does it double harm, ..." |
| Immune | "Zombie is not hurt by Mira's Poison Spray" |

The Prone that the Resolver writes for a hit is still dropped (#117): code owns it. These are real causes in the sense of #281, played by code as a fall or a shove is.

## 5. How long a condition lasts

Prone is the only one here. It has no clock: the hero stands at the start of their next turn, which costs half their movement (#87), or on their next act after the fight.

## 6. How deadly

`spikes/creature-abilities-346/fights.fsx` plays whole fights in Core: two heroes at full health, 2,000 seeds a cell, the same seeds before and after. The player neither flees nor
heals, so read the change and not the level. The **hesitant** player has each hero attack on half of their turns. That is nearer to play: of the 210 saved fights that were won or lost, 59 were lost.

Fights won, in %, at Gentle / Normal / Hard:

| Foes | Attacking, before | after | Hesitant, before | after |
|---|---|---|---|---|
| **Line-ups as met in saved stories** | 97.4 / 97.5 / 97.5 | 97.4 / 97.5 / 96.5 | 89.2 / 89.6 / 89.3 | 89.2 / 89.6 / 85.9 |
| 1 zombie (the most met) | 99.8 / 99.8 / 99.8 | 99.8 / 99.8 / 98.7 | 95.2 / 95.7 / 95.7 | 95.2 / 95.7 / 89.1 |
| 2 zombies | 94.2 / 94.6 / 94.6 | 94.2 / 94.6 / 82.0 | 62.5 / 64.6 / 64.6 | 62.5 / 64.6 / 44.0 |
| 2 wolves | 86.5 / 87.5 / 87.5 | 82.3 / 83.4 / 78.5 | 48.6 / 50.2 / 50.2 | 43.4 / 44.8 / 37.8 |
| 1 scout | 98.8 / 98.8 / 98.8 | 98.8 / 98.8 / 87.7 | 87.0 / 88.0 / 88.0 | 87.0 / 88.0 / 57.5 |
| 1 brown bear | 93.4 / 93.7 / 93.7 | 93.4 / 93.7 / 76.5 | 63.0 / 65.1 / 65.1 | 63.0 / 65.1 / 36.8 |
| 4 wolves, heroes of level 3 | 74.5 / 76.2 / 76.2 | 60.5 / 62.2 / 47.2 | 22.1 / 23.6 / 23.6 | 14.9 / 15.9 / 8.4 |

A hero died in the line-ups as met, in %:

| | Before | After |
|---|---|---|
| Attacking | 0.7 / 1.7 / 1.7 | 0.7 / 1.7 / 2.0 |
| Hesitant | 1.0 / 5.0 / 5.2 | 1.0 / 5.0 / 6.0 |

- **Multiattack, Pack Tactics and Undead Fortitude are played at Hard only.** They are the deadly ones. Undead Fortitude took two zombies against a hesitant player from 65% won to 44% at
  Normal, and zombies are the creature met most. Played everywhere, one scout against a hesitant player went from 88% won to 57%, and four wolves
  from 76% to 47%. The SRD gives them to every such creature, so this is a cut (`docs/rules-cuts.md`), and Ryan's to change: `StoryDifficulty.foesPressHome`.
- A story with no difficulty (made before #154) is treated as not Hard, so its fights do not change character part way through.
- **The bites of wolves are what is left** at Gentle and Normal: 4 to 5 points for two wolves, 14 for four against attacking heroes of level 3.
- The skeleton's Vulnerability shows nothing here: Mira and Bram carry blades. It is there for a player who picks up a mace.
- The dice are the same at Gentle and Normal but for morale and death saves. The difficulty mostly picks which foes come (`Encounter`), which this does not play.

## 7. What stays out

| | Why |
|---|---|
| Parry (captain, noble) | a reaction; 4 fights in 334 |
| The extra damage of the goblin, cultist and acolyte | 1 or 2 points, and the goblin's needs Advantage, which it almost never has here |
| Nimble Escape | the goblin already flees with no opportunity attack (#100) |
| Divine Aid | no acolyte has ever fought |
| Immunity to the Poisoned condition | the spells that give it are in `CastSpell.fs`, which #344 is changing |
| Size limits ("Large or smaller") | every hero is Medium or Small |
| New blocks: ghoul, dragon, giant spider and so on | the block names are a closed list in the Resolver's schema, so each new one changes its request on every page: a measured change, with both cassettes recorded again |
