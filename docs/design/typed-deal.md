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
the heroes who pay. **When it is not sure, the Resolver's answer stands.** Then:

1. **The goods are the trader's.** A made thing is one of theirs, or of their stock, when it has the same name, else the same SRD key.
   A shorter name ("potion") counts only when the price list does not know it and one thing alone fits.
2. **The price is the counter's:** the list price, less half the list price of what is traded in. A sum that the player named (also in
   words that code cannot read), that the last two pages told, or that a won roll brought about, stands. A price "each" holds only
   for things that cost the same.
3. **Two payers:** the others pay what is written, and one pays the rest, if only one of them can. When each is charged the whole
   price, they pay it once, in like parts.
4. **All or nothing.** When a purse is short, no thing and no coin moves, and the beat says so. When the words name nobody who pays,
   the party pays together first, as at the counter.
5. **How many:** of a stack, as many as the coin pays for. Two equal orders are two things, unless the coin pays for one.
6. **A swap** in a shop is settled though no coin is written. A thing without a list price is not taken for nothing: no rule then.
7. A shop's till and stock change as they do at the counter. Anybody else's coin goes to their purse.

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

## 5. The review, and what was taken out (30 December)

The first build (a0c7f22f2) had about 280 lines more, each for one slip of the Resolver seen in a replay: the buyer who gets the coin,
the hero's own thing written for the bought one, a thing put down "here", a thing passed on, the smith's own sword sold to him, coin
alone for a dear thing. Each knew its case by a list of words. A review found that they break honest play: "pays Hesper to sharpen his
battleaxe" was refused, a reward was dropped with its quest, "I ask Jorn to pay" charged the hero. They are out, with their tests
turned round (`TypedDealTests`, "a right answer stands"). Also mended: names ("Healer's Kit" gave a climber's kit), a price agreed on
an earlier page that another ware also costs, two equal orders, a stack priced whole, a trade-in without a price, a swap without coin.

## 6. Played

**Before the cut** (`20261230-102714-586-last`): 40 of 45 turns right, 15 lines of the sheet three times. **After it: not played yet.**
These lines can fall back: gold-10, trade-02, trade-07, trade-14 and the slips of section 5. The coin question is not changed: 19 of 19
own lines.

**What it does not do.**
- Coin paid for a thing that never comes ("that red bottle"). Next, with one closed question.
- A sale of the buyer's own thing (fault 40), and coin alone for a thing too dear (fault 8, second line).
- "One of everything she has": the Resolver reads a theft, or people who sell nothing.
- An asked price that becomes a promise or a sale (faults 27 and 12, #490), and a debt on the slate that becomes a quest (trade-08).
- The sale question says SELL to "asks what it would fetch". It is asked only when the thing has left the hero's hands for nothing.
