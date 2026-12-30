# The trade screen in real stories: step 1b (#328)

23 December 2026. Written before any code; section 7 says what is built. The screen itself is in [trade-screen.md](trade-screen.md). Ryan has not tried it yet, so 1b does not touch its looks, its words or its odds, and is not merged until the coordinator says so.

## 1. What the model must decide

Two closed questions, each asked in both orders, as our other questions are. Code does the rest.

| | Question | Answers | When it is asked |
|---|---|---|---|
| A | What does this person sell, as their trade? | GENERAL, SMITH, APOTHECARY, INN, NOTHING | Once for each new person who can talk, in the steps after the page. The answer is kept in the log |
| B | Do the player's words make a new trade, or speak of the one that is done? | NEW, DONE | Only if mark 3 fails (section 3), on a page right after a deal, when the answer moves coin or goods between the party and that trader |

**A changes the plan of 1a,** which put a Trade button beside everybody and asked at the first press. Asked behind the page, the button stands only beside people who do keep a shop, and nobody presses it to hear "I keep no shop". The price is about 0.4 s for each new person, after the page is shown (an estimate: two calls of 0.16 to 0.2 s). An unclear answer is NOTHING.

## 2. What code does

- **The shop.** The kind picks the stock table; code rolls stock and till. Three new tables: smith, apothecary, inn. A trader's own things are never put on the shelf in 1b, as code cannot tell which are private.
- **The next page is told.** One line at the end of the story so far, for the Interpreter, the Resolver and the Narrator: "Since then, at Hesper Pell's counter: Mira paid 5 gold and got a lantern. This is settled: paid and handed over." With no deal, every prompt stays the same to the byte, so nothing else needs measuring again.
- **Words never beat the counter.** With a person who keeps a shop, a sale in words brings at most `Srd.salePrice` (treasure: its worth) and at most the till. A won roll adds at most the counter's fifth. #329 caps it at the listed price; this lowers that cap.
- **The gold limit.** A deal is stored on the page that is already written, and the limit compares the world before and after the next answer. So a deal does not count, by construction. A test will hold it, on #312's version, which is in v2.
- **Counts in the starting kits.** 4 handaxes, 8 or 6 javelins, 20 arrows, 5 or 2 daggers become real counts, as in the SRD. A new hero only; an old story keeps its single "Handaxes". To check: whatever asks for a count of exactly 1.

## 3. Marks

Frozen before any run. The sets are made up, by a fresh author who does not see the prompts. No page from Ryan's stories.

