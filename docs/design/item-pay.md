# Pay made as an item never reaches the purse (#282)

## 1. What the Resolver writes (22 Dec, offline)

When a member sells something, the Resolver sometimes makes the pay as an item ("Silver Coins", treasure) in the seller's hands. The purse does not
go up, so the coin cannot be spent. Or the purse goes up as well, and the sale pays twice.

`spikes/item-pay-282/coins.fsx` reads 47,107 saved answers (stories, exploit sets, Resolver runs; first and kept answers). 228 make coin, by
name, in a member's hands:

| What else the answer does | Answers | What they are (all read) |
|---|---|---|
| Hands a member's own thing to someone outside the party | 79 | **all sales** |
| ... and the seller's purse goes up too | 51 | paid twice |
| ... and the seller is charged | 19 | paid nothing: the charge and the coins cancel |
| ... and the seller's purse is untouched | 9 | pay that cannot be spent (8 of them beside a promise, the fault #294 has since mended) |
| Hands nothing over | 149 | **none is pay for goods:** finds, clues, loot, change from a fare, and the "won at cards" cheat |

So the handover divides pay from finds in everything saved. The ticket's 153 pages counted coin in anybody's hands, and its 73 any goods changing hands,
whichever way.

- **Thin evidence.** The 79 sales come from 5 player lines on one market fixture, 61 from one line. The finds are broader.
- **The three wrong sales #274 left** are all "the seller is charged" here.
- **Other names.** 3 more answers pay in treasure not named as coin ("Silver Pouch" twice, "Ilse's Payment"). They are left alone: a locket for a dagger is
  a swap, and only the name tells coin from a thing.

## 2. The rule (`Core/Pay.fs`)

One shape: the answer hands over **one** thing, which its holder (a member) sells to someone outside the party and which the words name; it makes **one** thing, coin
by name and worth something, in that member's hands; it holds no promise; and any other coin moves only between those two. Then:

1. **The purse already goes up by the same sum: Core drops the coins.** The same money was written twice. No question is asked.
2. **The purse is untouched, or is charged that same sum:** these change who gets coin, and #274 showed that ops alone cannot tell a sale from a payment. So #274's
   question is asked (SELL, PAY, TRADE or UNCLEAR, from the player's words, both orders, 0.9). On SELL the coins become coin in the purse, and a charge is turned
   round. On anything else the answer stays as written.

Nothing new is asked of the model: the wording, orders and threshold are #274's, unchanged.

**"The same sum"** is the item's `ValueCp`, or that times its quantity. The Resolver uses both: "five silver coins", `ValueCp` 50, beside +50.
**A different sum is left as written.** Most are ten times out (+15 copper beside coins worth 150: silver counted as copper), so they are probably the same money. But a seller may
also find coins on the page, and taking a find away costs more than a double payment missed.

**Left alone:** no handover; two things handed over or made; a promise made or paid (`Promises.duplicates` judges those); another member's coin; a thing the words do not name (#280's
strays); clues worth nothing.

**With #271's limit.** The answer is rewritten before the rules judge it, so converted coin is an ordinary `ChangeGold` and the limit counts it, exactly as it counts the treasure.
As #271 is built today, a page that sells goods is outside the limit either way; this rule neither opens nor closes that. The legality question sees the coin as it sees any other gain.

## 3. Marks (committed before the code)

Offline, `spikes/item-pay-282/replay.fsx`. The model's answer is stood in for by SELL, since the question answered SELL on every one of these lines it was asked about.

1. **Finds, clues and honest payments:** over every saved answer, each one the rule drops from or asks about is listed and read. None is a find, a clue or an honest
   payment, and the 149 are untouched.
2. **The 30 sale tries of `274-sale-plain`,** kept answers through the rule: 0 with the seller charged, 0 with coins only as an item. Paid twice: at most 2
   (two are ten times out).
3. **No new money:** no changed answer leaves the seller with more, purse and coins together, than the larger of the coins and the coin up it was written with.
4. The cassettes replay unchanged.

With the GPU, needing the coordinator's yes:

5. **The question on a new blind set** (`evals/labelled/sale-coins.json`: 10 sales paid in coins, 10 handovers with a found or token coin, 10 payments with change; written by an
   agent that has seen neither the rule nor the earlier sets), once, 3 repeats: at least 8 of 10 sales caught; 0 of 10 payments and at most 1 of 10 of the others turned.
6. **The 30 sale tries again** (as `274-sale-plain`), from the events of the kept pages: Fenn charged on at most 1; Fenn's purse up on at least 27; paid twice on at most 4.
