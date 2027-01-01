# We share the gold out

1 January 2027, from the unseen sheet (`sheet-2-read.md`: gold-07, thing-07, gold-11). The player plainly orders a split; the log keeps the coin with one hero.

## The causes, from the saved calls

- **gold-07.** The Resolver takes the dead man's purse, makes it a second time, and writes a share for each hero (6 and 6; the purse holds 22). Coin beside a treasure that holds
  it is the same money twice, so `TreasureCoin` drops both shares (`moneydropped` 2), and the purse stays whole with the hero who took it.
- **thing-07.** The hero's own gold is charged for the part that is given back, and the purse goes to the other person too.
- **gold-11.** The roll is won, but the answer's page stops at the stake on the table, and a question then finds the coin with the other player.

## The rule (code alone; not the parked question of #628)

1. **A plain order to share** ("we split the purse", "Mira shares the gold out evenly with Bram") divides the coin that the log has with one hero: a purse that is a thing, or what one hero got on this
   page or last. Equal shares for the heroes, what is over to the one who held it. The purse is then gone. A hero's other gold is not touched.
2. **A part of a purse handed back** comes out of the purse, once.

In any doubt the answer stands: a wish, a later time, a question, somebody who is no hero, another number of ways.

## Marks, written before the code and before any run

| | Mark |
|---|---|
| 1. Saved pages: coin moved between heroes where the line does not ask for it | 0 |
| 2. Saved pages and tests: the party's gold and treasure changed by a split | 0 |
| 3. The two spent sets of #628 (130 lines, seen; words alone): a line paid that is not EVERY | 0 |
| 4. Fresh lines (`evals/mechanics/shares.json`, by the one who mends it), 3 tries: `split` right in 3 of 3 | 6 of 8 |
| 5. The same, `no-split`: coin shared out, in any try | 0 |

Mark 3's catch (EVERY lines paid) is reported and is no mark. 
## The stake (marks written before its code)

A hero bets a sum with one person who is no hero, the words name that sum alone, and the page has one roll of that hero. Won: the hero has the other's stake. Lost: the other has the hero's. No roll: the
answer stands. The other can lose no more than they have.

| | Mark |
|---|---|
| 6. Saved pages changed where the line bets nothing | 0 |
| 7. Tests and live: a winner who is poorer, or a loser who is richer | 0 |
| 8. `evals/mechanics/stakes.json` (seen), 3 tries: right in every try with a roll | 3 of 4 lines |

## What was built, and what the runs changed (`Core/Rules/ShareCoin.fs`, events only, after `FoundCoin`)

- The first live run (`20270101-101935-share-new`) showed the answer leaving the named purse on the dead man and making up small sums. So a purse that the line names and that lies there, with nobody alive
  who could claim it, is shared as well, unless a roll of the page was lost; and what the answer moves between the heroes beside the purse is not paid on top of it.
- The doubt about time and wishes is read in the sentence that gives the order, and words that pay somebody else in the whole line. This was fitted to the sets of #628, so their counts are not blind.
- The stake: my first version took a trader's purse for all their money; the till is where it is. And "the other can lose no more than they have" holds for a trader only: the log does not say what anybody
  else owns (`BothSides`), so a hero who wins has the whole stake. The sum is no more than the hero has, nor than the page's limit.
- **thing-07 is half mended.** In the log the prisoner still has the purse, and nothing says that he is bound. No words take it from him without a roll, or theft would be free; but the hero no longer pays
  from their own gold for it. When the purse is the hero's, the part comes out of it, the rest is the hero's, and the purse is gone.

## Results

| Mark | Result |
|---|---|
| 1. Saved pages, coin moved unasked | **0** of 81,273; and of 4,503 pages of the mechanics runs only lines that order a split, a bet or a part back (`spikes/share-coin/sheets.fsx`) |
| 2. Totals changed by a split | **0**: the sum is shared as the log has it (tests) |
| 3. Spent sets of #628, not EVERY but paid | **0** of 102 (caught: 19 of 58 EVERY; the rest are other wordings, and the answer stands) |
| 4. `split`, 3 of 3 | **missed: 5** of 8 (19 of 24 tries; 14 before the lying purse, `20270101-102557-share-new-2`). Two tries lost the roll for the purse; `split-08` has a second 35 gold in its scene, and the answer takes that one |
| 5. `no-split`, coin shared in any try | **missed as written**: in `keep-03` the answer itself gives the other hero coin for shared bread (2 of 3). The rule did nothing there; an older fault |
| 6. Saved pages changed by the stake without a bet | **0** |
| 7. A winner who is poorer, a loser who is richer | **missed once** in the second run (the answer also moved a thing, so the page went the way of a sale, where the rule was not asked); mended, then **0** of 10 rolled pages in the third (`20270101-103202-stake-new-3`) |
| 8. `stakes.json`, every rolled try right | **missed as judged: 1** of 4 lines. The facts ask that a tinker and a chandler lose coin that the log does not know they have, and the answer moves other things. The hero's own gold is right on all 10 rolled pages (4 of 4 lines) |

On a page with no roll (two tries of a throw of dice) the answer still takes the hero's stake and gives it to nobody: left.

The three lines of the sheet, by the saved answers: gold-07 11 and 11 (was 22 and 0); gold-11 the winner has 5 more (was 5 less); thing-07 no coin moves (was 3 less).

## "We split our gold" (the same day, from play by hand on batch 37)

"We split our gold evenly between us", with 7 and 4, gave 4 and 7: no purse and no gain, so the answer's sum stood. Where the line has the heroes share **our** gold ("our coin", "the gold we have") and none
was found or paid just now, their own purses become even: the total is kept, the odd coin is with who had more, and a companion's purse is their own. That page is now 6 and 5; of 81,273 saved pages none changed.

**The same line once more, by hand on batch 38:** the storyteller wrote both shares and nobody who gives (-3, +3, +3, +1), so 4 gold came from nothing and the rule stood aside, for a gain may be a find. Where the line orders the share and nothing else it cannot be one, and the purses become even then too (`isOnlyShare`).
