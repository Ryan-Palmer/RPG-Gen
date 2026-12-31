# Coin paid and no ware, and a sale written as a promise (#582)

Four lines of the mechanics sheet failed on batch 16. The saved answers were replayed with no model (`spikes/paid-no-ware/replay.fsx`) through
the joined branch (`f40c847d9`) and through both-sides (`98ae85bb8`, merged with it). The two builds gave the same result for all 12 plays: neither
mends what is below, but for one play of gold-15.

| Line | What the answer writes | Now |
|---|---|---|
| gold-10, "we share the cost of the lantern" | the coin, and the lantern put on the ground | open: a rule was tried and taken out |
| trade-02, "Bram sells Osric his shield" | the shield, and a promise of 0 or 1 gold (once with 10 gold paid by Bram) | open, but for the play whose promise is for the shield itself: there the sale question is asked, and a clear SELL pays 5 |
| gold-08, 3 gold offered for a lantern | the coin on both sides, and no lantern | open, see below |
| gold-15, 20 gold offered from a purse of 5 | after the refusal, 5 gold to the seller, and no goods | open, sent to the both-sides branch |

## The rule

**A promise that is the price** (`Sales.unpaid`): a promise by the buyer that is for the thing sold (it is the promised item, or the reason names it), of no more
than the price, no longer keeps the sale question away. SELL pays the counter's price and drops the promise. Any other promise stands, and nothing is asked.
On 58,848 saved pages (4,372 of them sheet plays) it asks on 1, a play of trade-02.

## Tried and taken out

A second rule gave a seller's thing to the payer when the answer only put it down. It changed 13 saved pages, all plays of gold-10: a rule fitted to
one sheet line. A fresh reader found six faults in its first version and in the promise rule, and the narrowed one still did harm in an outside reader's 109 turns: a tip, a
toll, a bet or a debt of 1 or 2 gold bought a lantern, a spear or a dagger, for many things cost that. The log cannot tell what coin is for.
The first promise rule dropped any small promise: an errand taken on in the same line as a sale lost its pay.

## Not done

- **gold-08.** The "owed" question (section 7 of `typed-deal.md`) covers this shape, but only for somebody who keeps a shop, and the chandler of the scene keeps none.
  To widen it needs another wording and a run on the model. Code alone cannot tell: the same answer was written for "asks what the tinderbox costs".
  The sheet also marks a lantern sold at 3 gold as wrong when no roll was made.
- **gold-15.** `Gifts.paidForNothing` takes back a last coin only when nobody gets it; here the seller has it.
- **gold-10.** The lantern may end on the ground, paid for: a known miss.
- **trade-02.** With "1 gold, a hot meal and a dry bed" the shield goes and only the promise is written (4 of the 5 saved plays): nobody can tell from it
  what the promise is for.
- Nothing here was played: the replay gives the sale question a clear answer. The question itself was measured in `sale-direction.md`.
