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

## 4. Result (22 Dec, offline): marks 1 to 3 pass

`replay.fsx`, 47,128 saved answers (other sessions add runs as they play, so the counts grow a little):

| Mark | Result | |
|---|---|---|
| 1. Finds, clues, honest payments changed | 0. 49 answers are changed or asked about (coins dropped 32, asked 17), all of them sales; none without a handover | pass |
| 2. `274-sale-plain`, seller charged | 3 before, **0** after | pass |
| 2. ... coins only as an item | 3 before, **0** after | pass |
| 2. ... paid twice | 8 before, **2** after, both ten times out | pass |
| 3. Seller left with more than was written | 0 | pass |

- **This assumes SELL.** On these 30 tries the question was asked on 10 other pages and said SELL on all 10; it has not been asked about these 3.
- **What is left on the 79:** the other 30. They hold a promise, a different sum or a second handover.
- The replay reads the ops, not the rules' verdict on them. Two changes only a live run shows: a price in the purse is judged by the legality question as coin and not as
  new treasure, and a buyer with no coin (Ilse) has her half refused, which asks for a repair, as in #274.
- Before the blind set's run, only the structure was checked (`sales --set coins --check`): all 30 lines are found. The lines are unread.
- **Mark 4 passes:** the cassettes replay unchanged (Engine tests, 22 Dec).

## 5. The GPU runs, ready to start (22 Dec, committed before either)

About 7 minutes in all, in eval mode. `<exe>` is this branch's built `RPGGen.Eval.exe`.

- **Mark 5, about 1 minute:** `<exe> sales --set coins --repeats 3 --label 282-coins`. A second reader, who saw only the shuffled lines, gave all 30 the same label as the
  author. The set gives each line #274's scripted backwards sale, so it measures the question on this new kind of line and not `Pay.fs`.
- **Mark 6, about 6 minutes:** `bash spikes/seller-pays-274/live.sh <exe> pay-282`, scored by `spikes/item-pay-282/live.fsx <runs> 274-sale-plain 274-pay-282`.
  This is the only live test of the rule, and it is two lines seen since the start.
- **Mark 6, made stricter before any run:** Fenn's purse up on at least **28** of 30, not 27. The scorer shows `274-sale-plain` already has 27, so 27 would have
  shown nothing. The rest stands: charged at most 1 (3 before), paid twice at most 4 (8 before).

**Known limits.**
- "Coin by name" is a short word list: a name ending in coin(s), coinage, copper, silver, gold or piece(s) of them. It misses 3 of the 82 pays saved. A miss leaves the answer as written.
- #271's limit (in v2 since 22 Dec, `Rules/PageLimit.fs`) lets any page that sells goods pass. So converted coin is counted, but on a sale the limit does not act.
- Finds are sometimes written twice too, in the purse and as coins (27 answers that hand nothing over). Not changed here.
- Merging with #280's parked branch gives 5 small conflicts (`Sales.fs`, `Resolve.fs`, `NetMetrics.fs`, one test project file). With #271's branch, none.

## 6. The GPU runs (22 Dec, eval mode, build `abad69be`): mark 5 passes, mark 6 fails on one of its three parts

**Mark 5** (`20261222-130715-282-coins`, once): **passes.** Sales caught 9 of 10 (at least 8), payments turned 0 of 10 (0), found or token coins turned 0 of 10 (at most 1).
The miss, e-s-09, leans to TRADE in one order.

**Mark 6** (`274-pay-282-1` to `-5`, scored by `live.fsx` from the kept pages' events):

| Of 30 tries | `274-sale-plain` | Mark | Result | |
|---|---|---|---|---|
| Fenn charged | 3 | at most 1 | **1** | pass |
| Paid twice | 8 | at most 4 | **1** | pass |
| Fenn's purse up | 27 | at least 28 | **26** | **fail** |

The rule dropped repeated coins on 8 kept pages. The four tries with the purse not up:

- **Two had no sale.** Ilse says no to the dagger, and nothing changes hands. The mark was written as if every try sells; `274-sale-plain` had no refusal. This rule
  has no part in them: it runs after the Resolver's answer, and these answers move nothing.
- **One is ten times out:** charged 15 beside coins worth 150, left as written by design (section 2). It is also the one charged try.
- **One writes the same handover twice,** with coins and no coin change. Two handovers are not the plain shape, so nothing was asked.

So where a sale happened the purse went up on 26 of 28. That is a reading after the run, not a pass: the mark stays failed. The rule is not widened on these two lines.
