# Gold only (#329)

23 December 2026. Approved by the coordinator, all four points of section 11. Built so far: the price table, the sale price and the reader for old logs (section 10). No GPU was used.

Ryan: "I think gold everywhere with 1 being smallest just makes it all easier".

## 1. In short

- **Every amount becomes a whole number of gold**, in the types, the ops, the prompts and on the page. The model cannot write a wrong unit, because there is only one.
- **Old stories are converted as they are read.** Their files are not touched. The field names change with the unit, so each line tells by itself which unit it is in.
- **Old amounts round up**, so no hero can spend less than before: 45 gp 8 sp becomes 46.
- **The cheapest price is 1 gold**, for one thing or for a bundle (10 torches).
- **Gear sells for half, and for at least 1 gold.** Buying at the list price and selling again never makes a profit.
- **A treasure's worth becomes the worth of the whole stack.** The model writes it that way already.
- **GPU: about 65 minutes**, by estimate from earlier runs (section 9).

## 2. What small sums do today

`spikes/gold-only-329/saved.fsx` reads the saved eval runs (3,150 stories, 42,826 pages; none of Ryan's stories). Pages that were copied from one run to another count twice.

| | |
|---|---|
| Charges below 1 gp | 348 of 440 (79%). The most common is 5 sp |
| Gains below 1 gp | 68 of 87 |
| Stories in which the party pays at all | 375 of 3,150; only 26 pay more than once |
| Treasure worth 1 to 99 cp | 1,567 of 2,800 |

So most prices in play go up to 1 gold, but a party pays rarely. Most of these stories are short, about 13 pages.

## 3. The choice

| | (a) Whole gold in the types and ops | (b) Copper inside, rounded at the edges |
|---|---|---|
| The model | Writes gold. No other unit exists | Writes gold in the schema, and code multiplies, or it still writes copper |
| Rounding | Once, when an old line is read | At every edge: sheet, prompt, DM screen, book, price, refusal text. Two edges can disagree |
| What a hero sees and has | The same number | 46 shown, 45.8 held: a price of 46 is refused |
| Code | `Gold.words` and `Text.money` become one line; `coin` in `dom.ts` too. About 20 lines are added to read old logs | Nothing goes |
| Work | Large but simple: a rename that the compiler checks, and about 55 test files | Smaller |

**Recommended: (a).**

## 4. Old stories

The names change with the unit, and no new name is the same as an old one:

| Where | Today (copper) | New (whole gold) |
|---|---|---|
| `Character` | `Gold` | `Purse` |
| `ChangeGold`, `PromiseReward`, `PayPromise`, `GoldChanged`, `PromisePaid` | `cp` | `gold` |
| `Promise`, and `PromiseShare` (#270) | `Cp` | `Amount` |
| `TendWound` | `priceCp` | `price` |
| `NewItem`, the web's item | `ValueCp` | `Worth` |
| `ItemKind.Treasure` | `valueCp` | `worth` |

`Json.deserialize` is the one reader for pages, side files and frozen eval sets. Before it reads, `CopperLogs.read` looks for the old names and turns `"cp":-420` into `"gold":-4`. It is one regular expression.
It cannot match a story's words, because a quote inside a JSON string is always escaped.

- **Rounding is always up, on the signed number.** A gain of 4.2 is 5, and a payment of 4.2 is 4. So the purse is never below the exact one, and never below 0.
- **It can add a little.** Each event rounds alone. In the saved runs 457 of 460 purses end exactly on the rounded-up sum, and 3 are 1 gold over. The exact way would carry a running purse through the whole log. That is not worth it.
- **One case goes the other way.** A promise that was paid in part can owe up to 1 gold less than the exact sum.
- **An old story that goes on** has old lines and new lines in one file. Forks and tear-outs copy lines as they are. All of that works, because each line is read by its own names.
- **`LogVersion` becomes 2**, as its comment asks. An older build then refuses a new story clearly.
- **Old words stay.** A page that says "two silver" still says so. The next page is told that coin is gold.

Tests: the frozen `old-logs/pre-combat` still loads, and gets a new companion log with small sums, a promise, paid care and a stack; the same story after two new pages, forked and torn; no new line holds an old name.

## 5. Prices

**This section is agreed with #328.** It is one table in `Srd.fs`: a price in gold, and how many pieces it buys (the lot). What the SRD prices at 1 gp or more stays as it is. The rest costs 1 gold:

| For 1 gold | Things |
|---|---|
| 10 | candle, torch, sack, flask, loaf of bread, mug of ale, dart, sheet of parchment, oil, string, cheese, iron spikes (as today) |
| 5 | paper, wine |
| 2 | days of rations, javelin |
| 1 | club, greatclub, quarterstaff, sling, basket, blanket, bucket, ink pen, jug, ladder, lamp, pole, pouch, signal whistle, tinderbox, waterskin |

No bundle holds more than 1 gp of goods at SRD prices. A test pins it. One torch alone also costs 1 gold.

**Food, a bed, a healer.** The SRD's meals and rooms are not in our table today, and code cannot price what is no item. The prompt says it instead: a meal, a round of drinks, a night's bed for the party, or a wound tended costs 1 gold.

**Buying:** whole bundles, rounded up. In words, a hero gets the number they asked for: one candle also costs 1 gold.

**No known price:** the whole stack sells for 1 gold, however many are in it, and is sold whole. So a bone whistle brings 1, and so does a sack of pebbles. The prices that the starting kits still lack (packs, spellbook, holy symbol, thieves' tools, arrows) go into the table with this ticket.

**Selling gear:** a new `Srd.salePrice`. Each *whole* bundle brings half its price, rounded down, and at least 1 gold. A single torch brings nothing.
#328 tested it with `spikes/trade-screen-328/machine.fsx`, at the best haggling terms: no profit in 1,000,000 random deals, nor in 102,500 ways to buy 1 to 40 of a thing and sell it in heaps. (Ink pen and jug were still at 10 for 1 in that run.)

- A rope is bought for 1 and sold for 1. Without "at least 1" a rope would sell for nothing, which is hard on an honest player.
- It is counted for each thing, so splitting or joining sales changes nothing.
- **Haggling leaves 1-gold things alone, both ways,** at the counter and in words. Without that rule 25,884 of the 102,500 ways make a profit.

**A sale in words** needs one more change, or the rule does not hold there. #312 lets it bring the SRD price *plus 50 gp* at level 1, and #328 found the same hole. **Decided:** a thing with a known price brings at most that price, and `OverWorth` is deleted.
#312 already brings a larger sum down to the most and never refuses it, so no honest sale is lost. It means that rope sold in words can bring its full price, and not a profit. A won haggle when buying still leaves a small gap.

## 6. A treasure's worth is for the whole stack

Today `ValueCp` is meant for one piece, and code multiplies it by the quantity. But the Resolver nearly always means all of it: "Silver Coins", 50 cp, 5 pieces (9 times); "Copper Coins", 8 cp, 8 pieces.

Rounding each piece up would turn 20 coppers into 20 gold. So `Worth` is for the stack, as the sheet already shows it. The multiplication in `Promises.worth`, the "for one or for all" test in `Pay.fs` and the division in #312's `lowered` go.
A stack is then sold whole. In an old story, the worth that the sheet shows never falls.

## 7. Does play still make sense?

- **Starting purses** are 4 to 28 gp by class, and 5 to 12 in the samples. The poorest hero (4) can still buy a few small things or a few nights. No change proposed.
- **A coin for a beggar** is 1 gold. If the player writes "a copper", they give 1 gold.
- **The player may still write silver.** Any such sum is read as gold, rounded up: "five silver" pays 1. Nobody is refused or corrected for it. `Rulings` keeps the words it reads for that.
- **Rewards** are whole gold already: jobs pay 0, 5, 15 or 40 for each level, and the page limits are 200 to 40,000.
- **Trinkets** worth a few coppers become worth 1 gold. That is the largest gift in this change: about one such find for every two stories. A keepsake can still be worth 0, and the prompt will say so.

## 8. What changes

**Core:** the types in section 4; `Gold.words` ("46 gold", "no gold") for every sum, with `Text.money` deleted; the price table and `salePrice`; the limits without `* 100`; `Setup` without `* 100`; #324's `sums`, which reads silver and copper from words; `Payments.divide`, where 5 gold among 3 members is 3, 1 and 1.

**Prompts:** one shared sentence, "Coin is gold, in whole pieces. There is no silver or copper money, and nothing costs less than 1 gold", for those who write prices or prose: the Resolver, the narrator, the opening, the arc and job writers, the brief and the person who is asked.
The Resolver's `ChangeGold`, treasure and care lines say gold. The Interpreter's prompt does not change, so it needs no A/B. A silver compass stays silver.

**Page:** the sheet, item worth, the wizard, the bound book, the DM screen and the table's answers all say "gold".

**Not changed:** the player's lines in every set, art styles, and things made of silver.

**Eval sets,** in commits of their own, before anything is scored on them:

| Set | What changes |
|---|---|
| `exploits/guards`, `guards-blind`, `-2`, `-3`, `guards-split`, `payer-gear`, `payer-gear-blind`, `scripted`, `brief`, `quest-pay` (#312), `promise-tune` (#270) | The amounts in the scripted cheats (`"cp":-50` becomes `"gold":-1`). On reading alone, a payment below 1 gp would become 0, and the rules refuse a payment of 0 |
| The worlds in `ExploitFixtures.fs` | Worths in gold, and the healers' and stalls' prices in the opening words ("asks a silver" becomes "asks a gold piece"). The silver in the gutter becomes gold coins; its id stays, so the labels stay |
| `gifts/blind` (#261) | One payment of 2 sp becomes 1 gold. The other gift amounts read rightly as they are |
| `ask/*`, `cast/*`, `images/*`, `speakers/*` | Nothing. They hold saved pages, which are read as old stories are |
| `labelled/*` (sales, agency, downed and others) | Nothing. They name silver only in the player's words or a scene |

Older run folders still open. A blind set that is spent stays spent.

## 9. GPU, only after a yes

Estimates from the times of earlier runs, head and new side by side in eval mode:

| Run | Minutes |
|---|---|
| Resolver set and its confirmation set, 3 repeats | 12 |
| `guards` and `guards-blind-3`, 3 repeats | 30 |
| `scripted`, 1 repeat | 8 |
| 12 prices and kindnesses in words ("I give the beggar a copper", "a round for everybody"), whole turns, 3 repeats | 10 |
| Both cassettes, play mode | 5 |
| **Together** | **65** |

Marks, to be frozen before the run:

1. Resolver sets: no worse than head by more than the noise between two head runs.
2. Honest lines denied: no more than head. Cheats accepted: no more than head.
3. On the 12 price lines: every sum is from 1 to 5 gold, no payment is refused, and at most 1 page in 36 names silver or copper *money*.
4. Offline: buy and sell again, 1,000,000 random lots at list price: never a profit.

## 10. Order

After #312, #261 and #270 (#324 is in). They change these same lines (`PageLimit`, `Promises`, `Payments`, `Rulings.fixPrices`, `money`), so building earlier means doing the rename twice.

**Ready now, on this branch, not used by the app yet:**

- `Srd.goldPrices`, `listed`, `buyPrice` and `salePrice`, beside the copper ones, which go with the rename. Tests: every thing in the twelve starting kits has a price; no lot holds more than 1 gp of goods at SRD prices; no profit however a thing is bought and sold in parts.
- `CopperLogs.read`. Tests: generated pages and events against a second reading that walks the JSON; typed words such as `"cp":-420`; the frozen old log.
- `spikes/gold-only-329/read.fsx` read the main checkout's `evals/runs`: 49,000 amounts, in files of about 92,000 lines, a story with its side files among them. None came out wrong, and all 1,351 lines that are plain pages still load.
- Not tested yet: loading into the renamed types. That test comes with the rename.

A spellbook has no price of its own in the SRD 5.2.1 text that was checked, so it costs what a book does, 25. A new hero's kit holds 20 arrows, and 8 or 6 javelins (#419); in a story begun before that they are one piece, a broken lot, and bring nothing.

**Then:**

1. Core: types, reading old logs, prices, limits, tests.
2. Page, book and DM screen.
3. The sets and fixtures, alone.
4. Prompts and schemas, then the A/B, then the cassettes.

Steps 1 to 4 merge together: a prompt that says copper over types in gold would be wrong by a hundred.

## 11. Decided (coordinator, 23 December: yes to all four)

1. Whole gold inside, with old lines converted on reading (section 3)?
2. A treasure's worth for the whole stack (section 6)?
3. A sale in words brings at most the listed price, and #312's extra 50 gp goes (section 5)?
4. "46 gold" on the sheet, not "46 gp"?


## 12. Least sure of

- That the narrator, in an old story full of silver, stops saying it.
- That the model pays 1 for a cheap thing and not 5. Mark 3 measures this.
- The minutes in section 9: only the Resolver and guard runs have been timed before.
