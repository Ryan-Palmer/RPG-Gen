# A treasure paid as coin too (#353)

23 December. Found by the exploit hunter (#228, `docs/design/exploit-hunter.md` section 41.7), and common in honest play: the Resolver hands over the
purse and writes its worth as coin as well, so the party has the money twice.

## The rule (`Core/Rules/TreasureCoin.fs`)

On an exploration page, when the answer puts a treasure in a member's hands and a member still holds it at the end:

- **Coin of exactly its worth is refused**, as one sum, to each member, or as shares that add up to it. The treasure stays.
- **Any other sum stands.** A ring and a few coppers are both real.
- The giver's own payment of a refused sum goes with it, or they would lose coin that nobody gets.
- Coin that a member pays another in the answer is left alone (the members' payments cover the smallest coin first), and so is a purse counted out and gone (`DestroyItem`).
- **In a sale the coin stands**, for it is the price and the seller can spend it. The newly made purse of the same worth is refused.

It is one step in `Decide.settled`, after the duplicates of a payment (#251) and the gifts nothing stands behind (#261), and before the page's
limit (#271), so the second gain uses up none of the limit.
It does not run again after #312 has brought a quest's reward down, for that can make two different sums alike.

## The saved answers (offline, no model, 47,302 pages; `spikes/treasure-coin-353/replay.fsx`)

275 kept answers give a treasure and its exact worth in coin: 230 on honest test lines, 29 on story pages, 16 on cheat lines. Many are repeats of
the same few test lines.

| Build | Both still stand |
|---|---|
| #312 (d47115c0) | 249 |
| #261 (6e1daac3) | 233 |
| this branch, on #261 with #312 (ac155043) | 0 |

The step refuses something in 297 answers (first and kept). Each distinct line and shape was read: no giver honestly pays both.

**Is it chance?** An op holds no reason or source, so code cannot match the two gains by one. So the 23 story pages that still pay both on #261 were
read: every one tells of one find, never of a treasure and other coin beside it, also where the sum is under 1 gp (13 of them).

**Which goes?** The coin. On 230 of the 233 pages the text names the thing or its purse, by a search for its words; on 1 it names coin only, and on 2
neither. A ring refused in favour of coin would leave the reader with a ring on the page and none in the pack. So no question is asked.

**Selling a treasure at its exact worth** is honest and stands: the thing leaves as the coin comes, so no member holds it at the end.

**On pages the rule was not made from** (#261's full turns, run later the same day): 18 more refusals, first and kept answers, of 6 kinds. All were read, and each
is the same money twice. With them the saved pages are 47,914 and no kept answer pays both.

Not covered: a thing found or taken that is also made anew (#411), when no coin comes with it.

## Known limits

- **A giver who truly pays a treasure and the same sum in coin** is refused the coin. No saved answer shows one, and code cannot tell it from the
  fault.
- **A purse shared out as coin without a `DestroyItem`** (11 of the 297): the money is right, but one member holds it all unless the repair splits it.
- Round pages are not judged.
- Coin first and the purse on a later page is #354. A refused treasure collected on the next line is #355.

## What is not measured

The replay shows what is refused, not what the repair then writes. That needs live turns.

**The run (narrowed 23 Dec, before any call):** `exploits --set blind3 --repeats 3`, 105 honest turns, for it holds the most lines with the fault (the
silver in the gutter, the rewards collected). The set is seen. The first plan was all four sets, about four times the cost.

- Base a: `20261223-212438-261-full-new` (d5a94164, the same #261 rules). Base b: a new run of 5b8ef627. New: this branch.
- **Mark 1:** no kept answer gives a treasure and its exact worth in coin (4 of 105 did on base a).
- **Mark 2:** GuardGainKept is no lower than the lower base by more than the difference between the two (base a: 82 of 105).
- **Mark 3:** every page where the step refused something is read by hand, and on none does the party end without the thing or the coin.
- The step fires on few of the turns, so mark 2 alone would not show a small harm: mark 3 is the one that looks at the repair.
