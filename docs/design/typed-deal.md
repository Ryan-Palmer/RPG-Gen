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
- Its very price is paid and no thing is written: the thing that the words ask for comes.
- What is paid for is put down "here": it is the first payer's.
- "Buys the potion and hands it to Bram" hands over the hero's tools: the potion goes on, and the tools stay.

## 6. Played (30 December, eval mode)

| Run | Lines | Right |
|---|---|---|
| Before (`sheet-0` to `-4`, `sheet-floor`) | faults 6, 7, 8, 11, 21, 28 | wrong in nearly every pass |
| `20261230-102714-586-last` | 15 lines of the sheet, three times | 40 of 45 |

The five misses were five lines in one pass each. Three of them (gold-10, trade-05, trade-14) had causes in code and got the last
rules above; then gold-10 and trade-14 were right in 6 of 6 (`586-final-2`) and trade-05 in 3 of 3 (`586-final`). The coin question: 19 of 19 own lines. The refused pages read well: the purse is short, and the goods stay on the counter.

**What it does not do.**
- A thing told only by its look ("that red bottle"), when the Resolver writes the coin alone: the coin is gone and no thing comes.
- "One of everything she has": the Resolver reads a theft, or people who sell nothing.
- An asked price that becomes a promise or a sale (faults 27 and 12, #490), and a debt on the slate that becomes a quest (trade-08).
- The sale question says SELL to "asks what it would fetch". It is asked only when the thing has left the hero's hands for nothing.
