# The young white dragon breathes (#407, first part)

24 Dec; Ryan's answer built the same day (section 3). Core rules, code's choice and the words told. No model was used. The other special abilities stay in the ticket.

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
| Recharge | At Hard, a d6 for a spent breath as each round ends, 5 or 6. At Normal none: one breath a fight | The same as the SRD's roll at the start of its next turn, and the foes' orders are chosen before the round. No roll is shown |
| A new fight | The breath is ready | Outside a fight it would roll every 6 seconds |

"Spent" is a `Resource` on the dragon ("breath", 0 of 1). A creature with none stored is ready, so nothing changes in saved stories. The Resolver cannot spend it.

## 3. When it breathes

**Ryan, 24 Dec, asked "Should dragons breathe fire only on Hard?", with one breath a fight on Normal as the other choice: "On Normal too".**

| Story | Breath |
|---|---|
| Hard | As the SRD has it: back on a 5 or 6 |
| Normal | One a fight. A new fight has its own |
| Gentle | None. Ryan did not name Gentle; this is the coordinator's reading |
| No difficulty (made before #154) | None, as before. Such a story has Hard's budget but none of the sharp abilities (#346), and its fights do not change part way through |

The rule is `StoryDifficulty.breaths`, apart from the switch of Multiattack and Pack Tactics (`foesPressHome`), which stay at Hard only.

The dragon breathes when the breath is ready, it is not Far off, and **either two or more heroes stand, or it is round 1 or 2**. Otherwise it claws. No die is drawn for
the choice. A breath is the whole turn: no Multiattack with it. So at Normal, with two heroes up, the breath comes in the first round.

## 4. How deadly

`spikes/dragon-breath-407/fights.fsx`: whole fights in Core, 2,000 seeds a cell, the sample heroes at full health. They attack every round and never heal, flee, cast or
use a feature, so read the differences and not the level. The dragon chooses its own targets, as in the game. Two heroes, fights won / fights where a hero died, in %:

| Level | Normal without a breath (before) | Gentle | **Normal, one breath** | Hard |
|---|---|---|---|---|
| 6 | 46 / 54 | 68 / 0 | **4 / 58** | 0 / 27 |
| 7 | 68 / 37 | 86 / 0 | **14 / 61** | 0 / 32 |
| 8 | 80 / 28 | 93 / 0 | **24 / 62** | 0 / 34 |
| 9 | 95 / 8 | 99 / 0 | **53 / 46** | 2 / 38 |
| 10 | 98 / 4 | 100 / 0 | **67 / 35** | 3 / 41 |

- Heroes who attack on half their turns win 3% at level 8 at Normal (21% without the breath) and 17% at level 10 (56%).
- The first part's table, with the dragon always at the weakest hero, gave 25% at level 8, so what Ryan was told holds.
- "Without a breath" is a story with no difficulty, whose fight rules are Normal's but for the breath. It wins as often as the first part's row did (80 and 79 at level 8);
  fewer heroes die (28, not 36), and #401, which ends a won fight sooner, came between.
- Fewer heroes die at Hard because the whole party falls sooner, and a party that falls is stabilised.

### Against other foes of the same budget, at Normal

Nine line-ups of 2,100 to 2,900 XP (the dragon is 2,300): mage, shield guardian, troll and ogre, hill giant and berserker, two ghosts, two guard captains, three owlbears, three
knights, five ogres. The mark, written before the run: the dragon costs too little if it is won 15 points or more less often than the middle line-up, at the first level whose budget
admits it. Heroes who always attack, fights won in %:

| Heroes | First level with the dragon | Dragon | Middle line-up | All nine | Too cheap? |
|---|---|---|---|---|---|
| 2 | 7 | 14 | 9 | 0 to 86 | No |
| 3 | 6 | 18 | 29 | 0 to 97 | No, but below it |
| 4 | 5 | 14 | 45 | 0 to 99 | **Yes, by 31** |

The breath hits everyone, so it is worth more against more heroes. With four, the gap stays at higher levels: 30 against 62 at level 6, 56 against 82 at level 7. One hero alone wins
none of these fights, whoever the foe is.

**A higher cost against four heroes: proposed at 2.5 times, then withdrawn.** The figure had been chosen on the runs it was counted on. `spikes/dragon-breath-407/budget.fsx` played it
again on fresh seeds, 1,000 fights a cell, with the same mark of 15 points, also against line-ups worth what the dragon would then count as (each of the nine repeated up to that XP).
Four heroes at Normal, fights won in %:

| The dragon counts as | First comes at | Dragon won | Middle line-up of 2,100 to 2,900 XP | Middle line-up of the XP it counts as |
|---|---|---|---|---|
| 2,300 (as now) | level 5 | 13 | 45 | the same |
| 3,450 (1.5 times) | level 6 | 29 | 62 | 2 |
| 4,600 (2 times) | level 7 | 56 | 82 | 0 |
| 5,750 (2.5 times) | level 8 | 75 | 90 (15.4 short: misses the mark) | 0 |
| 6,900 (3 times) | level 9 | 94 | 98 | 0 |

- Against foes of its own XP the first result repeats: too cheap at level 5, and 2.5 times is not clearly enough.
- Against line-ups of the XP it would count as, every higher cost passes, but that says little: seven of the nine line-ups of 4,400 XP or more are won 2% of the time or less. 1.5 was
  added after a trial of 20 fights a cell showed this.
- So a raised cost would make the dragon much easier than what the same budget may already bring. The dragon keeps its XP.
- The larger question is the budget itself: four heroes who only attack lose to nearly any group that fills it. These heroes cast nothing, and spells that catch several foes would help most
  against groups, so this is not yet a finding about play.
- For two heroes too, a full Moderate budget spent on strong foes is a hard fight if they only attack.
- Hard was not compared.

The storyteller cannot name the dragon. It comes through #406's look question, which keeps within the budget and never uses the chapter's one foe over it.

### Seeing it coming (proposed, not built)

At Normal the breath comes in round 1. If the party starts the fight, no page comes before it, so a fact at the round's end cannot warn of it. Two small changes together would:

1. **At Normal the dragon holds its breath until round 2.** This costs nothing in the fights: 25% won at level 8 against 24%, and 67% at level 10 both ways.
2. **At a round's end code tells one fact when the dragon will breathe next round:** "Young White Dragon draws in a long, freezing breath". Code already knows it: it is the
   rule of section 3 asked of the next round. At Hard the same fact follows a 5 or 6.

- The player then has one turn to use: heal, get away, or finish it. Dodge does not help a Constitution save.
- The fact stays true if the breath never comes (the dragon dies, or one hero is left after round 2).
- The risk is the one in section 1: the page may tell the breath itself, a round early. So it needs a run with the model, and #400's lines in v2 first.

## 5. What is not done

- No page with a breath has been written by the model.
- #400 moves the round's lines to `Engine/Prompts/RoundBeat.fs`. There a breath needs the two lines of section 1 in place of "resists it", and no opening line.
- The page's dice show the saves, not the breath or its damage, and may show them under the turn before, as a spell's saves do today (`StoryView.turnsOf`).
- Bardic Inspiration does not help the save, as with a spell's (`docs/rules-cuts.md`).
- `Invariants.checkPage` does not follow a fall by a breath or a save spell, so it would miss someone who acted after one. It raises no false alarm.
- `FightMetrics.strikers` does not know a breath, so a page that tells one may count as `AttackWithoutDice`. That is a metric, so a commit of its own.
- Nothing tells the players that a breath is coming (section 4, proposed).
