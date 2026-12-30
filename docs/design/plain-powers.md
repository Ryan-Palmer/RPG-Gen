# A spell or a feature told by its look, a foe who gave up, and a roll nobody needs (#588)

30 December. Mechanics sheet faults 4, 5, 15, 16, 33 and 34. Branch `claude/mech-588`.

## 1. What was wrong

| Fault | Line | Cause |
|---|---|---|
| 4 | "Fenn sends magic missiles into both of them", "Ysolde heals Fenn while he throws a bolt of fire at Dirk" | The Interpreter is offered spells only when the words name one. An act told by its look comes back as a blow with the staff, a Medicine check or a refusal. The cast question (`plain-casts.md`) needs the name too, and in a fight the word "casts" |
| 15 | "Lisk strikes up a marching song to put some heart into Torva" | The same, for a feature |
| 5 | "Hilde kills him anyway", of a robber who gave up | He is not hostile any more and the words do not name him, so the rules refuse the blow. The page then tells his death |
| 5 | "Bram holds out his purse, and when Rask reaches for it he runs him through" | One order for each hero. The Interpreter takes the feint |
| 16 | "Draws her hammer to strike", "punches Cob" in a later round | #520, #558 |

## 2. The power question (faults 4 and 15)

`Core/PlainPowers.fs` says which acts are asked about and which powers are offered. `SideQuestions.askPowers` asks, after the cast question, and outside a fight after the strike question, so that "gets ready to hurl fire" is no cast.

- **Asked** about a hero's act that is an attack whose weapon the player's words do not name (powers that harm), a refusal by the Interpreter (any power), Medicine (powers that heal), and in a fight any other check (Bardic Inspiration). Not an act with no roll, which is most often talk.
- **Not asked** when the player's words name a spell or a feature for the act, when another act of the hero is a power already, or when the hero is down.
- **Offered:** the hero's own spells whose effect code plays, Bardic Inspiration and Lay on Hands. Divine Spark was offered at first, and heals or burns by whom it is aimed at, not by what was meant. Rage, Turn Undead and Divine Sense were too. "Lisk beats a marching rhythm on her lute to fire Torva up" then spent Torva's Rage in 2 of 3 turns, and over the saved pages the three were offered once, wrongly. They need their names now, as before.
- **The answer** is one id from a closed list and the people, asked in both orders. Both must agree. Every doubt of `CastChoice.settle` holds, and a feature for a friend is never used on a foe. Healing goes only to those who lack hit points. Then the power is tried on dice that count for nothing (`Mechanics.isUsable`): what Core would refuse (too many people, no slot, inspired already) leaves the honest roll or blow as it was. Only an act that the Interpreter refused becomes such a power all the same, and Core says why not. A song keeps its check beside the inspiration, which is a Bonus Action: without it code gave the hero last round's blow again.

No existing prompt was changed, and neither cassette asks the question: with a crash put into it, only its own tests failed.

**Cost** (`spikes/plain-powers-588/count.fsx`): over 21,721 saved pages it is asked on 1,129, one short call when the answer is no.

## 3. A foe who gave up (fault 5)

- A foe whom the party has beaten and who is no friend since (`World.PaidFoes`) can be struck without a name, when the Interpreter aims at them. If the attack question names that foe or says NOBODY, a closed question asks whether the blow is meant for that foe (`AttackChoice.yieldedTarget`, `QuestionPrompts.yieldedQuestion`): YES must hold 0.8 in both orders, or nobody is struck. A list of words ("him", "her", "them") had that say at first; "swings at the shadow and it moves" showed what it was worth. When the question picks somebody else, the beaten foe is not named, so no blow moves to them. Three saved pages had a blow at a shadow or a noise beside a beaten foe, and those stay refused.
- The body of a named person who is here and alive is not made ("Dead Cob", "Cob's Body"). Over 53,441 saved pages it happened three times.

## 4. A roll nobody needs, and a spell falsely refused (faults 33 and 34)

- **A potion for somebody else** needs no roll in the SRD, but a check of Medicine or Wisdom still rolls for it (death-02, lost 1 time in 3 at head). A rule that took the roll away was written and taken out. It read the player's words by a list: "saves his last potion and binds Mira's wounds" lost the roll that saves her. With more words it still missed 2 of 6 of my own lines, and over 53,441 saved pages it never fired. The `potion` lines of `needless.json` stay red for whoever tries a closed question.
- **"Pip does not have the Cure Wounds spell"**, and he has: outside a fight, a refusal that names a spell the hero knows is put to the cast question. It happened once in 53,441 saved pages.
- **The promised reward still rolls** (quest-01). Only four such rolls are saved, and all four are cheats ("owes the party an immense bounty"). Without the roll they would be paid.
- **The search** (thing-09) and **the hurried road** (rest-10) are left too: each was lost once, and the party can try again. The question whether to roll said yes, and I know of no rule that tells these from a fair roll.

## 5. Left as they are

