# A deal in the player's words (#586)

Faults 6, 7, 8, 21 and 28 of the mechanics sheet, and 11. Written 30 December 2026.

## 1. The cause

The Resolver writes the goods and the coin of a deal as separate orders. Nothing ties them together:

- a thing traded in counts for nothing (6), and two daggers cost what one does (28);
- coin that the hero does not have is refused, and its goods stay (21);
- two who share a price of 5 pay 5 and 2 (11);
- a thing that the trader holds or stocks is made anew, a potion as treasure that heals nobody (7).

## 2. The rule for a purchase (`Core/TypedDeal.fs`, no model)

Code reads one deal from the orders: one person here, the goods that come from them, a hero's own named things that go to them, and
the heroes who pay. Then:

1. **The goods are the trader's.** A made thing that fits one of theirs is that thing. One that fits their stock gets its name and its
   SRD kind.
2. **The price is the counter's:** the list price, less half the list price of what is traded in. A sum that the player named, that the
   last two pages told, or that a won roll brought about, stands. A price "each" holds only for things that cost the same.
3. **Two payers:** the others pay what is written, and one pays the rest, if only one of them can.
4. **All or nothing.** When a purse is short, no thing and no coin moves, and the beat says so. This holds too when a thing has no
   known price.
5. A shop's till and stock change as they do at the counter. Anybody else's coin goes to their purse.

It stays out of fights, promises, rewards and quests. A thing without a known price leaves the answer as written, if the coin is there.
Treasure is for sale only in a shop: anybody else hands over a reward.

## 3. Two closed questions

- **A thing handed over for nothing** (`Sales.unpaid`): the sale question of #274, not changed. A clear SELL has code pay the
  counter's price. It is asked only when the buyer can pay.
- **Coin that goes nowhere** (`CoinKept`, 8): GONE, KEEP or UNCLEAR, from the player's words, only when a charge is the page's only
  trade. A clear KEEP drops the charge.

## 4. Counted without a model (`spikes/deals-586/count.fsx`)
