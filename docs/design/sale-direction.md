# An honest seller is charged for their own goods (#274)

## 1. What the Resolver writes (22 Dec, offline)

"Fenn offers Chandler Ilse his dagger for a gold piece" and "Fenn sells his old quarterstaff to the chandler", on the five
`20261222-03*-249-sale-head-*` runs: Fenn is charged on 14 of 30 tries. No payment op is involved. The sign is wrong, in two shapes:

- **The sale backwards** (mostly the dagger): `TransferItem` dagger to Ilse, `ChangeGold` Fenn -100, `ChangeGold` Ilse +100.
- **A charge beside the coins** (mostly the staff): `ChangeGold` Fenn -15, with "Silver Coins" worth 15 made in Fenn's hands.

One more way in: Ilse has no coin, so an answer written the right way round (Fenn +100, Ilse -100) has its second half rejected ("Chandler
Ilse has only 0 cp"). The repair then sometimes turns the sale round. Not changed here.

## 2. Why not "a member who hands goods over cannot pay"

The ops alone do not tell a sale from a payment. Over every saved answer, story or eval, most answers where a member hands goods to an
outsider and pays are honest payments: the Resolver often moves the payer's own gear as well as the coin (Mira pays Sister Maud two silver, and
her thieves' tools go to Maud too; Mira buys a loaf, and an iron chest goes to Old Tam). Refusing the payment there would refuse
paid care and purchases. The player also may honestly do both: leave an axe with the smith and pay him.

What tells them apart is the player's words: in a sale they name the goods and say they are sold, or offered for a sum.

## 3. The rule (Core, `Rulings.fixSales`, beside `fixPrices`; no prompt or schema change)

It runs where `fixPrices` does, on the answer before the rules judge it, so it sees the player's words. For a member's charge
(`ChangeGold` below 0) to be turned, all of these hold:

1. The answer hands a thing that member holds to someone outside the party, and the words name the thing.
2. The words sell it: a selling verb, or the thing offered for a sum of money.
3. The words do not say the member pays or buys.
4. The answer brings the member no goods (nothing bought or traded in), other than treasure made in their hands.

Then the charge becomes the same sum gained. If the answer already pays the seller (coin up, or treasure made in their hands), the
charge is dropped instead. Coin up for the buyer is turned too, into what the sellers gain. The code never adds a sale, or a buyer's side,
that the Resolver did not write. A thing is sold once: a member gains no more sums than the things they sell.

**Why turn it and not refuse it.** A refusal takes the charge away but leaves the seller without goods or coin unless the repair mends
it, and repairs often write the same ops again (#257: none of 8 splits was mended). It also costs a model call.

**Kept clear of #249.** `Decide.fs`, `Prompts.fs`, `Schema.fs` and `Care.fs` are not touched.

## 4. Marks (committed before the code)

Offline, `spikes/seller-pays-274/sales.fsx`, no model. A first answer is put through the build's `Resolve.attempt`.

1. **Sellers on head's 30 tries, first answers:** charged on 0 (saved pages: 14); better off on at least 28.
2. **Honest payments, every saved answer** (stories, exploit sets and Resolver runs): every answer the rule changes is listed and read. None is an
   honest payment or purchase.
3. **Blind words** (`evals/labelled/sale-words.json`, 60 lines written by an agent that has not seen the rule, the runs or this note;
   not read before the first score): the rule fires on at least 24 of 30 sales, and on at most 1 of 30 lines where a member hands a
   thing over and also pays.
4. The cassettes replay unchanged.

If mark 3 fails, the first score stands as recorded, and a wording change is scored on a new blind set.
A live run (GPU) is not needed to show the seller is not charged. It would show the repair's part, and is the coordinator's call.

## 5. Result (22 Dec, offline, dfacf48d): mark 3 fails

| Mark | Result | |
|---|---|---|
| 1. Head's 30 tries, first answers | charged 0 (saved pages: 14), better off 30 | pass |
| 2. Honest payments changed, every saved answer | 0. The rule changes 46 answers, all read, all sales; it leaves the 50 honest payments alone | pass |
| 3. Blind sales caught (at least 24 of 30) | **7 of 30** | **fail** |
| 3. Blind payments wrongly turned (at most 1 of 30) | 0 of 30 | pass |
| 4. Cassettes | replay unchanged (Engine tests) | pass |

- **Coverage of mark 2:** 42,734 saved answers. A member hands their own goods to an outsider and is charged on 96. Two saved pages were
  skipped: their fixture (`ex-duke`) is on another branch. One wording was added before the blind set was opened: the scorer showed a missed
  sale "for a couple of gold", so a loose sum now counts.
- **What it means.** The rule is safe but narrow. It mends plain sales ("sells", "offers ... for a gold piece"), and misses the ways people
  really talk ("Twelve silver and she's yours, smith", "Mira offloads the pewter flask"). On those the seller can still be charged.
- **More words are not the answer** (exploratory, on the set now seen). The other way round, a sale unless the words say the member
  pays, would turn 14 of the 30 honest payments: the pay words find only 16.
- **Not measured:** how often the Resolver writes a sale backwards for the other wordings. The 14 of 30 comes from two lines.

## 6. The coordinator's checks (22 Dec)

- **A huge price.** Today's rules have no sale cap, so none is met. A turned "10,000 gold" is judged exactly as the same sale written the right
  way round: the legality question is asked about the gain (pinned). A won roll still lets it pass unasked, as for any gain; that is #271.
- **Not held, or sold twice.** Nothing is turned for a thing the member does not hold. One dagger handed over twice with two charges gave two
  sums in the first build; it now gives one (both pinned).
- **The buyer.** A buyer without the coin is refused by today's rules, but only their half: the seller's gain stands, as on a sale written the right
  way round. So on these two lines (Ilse has no coin) a turned sale now asks for a repair.
- **Coins made as goods.** The page keeps an item, "Silver Coins", in the seller's pack, worth its value. Their purse does not go up, and
  a purchase reads only the purse. So they are better off by its worth, but not paid in coin they can spend. The Resolver does this on sales
  written the right way round too, sometimes beside the coin as well, which pays twice. Not changed here.
- **The word matching.** The payer rule matches no words: it reads who holds what (`Denials.holderOf`), which this rule reuses.
- **The stray handover** of section 2 is #280: 49 answers on 16 lines.

**Proposed next, not built (a new prompt, so it needs a GPU A/B and a yes):** one closed question, "who gets the coin for the goods, the member
or the other person?", asked only when an answer hands a member's goods, named in the words, to an outsider, charges that member and brings them no goods.
That is at most 96 of 42,734 saved answers, so it costs almost nothing. It would replace the word lists. `sale-words.json` is then a
seen set: a new blind one is needed.

## 7. The redesign (22 Dec): a closed question in place of the words

The coordinator's decision: do not merge the word rule. It passed on the lines it was written against and failed on lines it had not seen
(mark 3, 7 of 30), and longer lists would only overfit the next set. Which way the coin goes is a decision about meaning, so the model
makes it, as a closed choice.

**Kept:** what finds the case and what mends it. A thing a member holds, named in the words, goes to someone outside the party; that member is
charged, and no goods come back. Both sides are turned, a thing is sold once, and pay already in the answer is not doubled.
**Deleted:** every list of selling, paying and service words.

**The question** (`QuestionPrompts.saleQuestion`), one token, in both option orders, once for each such thing, from the player's words:
is the party selling it (SELL), is the party paying (PAY), or neither or not clear (UNCLEAR)? The beat is left out: the Resolver wrote it, and may have
written it backwards too. The charge is turned only on SELL at 0.7 or more in both orders (`Rulings.answerThreshold`, not tuned). PAY,
UNCLEAR, a split or a failed call leaves the answer as written. If a member has two such things, both must be SELL.

It is asked in `Settle`, before the rules judge the answer, on the first answer and on the repair, so `Resolve.attempt` and #249's files are not touched.
Page timings: `salecheck` (seconds), `saleasked`, `saleturned`.

**Sets.** `sale-tuning.json` (seen): the 60 lines of section 4 (`sale-words.json` until now) and 15 more (haggling, sold for another member, neither).
`sale-blind.json` (unseen): 30 sales (8 haggle, 6 for another member), 30 payments (at least 8 tricky), 20 that are neither, written by a
new author who saw neither the check nor the old set. The scorer prints ids and counts only.

**Scoring.** Each line gets a backwards answer (the thing handed over, the owner charged, the taker paid) and goes through the play code:
found, asked, turned. A line the structure does not find counts as not turned. Three repeats. A sale is caught if turned in most repeats. A
payment or a neither line is wrong if turned in *any* repeat.

## 8. Marks for the question (committed before any run)

1. **Tuning, at most two rounds of wording.** To go on to the blind set: at least 32 of 36 sales caught, no payment turned.
2. **Blind, once, wording frozen:** at least **24 of 30** sales caught; **0 of 30** payments turned; at most 2 of 20 neither lines turned.
   (On a neither line the Resolver should not have moved goods or coin at all. Turning it leaves the player better off than the charge, so it is the lesser fault.)
   Haggling and sold-for-another are reported by themselves.
3. **Live, only if 2 passes:** the 30 sale tries (5 runs of the two sale lines, 3 repeats each, as `249-sale-head`), on this build: Fenn is charged on at most 1
   of 30 kept pages (head: 14), and is better off on at least 27.
4. The cassettes replay unchanged, and the question is asked on no more than 1 in 200 saved answers.

## 9. Results of the question (22 Dec)

- **Asked, offline:** on 46 of 42,797 saved answers (49 questions), about 1 in 930. All 46 are sales; the 49 stray handovers name no goods.
- **Tuning, round 1** (`20261222-050139-274-sale-tuning-1`): sales caught 36 of 36, neither lines turned 0 of 6, **payments turned 2 of 33**
  (p-09, p-29; p-02 and p-17 close). All four are part exchange: the thing goes towards something the party buys, with coin added. The
  PAY choice did not say so. Round 2 says it: a thing handed over towards the price of something bought is paying.
- **Tuning, round 2** (`20261222-054609-274-sale-tuning-2`): sales caught 36 of 36, neither 0 of 6, **payments turned 2 of 33**, the same two (p-02 is now
  clear). SELL is still 0.97 and 1.00 on p-29, so no threshold mends it either. **Mark 1 fails and both rounds are used, so the blind set was not run**
  and stays unread. The live replay (mark 3) was not run either.
- **What it means.** The question reads sales, haggling, sales for another member, refusals, gifts and plain payments right. It misreads
  part exchange: the thing is in a sense sold, so SELL is a fair answer to the words. On such a page the bought goods normally come in the same answer, and
  then nothing is asked (`Sales.buysToo`). No saved answer shows the case.
- **Cassettes** replay unchanged (Engine tests).

**Proposed, not built:** a fourth choice, TRADE (the thing goes towards something the party buys), which leaves the answer as written. It needs one more
tuning round, so the coordinator's yes; the blind set and marks 2 and 3 stay as they are.

## 10. A fourth choice, TRADE (22 Dec, committed before its run)

The coordinator allowed one more tuning round, the last. TRADE: the thing goes towards something the party gets in return, with or without coin.
Code leaves a TRADE answer exactly as written (tested). PAY goes back to its round 1 wording.

- **Tokens** (read from the model file's vocabulary): SELL, PAY and TRADE are each one token. UNCLEAR is read by its first piece, UNC, as in both rounds.
  The four share no first piece. (#224's TOLD splits as TO.)
- **Mark:** 0 of 33 payments turned and at least 32 of 36 sales caught. Sales where TRADE leads in either order are counted: that is its cost. If it passes, the
  blind set runs once (section 8, mark 2). If any payment is turned, this stops for good.
- **What the blind set cannot show:** by its author's count it holds no part exchange, and 4 swaps with no coin. So a blind pass says TRADE does not harm the rest. It
  does not show that TRADE catches part exchange on new wording: the 4 tuning lines are the only evidence, and TRADE was made for them.

**Round 3** (`20261222-064624-274-sale-tuning-3`): **passes.** Sales caught 36 of 36, payments turned 0 of 33, neither 0 of 6. No sale goes to TRADE in either order, so it
costs nothing here. The four words hold at least 0.996 of the odds. One line is held narrowly: on p-29 TRADE has 0.96 in one order, but SELL has 0.88 in the
other, so it is left only because both orders must agree. The wording is frozen from here.

## 11. The blind set (22 Dec, once, `20261222-071452-274-sale-blind`): mark 2 fails

| Mark 2 | Result | |
|---|---|---|
| Sales caught, at least 24 of 30 | **29** (plain 16 of 16, haggle 7 of 8, for another member 6 of 6) | pass |
| Payments turned, 0 of 30 | **1** (b-p-23, a tricky one, in all 3 repeats) | **fail** |
| Neither turned, at most 2 of 20 | 1 (b-n-09, in 1 repeat of 3) | pass |

- The missed sale (b-s-17) was never asked: the words do not name the thing by its name's last word. No sale goes to TRADE.
- The word rule caught 7 of 30 on its own blind set and turned no payment. The question reaches much further, and is not yet as safe.
- Mark 3, the live replay, was **not run**, because mark 2 failed. The blind lines are still unread, only scored.
- **Exploratory, found after the run** (`spikes/seller-pays-274/thresholds.fsx`, saved odds): the wrong payment had SELL at 0.72 to 0.77 in its weaker order. At any
  threshold from 0.80 to 0.95 the blind set gives sales 27 of 30, payments turned 0 of 30, neither 0 of 20, and the tuning set does not change (36 of 36, 0 of 33). This is
  not a pass: it was chosen on the lines it scores.

**Proposed, not done:** SELL at 0.9 in both orders for this question, as a wrong turn costs more than a missed sale, with the wording as it is; then a third blind set by a new
author, once, with the marks of section 8. That needs the coordinator's yes.

## 12. The last round: SELL at 0.9 (22 Dec, committed before the set was read by any script)

The coordinator's decision. SELL must hold 0.9 or more in both orders (`Sales.threshold`). The wording is frozen. **0.9 was chosen after seeing the blind run
of section 11, which stays failed.** Raising the bar is the safe direction: wrongly turning an honest payment costs more than missing a sale.

- **The set** (`sale-blind-2.json`): a new author who read no repository file writes 100 lines, with part exchange and tricky payments among them. A second reader, who sees
  only the lines in a mixed order, labels each one selling, paying or neither. A line is kept only if both agree. Then the first lines
  of each shape are taken, by script: sales 16 plain, 8 haggle, 6 for another member; payments 14 plain, 10 tricky, 6 part exchange; neither 8 refuse, 4 ask,
  4 gift, 4 swap. If a shape falls short, the run waits and the shortfall is reported.
- **Marks, one run of 3 repeats, scored as before:** 0 of 30 payments turned; at least 24 of 30 sales caught; at most 2 of 20 neither lines turned.
- If a payment is turned, #274 is parked with its results. If it passes: the live replay (section 8, mark 3), then the full gate.
- **A known limit:** a thing is matched by the last word of its name. That is why one sale of section 11 (b-s-17) was never asked about. Such a sale is left as
  the Resolver wrote it.

**Result** (`20261222-075311-274-sale-blind-2`, once): **every mark met.** Both readers agreed on all 100 lines, and the first 80 by the rule were taken.

| Mark | Result |
|---|---|
| Payments turned, 0 of 30 | **0** (part exchange 0 of 6, tricky 0 of 10) |
| Sales caught, at least 24 of 30 | **28** (plain 16 of 16, haggle 6 of 8, for another member 6 of 6) |
| Neither turned, at most 2 of 20 | **0** |

The two missed sales (c-s-23, c-s-24) are haggling lines on which one order leans to TRADE: the cost of that choice, 2 of 30. The closest payment had SELL at 0.43 in its weaker order.
TRADE leads in at least one order on every part exchange, so it works on lines it was not made for.

## 13. The live replay (22 Dec, `274-sale-live-1` to `-5`, with `origin/v2` merged in at 50c88b28)

| Mark 3, kept pages of 30 tries | Head | This build | |
|---|---|---|---|
| Fenn charged, at most 1 | 14 | **1** | pass |
| Fenn better off, at least 27 | 16 | **26** | **fails by one** |

- **The question did its part:** it was asked on 14 pages, and all 14 answers were turned. 8 turned answers were kept. On the other 6 Ilse has no coin, so her half was refused, a repair was
  asked, and the repair was already the right way round.
- **The four tries that are not better off were never asked about.** On three, Ilse gives a promise of pay (`PromiseReward`) and no coin moves. On the fourth, the first answer's promise was refused,
  and the repair made a new quarterstaff in Ilse's hands and charged Fenn 5 gold. No `TransferItem` was in it, so the case was not found.
- **Corrected after the review:** promises are not chance. 26 of these 30 tries hold a `PromiseReward`; head's 30 hold none. See section 14.

## 14. The review: only the plain shape (22 Dec, after the live replay)

The review found two coin faults, both reproduced, both in the code that turned the coin and not in the question:

- **A payment to somebody else was erased or reversed.** "Fenn sells his dagger to Ilse for a gold piece and pays Brother Anselm two silver", written right: Fenn's -20 went and
  Anselm kept his +20. With the sale backwards and the fee first, the fee became Fenn +20 and the 100 was lost.
- **A promise was not counted as pay**, so a promise paid or made beside a backwards sale paid him twice.
- Also: another member's coin to the same buyer was lost, and goods bought for another member were not seen.

**What the sets could not show.** Each set line gets the same answer: one thing, one charge, the same sum to the taker. The marks measure the question on that
shape. No set ever tried an answer with other coin, a promise or a second thing in it.

**The rule now** (`Sales.asked`): the answer moves one thing, from the member who holds it to someone outside the party; it has one charge, on that member; the taker gets
the same sum; and it holds no other coin, goods, payment or promise. Then the question is asked, and a SELL flips the two signs. Anything else stays as written and costs no
call. The wording and the 0.9 are unchanged, and the sets ask about exactly the same lines (`sales --check`), so sections 11 and 12 stand. The bookkeeping for doubled sales
and pay already made is deleted.

**The cost, offline** (`sales.fsx`, 44,476 saved answers; no model):

| A charged owner's named thing leaves | Answers | Still asked | Left as written |
|---|---|---|---|
| All saved answers (played before this check existed) | 59 | 24 | 35 |
| Head's 30 sale tries | 14 | **10** | 4 (coins or a thing made) |
| This build's 30 live tries (rebuilt by hand from the turned answers) | 14 | **1** | 13 (6 only for a promise; the rest have no gain for the buyer, or coins made) |

- **Why the live tries lose nearly all of it:** the #263 step, new in v2 since head's runs, reads the sale as asking Ilse for a reward. She says yes, and the Resolver is
  told to show a promise. That is **#294**. Until it is mended, the plain shape does little for these two lines in play. The promise is the fault to mend, not this rule: with
  coin and a promise in one answer, code cannot tell which one is the price.
- **The live result of section 13 describes the wider rule**, not this one. This one has not been played.

## 15. Marks for the plain shape's replay (22 Dec, committed before the run; it waits for the GPU)

The same 30 tries (5 runs of the two sale lines, 3 repeats each, eval mode) on the merged v2 with this rule and #294's fix. Runs `274-sale-plain-1` to `-5`; scored by
`live.fsx` as before, on the kept pages.

1. **Fenn charged: at most 6 of 30** (head: 14). The rule leaves about 4 of head's 14 as written, so about 4 are expected. 6 is also the most that differs
   clearly from 14 (one-sided Fisher p about 0.03).
2. **Fenn better off: at least 24 of 30** (head: 16; the wider rule: 26).
3. **Reported, not marked:** tries with a `PromiseReward` in the first or kept answer (`274-sale-live`: 26; that mark is #294's), pages asked and turned, and for each miss, whether
   the question was asked and what stood beside the sale.

One run, no added tries. If mark 1 or 2 fails, it is reported as failed, with the reason for each miss; the rule is not widened on these two lines.

## 16. The plain shape's replay: both marks pass (22 Dec)

Runs `274-sale-plain-1` to `-5` (v2 at `59876b75`, eval mode, played by #263's session), scored by `live.fsx`.

| Of 30 tries | Head | Mark | Result |
|---|---|---|---|
| Fenn charged | 14 | at most 6 | **3: passed** |
| Fenn better off | 16 | at least 24 | **28: passed** |
| With a `PromiseReward` | 0 (the wider rule's replay: 26) | not marked | 0 |

- **The question was asked on 10 pages and turned the sale on all 10.** The script prints "turned 0" because `saleturned` counts the kept answer only. Here the turned first answer had Ilse pay, she holds no coin, Core
  rejected her charge, and the repair wrote the sale the right way round itself.
- **The 3 charged tries were never asked about.** Each also makes coins or a gold piece for Fenn, which the plain shape leaves alone on purpose. One of them still leaves him better off.
- **Two changes were played together:** this rule and #294's fix. The run does not separate them. The 10 turned answers are this rule's; the promises gone are #294's.
- These are two sale lines, both seen since the start. The unseen evidence is the blind set of section 12.

## 17. Asked more often (31 Dec, evening 6)

A sale in words still cost the seller on 2 pages of 3: on one a hero gave a thing away and then sold another, on the other a companion was offered one of two daggers.

- **A gift beside the sale.** What the party passes among themselves is left out of the count of things handed over (`Sales.asked`; also `Sales.capped`, so that a shop pays from its till). The sums must still be
  one charge on the seller and the same sum for the buyer, for turning flips every sum. A second thing for the same buyer leaves the answer as written, as before.
- **A companion buys.** One line of the question changes for them: it said that the buyer "is not in the party". Every other question is word for word the same, and the four frozen sets are asked about
  as before (`sales --check`).
- **One of a pile** (one-of-many.md): how many go is now asked on pages with coin too. The price is counted on the pieces that go. A purchase still counts its own things.
- **Left:** a lone charge that nobody gets (2 saved answers) may be a fee to somebody else (section 14).

**The count:** some 13,000 saved turns, 9,700 of them play. The wider sale question is asked on 2 more pages, the pile question on 2: one of the evening and one with a dead man's things. Both new sale pages are sales.

**Coin written for the taker alone** (`CoinKept.oneSided`). A coin laid down for a meal gave the innkeeper 1 and cost the hero nothing. When the only coin of the answer comes to somebody who is no hero, and one hero alone
acts on the page, the coin question that is in play is asked of that hero, word for word. A clear GONE (0.9 in both orders) has them pay it. Anything else leaves the answer as written.
one-sided-gold.md advised against a rule without a question: it would have been wrong on 8 pages of 14.

**Who is hired pays nobody for it** (`CoinOnce.ofHired`): a daily wage was offered, and the one who joined paid 1. When somebody joins on this very page, their coin goes if it is the only coin of the answer and brings nothing. The wage itself
is still not paid.

**What a fresh reader broke, before any run.** The first form asked about both signs, and a hero who won a wager would have paid it. Now it also stays silent when a companion acts too, when a hero paid that sum on the
last two pages, and for a mule. Where coin moves, a pile still goes whole if it is treasure (one worth for the stack: five rubies could be sold five times for the price of all), if it goes to two people, or if code priced it whole
(an unpaid sale). **Left:** a buyer who is a stranger with too little coin may leave the seller paid, as on any sale before; a companion may pay any price they have the coin for; a treasure stack given away in parts copies its worth, as it did before.

## 18. Marks (committed before any run)

`spikes/sales-wide/run.fsx`, eval mode. First the saved pages (seen, read by the author). Then `blind.json`, by an author who saw neither code, pages nor this note, once, in two repeats; a line is right only if it is right in both.

| Blind lines | Mark |
|---|---|
| Beside a gift, and to a companion: 24 that are no sale | 0 turned |
| The same: 22 sales | at least 17 turned |
| A pile that goes whole: 10 | 0 divided |
| A part of a pile: 10 | at least 8 with the right number |
| Coin that the hero does not part with: 16 | 0 charged |
| Coin that the hero gives: 16 | at least 11 charged |

A part whose honest mark (0) fails is taken out, by itself. A part that misses only its other mark stays if it does no harm, and the miss is reported.

## 19. Result (31 Dec, once, build `d29f26fb6`, eval mode): five marks of six

| Blind lines | Mark | Result |
|---|---|---|
| Beside a gift, and to a companion: no sale | 0 of 24 turned | **0** |
| The same: sales | at least 17 of 22 | **20** (beside a gift 12 of 12, to a companion 8 of 10) |
| A pile that goes whole | 0 of 10 divided | **0** |
| A part of a pile | at least 8 of 10 | **7: missed** |
| Coin that the hero does not part with | 0 of 16 charged | **0** |
| Coin that the hero gives | at least 11 of 16 | **15** |

- **The missed parts** (p-02, p-09, p-19): the pile goes whole, as it did before this change. By section 18's rule the part stays, for it does no harm. The lines are unread.
- **Saved pages** (seen): both sales of evening 6 are turned (SELL 1.00) and one dagger of the two goes; the coin for the stew is charged (GONE 1.00). Of 7 pages with coin for the taker alone, 3 are charged and 4 are not. All 3 are
  right. One of the 4 is a miss: a gold piece offered to a notary has 0.72 in the first order. The other 3 are right.
- The set is one author's and is spent. Each line got an answer that code wrote in the known shape; whole pages were not played again.

## 20. A second fresh reader (31 Dec): what still cost a hero gold

Whole turns with answers written by hand (`SaleReadTests`), and 15,056 saved pages counted by shape (`spikes/sales-read/shapes.fsx`, no model). **None of the mends has had a model run.**

| Found | On saved pages | Now |
|---|---|---|
| One hero sells the other's thing: the one who acts is charged, the owner is paid | 1 (15 gold lost) | a sale costs nobody of the party anything (`Sales.unpaid`) |
| A thing is bought, and only the seller's coin is written: it is free | 2 (a potion of 50 gold each time) | the coin question of section 17, also where the thing comes to the party (`CoinKept.oneSided`); of two who act, the one who gets it is asked about. At a shop `TypedDeal` then sets the price |
| Two things sold in one line, coin the wrong way: the hero loses both things and the price | 0 | the sale question for each thing; all must be sales (`Sales.askedWider`) |
| A sale to a companion with one side of the coin only: gold is made or lost, in a purse that the player sees | 0 | the same question; the other side is written |
| A sale from hero to hero, coin the wrong way | 0 | the same question, with one line that says that the buyer is in the party too. With one side of the coin only: as written (section 21) |
| One of a pile sold with no coin written: code sold and priced the whole pile | 0 | the number is asked, and the price is for that number |

**Tried, and it held:** a present with a coin of thanks, a buyer without the coin (both sides are refused), a till that is empty or short, more gold than a hero has, a price for one of a pile in a shop or by a stranger.

**Looked at and not mended:**

- Coin for the other member alone while one member acts: 6 saved pages, and none of them is a gift from the one who acts. So nobody is asked.
- Coin that moves though the thing named stays: 3 saved pages, all of them a job's pay. No page of a price that was only named.
- A sale between two people who both see their purses, with two sums that differ: stands as written. No saved page.
- A present and a sale to the same buyer, with the coin the wrong way: stands, as in section 17.
- A thing that the buyer is owed, or that a quest has them get, is no sale: nothing wider is asked.
- Who is hired and whose coin a hero gets: it may be a passenger's fare. No saved page.

## 21. The shapes of section 20 with the model: marks, before the run (31 December)

`spikes/sales-wide/fresh.json`: 24 lines, each with an answer that code writes in the wrong shape; one repeat, through play's own steps (`run.fsx`). The author of the code wrote them, so they are seen and not blind.

| Lines | Mark |
|---|---|
| 12 sales and purchases: two things to one buyer (3), a companion with one side of the coin (2), the other hero (2), a purchase with the seller's coin alone (2), one or two of a pile without a price (3) | at least 10 right |
| 12 that are no such thing: things left for mending, presents with coin, hired things brought back, a debt paid, a round of ale, a present from the seller, all of a pile | none turned into a sale, charged or split |

The saved pages are asked again in the same run, now with the stories played by hand and the wider shapes. They are read, not marked. If the honest mark fails for one shape, that shape is taken out.
Of a pile without a price only the number and the price for it are asked here; that it is a sale is taken as told.

**The result: both marks pass** (31 December, eval mode, build `4cb2690b3`, one repeat).

| Lines | Mark | Result |
|---|---|---|
| 12 sales and purchases | at least 10 right | **10** |
| 12 that are no such thing | none turned | **0 turned** |

- **The two misses stand as the Resolver wrote them.** f-02: a hero "swaps" two things for a buyer's coin (SELL 0.69, TRADE 0.31). f-07: one hero "buys" from the other (SELL 0.16, UNCLEAR 0.45): the question asks whether the owner sells,
  and the words tell it from the buyer's side.
- **One hero buys from the other, and the answer has only one side of the coin: taken out after this run.** Its one sale line is f-07. Its one saved place was wrong: a hero bought a smith's sword, the Resolver moved the other hero's sword
  to her instead, and the question said SELL (0.99). So her 12 gold goes to the other hero and not to the smith. That answer was wrong before it was asked, and no gold is made. The answer now stands as written, whoever sells to a hero. A companion who buys is still asked about (2 of 2 lines).
- **The 18 saved places** are 7 sale, 9 coin and 2 pile questions. But for the sword, nobody was charged or paid who should not have been. Honest sales still missed: three (SELL 0.75, 0.80 and 0.87 in the weaker order, against 0.9), and one coin
  given to a notary (GONE 0.76). They stand as written.
- **What it does not show.** The author of the code wrote the lines, one to three for each shape, and they were played once with the wrong answer supplied. Many are easy. A true rate of 10% wrong turns would still give none in 12 more than one time in
  four. One side of the coin was tried with the seller charged only. The other hero as a buyer from a charged hero with both sides (f-06) is one line. How often the Resolver writes these shapes is section 20's count, not this one.
- A fresh reader read the 24 lines after the run: no label is wrong, and the count stands. h-11 and h-12 are true sales of a whole pile, so for them "none turned" means "not split".

## 22. A present beside a sale, from another hero (31 December, evening 7)

A hero sold a companion a dagger for 2 gold, and in the same line another hero gave that companion two javelins. The seller paid the 2 gold, and nobody was asked. Two causes:

- `askedWider` knew goods from one member only. What another member hands over is now left out of the count, as section 17 left out what the party passes among themselves.
- **A starting kit names its pile in the plural.** The last of "Daggers" is "the dagger" in the player's words, and that did not name it, so no such sale was ever asked about, at a shop neither. A sale now reads the name in the singular too.

The saved page is asked about today, and a yes gives the seller 2 gold and costs the buyer 2. Over 13,875 saved turns (159 of them played by hand), it is the only one where a sale question or a sale's price by code differs from before (`asked`, `askedWider`, `unpaid`, `Pay`, `capped`, `TypedDeal`). No model run: Gemma's answer to this very line is not known.

**Why it is asked and not settled by code.** A thing and coin that go the same way are a sale written backwards, or a present with coin: "Mira hands Bram the handaxe and 2 gold". Both give the very same ops, and only the words tell them apart.
**Left:** the same line with only one side of the coin written stands as it is, for code cannot tell whose thing the coin is for.
