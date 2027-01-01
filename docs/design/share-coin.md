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
