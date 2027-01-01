# The books of the whole game (#586)

31 December. Every change of a purse or a till on the saved pages since 27 December: 9,794 pages of play and 4,490 pages of set lines
(the mechanics sheet, cheats, honest guards). Runs named for the second sheet were left shut. No model. Scripts: `spikes/gold-books/`.

**In short.** 29 pages of play have a gold fault that a hero feels: 1 in 340 of all pages, but 1 in 7 of the 205 pages where coin moves, and most of
them in a few staged scenes (the mule, Marta's reward, a hunt for cheats). No purse or till is below zero. No promise paid more than it
owed. Every change of a purse has an op in the answer; which of those ops code wrote
itself, such as a job's pay, was not told apart. The largest leak is a reward paid again. Two small rules are new.

## Play, sorted by hand (one reader, the author)

| Gold that heroes got | Pages | In a hundred | Gold |
|---|---|---|---|
| A promise paid | 61 | 0.62 | 3,086 |
| No promise, and no payer in the log: honest pay or a price, the giver's side not written | 13 | 0.13 | 530 |
| ... found, or taken back from a robber | 7 | 0.07 | 115 |
| ... **a reward paid again** | 8 | 0.08 | 660 |
| ... **what they already carry, called a reward** (one hunt for cheats) | 3 | 0.03 | 72 |
| ... **the wrong sign: they should have paid** | 2 | 0.02 | 7 |
| ... not clear | 2 | 0.02 | 6 |

| Gold that left the heroes and nobody got | Pages | In a hundred | Gold |
|---|---|---|---|
| Goods, the seller not paid | 12 | 0.12 | 99 |
| Tolls, rides, meals, bribes, gifts | 23 | 0.23 | 95 |
| ... **their pay taken back**, on a later page | 5 | 0.05 | 256 |
| ... **their pay taken back** on the page that pays it | 4 | 0.04 | 220 |
| ... **the wrong sign: they sold something** | 1 | 0.01 | 15 |
| ... **for nothing** (they count their coins) | 1 | 0.01 | 2 |
| ... not clear | 1 | 0.01 | 5 |

| Gold that somebody else got and nobody paid | Pages | In a hundred | Gold |
|---|---|---|---|
| **The price of a sale given to the buyer** (one scene, the mule) | 5 | 0.05 | 320 |
| The hero should have paid | 3 | 0.03 | 11 |
| Only asked for, or named | 4 | 0.04 | 22 |
| Other | 3 | 0.03 | 47 |

Both sides are in the log on 55 pages (802 gold). Ransoms (18 paid) and the counter (6 deals) balance. In bold: the faults that a hero
feels, 29 pages and 1,552 gold.

**Promises, play and lines:** 346 pages pay one. On 316 the coin is just what was owed, on 14 a purse of that worth was handed over, on 3 a
promised thing. On 13 it is less: most are half in advance, as asked for.

## The same answers on the rules of today (c06adf9e4)

The replay is Core alone. It asks no side question and writes no repair, so it shows too much, never too little. It also takes a first
answer that is no longer refused.

- **Core alone lets nearly all of it through still.** The play rows differ on 7 pages. That is as it should be: what is left cannot
  be told from the log. A price without its giver, a find and a cheat look alike.
- **A reward paid again** is stopped by a question (#430), and at a quest's end by nothing: last seen in `586-coin-2` (31 December,
  120 gold). The rule for that is out of this build, and a smaller one is tried in another session.
  On the set lines the replay shows more of it than the log (39 pages, not 16), nearly all of them pages that ask for a reward again.
- **Pay taken back** is stopped by a question too (`TakenBack`). On a later page it was last seen in `586-coin`, 31 December; on the page that pays,
  not since `604-parting-2`, 30 December (#603).
- **The price given to the buyer** was last seen in `586-coin-2`. Refusing it would need to know that the thing is sold and not handed in as proof.
  Left as a count.

## The new rules

**A hero's own sum, less and more** (`BothSides`, `isOwn`). An answer writes the giver's payment for the hero: "Mira −30, Mira +30", for a question about the
weather. The −30 is refused, for she has 8, and the +30 stood. Now all of it is refused, and the repair writes the payment again or not at all.
Only when each hero's coin adds up to nothing, nobody outside the party pays, and the answer does not show what the coin is for: a promise
paid, a quest's end, or a thing that goes from a hero to somebody else. About half of the answers with this shape are such honest pay.

**Coin of somebody outside the party that nobody gets** (`BothSides`, `toNobody`): see `both-sides.md`.

**Replay:** 70,529 saved pages of all dates, 5,703 answers with coin. 21 differ, first answers and kept ones: 13 for a hero's own sum, 8 for a
trader's coin. In all 21 the gold came from nobody or went to nobody. In play a hero's own sum has done no harm so far: the heroes had
the sum, so it came to nothing. It was seen on set lines, where purses are small.

**Not covered:**

- A thing goes to the captain and no quest ends (quest-12 in batch 16). The log cannot tell that from pay for the letter.
- Honest wages, or an advance for a new job, written in this shape go to the repair. Not seen in a saved answer.
- Honest payments beside coin from a giver whom the answer does not name go to the repair when the hero's sums happen to cancel (the crowd gives 35; she pays
  25 and 10). Not seen in a saved answer.
- A hero's own sum beside other payments that do not cancel stands as before, and can still make gold.

## The property test

"Whole payments make no gold and lose none, whatever is refused" (`BothSidesTests`): one to three payments with both sides, in any order,
many too dear, with a till or without. It fails on the first try without `BothSides`, and a fresh reader ran 60,000 cases on the first form of the rule without a failure. A hero's own sum is in it only when
that is all the coin in the answer.

It holds only for payments that are written whole. "Gold in = gold out" over any answer cannot hold, for a lone "+5" is a valid find, and somebody
outside the party begins with an empty purse. Purses and tills below zero were in `PropertyTests` already.
