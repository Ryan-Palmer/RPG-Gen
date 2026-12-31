# The rules that choose a target, read together (#582)

31 December. Six branches of two days each moved the target of a blow or a spell, and each was tested alone. Here they are read as one, and tried in whole turns with canned answers
(`TargetsTogetherTests`, `WhomStepTests`). Code only: no prompt or schema changed, no model was asked.

## 1. The order

Outside a fight, and so on the page whose blow begins one:

| | Rule | What it may do |
|---|---|---|
| 1 | `RightTarget.settle` | From the dead, the away, the beaten or the tied to a free foe here: same name, then same band, then a shared word that the line says |
| 2 | `Targets.refuseAbsent` | Refuses a blow when the words name somebody who is not here |
| 3 | `NotHere.unopposed` | A contest against nobody becomes a check |
| 4 | The cast, strike and power questions | A blow becomes a spell, or no blow |
| 5 | `RightTarget.settle` again | For the spells of step 4 |
| 6 | The attack question, then "is it at the prisoner?" | Picks among those here; a thing; nobody |
| 7 | `Combat.atCalmed` | Names a creature that only the encounter budget made Indifferent, so that the blow lands |
| 8 | `Combat.drawnIn` | Brings in the foe next door whom the blow is at |
| 9 | `WhomStep.settle` | Makes the monster that only the page has. Not when an enemy is here, step 8's too |
| 10 | `Combat.gathering`, `Bands.spread`, `atGathered` | A band becomes several; blows that the words set apart go to different ones |
| 11 | `SpellAim.aim`, at the dice | The last word on a spell; it never picks somebody new when the answer has a free foe |

In a later round: 1, 2, 4 (no strike question), 5 and "is it at the prisoner?" for spells, then the dice. There is **no attack question**, so a wrong pick of the reading stands unless step 1 mends it.
Steps 7 to 10 never run in a fight.

**Does the second hero see what the first did?** On the dice, yes: whoever acts later has the world as it is by then, and a blow or spell at a foe who has just fallen goes to the next one. In steps 1 to 10, no: all acts are read
in the world as the page began, except that steps 8 to 10 hand their new foes on. That is right for the words, which were written before the dice.

## 2. What was wrong, worst first

Each failed in a test first, but for the two marked *.

| Fault | Now |
|---|---|
| **A prisoner once struck in his bonds was an ordinary enemy** (Hostile). Any blow of a later page could fall on him, he came into the next fight's order as a foe, "the next foe" could be he, and the fight went on when he alone was left | He is a prisoner for as long as he is tied: struck only when the words mean him, in no order that he was not in, and no foe left to fight |
| "I step past the prisoner and hit the nearest raider", aimed at the prisoner by the reading: refused in a later round, or he was struck | To a raider. "The body" does not count when the hero only passes it. "The prisoner" does not when the hero passes, leaves, guards or stands over him **and** the line says "nearest", "next" or "other", or names another target with no "him", "her" or "his" in it. "I stand over the prisoner and cut his throat" is at him |
| "Fenn guards the prisoner while Mira stabs the nearest raider": Fenn's prisoner kept Mira's blow on him | Each hero's own part of the line counts, unless it is short or says "him" |
| **A monster beside a struck prisoner was never made** *: he counted as the enemy who is here | It is made, and he is not in the fight |
| A blow moved from the dead leader of a band kept his name in its words, from which the page is told | The words name the one it goes to |
| A fight that ended with a foe tied up in it and struck again would have paid nothing for him, had he not been paid for as he was tied * | It pays, once |
| A spell at a creature that the budget had made Indifferent was refused, and step 9 could then make the same creature a second time * | It lands, as a blow does |
| A name that code or a question adds to the words, "(at Old Tam)", was not read by the spell rule: a spell told by looks ("at the grey shape") was refused after a yes | It is read |
| A fire bolt whose answer held the foe and a companion was refused | The companion, at whom it is not cast, is left out |
| A shove at a foe who fell earlier in the round was lost, where a blow and a spell go on to the next | It goes to the next |

**One rule where there were two:** `Bands.standIn` is gone. A band mate is the second choice of `RightTarget.settle`, with the same words for prisoners and bodies.

## 3. Sound as it was

- Steps 8 and 9 never both act: a foe drawn in is an enemy who is here.
- A step 9 monster that is several, and two heroes at it, each with a foe of their own.
- Step 11 undoes no move: it sees a free foe whom step 1 or 10 has put there.
- A throw goes where a blow goes.

## 4. Left as it is

- **Two of one name, one here and one made next door.** The blow brings in the one next door, and both fight. The page most often shows the one it made last, so neither choice is sure.
- **"Cuts the prisoner's throat"** still asks "is it at him?", and with no answer nobody is struck. That now holds for the second cut too. After a yes he is struck, in a fight's order or not, and a blow at him alone starts no fight that goes on.
- A line that says "him" of another hero's prisoner keeps to the prisoner.

- **"I ignore the prisoner and strike", with nobody else named,** goes to a free foe; "I step over the prisoner and strike" asks about the prisoner.
- **Lines that still go to the question, and in doubt to a refusal** (played, in a later round): "steps over the bound man and throws her dagger **at** the raider", "past the prisoner and stabs the raider with **her** dagger", "hit the raider behind **him**". The words
  cannot tell "her dagger" from "his throat"; what the hero holds could. A third list of words was not tried.
- The end of a fight with only a struck prisoner left is tested on the round's close, not by playing the last blow.

## 5. On the saved turns

`spikes/targets-together/count.fsx`, no model. Of 55,084 saved turns (3,299 in a fight) no blow or spell of the saved answers moves, though 121 blows were at somebody dead and 245 at somebody away. None of these turns has a tied prisoner here and only 24 have a band, so
they show no harm to an honest blow, and nothing of prisoners. Five
evening stories (270 turns, 55 with somebody tied) have one move, and it is right: from a dead raider to the living one of the same name. The first mend here was too wide: "I stand over the prisoner and cut his throat" struck a raider who stood by. A test with
a canned yes found it, and no saved turn would have.
