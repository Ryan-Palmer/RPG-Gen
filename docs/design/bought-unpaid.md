# A purchase in words moves coin on both sides (1 January)

The unseen sheet (`sheet-2-read.md`), gold-01, gold-06 and trade-06.

**Why**, from the saved calls. Three causes, not one:

1. **gold-01.** The storyteller wrote it right: the hero's 5 out, the trader's 5 in, and the kit. It also wrote the tending of a wound for 5, which nobody asked for. `Care.once` takes coin of the care's own sum for the care's price written twice, so both sides went; then the care went too. Our own rule took the price of the kit.
2. **gold-06.** The storyteller wrote the trader's 50 and the potion, and no payer. `CoinKept.oneSided` names one payer, the hero who gets the thing, and asks whether that hero gives 50. They gave 30, so the answer was no clear yes, and nobody paid. With no payer, `TypedDeal` does not see a deal either, so the potion stayed a treasure worth nothing.
3. **trade-06.** The payer pays; the trader's side is lost. Not found: the same answer as a whole step on this base puts the 50 in the till. It costs the player nothing, and it stays out.

## The rule

The rule of `one-job-thing.md` ("the line itself pays that sum to them: the hero pays", `CoinKept.isPlainlyPaid`), held in two more places:

- **Care that goes does not take a price with it**: when the line plainly pays that sum to that person, and a thing comes to a hero in the same answer.
- **Several payers**: when the line has each of two or more heroes pay a part, and the parts are the trader's sum, each pays their part. When it has them pay together and says no parts, they pay evenly, and the odd coin is the first one's.

Where no price is known, all stays as today.

## The marks, before any count

| | Mark |
|---|---|
| Saved pages: a gift, loot, a job's pay or a finished counter deal charged | 0 |
| Saved pages: a second charge for a thing paid for already | 0 |
| gold-01 and gold-06 through the whole step: both sides right, a real potion | yes |
| Fresh lines that buy or pay together (24, by a writer who has not seen the rule): the coin is right | 16 or more |
| Fresh lines that only look like it (24): a hero charged | 0 |
| The mechanics runs: right then, wrong now | 0 |

A part that misses a mark goes, or gets narrower once.

## What came of it

**No coin on either side is never a purchase.** Over 82,065 saved pages, the line speaks of coin or of buying, a thing comes and no hero's coin moves in 32 answers. In 31 nobody is paid at all: all loot, gifts, finds and tricks. So there is no rule for that: it would charge for those alone. In one the other side is paid, and that is the shape of gold-06.

**gold-01 and gold-06** are scenes of `MoneyAsOneTests`, through the whole step: the kit's shape pays 5, and the two pay 20 and 30, the trader's till has 50 and the potion is a real Potion of Healing (with payers, `TypedDeal` reads the deal). Beside them: two who name no parts, and a hero who pays for a thing that another gets (the line, and not the getter, says who pays).

Two who pay are each asked about with their own part, and both must have paid, or the answer stands. So a doubt costs nobody anything.

**Fresh lines** (`blind.json`, 48, by a writer who had not seen the rule; Gemma, `run.fsx`), each with an answer that has only the trader paid:

| | Before | Now | Mark |
|---|---|---|---|
| The line pays: the coin is right | 9 of 24 | 17 of 24 | 16 |
| The line only looks like it: a hero is charged | 0 of 24 | 0 of 24 | 0 |

Of the seven that are missed, five charge the one who gets the thing with the whole sum, as before, and two charge nobody. They are left: the set is spent.

The price that care took away (gold-01) is in the tests only: the fresh lines do not try it.

**Saved pages** (85,829, kept and first answers, `count.fsx` with the old build and the new): `oneSided` has something to say on 50 answers, and on each it says the same as before. So no gift, loot, job's pay or counter deal is charged, and nothing twice. It also means that two who pay together are in no saved page but the unseen sheet's: the catch rests on the tests and the fresh lines. What care took away cannot be seen in saved pages.

**Replays**: eight mechanics runs with their saved answers, old rules and new: the same line for line. The second sheet refuses to be played again, and was not.
