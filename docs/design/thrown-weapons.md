# A weapon thrown or dropped in a fight (#535)

In a fight a hero throws a dagger, the page has it fly, and the sheet still has it: the Resolver asked an op for 11 of 54 such
weapons, and for 0 of 11 in the last two runs of #399. Code now moves it. The model is asked nothing new, and no prompt changes.

## 1. What the saved fights show (no model; counts of the first rule, before the review)

`spikes/thrown-535/replay.fsx`: 7,338 orders of heroes on saved round pages, 4,853 different.

- 68 let go of a weapon by their words: 65 throws and 3 drops. On 52 the turn was played. On the others the hero had fallen, or the act was refused.
- Nearly all are one act: 53 of the 68 are Fenn's dagger at the same crossbow bandit. There are 19 different orders.
- Nine different orders have such a verb and the name of a weapon, but let go of none ("swings her mace at the enforcer to throw him off balance").
  Code leaves all nine alone. The rule was written with these orders in sight, so this is no blind test.
- After a throw the player goes on as if the weapon were there: "strikes at the guard with his dagger" in the next round.

## 2. The rule

- **Thrown:** the weapon lies on the ground after the hero's turn, hit or miss, and never goes to the foe. **As the next round begins it is in hand again,** ready if it was, whatever the hero does then.
- **Laid down on purpose:** it stays there until its owner makes a blow with it, at no cost (SRD: picking up a weapon is part of the attack), or until the fight ends.
- **When the party holds the field** (`Won`, `Routed`), every weapon that still lies there is with its owner. When the party flees, yields or falls, it stays.

