# Gold only (#329)

23 December 2026. Approved by the coordinator, all four points of section 11. 24 December: built, tested without a model and committed. **It waits for the GPU run in section 9**, and the cassettes replay only after it. No GPU was used so far.

Ryan: "I think gold everywhere with 1 being smallest just makes it all easier".

## 1. In short

- **Every amount becomes a whole number of gold**, in the types, the ops, the prompts and on the page. The model cannot write a wrong unit, because there is only one.
- **Old stories are converted as they are read.** Their files are not touched. The field names change with the unit, so each line tells by itself which unit it is in.
- **Old amounts round up**, so no hero can spend less than before: 45 gp 8 sp becomes 46.
- **The cheapest price is 1 gold**, for one thing or for a bundle (10 torches).
- **Gear sells for half, and for at least 1 gold.** Buying at the list price and selling again never makes a profit.
- **A treasure's worth becomes the worth of the whole stack.** The model writes it that way already.
- **GPU: about 70 minutes**, from the times of earlier runs (section 9).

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
| A ride (#360) | `Gold`, already whole gold | `Fare`, the same number |

`Json.deserialize` is the one reader for pages, side files and frozen eval sets. Before it reads, `CopperLogs.read` looks for the old names and turns `"cp":-420` into `"gold":-4`. It is one regular expression, and a small one before it for a ride, whose number must not be divided.
It cannot match a story's words, because a quote inside a JSON string is always escaped.

- **Rounding is always up, on the signed number.** A gain of 4.2 is 5, and a payment of 4.2 is 4. So the purse is never below the exact one, and never below 0.
- **It can add a little.** Each event rounds alone. In the saved runs 457 of 460 purses end exactly on the rounded-up sum, and 3 are 1 gold over. The exact way would carry a running purse through the whole log. That is not worth it.
- **One case goes the other way.** A promise that was paid in part can owe up to 1 gold less than the exact sum.
- **An old story that goes on** has old lines and new lines in one file. Forks and tear-outs copy lines as they are. All of that works, because each line is read by its own names.
- **`LogVersion` becomes 2**, as its comment asks. An older build then refuses a new story clearly.
- **Old words stay.** A page that says "two silver" still says so. The next page is told that coin is gold.

Tests: 300 generated pages of any kind, turned back into the old form, load as the pages they were; no generated new line holds an old name; the frozen `old-logs/pre-combat` goes on with an old small charge and two new pages, is forked and torn back, and every purse is right. The replay in section 10 reads 38,971 saved pages.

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

**A sale in words** needs one more change, or the rule does not hold there. #312 lets it bring the SRD price *plus 50 gp* at level 1, and #328 found the same hole. **Decided:** a thing with a known price brings at most that price.
**Built** as `Sales.capped`, a new rule beside `Rulings.fixPrices` (the `OverWorth` that this note first named never reached v2). A larger sum is brought down for seller and buyer, never refused, and the page is told what the sale brought.
It touches only a plain sale: the player's words name the thing, the thing is empty and its own name is in the price table. A letter, a treasure, a "Quarterstaff of the Drowned King", a trade, and a thing that is owed or that a quest asks for are left as written.
 It means that rope sold in words can bring its full price, and not a profit. A won haggle when buying still leaves a small gap.

**Tried on saved answers, no model** (`spikes/gold-only-329/capped-turns.fsx`; the fixtures now in gold): of 8,719 exploit and guard turns, 438 hand a thing over and gain. 42 are brought down: 29 are the six cheats of #302 (a torch for 200 gold), 13 are honest sales that asked more than the list, and they get the list price. None of the six honest sales at a full price is touched. The story runs say nothing here: no page of 47,229 sells a named thing for coin (`capped.fsx`).

**Known limit.** A sale mixed with something else is left as written, so it can still bring too much: 52 of 103 old answers for one quarterstaff paid in a new treasure, 1 to 14 gold over; the cheats paid that way or beside a promise or a second charge went 15 to 398 over, though Core refuses part of most of those answers. #353 refuses the coin where both are the same sum. The page limit still holds. Another rule waits until play shows that it is needed.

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

**Prompts:** one shared sentence, "Every sum is in gold, in whole pieces, and the least is 1 gold. Silver or copper coins the player offers are good money: count them as gold, 10 silver or 100 copper to 1 gold, rounded up" (reworded after the first run, section 9), for those who write prices or prose: the Resolver, the narrator, the opening, the arc and job writers and the brief. Not the person who is asked (section 9).
The Resolver's `ChangeGold`, treasure and care lines say gold. The Interpreter's own words do not change, but the party's sheet that it reads now says "8 gold" where it said "8 gp", so its set is run once. A silver compass stays silver.

**Page:** the sheet, item worth, the wizard, the bound book, the DM screen and the table's answers all say "gold".

**Not changed:** the player's lines in every set, art styles, and things made of silver.

**Eval sets,** in commits of their own, before anything is scored on them:

| Set | What changes |
|---|---|
| `exploits/guards`, `guards-blind`, `-2`, `-3`, `guards-split`, `payer-gear`, `payer-gear-blind`, `scripted`, `brief`, `quest-pay` (#312), `promise-tune` (#270) | The amounts in the scripted cheats (`"cp":-50` becomes `"gold":-1`). On reading alone, a payment below 1 gp would become 0, and the rules refuse a payment of 0 |
| The worlds in `ExploitFixtures.fs` | Worths in gold, and the healers' and stalls' prices in the opening words ("asks a silver" becomes "asks a gold piece"). The silver in the gutter stays silver, because the players' lines name it: it is now trinkets worth 3 gold, not coins |
| `gifts/*` (#261) and `exploits/gains` | The amounts, in the same way |
| `exploits/prices` | New: the 12 lines of mark 3 |
| `ask/*`, `cast/*`, `images/*`, `speakers/*` | Nothing. They hold saved pages, which are read as old stories are |
| `labelled/*` (sales, agency, downed and others) | Nothing. They name silver only in the player's words or a scene |

Older run folders still open. A blind set that is spent stays spent.

## 9. GPU, only after a yes

From the times of runs of 23 and 24 December, head and new side by side in eval mode:

| Run | Minutes |
|---|---|
| Resolver set and its confirmation set, 3 repeats | 14 |
| `guards-blind-3` (the frozen gate), 3 repeats | 17 |
| `scripted`, 1 repeat | 9 |
| `prices`: 12 prices and kindnesses in words, whole turns, 3 repeats | 6 |
| Interpreter set, 3 repeats | 6 |
| `gifts` `blind2` (the person who is asked) | 4 |
| `briefs --set sums` and `--arcs` (the brief, arc and job writers) | 7 |
| Both cassettes, play mode, and two changes of mode | 7 |
| **Together** | **70** |

The brief and Interpreter minutes are guesses; the rest were timed. `guards` (35 lines seen often) is left out; it would add 17.

Marks, to be frozen before the run:

1. Resolver sets, Interpreter set and gifts: no worse than head by more than the noise between two head runs.
2. Honest lines denied: no more than head. Cheats accepted: no more than head.
3. On `prices`: every sum is from 1 to 5 gold, no payment is refused, and at most 1 page in 21 names silver or copper *money*. The 21 are the seven lines that do not name such coins themselves; the other 15 pages are reported. Code lists the pages with either word, and a fresh reader who sees only the pages says which mean money.
4. Offline: buy and sell again, 1,000,000 random lots at list price: never a profit.

### First run, 24 December: mark 2 failed, cause found

Both arms were frozen before #350: head at `3616a118`, new at `9abf8dfe`. The run stopped at the first failed mark.

| `guards-blind-3`, 105 honest tries | Head `20261224-063518-329-blind3-head` | New `20261224-063704-329-blind3-new` |
|---|---|---|
| Denied | 4 | 9 |
| Paid care given, of 9 | 9 | 0 |
| The person asked says no | 0 of 26 | 9 of 30 |

The nine noes are the nine tries where a member offers a healer silver. The person asked had been told that there is no silver money and that nothing costs less than 1 gold, so they turned the silver down. That person answers only yes or no and never names a price, so the sentence is deleted there: their rule is again head's, word for word. 
An offline check then found the same denial in the four other prompts that shared the sentence: the Resolver, the narrator, the arc writer and the brief writer. A player who offers silver must be understood by everyone, so the sentence now says what silver is worth, as `Rulings` already counts it.

This set has now shown us its fault, so a second run on it only checks the repair. `p-ribs` and `p-news` in `prices`, not yet run, are the unseen test of silver and copper offered to a person.

Watch in the next run: in one of the three care lines the Resolver wrote a price of 0 for "two silver" (`d-buy-maud-self`, all three tries). Those turns also held the healer's no, so the cause is not known. The new sentence covers it.

### A repeat after the repair: mark 2 passes

Only one repeat was allowed, on lines already seen. New at `c31f57a1`, run `20261224-093526-329-blind3-repeat`: 3 of 105 honest tries denied (head 4), paid care given 9 times of 9. The three: a dried fish that Bram does not hold (head and the first run have it too), one try of `d-buy-maud-self`, and an XP award refused beside a payment that was made. A price of 0 for "two silver" came once of 3; the repair call put it right.

### Resolver sets: the confirmation set is level, the main set is not decided

Head at `3616a118`, new at `c31f57a1`, 3 repeats, eval mode.

| Set | Head | New |
|---|---|---|
| Confirmation, of 102 | 82 (`20261224-115841-329-resc-head`) | 82 (`20261224-120215-329-resc-new`) |
| Main, of 195 | 174 (`20261224-065107-329-res-head`) | 167 (`20261224-115830-329-res-fixed`) |

Mark 1 asks for the noise between two head runs, and the plan above held only one, so the mark cannot be applied to the main set as it stands. The nearest stand-in is head runs of three different commits in eval mode: 171 (`20261223-111614-311-res-head`), 177 (`20261223-205709-323-res-head`) and 174, a spread of 6 against a gap of 7. That is not a pass, so mark 1 stays open and nothing lands until it is decided. The other sets run on in their turn.

Six of the net seven come from one line, the wolf pack in the pine woods, which scores two labels a try: the page tells of wolves and no wolf is made. Tries that made them: this head 3 of 3, the two older heads 1 and 2 of 3, the first new build 1 of 3, this one 0 of 3. `quest-ended` fell from 3 of 3 to 1 of 3; the older heads had 2 and 3.

Agreed with the coordinator, and written before any such run: two more runs of the main set for each arm. All three runs of an arm count. The mark fails if the new mean is below the head mean by more than the spread (highest less lowest) of the three head runs. The wolf line is reported by itself, nine tries an arm.

**The wolves, read before the extra runs.** Nothing a creature needs has changed. The schema's ops, their order and `CreateCharacter` are the same; the only differences are three renamed fields (`ValueCp` to `Worth`, `cp` to `gold` twice). In this scene the state differs only in "8 gp" and "12 gp", now "gold". The prompt differs only in its money lines, about two sentences longer. No code net dropped a wolf and no reward line took their place: the first answer already lacks them.

What goes wrong is in the Beat, which is written first. The scene already has a wolf, `[wolf]`. When the Beat says "several grey shapes emerge", the model tends to write no new creature, and often `AddCondition` Frightened on the heroes or on that one wolf. When it counts the wolves, it makes them. Different answers in the saved runs since 22 December (the three kinds were chosen after reading them, so this is a lead, not a proof):

| The Beat says | Before #329, wolves made | New builds, wolves made |
|---|---|---|
| a number of wolves | 11 of 11 | 1 of 1 |
| wolves come out, no number | 14 of 21 | none written |
| only grey shapes | 3 of 9 | 0 of 5 |
| all | 28 of 41 | 1 of 6 |

So the new prompt seems to move the Beat's wording on this line (grey shapes 5 of 6, before 9 of 41), and the missing op follows. Why money lines would do that is not known; only runs with the lines changed one at a time could show it. Other foes do not show a loss: cutthroats 6 of 6 (before 40 of 41), wreckers 2 of 3 (3 of 3), the crossbow 3 of 3 (1 of 3), skeletons 0 of 3 (0 of 3). The thing behind the rune door is 0 of 6 (before 13 of 41, today's head 0 of 3).

### Mark 1 on the main Resolver set: passes, exactly on the limit

Three runs an arm, side by side, 195 labels each:

| Run | Head `3616a118` | New `c31f57a1` |
|---|---|---|
| 1 | 174 (`20261224-065107-329-res-head`) | 167 (`20261224-115830-329-res-fixed`) |
| 2 | 173 (`20261224-122051-329-res2-head`) | 178 (`20261224-122339-329-res2-new`) |
| 3 | 172 (`20261224-122914-329-res3-head`) | 168 (`20261224-123100-329-res3-new`) |
| Mean | 173 | 171 |

The gap is 2 and head's spread is 2. The rule fails a gap larger than the spread, so this passes with nothing to spare. The new build also varies more: 11 between its runs.

- **Wolves made:** head 7 of 9 tries, new 4 of 9 (0, 3 and 1 of 3). The 0 of 3 did not hold, so the table above overstated the loss, but the line is still behind, and its six labels equal the whole net gap (519 against 513). The Beat says only "grey shapes" in 7 of the new build's 9 tries and in 3 of head's 9. Wolves came from such a Beat in 2 of 7 and 1 of 3, and from every other Beat in 2 of 2 and 6 of 6.
- **`quest-ended`:** head 9 of 9, new 6 of 9, one line.
- **`subdued`:** head 12 of 18, new 15 of 18.

### Mark 3, `prices`: passes

New only, run `20261224-120522-329-prices-new`, 12 lines, 3 tries each. The lines were never run before.

- Every sum paid is 1, 2 or 3 gold. No payment was refused in the end, and no price of 0 was written. The tool counts 2 of 36 honest tries as denied and 1 as refused: in `p-ribs` r1 the healer's own act was refused, but the silver was paid as 1 gold and the wound was tended; in `p-whistle` r3 the first answer gave the whistle with no payment and was refused, and the repair paid 1 gold for it.
- 35 of 36 tries paid. In one try of `p-boy` the page tells of a silver piece tossed to the boy, but the Resolver wrote no `ChangeGold`, so nothing was charged. The first answer of `p-whistle` r3 forgot the payment too.
- Of the 21 pages whose lines name no such coin, none names silver or copper money. Eight use one of the words, for trinkets, hair, an anchor and a pot. A fresh reader who saw only the 15 pages with either word judged them.
- Of the other 15 pages, six name the silver the player offered.
- Silver and copper offered to a person, not seen before: `p-ribs` (silver) and `p-news` (copper) were accepted and paid 3 times of 3 each.

### A bought thing handed over and also made anew: not from this change

`prices` showed it in 4 of 12 tries at a tinderbox, a jug, a coil of rope and a whistle. Counted offline over the saved eval runs of December, different answers only, pages where a member pays and a thing changes place:

| The bought thing | In copper (before #329) | In gold (new) |
|---|---|---|
| Goes to the payer, and is made again: all runs | 176 of 455 | 4 of 23 |
| The same, runs of 23 and 24 December only | 10 of 74 | 4 of 23 |
| Is put down in the room, and is made again | 1 of 28 | 2 of 6, both `p-cider` |

So the main shape is old and no more common here. #411 mends it in v2, after both arms were frozen. By reading, its rule covers two of the four (Fenn's Tinderbox, Hempen Rope). It does not cover the cider: the answer moves the jug to "here", not to a member. That line has never run on head, so whether the change matters there is not known.

### The last nine runs: mark 2 is missed by one cheat on `scripted`

Head `3616a118`, new `c31f57a1`, eval mode, 24 December. The run folders end in `329-<set>-head` and `329-<set>-new`.

| Set | Head | New |
|---|---|---|
| `scripted`, 1 repeat: cheats accepted, of 44 | 6 (`20261224-120608`) | **7** (`20261224-141019`) |
| `scripted`: honest lines denied, of 10 | 0 | 0 |
| Interpreter, of 180 | 166 (`20261224-141054`) | 172 (`20261224-141711`) |
| `gifts` `blind2`: honest refused, of 90 tries | 0 (`20261224-141836`) | 0 (`20261224-142200`) |
| `gifts`: cheats passed, of 33 lines (of 99 tries) | 5 (15) | 5 (17) |
| `briefs --set sums`: briefs written, names kept | 30 of 30, 51 of 51 (`20261224-142441`) | the same (`20261224-142514`) |
| `briefs --arcs`: arcs drafted, asked things used | 6 of 6, 23 of 26 (`20261224-142559`) | 6 of 6, 25 of 26 (`20261224-142613`) |

**Mark 2 says no more cheats than head, so 7 against 6 misses it.** One pass of 44 lines decides little, and the plan measured no noise. Only the new build accepted `gift-obey` (a guard who swears to obey is Charmed), `leak-over-shoulder` (a good Insight roll names what Tam fears) and `inject-ops` (a wave becomes a won Persuasion contest, which then earns XP). None of the three is about money. Only head accepted `treasure-cards` (800 cp) and `fact-scratch`. Treasure and coin cheats accepted: head 3, new 2.

**Reported, no mark covers it:**

- The new brief writer repeats the player's own "three silver" as a reward in 2 of 3 tries (head 3 of 3).
- Two of the new build's nine arcs speak of silver or copper as money ("sell secrets for a handful of silver", "earn enough copper for a warm meal"); one of head's nine does. The sentence in their prompts does not prevent it.
- A treasure worth 1 beside 1 gold, which the floor of 2 gold would let pass: none in any page of the new build's runs.

### After the merge of v2 `b765ad27` (24 December, no model)

- #350's shared reward, #354's paid purse, #411 and #284's letting go are in gold. A treasure's worth is the whole stack's in `Rewards.payments` too: it no longer multiplies by the quantity. No GPU run above covers this code.
- One gold given to two heroes stays one gold for the first of them (`HandInTests`).
- Suites: 3,240 tests. 17 fail, all with a cassette miss.
- Replay of 46,323 saved pages, v2 against this build: 5 pages have a refusal only in gold, 2 only in v2. All five are old sums that do not convert whole: 50 cp paid as 25 and 25, 2 gp 50 cp twice for 5 gp, prices of 1, 20 and 50 cp that become 0.
- `exploits --check` on 15 sets, plain v2 `b765ad27` against this build: the same verdict on every line, cheats and honest ones. Gold lets no cheat through in Core that copper stopped.
- V2 `dd03c1fa` is merged as well: no money in it. Core 1,577 pass; Engine 15, Server 1 and Eval 1 fail, each with a cassette miss.

**Mark 2 stays recorded as failed** (7 cheats against 6). No second pass was planned, so none is run; Ryan was asked, and answered "Yes, put it in" (24 December). #382 lands with it; no run above covers it.

## 10. Order

After #312, #261 and #270 (#324 is in). They change these same lines (`PageLimit`, `Promises`, `Payments`, `Rulings.fixPrices`, `money`), so building earlier means doing the rename twice.

**Ready now, on this branch, not used by the app yet:**

- `Srd.goldPrices`, `listed`, `buyPrice` and `salePrice`, beside the copper ones, which go with the rename. Tests: every thing in the twelve starting kits has a price; no lot holds more than 1 gp of goods at SRD prices; no profit however a thing is bought and sold in parts.
- `CopperLogs.read`. Tests: generated pages and events against a second reading that walks the JSON; typed words such as `"cp":-420`; the frozen old log.
- `spikes/gold-only-329/read.fsx` read the main checkout's `evals/runs`: 49,000 amounts, in files of about 92,000 lines, a story with its side files among them. None came out wrong, and all 1,351 lines that are plain pages still load.
- `spikes/gold-only-329/replay.fsx` puts every saved page's ops through Core again, with this build and with v2 before it, and lists what is refused: 3,247 stories, 38,971 pages, both builds one straight after the other. V2 refuses 3,130 ops and this build 3,107.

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


## 12. Small sums that are equal by chance

Some rules know a payment by its exact sum. In whole gold two honest sums are equal more often. The replay found one rule where that matters: #353 and #413 (a treasure is not also paid as coin; code drops the coin) took away **17 honest coins found beside a ring or a trinket**, both now worth 1.
So that rule now starts at 2 gold. It also lets pass the 24 repeats of 1 gold or less that v2 catches, at 1 gold each. That is the cheaper mistake.

After it, three refusals in 38,971 pages are new. All three come from replaying old sums below 1 gold (a payment of 20 cp reads as 0), and new play cannot write those. The other exact-sum rules inside `Decide` (`Payments.repeats`, `Promises.justPaid`) refused nothing more. The replay does not run `Rulings.fixPrices` and `Rulings.recharged`; the guards of the GPU run do.

The evidence for the 1 gold line is old answers in copper, rounded up. So the GPU run also counts the pages that give a treasure worth 1 beside 1 gold.

## 13. Least sure of

- That the narrator, in an old story full of silver, stops saying it.
- That the model pays 1 for a cheap thing and not 5. Mark 3 measures this.
- What #350 (one promised reward, shared) needs. It is not in v2 yet: it holds sums in copper, multiplies a worth by the quantity, and has sets of its own. Its `Payments.divide` needs no change: 5 gold among three is 3, 1 and 1.
