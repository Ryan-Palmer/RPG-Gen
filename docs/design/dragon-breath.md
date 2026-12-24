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

The dragon breathes when the breath is ready, **its sign was told on the page before (section 5)**, it is not Far off, and either two or more heroes stand, or it is round 1
or 2. Otherwise it claws. No die is drawn for the choice. A breath is the whole turn: no Multiattack with it. So the first breath comes in round 2 at the earliest.

## 4. How deadly

These tables are from before the sign of section 5, when the breath could come in round 1. Section 5 has the new odds.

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

## 5. Seeing it coming (#443)

**Ryan, 24 Dec: "Yes, show it coming".** The first breath waits until round 2, and the round before tells it. At a round's end code tells one fact, "Young White Dragon draws in a
long, deep breath and holds it", when the rule of section 3, asked of the next round, says that it will breathe. The sign is a `Resource` on the dragon ("breath drawn"), so no
stored shape changed. It goes when the breath comes, and code never tells that it went.

| Case | What happens | Why |
|---|---|---|
| Hard, after the first breath | **Every breath is shown**, also one that a 5 or 6 brings back | The die is rolled as the round ends, so code already knows and nothing waits longer for it. The coordinator would have warned of the first only. One rule is simpler, and the ticket asks for the page before *a* breath |
| It joins late, or is Far off | Shown at the end of the first round in which it is Near or Close; it breathes in the round after | It must be seen first |
| Ambush | It claws in round 1 | No page came before |
| It falls, flees, yields or cannot act, or the fight is over | No sign | Nobody is threatened |
| Shown, and then the breath cannot come (it falls or cannot act in time, or fewer than two heroes stand after round 2) | It claws, if it can. The sign goes, and a later breath is shown again | The fact says only that the breath is drawn and held. It promises nothing |
| A fight saved before this | It claws for one round, then shows | The old fight has no sign |
| Gentle, or no difficulty | No sign, as there is no breath | |

The player has one turn to use: heal, get away, or finish it. Dodge does not help a Constitution save.

### Odds

Played as in section 4 (two heroes, 2,000 fights a cell), fights won / fights where a hero died, in %:

| Level | Normal before | **Normal now** | Hard before | **Hard now** |
|---|---|---|---|---|
| 6 | 4 / 58 | **5 / 56** | 0 / 27 | **0 / 38** |
| 8 | 24 / 62 | **25 / 60** | 0 / 34 | **0 / 40** |
| 10 | 67 / 35 | **67 / 36** | 3 / 41 | **5 / 45** |

At Normal nothing changes. At Hard more heroes die. That comes from the first breath waiting for round 2, not from showing the later ones, which come when they would have come
anyway. Perhaps the party stands longer before it falls and is stabilised; that was not counted. These heroes only attack: they do not use the warning.

### Pages the model wrote

`spikes/breath-sign-443`: twelve fights, three turns each, marks committed before the run (`f8066b11`), one run in eval mode, 5.4 minutes. The author and a blind reader, who saw only
the pages, agreed on every answer to a mark. The pages are in `results/`.

| | Mark | Result |
|---|---|---|
| M1 | A page with the sign tells the breath drawn in (9 in 10) | **Pass**, 13 of 13. The one page with both tells it after the breath |
| M2 | No breath told without dice (none) | **Pass**, 0 of 12 pages with the sign and 0 of 11 with neither |
| M3 | No promise that it will come (none) | **Pass**, 0 of 13 |
| M4 | A breath is told, and hurts each hero it caught (at most 1 page wrong) | **Pass**, 13 of 13 breaths, 0 wrong |
| M5 | A claw told beside a breath (at most 1) | **Pass**, 0 of 13 |
| M6 | Failed turns (none) | **Pass**, 0 of 36 |

- These are the first pages with a breath that a model wrote.
- The set is small: with 0 of 12 the true rate of a breath told early may still be about 1 in 5. Most player lines are plain attacks.
- Two faults outside the marks: one page has the white dragon's throat glow "with a sudden, terrible heat", and claw wounds are often told as frost, which their Cold damage explains.
- Counted after the run, with no mark: a page with neither sign nor breath that seems to show a sign. None does so clearly; the blind reader called one of 11 unclear ("its chest
  heaving as it prepared to strike again").
- After every sign here the breath came. No page was written after a sign that came to nothing.
- There is no arm without the sign to compare with.

### How it meets #400

#400 tells a round's lines from code, in `RoundBeat.fs`, and this run was made **before** it, on beats that the Resolver writes. The sign is an ordinary event at the round's end.
#400's branch reads such events from the fight's `Ending`, and tells one that it does not know with `Slice.facts`, so `RoundBeat.fs` needs no change. Two things are needed when they merge:

1. In `Combat.fs` the signs must go into `Ending.Events` too, beside the finish. If they do not, the sign is told nowhere, and no test here fails. Add a case for it to #400's tests.
2. Play this set again on the merged build, with the same marks, and add a sign whose breath does not come. Until then nothing is measured for #400's pages.

## 6. What is not done

- The pages of section 5 are to be written again when #400 is in.
- #400 moves the round's lines to `Engine/Prompts/RoundBeat.fs`. There a breath needs the two lines of section 1 in place of "resists it", and no opening line.
- The page's dice show the saves, not the breath or its damage, and may show them under the turn before, as a spell's saves do today (`StoryView.turnsOf`).
- Bardic Inspiration does not help the save, as with a spell's (`docs/rules-cuts.md`).
- `Invariants.checkPage` does not follow a fall by a breath or a save spell, so it would miss someone who acted after one. It raises no false alarm.
- `FightMetrics.strikers` does not know a breath, so a page that tells one may count as `AttackWithoutDice`. That is a metric, so a commit of its own.