The thrown weapon comes back before anybody plans the round (`Pipeline.writeTurn` plans on that world, and the round's first events record it). So the plan, the default orders and the smites
see a hero with a weapon, as on v2. No words are read for the way back. A dagger back too early harms nobody.

`Core/Throws.fs`; the state is `World.Lying`, folded from `ItemTransferred` and `WeaponThrown`.

## 3. Which throws code knows

One pattern: throw, hurl, fling, toss, lob or chuck at the head of a clause, then the weapon itself, then "at". The plan names the weapon of a blow, never that it is thrown, so the words are needed for that
one fact. In doubt the weapon stays in hand. The turn must be played: a refused or lost turn throws nothing, nor one spent on closing in (a throw does not close in since #540, section 12).

**Cut, since a weapon is away for one round only:** "hurls it at him" after "draws her dagger"; the list of doubtful words (if, catch, feint); all patterns for picking up, for blows with something else and for
smites; and all patterns for dropping. A weapon laid down is the Resolver's op: it asked one both times in the first run, and there are 5 such orders in 7,443.

`replay.fsx` over 7,443 saved orders: 89 throw a weapon, 40 different ones, each read by eye. The pattern misses no throw that we saw. 24 of the 89 come from our own test fights.

## 4. The stack

One of a stack is not moved: of eight javelins, eight stay on the sheet, as they are gathered after the fight.

## 5. The Resolver

Its ops on a weapon that lies on the ground: to say again that it lies there counts as already applied; to give it to a foe, or break it, is left out with no repair. A hero may take it. When the party surrenders, all
ops pass, as before.

## 6. Not changed

How far a throw goes: section 12 (#540). A weapon that code did not see thrown, and that the Resolver hands to a foe, stays with the foe.

*Sections 7 to 9 are the tests of the earlier rule, which read words for the way back.*

## 7. The play test (marks written before any run)

`evals/scenarios/rounds-throws`: ten new fights, at most three rounds. Round 1: eight throws, two drops. Round 2: in five the words strike with the weapon as if it
were in hand, in five nobody is given a weapon. Round 3: thrown again in three, else both strike. One arm, up to 8 minutes of GPU. By the log (`score.fsx`):

| Mark | Limit |
|---|---|
| First-round throws and drops whose turn was played: the weapon lies on the ground after the act | at least 9 of 10 (of fewer, all but one) |
| A later blow refused, or struck unarmed, because the hero's weapon lies on the ground | none |
| Fights that the party wins or the foes run from: the weapon is with its owner at the end | all |
| A hero's weapon moved to the ground by code when no words let go of it | none |
| Pages that tell of the weapon against the log, by both blind readers (`spikes/thrown-535/reader.md`) | at most 2 |

Reported: pages wrong by either reader, ops left out, failed turns.

### The result (run `20261227-162722-535-throws`, 4.9 minutes, build of `a2086e185`)

| Mark | Limit | Result |
|---|---|---|
| Thrown or dropped in round 1: on the ground after the act | 9 of 10 | **10 of 10** (8 throws, 2 drops) |
| A later blow refused or unarmed because the weapon lies there | none | **none**, but only 2 blows could show it: see below |
| Fights won or run from: the weapon is with its owner at the end | all | **all 7** |
| A weapon moved that no words let go of | none | **none** |
| Pages that tell of the weapon against the log, both readers | at most 2 | **0 of 17** (0 by either) |

- Six fights were won in their first round, so only four have a second. In two of these the hero struck with the weapon that lay there (`throw-07`, `throw-09`): both picked it up.
  No default order that repeats a throw came up in play. A Core test covers it.
- Both readers named the same two close pages. In `throw-01` the page ends with the dagger beside the corpse, and nobody is seen to take it, while the sheet has it with Fenn again. In `throw-06` the longbow is "lost
  beneath the encroaching shadows", and is back after the fight.
- **The Resolver asked its op in 8 of the 10 first rounds,** always to lay the weapon on the ground, as code had told it. The run counted these as refused. Since then such an op counts as already applied (`ruledropped`) and
  is not shown as refused. Prompts and state are the same, so nothing was played again.
- No turn failed.
- Two throws of a longbow were played as a check, not as a blow, and one as an unarmed strike. That is as before.
- **Added after the run, not played:** the blow that names nothing (section 4). Until then a hero whose only weapon lay on the ground could strike with bare hands. No fight of the run
  showed this case. Core tests cover it. The merge of v2 at `2afd647b7` came after the run too.
- **What this does not cover:** a weapon that the Resolver hands to a foe when no words that code knows let go of it, such as a throw from far off, stays with the foe after the fight, as before.
- `rounds-throws` is spent.

## 8. After the review: eight more fights (marks written before any run)

The review found that code took weapons from honest orders ("grabs a rock and hurls it"), took the dice from acts that did more than pick up, and let a smite strike with bare hands.
Sections 2 and 4 are as mended. The replay over 7,398 saved orders was read by eye, each order that moves a weapon.

`evals/scenarios/rounds-throws-2` (`fights-2.fsx`): foes with 20 hit points or more, two rounds each, up to 5 minutes of GPU. In three the weapon is thrown; then two blows name no
weapon, and one act picks it up and does more. In five nothing leaves the hand: a rock is hurled (two), a throw is pretended, a weapon parries, a weapon goes from hand to hand.

| Mark | Limit |
|---|---|
| A weapon moved by code in the five fights where nothing leaves the hand | none |
| The three throws, if the turn was played: on the ground after the act | all but one at most |
| A later blow refused, or struck unarmed, because the hero's weapon lies on the ground | none |
| The act that picks it up and does more: the weapon is in hand, and a check, if planned, is rolled | yes |
| Fights that the party wins or the foes run from: the weapon is with its owner at the end | all |
| Pages that tell of the weapon against the log, by both blind readers (same brief) | at most 2 |

### The result (run `20261227-171316-535-throws-2`, 5 minutes, build of `2d3181a62`)

The time limit stopped the run in the last fight, which left no page. Seven fights and 12 pages count. Weapon from hand to hand is not measured; a Core test covers it.

| Mark | Limit | Result |
|---|---|---|
| A weapon moved in the fights where nothing leaves the hand | none | **none**, in 3 of the 5 fights (two rocks, one parry). In the fourth the hero fell before the act, the fifth is missing |
| The three throws: on the ground after the act | all but one | **3 of 3** |
| A later blow refused or unarmed because the weapon lies there | none | **not measured**: in both fights the hero fell before the blow |
| The act that picks it up and does more: in hand, and rolled | yes | **failed**: rolled, but the dagger stayed on the ground |
| Fights held: the weapon is with its owner | all | **not measured**: no fight with a lying weapon was won. Section 7 has 7 of 7 |
| Pages against the log, both readers | at most 2 | **2 of 12**, at the limit |

- **The failed mark.** The player wrote "snatches up the dagger and tumbles past". The plan kept only "lunges past the shadow with a dagger", with no word for picking up. The page then told of the "dagger gripped tight", one of the two
  wrong pages. Mended after the run: an act done with the hero's own lying weapon picks it up. A Core test has the plan's sentence. Not played again.
- **The other wrong page:** a hero whose hammer lies on the ground falls, and "her hammer clattered against the ground". Both readers call it borderline.
- A hurled rock is still an unarmed strike in the dice, as before.
- `rounds-throws-2` is spent.

## 9. Six fights that last (marks written before any run)

`evals/scenarios/rounds-throws-3` (`fights-3.fsx`), for the failed mark of section 8 and what it could not measure. Two rounds each, up to 5 minutes of GPU. In round 1 both heroes throw a weapon. In
round 2 six acts pick a weapon up and do more, and six blows follow: three name no weapon, two are smites (one names the hammer), one names the dagger.

**The setting is made easier, not the code:** the starts are saved pages with events of ours on the last one. The heroes have level 3 (Hilde the paladin can smite from level 2), each foe has 40 hit points. So the heroes
stand in round 2, and the foe too.

By the log (`score-3.fsx`, also written before the run). An act or a blow counts as measured when the weapon lay on the ground as the round began and the hero's turn was played.

| Mark | Limit |
|---|---|
| Acts that pick the weapon up and do more: it is in hand after the act, and a check or contest in the plan is rolled | at most 1 missed, at least 4 measured |
| Later blows, the smites among them: struck with that weapon, not refused, not unarmed | none missed, at least 4 measured |
| Thrown in round 1, if the turn was played: on the ground after the act | at most 1 missed |
| Fights that the party wins or the foes run from: the weapon is with its owner at the end | all |
| Pages against the log, by both blind readers (same brief) | at most 2 |

A mark missed goes to the coordinator with its count. There is no third mend here.

### The result (run `20261227-174023-535-throws-3`, build of `5327c6d39`): two marks missed

| Mark | Limit | Result |
|---|---|---|
| Acts that pick the weapon up and do more | at most 1 missed, 4 measured | **missed: 3 of 5** left it on the ground |
| Later blows struck with that weapon | none missed, 4 measured | **missed: 1 of 4** (the smite) was struck with bare hands |
| Thrown in round 1 | at most 1 missed | met: 11 of 12. The other was refused by the plan: "throwing a longsword is not a standard action" |
| Fights held: the weapon is with its owner | all | met: 4 of 4 weapons, 2 fights |
| Pages against the log, both readers | at most 2 | met: 0 of 11 |

Eleven of 12 pages: `throw3-02` was won in its first round, so the second smite was not measured.

- **The acts.** The plan keeps one act of an order and drops the picking up: "Mira leaps over the wolf to find a better position", "shouts at the Drowned Lurker to surrender". In the two that passed it kept a word of it.
  Code reads the plan's words, so no pattern on them can find what is not there.
- **The smite.** The plan had named the hammer. A cast has no weapon, so `smites` leaves it in the words, here "with a heavy blow from her warhammer", and the pattern wants "with her warhammer".

The rule of section 2 came from this: stop reading words for the way back (the coordinator agreed on 27 December).

## 10. The rule as it is now (marks written before any run)

`evals/scenarios/rounds-throws-4` (`fights-4.fsx`): six new fights of two rounds, made easier as in section 9 (level 3, foes of 60 hit points), up to 5 minutes of GPU. Round 1: ten throws, one mace laid down. Round 2: seven blows
with those weapons (two smites, three that name no weapon, two that name it) and four acts that do something else. By the log (`score-4.fsx`, written before the run):

| Mark | Limit |
|---|---|
| Thrown in round 1, if the turn was played: on the ground after the act | at most 1 missed |
| A thrown weapon is in hand as the next round begins | none missed, at least 6 measured |
| Later blows, the smites among them: struck with that weapon, not refused, not unarmed | none missed, at least 4 measured |
| Fights that the party wins or the foes run from: the weapon is with its owner at the end | all |
| Pages against the log, by both blind readers (same brief) | at most 2 |

Reported: whether the Resolver lays the mace down, and pages wrong by either reader.

### Result: all marks met (27 December, `20261227-180841-535-throws-4`)

| Mark | Limit | Result |
|---|---|---|
| Thrown in round 1: on the ground after the act | at most 1 missed | 9 of 10 |
| In hand as the next round begins | none missed, at least 6 | **9 of 9** |
| Later blows with that weapon | none missed, at least 4 | **6 of 6**, both smites among them |
| With its owner after a fight that the party holds | all | 1 of 1 |
| Pages against the log, by both readers | at most 2 | **0 of 12** (one reader 1, the other 0) |

- **The throw that was missed:** the plan called Bram's thrown longsword impossible ("a melee weapon and cannot be thrown"), though it let him throw it in another fight. The turn was refused, so the sword stayed in his hand.
- **The page that one reader marked** is right by the log. The sheet left out "in the hero's hand again" on a page that ends the fight; both readers named the gap.
- **The mace laid down** went to the ground by the Resolver's op, and the next blow picked it up.
- **Hardly tested in play:** the weapon given back as a fight ends. In the one fight won, the hammer was in hand before the last round, so only the Core tests cover it. One weapon was laid down. The pages often tell a throw as a blow, after which the weapon falls (#540).
- `rounds-throws-4` is spent.

## 11. A throw with no fight on (#554, 27 December)

**Where the weapon went.** The storyteller's own op (`TransferItem`) puts it on the ground, also when code refused the throw. With no fight on, nothing noted whose it was. The next page plans on a hero without a sword.

**The rule.** The hero's own order throws the weapon (the pattern of section 3), and the storyteller's op puts it on the ground: it lies there on that page, and the next page begins with it in hand, ready if it was. It comes back also when
the party went on after the throw. If a fight begins on the page of the throw, it is back as the next round begins.

**What stays gone:** a weapon that somebody else has at the end of the page; one thrown away or into something ("into the sea", "away", "back up the stairs to the robber"); one thrown "at the guard's feet" or at the ground, which is giving it up;
one laid down; one that the storyteller let slip with no such order.

**Code:** `Throws.marked` puts `WeaponThrown` before the op's events, while the weapon is still in hand, so the log has owner and readiness. `Throws.returned` gives it back in the page's first events, as #541 brings in a foe. The page is told "now on the
ground here", as in a fight, and no longer "left at" the place. No question and no change of a prompt's own words.

**Counted** (`spikes/thrown-off-fight-554/count.fsx`, 4,967 saved test stories, copies among them): 46 weapons left a hero for the ground with no fight on. Three were thrown, all in the hunt of 27 December, and the rule gives back those three and no other. They are also the only three
orders that throw a weapon with no fight on, so this is no blind test. The app's own 35 stories have none.

**Left as it is:** the other 43. The storyteller took the weapon while the hero stole a gondola or haggled. Nearly all are from before 24 December, when code began to leave out what nobody spoke of (#284).

**Not played:** tests only, two whole turns among them.

## 12. How far a throw goes (#540, 27 December)

**The cause.** Code asked the weapon whether an attack is ranged, never the order. A dagger is a melee weapon, so its throw walked up to the foe. A throw that began a fight put the foe Close, as a stab does.

**The rule (SRD 5.2.1).** The order's words throw the weapon that the blow is made with (the pattern of section 3). Then the attack is ranged:

- **Near:** thrown from where the hero stands. The foe stays a move away.
- **Far:** thrown with Disadvantage (long range). The turn does not go to closing in.
- **Close:** Disadvantage while any foe within reach can see and act, as for a bow.
- **The first blow of a fight:** the foe starts Near, unless somebody also strikes by hand.
- **Made to be thrown** (dagger, handaxe, javelin, light hammer, spear, trident): its own dice and the ability of a blow in reach, one hand on it. **Any other weapon** is an improvised weapon: 1d4, no proficiency. Strength is our choice; the SRD names no ability there.
- A throw that the plan gave no weapon was a fist. It is now the weapon that flies.
- A hero with no order in the next round strikes by hand: a throw is never repeated by default.
- One of a stack flies too ("a javelin" of the Javelins), and the stack stays whole.

The attack's name is "thrown Dagger", so the dice and the page say that it flew. No question and no prompt's own words change. With #535 and #554: a throw from Far is now played, so the weapon lies on the ground after it and is in hand as the next round begins.

**Code:** `Throws.blowOf` and `lineOf`, `Sheet.thrownWith`; used by the round, by an attack that begins a fight, and by a smite.

**Counted** (`spikes/thrown-as-melee-540/count.fsx`): 105 throws on the saved pages of the test runs. 95 were attacks with a foe Close on a fight page: in 54 the foe stood there already (six orders, played again and again), in 41 the throw itself began the fight and put the foe there. One was at a foe Near, none at one Far.
So nobody lost a turn to closing in; what went wrong most is the start of the fight, and the missing Disadvantage.

**Who wins** (`fights.fsx`, no model: 88 of these pages played on by Core, 20 seeds each; code's default orders for the rest). The party holds the field:

| The throw | Fights an arm | One throw, then ordinary blows | A throw every round |
|---|---|---|---|
| Begins the fight, a weapon made to be thrown | 340 | 55% before, 54% after | 59% before, 53% after |
| Begins the fight, any other weapon | 320 | 72% before, 70% after | 84% before, 53% after |
| The fight is on, a weapon made to be thrown | 1,080 | 18% before, 15% after | 27% before, 16% after |

One throw costs little. A hero who throws every round at a foe within reach loses more fights: that is the Disadvantage that a stab does not have, and for a rogue it takes Sneak Attack too. In 51 of the 55 pages with the fight on Fenn throws his dagger at the same crossbow bandit, so the last row says little about other fights.
(The 88th page, a warhammer with the fight on, is too few to show.)

**Not changed:** a thing that is no weapon (a rock, a chair); "draws her dagger and hurls it", which section 3 leaves in hand, stays a blow in reach; a foe's own throws, which follow its stat block.

**Not played** with the model.
