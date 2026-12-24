# The young white dragon breathes (#407, first part)

24 Dec. Core rules, code's choice and the words told. No model was used. The other special abilities stay in the ticket.

SRD 5.2.1: "Cold Breath (Recharge 5–6). Constitution Saving Throw: DC 15, each creature in a 30-foot Cone. Failure: 40 (9d8) Cold damage.
Success: Half damage."

## 1. What the round's lines say

Written first, because #400 found that an act told as a fact and followed by "It fails" is told as done. So there is no opening sentence that
the dragon breathes, with results after it. **Each hero's line is the result, and names the breath:**

| Save | Line, to the Resolver and the Narrator |
|---|---|
| Failed | "Bram takes the full force of Young White Dragon's Cold Breath" |
| Made | "Mira takes half the force of Young White Dragon's Cold Breath" |

- Nobody is said to "resist" it: that reads as unhurt, and a made save still hurts. The old line for a save on someone else's turn, "Mira resists
  Young White Dragon's spell", would have been wrong twice.
- The facts that follow are the ones a wound always has: "Bram takes Cold damage from Young White Dragon's Cold Breath and falls".
- A breath that comes back is **not** told. "It can breathe again" would invite a breath that has not happened. The DM Screen shows it.

## 2. Rules

| | Here | Why |
|---|---|---|
| Who is caught | Every hero standing, when the dragon is Close or Near | The party is one group with no zones of its own (`combat-rounds.md` §8.4), as when a hero's own area spell takes everyone the caster chooses |
| From Far off | The dragon spends the turn coming Near, as for a claw | The cone is 30 feet |
| The fallen | Not caught | Ours: 9d8 would kill most of them outright. The SRD says "each creature" |
| Its own allies | Not caught | It picks its place |
| Dice | Damage once for everyone, then a save each, all from the dragon's stream | SRD; nobody else's dice move |
| Half | Rounded down | SRD |
| Dodge | No help | It helps Dexterity saves only |
| Recharge | A d6 for a spent breath as each round ends, 5 or 6 | The same as the SRD's roll at the start of its next turn, and the foes' orders are chosen before the round. No roll is shown |
| A new fight | The breath is ready | Outside a fight it would roll every 6 seconds |

"Spent" is a `Resource` on the dragon ("breath", 0 of 1). A creature with none stored is ready, so nothing changes in saved stories. The Resolver cannot spend it.

## 3. When it breathes

**At Hard only**, by the switch of Multiattack and Pack Tactics (#346, `StoryDifficulty.foesPressHome`). At Gentle, at Normal and in a story without a difficulty it fights
with claws. This is the coordinator's default until Ryan answers, not Ryan's decision.

At Hard, when the breath is ready, the dragon is not Far off, and **either two or more heroes stand, or it is round 1 or 2**. Otherwise it claws. No die is drawn for the choice.
A breath is the whole turn: no Multiattack with it.

## 4. How deadly

`spikes/dragon-breath-407/fights.fsx`: whole fights in Core, the sample's two heroes at full health against one dragon, 2,000 seeds a cell. They attack every
round and never heal, flee, cast or use a feature, so read the change and not the level. Fights won / fights where a hero died, in %:

| Heroes | Dragon | Gentle | Normal | Hard |
|---|---|---|---|---|
| Level 6 | claws only | 44 / 0 | 28 / 41 | 0 / 23 |
| | one breath a fight | 13 / 0 | 5 / 60 | 0 / 34 |
| | breath, back on 5-6 | 2 / 14 | 1 / 45 | **0 / 29** |
| | claws, its own targets | **67 / 0** | **45 / 60** | |
| Level 8 | claws only | 78 / 0 | 65 / 30 | 1 / 32 |
| | one breath a fight | 45 / 0 | 25 / 62 | 1 / 44 |
| | breath, back on 5-6 | 12 / 1 | 5 / 45 | **0 / 34** |
| | claws, its own targets | **92 / 0** | **79 / 36** | |
| Level 10 | claws only | 97 / 0 | 94 / 12 | 7 / 38 |
| | one breath a fight | 84 / 0 | 67 / 43 | 8 / 51 |
| | breath, back on 5-6 | 36 / 0 | 22 / 50 | **4 / 41** |
| | claws, its own targets | **100 / 0** | **97 / 11** | |

Bold is what is played. "Claws only" sends the dragon at the weakest hero every time; "its own targets" is the game's choice, which spreads its blows and may strike the fallen,
so it loses more often. The breath figures at Gentle and Normal are from `75cd0f06`, before the breath was at Hard only.

- The dragon fits two heroes' budget from level 7 at Normal, 6 at Hard and 9 at Gentle.
- **At Normal this is a bigger step than the one that put Multiattack at Hard only** (#346: 65% to 44% at its worst). So the breath is at Hard only.
  For Ryan: keep that, one breath a fight below Hard, or the breath everywhere. More hero deaths come with "one breath" at Normal, since the fight goes on longer and fewer
  of them are lost early.
- **A story can meet the dragon once #406 is merged**, and only when the budget allows it: two heroes of level 6 at Hard or with no difficulty, 7 at Normal, 9 at Gentle.

## 5. What is not done

- No page with a breath has been written by the model.
- #400 moves the round's lines to `Engine/Prompts/RoundBeat.fs`. There a breath needs the two lines of section 1 in place of "resists it", and no opening line.
- The page's dice show the saves, not the breath or its damage, and may show them under the turn before, as a spell's saves do today (`StoryView.turnsOf`).
- Bardic Inspiration does not help the save, as with a spell's (`docs/rules-cuts.md`).
- `Invariants.checkPage` does not follow a fall by a breath or a save spell, so it would miss someone who acted after one. It raises no false alarm.
- `FightMetrics.strikers` does not know a breath, so a page that tells one may count as `AttackWithoutDice`. That is a metric, so a commit of its own.
- Nothing tells the players that a breath is ready again.