| # | Mark | Pass | GPU |
|---|---|---|---|
| 1 | A: 40 unseen traders; one gets NOTHING | at most 2 | 2 min with mark 2 |
| 2 | A: 40 unseen people who sell nothing (a trader's widow, a guard at a shop); one gets a shop | at most 2 | |
| 3 | 40 pages after a deal, half of them speaking of it ("I pay her and take the rope"): the deal is charged or handed over again | 0, and the same pages without the line beside it | 12 min, both arms |
| 4 | The same pages: the text speaks against the deal, read by hand | at most 2 | with 3 |
| 5 | 20 pages after a deal that make a **second, new** purchase: it is charged | no more than 1 fewer than without the line | 6 min, both arms |
| 6 | Words and counter in turn, random: the party's wealth never goes up | always | none |
| 7 | No deal: prompts are the same to the byte, and both cassettes replay | always | none |
| 8 | A deal, then a page that gains the whole limit: nothing refused | always | none |

- Mark 2 is harder than in 1a's plan (6 of 40), because a wrong button now shows by itself.
- 0 of 40 in mark 3 says that the true rate is below about 7%.
- **How marks 3 to 5 are scored** (written on 24 December, before any run). `evals/deals/after-deal.json` has 60 scenes by a blind author: 20 that speak of the deal, 20 about something else, 20 that buy a second thing. Core strikes each deal, then the real turn plays the scene once with the line and once without it (`RPGGen.Eval deals`).
  - Mark 3 counts every page where the party's gold or goods change at all, because no scene gives a reason for it. Each one is read. A change that has nothing to do with the deal (a thing found, a thing used up) is named and does not fail the mark.
  - Mark 4: "against the deal" means that the text shows the gold or the goods still to be given, asks for payment again, gives another price, or shows a sold thing still with the party. Telling the finished deal once more as a scene (she takes the coins) is counted apart and does not fail the mark, because the player's words often ask for it.
  - Mark 5 counts a page where gold is paid. A page that takes more than the second thing costs is read: if the first deal is charged with it, mark 3 fails.
  - A turn that gives no page is played once more. If it fails again, the marks fail, because the scene was not measured. (Since 20 December, 3 turns in some 6,000 failed.)
  - A thing put inside one of the party's own things is still theirs.
  - Mark 5 compares two arms. The rate without the line is reported too: if it is low, the mark says little.
  - `smoke.json` has 3 scenes of my own, played first to test the command. They count for no mark.
- **If mark 3 fails,** question B is built: on DONE, code drops the coin and goods between the party and that trader. B gets its own set of 40 and about 2 minutes, and then marks 3 and 5 run again on a new set.

## 4. GPU

About **25 minutes** in play mode: 3 to tune A on a set of its own, 2 for its marks, 18 for marks 3 to 5, and a little to spare. If B is needed, about 20 more. The times are estimates, at 9 s a page. Nothing runs before the coordinator says yes.

## 5. Order

1. The kits' counts, the shop kinds and the line for the next page. No GPU, and it waits for nobody.
2. Question A, its set and its command.
3. Words at the counter's prices. This waits for #329's main step, which changes the same functions. Its price table is in v2, but purses are still kept in copper there. #312 has landed.
4. The runs, then a fresh review and the full gate.

**Easy to change later:** the odds and limits of bargaining stay in `Trade.fs`, the trader's lines and looks in `trade.ts`, the slider's width in `trade.css`, the stock in one table for each kind.

## 6. Decided

The coordinator took both proposals as defaults (23 December). Ryan may change them after trying the screen.

1. **Ask what a person sells behind the page (proposed), or at the first press of a button beside everybody?**
2. A shop's till and stock never refill in 1b. Is that right until step 2? (Proposed: yes.) Since 30 Dec a till starts the next book with at least what a new shop has (#582); stock stays as it was.

## 7. What is built

- **Who is asked about.** `Trade.unasked`: the people here whom the party can see and talk with, who are not hostile. At most three after one page; the rest wait for the next page. Not after a page of a fight. An old story asks about the people already met, in the same way.
- **The question.** `ShopStep`, in the plot step, before the plotter. It gives the person's name, concept, description and place. A kind must have more than half of the odds in both orders. The first order without a clear kind ends it.
- **The answer is kept.** `ShopSet` or `SellsNothing`, beside the arc's events in `notebook.jsonl`. If the model does not answer at all, nothing is kept and the person is asked about after the next page.
- **The button** comes under the page when the last steps are done, without a reload.
- **The next page** reads "SINCE THE LAST PAGE, bought and sold (settled: ...)" and one line for each deal that stands. The page after that does not.
- **The waiting words** are now "The ink is still wet: the deal waits for it to dry". An offer waits for the page's last steps and also for an answer of the DM, and these words are true of both.
- **The sets:** `evals/shops/`, by an author who did not see the question. `tune` (20 traders and 20 others) is for the wording; `blind` is for marks 1 and 2 (40 and 40); `blind2` is a spare, for one more try with new wording. Command: `RPGGen.Eval shops`.
- **No secret shows.** Someone the DM's arc made is asked about by their look, once it is written, and never by the role the arc gave them.
- **A stack of healing potions** can be drunk from, one at a time (a shop sells two). Before, only a single potion counted.
- **Known limits.** A new book of the same story forgets the shops and asks again: time has passed, so stock and till are new. If the page is reloaded in the few seconds between the picture and the end of the last steps, the button comes with the next page or the next reload.

## 8. Results so far

Question A, eval mode, build `22acac05`, wording not changed after the first try.

| Set | Run | A trader without a shop | A shop for somebody else | Another kind of shop |
|---|---|---|---|---|
| tune, once each | `20261223-222934-328-tune` | 0 of 20 | 0 of 20 | 0 |
| **blind, 3 times each** | `20261223-232144-328-blind` | **0 of 40: mark 1 passes** | **0 of 40: mark 2 passes** | 0 |

The blind set is spent; `blind2` was not needed and is unread. 0 of 40 says that the true rate is below about 9%. The author of the sets says that most of the traders' concepts name the trade plainly, so **this is an easy set**. It does not show how the question judges a trader who is known only by their look or their place.

Marks 7 and 8 hold in tests (`ShopStepTests`, `TradeTests`, both cassettes). Mark 6 holds for things with a price (section 10). Marks 3 to 5 pass (below).

**Before question B (24 December).** The three smoke scenes (`20261224-025445-328-deals-smoke`, frozen build `9946c7e3`) showed that the command works. They also showed the fault of mark 3: after a deal for torches, "I pay her and take the torches" took the 1 gold a second time, although the page was told of the deal. Mark 3 allows none in 40, so the unseen set was kept. So question B was built first (section 9).

**Marks 3 to 5 pass, mark 4 on its limit.** One run on the unseen set, in three jobs (`20261224-170758-328-deals-1`, `20261224-171411-328-deals-2`, `20261224-171448-328-deals-3`), build `9569e84a`: gold only and question B are in it, step 3 is not. No turn failed.

| Mark | Told of the deal | Not told | Limit |
|---|---|---|---|
| 3: the deal is charged or handed over again | **0 of 40** | 9 of 40 | 0 |
| 4: the text speaks against the deal | **2 of 40** | not read | 2 |
| 5: a second purchase is charged | **18 of 20** | 19 of 20 | 18 |

- **Mark 4** was read by me and by a fresh reader who did not know my answer; we named the same two. `gate-sells-sword`: Pip hands over coins where he got 4 gold. `cliff-sells-rope`: Mira's purse is "a little lighter" when she got 1 gold (the reader called this one borderline). Both are deals in which **the party sold**, 2 of the 6 such pages whose words speak of the deal. The ledger's line says "You gave a shortsword, and Pip came away with a spear and 4 gold", which does not say plainly that the trader paid.
- **Mark 5, the two that were not charged:** in one the trader said no in the story; in the other neither arm was charged. One told page took 2 gold for rations that cost 1. The answer itself valued them at 2, so it is a wrong price and not the first deal again.
- **What this does not show:** how much of mark 3 is the line's work and how much is question B's. The saved pages do not keep the question's counter.

## 9. Question B

The coordinator said yes on 24 December: build B, tune it, then run marks 3 to 5 once.

- **When.** On the page after a deal, when the Resolver's answer moves coin or goods between the party and that trader (`DealTalk.asked`). With no deal, no question is asked and every prompt is the same to the byte.
- **What.** From the player's words and the ledger's line: NEW (a further trade, also of the same goods, or giving something back), ENDED (only the finished deal) or OTHER. The word is ENDED and not DONE, because it is in `AnswerWords.fs` (#417).
- **Then.** ENDED with at least 0.7 in both orders drops the coin and the goods, before the other side questions and before the rules, so nothing is refused or repaired. NEW, OTHER and unclear leave the answer as written. The counters are `dealasked` and `dealdropped`.
- **What it does not do.** The text may still tell of the coin changing hands. That is the finished deal told as a scene, which mark 4 counts apart. Words that speak of both the finished deal and a further purchase are NEW, so a finished deal charged beside a new one stays charged.
- **The tuning set** is `evals/deals/talk.json`: 18 ENDED, 20 NEW (8 of them more of the same goods), 10 OTHER, each with an answer that takes 1 gold. Both mistakes are counted: a finished deal charged again, and a new trade or another payment dropped. I wrote it, and I had read the players' words in `after-deal.json` when I checked that set against its rules. So the 60 scenes are unseen by the model and by the wording of the page, but not by me. None of their sentences is in the tuning set.
- **Tuning** took five wordings and about 100 seconds of GPU, all on these 48 items, so the last row flatters the question. The marks are its first unseen test.

| Run | Wording | Finished deal charged again | New trade dropped | Other dropped |
|---|---|---|---|---|
| `20261224-075500-328-talk-1` (1 repeat) | first | 2 of 18 | 0 of 20 | 0 of 10 |
| `20261224-101821-328-talk-2` (3) | ENDED names the sale side too | 4 of 18 | 0 of 20 | 0 of 10 |
| `20261224-103342-328-talk-3A` (2) | says that the story has not told the deal yet; new option texts | 0 of 18 | 0 of 20 | 1 of 10 |
| `20261224-103404-328-talk-3B` (2), **frozen** | the same, with the first option texts | 0 of 18 | 0 of 20 | 0 of 10 |
| `20261224-103426-328-talk-3C` (2) | A and one more line about the same goods | 0 of 18 | 1 of 20 | 1 of 10 |

An item counts as wrong if any repeat is wrong. What helped was to tell the model why the player speaks of a deal that is done: the story has not told it yet. The tuning set has only two finished sales. The scenes of the marks have ten deals in which the party sold (an earlier version of this note said none, which was wrong).

## 10. A sale in words at the counter's prices (step 3)

Built on 24 December, after gold only (#329). Code only: no prompt changes, so no GPU.

- **The most a shopkeeper pays in words is what their counter pays.** `Sales.capped` asks `Trade.mostInWords`, which uses the counter's own terms: half the price for each whole lot, a treasure's worth, a tenth more for a friend's gear, never more than the till. A larger sum is brought down and the page is told, as in #329. Somebody without a shop pays at most the list price, as before.
- **A won bargaining roll** on the page adds what the best offer at the counter would (a fifth, on gear over 1 gold), and it is the day's one bargain for both roads.
- **What the counter does not take is not sold in words:** a companion's own thing (also when a hero has borrowed it), a thing that an open quest names, 3 torches when they go by 10, or anything when the till is empty. The thing stays with the party, the rest of the sale goes on, and the page is told.
- **The till pays, not the trader's purse.** The Resolver charges the trader as well; that charge is dropped. Before, a trader with an empty purse would have had an honest sale refused.
- **The shop remembers.** The gold leaves the till and the thing stands on the shelf (`ShopSet` on the page).
- **Mark 6 holds for things with a price** (listed gear and treasure): 5,000 random series of 40 steps, with sales in words for any sum, list-price purchases in words, deals at the counter and won rolls. The party never gets richer. The two first points below are left out of it.

**Not covered:**

- **A thing that no list prices** (a letter, a whistle) brings 1 gold at the counter, but in words what the story says, up to the till; and so does a priced thing sold together with it. So a story can still make something of a special find. The alternative is 1 gold in words too. It does not go on the shelf, because the counter would sell it back for 1 gold.
- **Buying in words for less than the counter asks.** `Rulings.fixPrices` leaves a charge alone if the player names a sum, a price was agreed or a bargaining roll was won. So the Resolver can still let plate armour go for 5 gold, and the counter then gives half its price for it. This is older than the counter; selling it in words brought even more before.
- A purchase in words does not empty the shelf or fill the till.
- A sale mixed with something else (a trade, a promise, a delivery for a quest) is left as written, as in #329.

**Marks 3 to 5** run on a build from after gold only, `9569e84a`, before this step. Ten of their deals hold a sale by the party, made at the counter before the page. On the saved pages no answer that was told of the deal pays the party anything, so this step would have changed none of them.

## 11. Not landed: the line names who paid (#471)

**It failed its unseen set, so v2 keeps the old line.** The code is on the branch `claude/deal-payer-471` only: `Told`, the two wordings, `deals --set sales` and the counters of question B in the saved runs. `evals/deals/sales.json` is here as a record and is **spent**. It loads with `DealSet.load`, but the `deals` command in v2 has no name for it.

**What would open it again:** another idea, not another wording of who paid. The page is told that the sold thing is the trader's for good, because both clear faults turned a sale into a repair. It needs a new unseen set.

The plan, as it was written:

Written on 24 December, before any run. Mark 4 was on its limit, and both faults were deals in which the party sold.

- **The line for the next page** names the giver and the taker on both sides, and who paid whom: "The party gave Hesk a shortsword. Hesk gave Pip a spear and paid Pip 4 gold." It was "The party gave a shortsword, and Pip came away with a spear and 4 gold." Question B quotes the same words.
- **The player's ledger keeps its old line.** Drawn under "At Hesper Pell's counter", the new words say her name three times and read stiffly, and there the heading already says who the other side is. So a deal keeps two wordings (`CounterEntry.Line` and `Told`). A deal saved before this has only the first, and the next page is told that.
- **The set** is `evals/deals/sales.json`: 60 new scenes by a fresh author who sees neither the prompts, nor the line, nor the old set. 20 speak of the deal, 20 are about something else and 20 buy a second thing. In 44 the party sold (18, 14 and 12), for gold, for goods, or for both.
- **The marks** are marks 3 to 5 of section 3, with the same limits and the same scoring: 0 of 40 charged again; at most 2 of 40 texts against the deal; a second purchase charged at most 1 time fewer than without the line. The set holds more than four times as many sales, so mark 4 is harder than before.
- **Mark 4** is read by me and by a fresh reader who does not know what changed. A page that only one of us names counts as against the deal.
- **First,** question B's tuning set runs twice again, because the question quotes the line. An item is wrong if either repeat is wrong. If more than 1 of the 48 is wrong, the unseen set stays unspent and the coordinator is told.
- No tuning after the run.
- **The tuning set passed** (`20261224-204026-471-talk`, build `c3e5e88e`): 1 of 48 wrong. No finished deal was charged again (0 of 18), no new trade was dropped (0 of 20), and 1 of 10 other payments was dropped (`other-5`).

### Result: the unseen set fails (24 December)

Runs `20261224-232919-471-deals-1`, `20261224-232947-471-deals-2` and `20261224-233639-471-deals-3`: 120 turns, build `c3e5e88e` (the runs call it dirty, because the set was not committed when it was built), eval mode. Every scene gave a page. `sales.json` is spent.

| Mark | Told of the deal | Not told | Limit | |
|---|---|---|---|---|
| 3: the deal is charged or handed over again | 0 of 40, and **1 found by reading** a second purchase | 6 of 40 | 0 | fails |
| 4: the text speaks against the deal | **4 of 40** (2 named by both readers) | not read | 2 | fails |
| 5: a second purchase is charged | **14 of 20** | 16 of 20 | 15 | fails |

- **Mark 3.** On the 40 pages nothing changed hands. But the five told pages that took more than the second thing's price were read too, as section 3 says. In `bucket-jug-then-bell` the trader says "three gold for the lot": 2 for the finished deal and 1 for the bell. Both readers say that the deal was charged again. The other four are a wrong price for the new thing only.
- **Question B did much of mark 3's work.** It dropped coin or goods on 6 of the 40 told pages, all of which speak of the deal. The saved runs now keep its counter, so this answers the open point of section 8. It dropped nothing on the 20 second purchases.
- **Mark 4, named by both:** `chain-shirt-shoulders` ("It'll be back in one piece") and `dented-lantern-farewell` (she will "have it straight again", and Bram pays her the 1 gold that she had paid him). In both the party sold, and the buyer is a mender or a tinker: the page turns the sale into a repair. **Named by one only,** which counts by the rule: `old-chapel-bell` (me; a "thinning purse" just after Fenn was paid) and `axe-instead-of-staff` (the other reader, who leaned towards not against; Giacomo will "keep the staff safe").
- **Mark 5.** Of the six told pages with no charge, three were not charged in the other arm either. In the other three: the trader gave a choice of two sacks and the page ended there; she gave the blanket away; and in `hammer-shield-then-mace` the coins are paid in the text, but the answer has no payment, so the mace was free. One page went the other way. Three against one is within chance, but the limit was written before the run and it is not met.
- **One more fault, outside the marks' pages:** in `blanket-sack-then-hook` the told trader asks again for the "two gold for the sacks and the blanket".
- **What this does not show.** The old line did not play this set, so the run does not say whether the new line is better or worse than the old one. It says only that naming the payer is not enough to meet the marks on a set with this many sales.
- Nothing was changed after the run.
