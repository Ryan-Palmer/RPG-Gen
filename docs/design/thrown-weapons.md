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

## 2. Which throws code knows

By the order's words, read narrowly. The plan names the weapon of a blow, never that it is thrown: "stabs with her dagger" and "hurls her dagger" are the same plan.
So the words are needed for that one fact. **In doubt nothing leaves the hand:** a weapon that stays though it was thrown is the old, small fault, and one lost by an honest order is a new, large one.

- **Thrown:** throw, hurl, fling, toss, lob or chuck, then the weapon itself, then "at". "Throws up her sword to parry", "throws the weight of her sword at him" and "tosses it from hand to hand" do not fit.
- **"Hurls it at him"** is the weapon only when the plan makes the blow with that weapon, and the clause before names it and nothing else ("draws her dagger and hurls it at him"). After "grabs a rock" it is the rock.
- **Dropped:** drop, discard, let go of, lay or put down, then the weapon itself, and there the clause ends, or goes on with "on the ground" or "to show ...". "Drops the tip of her sword" does not fit.
- The verb must be the hero's own deed: it heads a clause ("orders him to yield and drop his dagger" does not count).
- An order with if, until, catch, juggle, feint, pretend or threaten lets go of nothing.
- The turn must be played. A refused or lost turn throws nothing. A hero who is too far away spends the turn closing in, and throws nothing.
- What the words leave unclear stays as it is on v2: the Resolver may ask its op.

**Patterns that went after the review:** "it" for a hero's only weapon; "launch"; a throw with no "at" ("throws the dagger"); an adverb before the verb or after the weapon; "her weapon" for any weapon.

**A closed question instead?** "Does this weapon leave their hand for good?", asked only when an order has such a verb and names a weapon the hero holds. It would know more phrasings. It
costs a call on about 1 in 80 orders in fights, a labelled set, a blind set and about 15 minutes of GPU. The saved orders do not need it: of 79 that let go of a weapon, the narrow words miss
none that we saw. 11 of the 79 are the first test's own fights, written with such words, so this leans partly on ourselves. Not proposed now. If play shows throws that are missed, this is the next step, not more patterns.

`Throws.letsGo`, `Throws.letGo`.

## 3. Where it lands

On the ground where they fight, hit or miss. Never with the foe: a foe who runs would carry it off, and a foe with no weapon would strike with it (#534).
The page may have it stick in a shoulder. The state remembers who held it (`World.Lying`, folded from the events) until the fight ends.

One of a stack is not moved: of eight javelins, eight stay on the sheet, as they are gathered after the fight.

## 4. How the hero has it again

- **The next blow with it picks it up, and costs nothing.** The SRD says so: a weapon is picked up as part of the attack. This holds for the player's words
  ("strikes with her dagger") and for the default order that repeats the last blow.
- **A blow that names nothing to strike with** is made with it, when the hero holds no other weapon. A punch, a kick or a blow with a stone stays one.
- **A blow that carries a spell** (a smite) is made with it too, when the words name it or the hero has no other weapon for a blow in reach.
- **An act that only picks it up needs no dice.** It is the hero's act for the round, as the player said. An act that does more ("snatches up her dagger and leaps across the chasm") keeps its
  dice, and the weapon is in hand before it.
- **An act done "with" it** ("lunges past the bandit with her dagger") picks it up too, whatever the act is.
- **It is ready again** if it was ready when it left the hand, or if no other weapon is.
- **When the party holds the field** (`Won`, `Routed`), every weapon that still lies there is with its owner again, with no word needed.
- **When the party flees, yields or falls**, it stays where it lies, in the place's list, and can be picked up there.
- Another hero may take it up. Then it is theirs until they give it back.

## 5. The Resolver

Its op for such a weapon on the same page is left out, with no repair: code has already said where the weapon is. Another hero may still catch it. On later pages the
owner may be handed it, but no foe. When the party surrenders, all ops pass, as before.

## 6. Not changed

A throw is still played as a blow in reach: from a move away the hero closes in first, and from far off cannot throw at all. The SRD gives a
dagger a range of 20/60 feet. To change that changes the dice of fights, so it is a ticket of its own.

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

### Proposed, not built: no words for the way back

**A weapon that a hero threw is in hand again as their next played turn begins, whatever they do.** Section 4 already gives it back at no cost for a blow. This drops the patterns for picking up, for blows
with something else and for smites (`picked`, `struckWith`, `otherBlow`), and the plan's words no longer matter. On the logs of the three runs it would have given back the weapon in all five misses.

- **What it costs:** a hero who throws a dagger and then only shouts has the dagger again, though nobody said so. The page may still have it on the ground for that turn.
- **A weapon laid down on purpose** ("to show she means no harm") should stay until a blow is made with it or the fight ends. `World.Lying` would keep which of the two it was.
- It needs tests and a short run. `rounds-throws-3` is spent.
