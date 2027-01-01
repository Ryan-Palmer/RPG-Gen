# A purchase in words moves coin on both sides (1 January)

The unseen sheet (`sheet-2-read.md`), gold-01, gold-06 and trade-06.

**Why**, from the saved calls. Three causes, not one:

1. **gold-01.** The storyteller wrote it right: the hero's 5 out, the trader's 5 in, and the kit. It also wrote the tending of a wound for 5, which nobody asked for. `Care.once` takes coin of the care's own sum for the care's price written twice, so both sides went; then the care went too. Our own rule took the price of the kit.
2. **gold-06.** The storyteller wrote the trader's 50 and the potion, and no payer. `CoinKept.oneSided` names one payer, the hero who gets the thing, and asks whether that hero gives 50. They gave 30, so the answer was no clear yes, and nobody paid. With no payer, `TypedDeal` does not see a deal either, so the potion stayed a treasure worth nothing.
3. **trade-06.** The payer pays; the trader's side is lost. To be traced in a test.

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
