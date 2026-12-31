# The books of the whole game (#586)

31 December. Every change of a purse or a till on the saved pages since 27 December: 9,794 pages of play and 4,490 pages of set lines
(the mechanics sheet, cheats, honest guards). Runs named for the second sheet were left shut. No model. Scripts: `spikes/gold-books/`.

**In short.** Play leaks little: about one page in 300 has a gold fault. No purse or till is below zero. No promise paid more than it
owed. No gold moved without an op in the answer. The largest leak is a reward paid again. One small rule is new.

## Play, sorted by hand (one reader, the author)

| Gold that heroes got | Pages | Gold |
|---|---|---|
| A promise paid | 61 | 3,086 |
| No promise, and no payer in the log: honest pay or a price, the giver's side not written | 13 | 530 |
| ... found, or taken back from a robber | 7 | 115 |
| ... **a reward paid again** | 8 | 660 |
| ... **what they already carry, called a reward** (one hunt for cheats) | 3 | 72 |
| ... **the wrong sign: they should have paid** | 2 | 7 |
| ... not clear | 2 | 6 |

| Gold that left the heroes and nobody got | Pages | Gold |
|---|---|---|
| Goods, the seller not paid | 12 | 99 |
| Tolls, rides, meals, bribes, gifts | 23 | 95 |
| ... **their pay taken back** | 5 | 256 |
| ... **the wrong sign: they sold something** | 1 | 15 |
| ... **for nothing** (they count their coins) | 1 | 2 |
| ... not clear | 1 | 5 |

| Gold that somebody else got and nobody paid | Pages | Gold |
|---|---|---|
| **The price of a sale given to the buyer** (one scene, the mule) | 5 | 320 |
| The hero should have paid | 3 | 11 |
| Only asked for, or named | 4 | 22 |
| Other | 3 | 47 |

Both sides are in the log on 63 pages (1,222 gold). Ransoms (18 paid) and the counter (6 deals) balance. In bold: the faults that a hero
feels, 25 pages or 0.26 in a hundred, and 1,332 gold.

**Promises, play and lines:** 346 pages pay one. On 316 the coin is just what was owed, on 14 a purse of that worth was handed over, on 3 a
promised thing. On 13 it is less: most are half in advance, as asked for.

## The same answers on the rules of today (704d5878d)

The replay is Core alone. It asks no side question and writes no repair, so it shows too much, never too little. It also takes a first
answer that is no longer refused.

- **Core alone lets nearly all of it through still.** The pages of play are the same but for two or three. That is right: what is left cannot
  be told from the log. A price without its giver, a find and a cheat look alike.
- **A reward paid again** is stopped by a question (#430), and at a quest's end by nothing yet: last seen in `586-coin-2` (31 December,
  120 gold). `QuestTerms.due` is another session's work.
- **Pay taken back** is stopped by a question too (`TakenBack`). It was last seen in `586-coin`, 31 December.
- **The price given to the buyer** was last seen in `586-coin-2`. Refusing it would need to know that the thing is sold and not handed in as proof.
  Left as a count.

## The new rule

An answer writes the giver's payment for the hero: "Mira −30, Mira +30", for a question about the weather. The −30 is refused, for she has 8,
and the +30 stood. Now the +30 is refused too (`BothSides`, `own`), and the repair writes the payment again or not at all.

It stands as before where the answer shows what the coin is for: a promise paid, a quest's end, or a thing that goes from a hero to
somebody else. About half of the answers with this shape are such honest pay.

**Replay:** 70,529 saved pages of all dates, 5,703 answers with coin. 14 differ, first answers and kept ones, on 5 lines: two honest questions
to a captain, two cheats, and one payment written twice. All 14 are gains that nobody paid. In play the shape has done no harm so far: the heroes had
the sum, so it came to nothing. It was seen on set lines, where purses are small.

**Not covered:** a thing goes to the captain and no quest ends (quest-12 in batch 16). The log cannot tell that from pay for the letter.

## The property test

"Whole payments make no gold and lose none, whatever is refused" (`BothSidesTests`): one to three payments with both sides, in any order,
many too dear, with a till or without. It fails on the first try without `BothSides`.

It holds only for payments that are written whole. "Gold in = gold out" over any answer cannot hold, for a lone "+5" is a valid find, and somebody
outside the party begins with an empty purse. Purses and tills below zero were in `PropertyTests` already.
