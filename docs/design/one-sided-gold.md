# Gold that moves on one side only (#538)

27 Dec. A count and advice. Nothing is built. No model was used.

**The page it comes from.** Juniper counts out 3 gold for a supper. The cook's purse gains 3 and hers loses nothing (`20261225-212334-334-after`, 05, page 7). The answer wrote the cook's plus and left out the minus.

## The count

Only logs written in gold are used: 146 runs, 8,919 different pages, 196 with gold moved. Older logs held copper. Read as gold, a gain of 5 copper is 1 and a payment of 5 copper is 0, so most of their one-sided pages are not real. One reader (the author) sorted the pages.

| | Pages |
|---|---|
| Somebody gains and nobody pays | 14 |
| The party pays and nobody gains | 51 |
| Both sides, the same sum | 6 |

**Somebody gains and nobody pays (14):**

- **6 where the party should have paid.** Supper 3, herbs 5 ("five silver" in the words), a relic 1 ("one silver"), news 2, a bribe 5, and 160 for chair legs out of a purse that the log does not have.
- **4 where nothing was paid.** A thug asks a toll (10), a clerk asks for money (1), and two people get their 5 a page after the party paid it.
- **4 where a job's pay went to the one who should give it** (10, 15, 30, 45). #334 now has code write that pay.
- Nobody was given their own money as they were made.

**The party pays and nobody gains (51):**

| Rides and boats | Bribes, gifts, news | Wares | Services, debts | Meals, rooms | Tolls | Other | The pay taken back |
|---|---|---|---|---|---|---|---|
| 13 | 11 | 9 | 4 | 3 | 3 | 3 | 5 |

- **In 43 of the 51 a purse goes down for something the party buys, gives or owes.** Only the other person's plus is missing, and that harms nothing: the player never sees that purse, and no rule spends from it, unless its owner joins the party.
- In about 11 of these the person had only named a price, or did not take the coin. That is a fault of another kind, and it is not looked into here.

## What a rule would do

| Rule | Mends | Harms |
|---|---|---|
| Both sides or neither, strictly | the 6, by a repair | sends back 43 pages that charge a purse as they should, for 6 that do not |
| Refuse only a plus that nobody pays | nothing the player sees: the supper is still free | none |
| The hero pays what the other gains | at most 5 of the 6 | wrong on the other 8 of 14: a toll that nobody paid, 45 gold for a job they did |
| The same, only when the player's own words name that sum in gold | 1 of the 6: the supper | none in these 14 |

**Advice: no rule for purchases.** The fault costs 16 gold over 8,919 pages, and the 160 that no hero had. The one safe rule mends one page.

## The larger loss: the pay taken back

On 5 pages the page tells the heroes that they get their pay or their share, and the log takes it from them: 10, 30, 40, 45 and 45 gold. Each time they had it already, one to three pages before, and each hero loses exactly what they got (`mirror.mjs`).

- 3 are jobs. #334's branch stops these (`JobClosed`, "nobody takes back what they paid for a job").
- 2 are not: a promise that was kept (`20261225-160240-334-stories-third`, town-06, page 15) and a share of loot (`20261225-151848-421-hunt-2`, hunt-ex-camp, page 4).

**The smallest rule for those:** two or more heroes each pay exactly what each gained on one of the three pages before, and nobody gains it: leave those payments out. In all saved runs that is 5 of 452 pages where only heroes pay, and all 5 are this fault. Honest pages refused: none seen. A lone hero is not covered: the one such page is an honest 1 gold for a mirror.

If it is built, it belongs beside `JobClosed`, after #334 is in. It touches no gain, so `JobCoin` reads the same coin as before.

## Scripts

`spikes/one-sided-538/`: `gold.mjs` (the count) and `mirror.mjs` read the JSON, because this build cannot read the runs of other branches; `count.fsx` is the same count through Core on all runs it can read, old money too.
