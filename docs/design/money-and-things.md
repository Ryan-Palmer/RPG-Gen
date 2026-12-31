# Money and things: all the rules as one turn (30 December)

Twelve tickets each put a rule on gold and things (#430, #490, #585, #586, #587, #597, #601, #602, #603, #606, #611, #612), on top of older
ones. This is the order in which one page runs them, what each may do to the next, and what is left. **Before you add a rule, find its row.**

The scenes in `tests/RPGGen.Engine.Tests/MoneyAsOneTests.fs` play the whole Resolver step with no model: the answer and each side question's word are
written in the scene. Add a scene there for a new rule.

## The order

"Asks" is one closed question; with no clear answer the Resolver's ops stand, unless the row says otherwise.

| | Step (where) | What it does to gold and things |
|---|---|---|
| **Before the answer** | | |
| 1 | Only a price? (`OnlyAsksStep`, #490) | Asks, of the one whom a roll tries to sway, else whom the reader found. The page then holds no deal (row 4) |
| 2 | Does the person agree? (`AskPerson`, #261, #263, #379) | A no, or a gift that only the player tells, goes to the rules (row 30) |
| 3 | The dice (`Mechanics`) | A won bargaining roll frees the price. Potions drunk and arms thrown are moved by code |
| **The answer, before the rules see it** (`Resolve.settleAll`) | | |
| 4 | `OnlyAsks.withoutDeal` (#490) | Takes the deal out, first, so nothing below reads it as one; also coin for a hero that is just the seller's price |
| 5 | `TermsStep.settle` (#587, #602) | Asks if the quest's thing is handed over: it stays, or it goes though the answer forgot. Drops a heal by nothing (`FirstAid`) |
| 6 | `CountAsGold` (#611) | Drops gold that is a number of things. Before row 21, which is asked only where no gold moves |
| 7 | `PricedPromiseStep` (#287) | Asks if a promise is a price: dropped |
| 8 | `CareStep` (#585) | Asks if care was wanted |
| 9 | `judgeDeal` (#328) | After a deal at the counter: asks if the words only act it out |
| 10 | `Payments.fill` (#270) | `KeepPromise` becomes `PayPromise`, with the sum from the log. Then `Care.once` (#250) drops the price of care written a second time |
| 11 | Quest check, `HandIn.oneSum` (#347, #350) | A goal not met stays open. One reward written whole for each hero is shared |
| 12 | `judgeUnnamed` (#280, #586, #601) | Asks of each hero's thing that leaves and is not named. One in use stays on a doubt. Before the sale checks: a stray hides their shape |
| 13 | `ShopSlip.without`, `idle`, `dropShown`, `theirOwn` (#586, #601) | What a stray leaves behind: its coin, and things only laid on the counter |
| 14 | Coin check (`CoinKept`, #586) | Asks if a lone charge is kept after all. Before row 15: coin that is kept buys nothing |
| 15 | `judgeOwed` (#586) | Asks if the words buy what is paid for and not received: they get it |
| 16 | `judgeCoinTaken` (#586) | Asks who has coin that nobody got |
| 17 | `judgeSale`, `judgeUnpaid` (#274, #282, #586) | Asks if it is a sale: the coin is turned round, or the counter's price is paid |
| 18 | `QuestTerms.unpaid` (#587) | No pay for a quest's thing that row 5 kept |
| 19 | `HandedStep` (#449) | Asks who has a new thing |
| 20 | `judgeTrade` (#586) | Asks if a hero's thing goes towards the goods. Used in row 25 |
| 21 | `ManyStep` (#582) | Asks how many of a pile go. Used in row 32 |
| **Jobs** (`Resolve.judgedJobs`) | | |
| 22 | `JobEnd`, `JobDone`, `JobPaid` (#334, #612) | Code ends a job and writes its pay. Coin found beside it stays |
| 23 | Paid before? Potion wanted? Gold spent? (#430, #585, #603) | Three questions. Their answers are reasons for rows 27 and 28 |
| **The deal** (`Resolve.attemptWith`) | | |
| 24 | `LetGo.dropUntold`, `BetweenHeroes.dropUntold` (#284, #457) | A hero's thing that neither the words nor the page tells of stays. To somebody dead, helpless or beaten it goes only by words for that thing (#620) |
| 25 | `TypedDeal.settle` (#586) | A purchase, with a trade-in, is settled whole at the counter's price, or not at all |
| 26 | else `Rulings.fixPrices` (#133), then `Sales.capped` (#329) | A lone price put right; a sale brought down. Then `Rulings.dropTended` (#606): no heal beside care for the same wound |
| **The rules** (`Decide.applyInOrder`: again from the start after each refusal) | | |
| 27 | `Rewards.unfinished`, `JobAdvance`, `JobClosed`, `PaidAgain` (#503, #334, #430) | Pay for what is not done, or was paid before |
| 28 | `PotionKept`, `TakenBack` (#585, #538, #603) | A potion nobody wanted; new gold taken back |
| 29 | `Promises.duplicates` (#251) | The same payment twice |
| 30 | `Gifts.unearned` (#261) | What the person did not give |
| 31 | `TreasureCoin`, `FoundTwice`, `Rewards.repeated`, `PageLimit`, `Gifts.paidForNothing` (#353, #411, #350, #271, #312, #465) | One treasure or thing written twice; more than a page may give; coin for a refused thing |
| **After the rules** | | |
| 31b | `PageLimit.lowered` (#312), `takingThings` (#424), `Rewards.kept` (#350), `Companions.givenForGood` (#324) | A reward brought down to the limit; a thing only made is taken instead; the reward kept as a promise paid; what a companion sold is no loan |
| 32 | `OneThing`, `OneOfMany.divide` (#545, #582) | One thing made twice; the part of a pile (this second not on a page with a deal) |
| 33 | `TypedDeal.after`, `Sales.shopAfter`, `Potions.poured` (#328, #530) | Stock, shelf and till; the potion used up |
| 34 | `QuestTerms.due` | A quest ends done: what is left of the asker's one open promise of coin is paid, shared as a job's pay, less the coin and treasure given on this page and on earlier ones where the asker was there. Only a promise that shares a word with the quest, within the goal's sum; one made on that page only when it is the sum the goal names. Not while a hero still has a thing that the goal names, after a lost lie, where the player's words turn pay down, or the asker is away, dead or hostile |

One order is not Core's but the reason most rows are where they are: **a question about one stray thing or coin comes before any rule that reads the whole
answer as a deal**, because one stray line makes a plain deal unreadable.

## What the scenes found

| Fault | Which rule did it to which | Mend |
|---|---|---|
| A purchase or a sale beside anything else (a reward, a tip, a robber): the shopkeeper's gold went to or came from their own purse, and the till stood still. A sale for more than that purse holds was half refused: the hero had the gold, nobody paid it, and the page was written again | Rows 25 and 26 leave a mixed page alone, and only row 33 knew the till | A shopkeeper's `ChangeGold` is always the till's (`Decide`), and what the till does not hold comes out of their purse |
| "Mira sells the silver candlestick": no gold, for a quest asks for a silver *locket* | The quest's "delivery, not a sale" let any thing through that shares a word with a goal, whoever took it | `QuestPaid.isAwaited`: words of the goal that mean another thing do not count |
| The quest's locket sold at the shop: gold from nowhere, or the locket gone for nothing | The same | As at the counter: they do not buy it, and the page says so. Only when the goal has it *brought* to somebody else ("Bring Marta the locket"): "the locket that Rook stole" may be the shopkeeper's own quest |
| The locket handed to Marta and a mace bought on one page: a mace of 5 gold cost 12 | Any thing that leaves a hero may be part of the price, so row 26 stood still | `TypedDeal.mayBePrice`: not what a quest has them bring to that very person, who sells nothing |
| A shopkeeper's gold beside a job's open pay would count as that pay, now that it comes from the till | The first mend, and `JobCoin`, which knew purses only | `JobCoin.ofPage` counts a till that went down as a purse |

| A sale that the quest itself orders was refused: "Sell the silver locket and bring Marta the money" | The mend above: any thing in such a goal counted as brought to Marta | What the goal has them *bring* must be the thing, or "it". Else the shop buys: a false refusal costs more than a miss |
| Care for a gold, and a torch for a gold: the torch was free, and the till had a gold from nowhere | `Care.once` took the second charge for the first one written twice | It stays if somebody else gains that sum and no other charge pays it |
| A mace and a toll in one charge of 15: the hero paid 5, and the robber still had 10 | Row 26 put the whole charge right as the mace's price | It leaves a charge that also pays somebody else (`fixPrices`) |

The last three came from an outside reader of the first mends (31 December).

Each failed as a test first. In all the other scenes every purse, the till and every thing came out right.

**By design, and easy to take for a fault:** a kept promise is paid from outside the promiser's purse (`Decide`), except a companion's. The same reward
written as plain coin does leave the purse, or a shopkeeper's till. The price of care (`TendWound`) goes to the healer's purse, a shopkeeper's too. A price that the words name may stand a little under the list (8 gold for 10).

**Row 34** (31 December, "I did the job and was not paid"): replayed with no model, it pays on the sheet's three pages of that kind (quest-01, quest-09 and one of #587's lines) and on one more, where the thing was handed over against the words and only half the sum came: the rest is paid; of 87 saved story pages with a quest done, on 7. On some of those the asker's own words put the pay off, and code's line, added after them, says it is paid. Missed still: a goal that does not name the asker, an asker who has joined the party, a refusal
in words that the list does not have, and pay lost to an unrelated find on a page where the asker was. A giver who
gave coin for something else beside them has that taken off too.

## Rules that cover the same case

Nothing was proven dead: every public function of these modules is called in play, but for two that evals read (`JobClosed.isRefusal`, `Denials.isDenial`). One rule was written twice ("a quest asks for it", in `Sales` and
`PayerGear`) and is now one.

| Could be one | Now | Gain | Cost |
|---|---|---|---|
| **Where does the hero's coin go?** | Rows 14 and 16: two questions about one lone charge | One question fewer on such a page | New wording and a blind set |
| **Why does this thing leave?** | Rows 12, 17 and 20: gear, sold, sale, unpaid sale and trade-in, five questions on one handover, each asked where the last one's shape fails | The largest: `PayerGear`, `Sales.asked`, `Sales.unpaid`, `Pay` and `ShopSlip.stray` share one reading (KEEP, GIFT, SELL, TRADE, WORK) | The largest too: five measured questions and their sets fall, and one with five answers is weaker |
| **The same pay twice** | `PaidAgain`, `JobClosed`, `Promises.duplicates`, `Promises.justPaid`, `Rewards.repeated` | One list of what each person has paid, and for what, read from the log | Rewards, jobs and promises are three records. They would have to become one first |
| **Rows 25 and 26** | `TypedDeal`, `fixPrices` and `capped` each set a price | `fixPrices` could go if `TypedDeal` could read a mixed page | `TypedDeal` must first tell the deal's lines from the others |
| **Care once** | `Care.once` and `Rulings.dropTended` | A few lines | Small: the second needs to know if the care was refused |

If one is taken up, take the fourth: it also closes the first two gaps below, and needs no question.

## Left

- On a mixed page the shop's stock does not go down, and a thing sold does not go on the shelf.
- On a mixed page the price is put right only for a hero who pays once, and when the player's words name no sum.
- The quest's thing traded in for goods at a shop, or sold on a page that also buys something, still goes. Only a plain sale of it is refused.
- One charge that pays for goods and for something else keeps the Resolver's price for the goods.
- A goal that names the thing after somebody's bringing verb in another way ("Marta wants her locket back") is not read as brought to her, so the shop buys it.
- With no clear answer to the sale question, a sale written backwards charges the hero, and one with no coin pays nothing (`sale-direction.md`).
