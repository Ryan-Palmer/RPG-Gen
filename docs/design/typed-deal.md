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

On both answers of a repaired page:

| Pages | Settled as written | Sum changed | Refused | Coin asked about |
|---|---|---|---|---|
| 69,449 story pages since 12 December | 0 | 0 | 0 | 92 (25 lines) |
| 7,017 saved pages of honest guards | 240, and 122 with only the thing changed | 61 (9 items) | 2 (1 item) | 142 (33 items) |

- The story pages say little about purchases: 98 of them have goods beside a charge, and most of those things have no known price.
- All changed guards go to the list price: 1 gold for a rope that was charged at 2, 5 for a lantern that was charged at 1 or 3.
- The refused guard had asked 10 gold of a purse of 6. The coin was refused and the goods were free before.

## 5. The slips that whole turns showed

The first turns on own lines (`spikes/deals-586/own.json`) showed slips that no saved page had. Each has a rule in code:

- The buyer gets the coin, or only the seller's side is written: the buyer pays.
- A hero's own thing is "handed" to that hero in place of the bought one: the one thing of the seller's that the words ask for is
  meant. "Her battleaxe" is not: it is there to be sharpened.
- Each of two is charged the whole price: they pay it once, as the words split it, else alike.
- The price told for another thing on the shelf is not agreed for this one, and a bargain won never raises a price.
- A sold thing is also made for the buyer: it is one thing.
- "Sells Osric the longsword off his own wall" hands over her shortsword: no deal (fault 40).
- Coin alone for a thing in the shop that costs more than the purse: not taken (fault 8, second line).
- A purse is short and the words name nobody who pays: the party pays together, as at the counter.