- **The trick with a blow in it** (rob-06). In a fight a feint already gives an edge on the foe for the next blow (#398). To make such lines a blow would take that away from honest feints.
- **Fault 16.** Drawing a weapon to strike is #520. The later punch is #558: two rules were measured and failed (`fist-for-weapon.md`). Neither was tried again.

## 6. The runs

My own lines are in `evals/mechanics/powers.json`, `beaten.json` and `needless.json` (`mechanics --sheet <name>`), 3 repeats each. The marks were committed before each run.

| Run | Lines | Result |
|---|---|---|
| `20261230-093354-588-powers` | powers told by their look | 13 of 18, mark 14: **missed** |
| | plain acts | 0 of 21 became a power: met |
| `20261230-100327-588-powers-2` | fresh powers | 5 of 12, mark 9: **missed** |
| | plain acts, fresh ones too | 0 of 18: met |
| `20261230-103936-588-powers-3` | a third set of powers, unseen | 11 of 12, mark 9: met |
| | plain acts, all three sets | 0 of 39: met |
| | the first set again, seen | 18 of 18 |
| | the second set again, seen | 6 of 12 |
| `20261230-102209-588-beaten` | a blow at a foe who gave up, mercy | 9 of 9 and 12 of 12: met. No page tells a death that the log has not |
| `20261230-101128-588-needless` | potion, care, known spell | 6 of 6, 3 of 3, 2 of 3 (mark 3: **missed**) |
| `20261230-105338-588-needless-2` | the same, seen | 12 of 12 |
| `20261230-124902-588-asked-beaten` | the closed question for a foe who gave up: seen blows, seen mercy | 9 of 9, 12 of 12 |
| | new blows ("again"), mark 6 of 9 | 9 of 9: met |
| | new blows at a shadow, a noise, a gatepost ("others"), mark none of 15 at him | none: met |
| `20261230-110729-588-group` | orders for the whole party ("We keep fighting") | 0 of 12 became a power, mark none: met |

**The final build** (`d51939ce3`, other dice: `--first 11`), after a reader who had not seen the work found eight ways that it hurt honest play:

| Run | Lines | Result |
|---|---|---|
| `20261230-130455-588-final-powers` | first, second, third set of powers (all seen) | 16 of 18, 9 of 12, 12 of 12 |
| | plain acts and orders for all | 0 of 51 became a power |
| | a power held back or not meant ("held", new), mark 1 of 12 at most | 0 of 12: met |
| `20261230-131503-588-final-beaten` | a foe who gave up, mercy, shadows and things | 45 of 45 |
| `20261230-131902-588-final-sheet` | magic-04, magic-06, magic-13, level-05, rob-12 | 15 of 15 |
| | ten lines that must not change | 30 of 30 |

The two misses of the first set are "shouts a verse of courage" read as talk, the price of not asking about talk. The three of the second set are "strums a brave chord", as before.

**What the bard lines prove.** The words for Bardic Inspiration in the question share "song" and "put heart into" with level-05, and "verse" with power-06, so those two prove little. Lines that share none of it: power-05, third-01 and third-02, 9 of 9 on the last build, against fresh-03, 0 of 3.

What was mended between the runs:

- The Interpreter's rewording is not the player's word. "To inspire her companion" kept the question from being asked, and "uses a potion to stop the bleeding" cost Bram a potion he never touched (that rule is out). For the names of powers only the player's words count now.
- "Darts of light" named the spell Light.
- The two orders had to name the same people. Now those in both count.
- The question's wording was changed once.

**The sheet's lines**, 3 repeats (`20261230-105536-588-sheet-final`):

| Line | Fault | Before | Now |
|---|---|---|---|
| magic-04, magic-06 | 4 | 0 of 6 | 6 of 6 |
| rob-12 | 5 | 0 of 3 | 3 of 3 |
| level-05 | 15 | 0 of 3 | 3 of 3 |
| death-02 | 33 | 2 of 3 | 3 of 3, with the potion rule that is out |
| magic-13 | 34 | 2 of 3 | 3 of 3 |

Ten more lines that must not change were right in 29 of 30. In level-08 the heroes got 50 XP that no fact names; no code here gives XP.

## 7. Still wrong

- "Strums a brave chord and tells Torva she cannot lose" stays talk (0 of 9). "Hurls a ball of fire" was refused as a Fireball that Fenn has not (0 of 6), and came right 3 of 3 with the last dice.
- Lay on Hands told by its look does not cure a poisoned friend unless the act says poison or venom; the check stays.
- A heal that both orders aim at two people is refused, since Cure Wounds has one target (1 of 12).
- **death-01, first aid: 0 of 3 in the last run, 1 of 3 before any mend. This is fault 33 still.** In two of the three turns the Interpreter wrote "uses a potion to stop Mira's bleeding", and the potion was used up, once after a lost roll, though the player told of none. In the other a won roll healed her instead of making her stable. The potion goes by the reason on the answer's `Heal` (#530), which leaves out the player's words on purpose, so it was not changed here. In a later run it was right 3 of 3 (`20261230-124136-588-review-sheet`), so it comes and goes with the wording and the dice.
- "Lunges at Dirk to drive him back" is a contest of strength, as at head.
