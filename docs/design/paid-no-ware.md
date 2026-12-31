# Coin paid and no ware, and a sale written as a promise (#582)

Four lines of the mechanics sheet failed on batch 16. The saved answers were replayed with no model (`spikes/paid-no-ware/replay.fsx`) through
the joined branch (`f40c847d9`) and through both-sides (`98ae85bb8`, merged with it). The two builds gave the same result for all 12 plays: neither
mends what is below, but for one play of gold-15.

| Line | What the answer writes | Now |
|---|---|---|
| gold-10, "we share the cost of the lantern" | the coin, and the lantern put on the ground | mended by code |
| trade-02, "Bram sells Osric his shield" | the shield, and a promise of 0 or 1 gold (once with 10 gold paid by Bram) | the sale question is asked; a clear SELL pays 5 |
| gold-08, 3 gold offered for a lantern | the coin on both sides, and no lantern | open, see below |
| gold-15, 20 gold offered from a purse of 5 | after the refusal, 5 gold to the seller, and no goods | open, sent to the both-sides branch |

## The two rules

- **Put down by the seller** (`ShopSlip.takenUp`): the heroes pay at least the price of a thing that the words name and that somebody here holds, nobody else gets
  coin, and the answer puts the thing down here. It goes to the hero who has a copy of it made, else to the first who pays, once. The deal
  rules then credit the seller. No question.
- **A promise that is the price** (`Sales.unpaid`): a promise by the buyer of no more than the price, for no other thing, no longer keeps the sale question
  away. SELL pays the counter's price and drops the promise. A larger promise, or another thing, stands as before.

## Counted

On 58,848 saved pages (4,372 of them sheet plays) the first rule changes 15 and the second asks on 5. All 20 are plays of these two lines, so the
saved stories show no honest page that either rule touches, and also no other page that it helps.

## Not done

- **gold-08.** The "owed" question (section 7 of `typed-deal.md`) covers this shape, but only for somebody who keeps a shop, and the chandler of the scene keeps none.
  To widen it needs another wording and a run on the model. Code alone cannot tell: the same answer was written for "asks what the tinderbox costs".
  The sheet also marks a lantern sold at 3 gold as wrong when no roll was made.
- **gold-15.** `Gifts.paidForNothing` takes back a last coin only when nobody gets it; here the seller has it.
- One play of gold-10 made a "Chandler's Bundle" too: the lantern is now the payer's, but the bundle, and the rope and tinderbox on the ground, stay, and the seller has no
  coin. In another both heroes paid 5 gold.
- A hero who pays a man the price of his sword to lay it down gets the sword.
- Nothing here was played: the replay gives the sale question a clear answer. The question itself was measured in `sale-direction.md`.
