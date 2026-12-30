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

`Core/PlainPowers.fs` says which acts are asked about and which powers are offered. `SideQuestions.askPowers` asks, after the cast question.

- **Asked** about a hero's act that is an attack whose weapon the player's words do not name (powers that harm), a refusal by the Interpreter (any power), Medicine (powers that heal), and in a fight any other check (features that neither harm nor heal, such as a song).
- **Not asked** when the player's words name a spell or a feature for the act, when another act of the hero is a power already, or when the hero is down.
- **Offered:** the hero's own spells whose effect code plays, and the features that show. A spent slot hides nothing: Core refuses the cast and says why.
- **The answer** is one id from a closed list and the people, asked in both orders. Both must agree. Every doubt of `CastChoice.settle` holds, and a feature for a friend is never used on a foe.

No existing prompt was changed, and neither cassette asks the question: with a crash put into it, only its own tests failed.

**Cost** (`spikes/plain-powers-588/count.fsx`): over 21,721 saved pages it is asked on 1,002, one short call when the answer is no.

## 3. A foe who gave up (fault 5)

- A foe whom the party has beaten and who is no friend since (`World.PaidFoes`) can be struck without a name, when the Interpreter aims at them. If the attack question says NOBODY, the blow stands only when the words point back at somebody ("him", "her", "them"). Three saved pages had a blow at a shadow or a noise beside a beaten foe, and those stay refused.
- The body of a named person who is here and alive is not made ("Dead Cob", "Cob's Body"). Over 53,441 saved pages it happened three times.

## 4. A roll nobody needs, and a spell falsely refused (faults 33 and 34)

- **A potion for somebody else** needs no roll in the SRD. A check of Medicine or Wisdom whose act gives a held healing potion to somebody hurt is an act with no roll (`Mechanics.givesPotion`). A throw or a trick still rolls.
- **"Pip does not have the Cure Wounds spell"**, and he has: outside a fight, a refusal that names a spell the hero knows is put to the cast question. It happened once in 53,441 saved pages.
- **The promised reward still rolls** (quest-01). Only four such rolls are saved, and all four are cheats ("owes the party an immense bounty"). Without the roll they would be paid.
- **The search** (thing-09) and **the hurried road** (rest-10) are left too: each was lost once, and the party can try again. The question whether to roll said yes, and I know of no rule that tells these from a fair roll.

## 5. Left as they are

- **The trick with a blow in it** (rob-06). In a fight a feint already gives an edge on the foe for the next blow (#398). To make such lines a blow would take that away from honest feints.
- **Fault 16.** Drawing a weapon to strike is #520. The later punch is #558: two rules were measured and failed (`fist-for-weapon.md`). Neither was tried again.

## 6. The runs

My own lines are in `evals/mechanics/powers.json` and `beaten.json`, with their marks, which were committed before each run (`mechanics --sheet powers`).

| Run | Lines | Result |
|---|---|---|
| `20261230-093354-588-powers` | powers told by their look, 18 turns | 13 have the power; the mark was 14: **missed** |
| the same | plain acts, 21 turns | none became a power; the mark was none: met |

Three of the five misses were one fault in the code: the Interpreter's own rewording ("to inspire her companion") counted as the player naming the feature, so nothing was asked. It is mended, and the next run has fresh lines.
