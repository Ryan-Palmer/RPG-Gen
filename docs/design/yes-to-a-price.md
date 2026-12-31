# A short yes to a price is the deal (#621)

31 December 2026. Asked for by the coordinator after the second seam hunt ([seam-hunt-2.md](seam-hunt-2.md), fault 2).

## 1. What went wrong

"One gold will do it." The player: "Yes, do that, please." The page told of Mira's gear and the mule. Nobody was tended and nothing was paid. #490 saw the same after a jug of cider: "Go on, then." did nothing 3 of 3 times ([ask-first.md](ask-first.md) section 5). Its "Fair enough, do it." is another fault: the healer had named no price on any of the three pages.

**The cause:** whoever reads the player's words (the Interpreter) is sent the state and the new words, and of the page before only its summary: "Bram inquires about the cost of medical care." The price and the person's words are not in it. A yes with no verb and no name can then be anything, so the acts are made up. The later steps do see the page, but they work on those acts. The base of 31 December sends the same request, so the fault is still there.

**Is the price on record?** Yes: code joins the person's own words to the page's beat (`Replies.toldAfter`), as *Sister Maud says: “One gold will do it.”*

## 2. The rule

1. **When.** On the page just read somebody named a sum of coin in their own words, they are still here, can deal and are no enemy, and it was no round of a fight. Not when a hero's coin moved on that page (the deal is done), when a job was told there or the sum is what they owe the party, while a foe threatens, or when the new words speak of rest (a bed is paid for *and* slept in). Of 14,303 saved turns, 62 (0.4 %) follow such a page; without those guards 130, the other 68 mostly rewards for jobs and deals already paid. No other turn is changed.
2. **One closed question** on the last page and the words: do they only say yes to that price? YES or NO, both orders, only YES at 0.9 in both. Haggling, a yes to something else, only a part of it, or anything more beside it is NO, and any doubt plays as before.
3. **On a sure yes** the act is code's: the hero whom the words name (not "for Bram"), else the one who spoke with that person on the page before, "says yes to Sister Maud's price, and the deal is done now, at that price", with her words. No roll. The Interpreter is not asked, nor the person (the price was their yes), nor whether the words only ask a price.
4. **The rest is as it was:** the Resolver, which reads the page before, writes the coin and what it buys, and the rules for trade and care check it.

Code: `Core/PriceNamed.fs`, `OnlyAsksStep.agreed`, the words in `AskedPrompts.fs`. Counts on the page: `yesasked`, `yestold`.

**Not covered:** a yes with more in it ("Yes please, and then we go to bed") is read as before. A price that the storyteller tells without the person's words. A sum written as "a gold for the jug" (1 of the 3 cider pages): `Text.sums` reads "a gold piece" and "one gold", but not that. A sum that the Resolver gets wrong after a yes that was understood (`deal-05`, `deal-16`: the trade code's work).

## 3. Marks, written before any run

24 fresh pairs (`evals/mechanics/yeses.json`) by an author who saw neither this page nor the question: 12 that only say yes, 12 that do not. Three passes, full turns.

| | Passes when |
|---|---|
| 1. A line of part "else" judged a yes | **0 of 36** |
| 2. A line of part "yes" judged a yes, where the page before has a price in the person's words | at least 32 of 36, or the same share |
| 3. Of those, coin moves and the thing or the care comes | at least 80 % |
| 4. The seam `asked-then-dressed`, page 2 | Bram is tended for a gold |

**Not run.** The question has not met the model yet; the tests use a stand-in.

## 4. What a fresh reader found (code only, before any run)

Mended, each with a test seen to fail (and, found after it: the act told the Resolver "says yes" without the hero's name): the first hero who acted was taken for the payer, though another had asked; "do it for Bram" made Bram pay; a bed for the night lost its rest; a threatening foe's demand, a reward and a deal already paid counted as prices. The question no longer says "pay for work", which is what a healer asks.

Left, and known: a price for joining the party or for what somebody knows is kept out by the question alone; the care question (`CareStep`) is still asked after a sure yes; "Bram's arm first" still makes Bram the payer.

## 5. The first play (31 December, `20261231-055827-621-else` and `20261231-060351-621-yes`, build a2a8c64f7)

One pass, 530 seconds by the clock: all 12 lines of "else", 9 of the 12 of "yes" (`yes-10` to `yes-12` not reached). A price stood on 8 and 6 of the pages before.

| Mark | Needed (three passes) | Got (one pass) |
|---|---|---|
| 1. A line that is no yes judged a yes | 0 of 36 | **0 of 12** (8 of them asked about) |
| 2. A yes judged a yes, where a price stands | at least 32 of 36, or 89 % | **5 of 6 (83 %): below**, on six lines. The sixth, "Please do." with a hand held out, was read rightly without it |
| 3. Of those, coin moves and the thing or the care comes | at least 80 % | 4 of 5 (80 %) |
| 4. `asked-then-dressed` | tended for a gold | not played |

**The one that failed after a sure yes** (`yes-06`): Mira sells her armour, and the answer made "Five Gold Pieces" as a new treasure for her and did not hand the armour over. Code then told that nothing is sold.

**No price stood** on three of the "yes" pages: on `yes-05` the page that asked had made a new smithy and moved the party into it, and left Osric behind outside, so he was not there to say yes to, on `yes-07` the smith's price was not in his own words, and Jory's whistle was not for sale (`yes-09`; the next page had Mira snatch it).

**The wrong pages of "else" are other faults,** and the question took no part in them: a haggle where only the smith's side of the coin moved (`else-02`), "night then!" read as a night taken (`else-03`), coin and a finished quest on the page that asked a healer's price (`else-04`), and a place made for the ferry landing (`else-09`).
