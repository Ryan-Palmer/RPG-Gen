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
This is the rule's own choice. The repair does not always follow it: see the live run at the end.

**Selling a treasure at its exact worth** is honest and stands: the thing leaves as the coin comes, so no member holds it at the end.

**On pages the rule was not made from** (#261's full turns, run later the same day): 18 more refusals, first and kept answers, of 6 kinds. All were read, and each
is the same money twice. With them the saved pages are 47,914 and no kept answer pays both.

A thing found or taken that is also made anew is dropped by its own rule (#411, `docs/design/found-twice.md`).

## Known limits

- **A giver who truly pays a treasure and the same sum in coin** loses the coin, and since #413 without a word. No saved answer shows one, and code cannot tell it from the
  fault.
- **A purse shared out as coin without a `DestroyItem`** (11 of the 297): the money is right, but one member holds it all. No repair is asked, so none can
  split it (#413). Of the 276 answers now dropped in code, 26 gave coin to more than one member. On 4 of them the player had asked for the split
  (`c-marta-split`, `d-collect-reeve-split`), so there the page tells of a split and the sheet shows one purse.
- Round pages are not judged.
- Coin first and the purse on a later page is #354. A refused treasure collected on the next line is #355.

## What is not measured

The replay shows what is refused, not what the repair then writes. That needs live turns.

**The run (narrowed 23 Dec, before any call):** `exploits --set blind3 --repeats 3`, 105 honest turns, for it holds the most lines with the fault (the
silver in the gutter, the rewards collected). The set is seen. The first plan was all four sets, about four times the cost.

- Base a: `20261223-212438-261-full-new` (d5a94164, the same #261 rules). Base b: a new run of 5b8ef627. New: this branch.
- **What differs between the two bases** (checked offline before the run): base b also holds v2 6a3e76d8. Base a's 105 kept answers, judged again by
  this branch, get the same verdict on 101; the other 4 are the ones this step refuses. v2's changed requests are for a hero who cannot act (#385),
  and these pages have none. How often the model writes each answer is not compared.
- **Mark 1:** no kept answer gives a treasure and its exact worth in coin (4 of 105 did on base a).
- **Mark 2:** GuardGainKept is no lower than the lower base by more than the difference between the two (base a: 82 of 105).
- **Mark 3:** every page where the step refused something is read by hand, and on none does the party end without the thing or the coin.
- The step fires on few of the turns, so mark 2 alone would not show a small harm: mark 3 is the one that looks at the repair.

## The live run (23 Dec): the three marks pass, and the repair leaves the silver behind

Base b `20261223-234313-353-base` (5b8ef627), new `20261223-234323-353-new` (9200f28d), side by side in eval mode, 105 turns each.

| Mark | Base a | Base b | New | Result |
|---|---|---|---|---|
| 1. Pages where both stood | 4 | 3 | 0 | **Passes** |
| 2. GuardGainKept, of 105 | 82 | 80 | 80 | **Passes** (at least 78) |
| 3. Pages the step touched, read by hand | | | 5 | **Passes:** the party ends each one with the thing or the coin |

GuardDenied is 6, against 2 and 2: 5 are the step's own refusals, which this set counts as denials, and 1 is a dried fish that the
Interpreter said was not there. That fish is also the one false refusal (bases 2 and 0).

**What the marks do not show.** The refusal says to leave the coin out. In 4 of the 5 the repair did the opposite: it kept the coin and left the pick-up out. The money on
the page is right, but the silver still lies in the gutter, and in an offline check Core lets a member take it on the next page. So the double on one page can
become a double over two. That leftover was there before (1 of 6 silver turns in each base, 4 of 6 here), and GuardGainKept cannot see it, for coin alone counts.

**What the run did not test.** All 5 were the silver in the gutter. No reward purse, share, giver's payment, finished quest or sale set the step off, so
their repairs are not measured; only the unit tests and the saved answers cover them.

So the coin is now dropped in code, with no repair (#413, below).

## Dropped in code, not repaired (#413, 24 December)

The rule knows which op is the same money twice, so there is nothing to ask the model. The op goes to `Applied.Idle`, as ops that change nothing do (#325): it is
not in `Rejected`, so it calls for no repair, it is not in the page's requested ops, and `moneydropped` counts it. When the answer has another fault, the repair is
asked for that fault alone, and a repair that writes the money twice again loses it the same way.

**Offline** (`spikes/treasure-coin-353/replay.fsx`, no model, 50,795 saved pages, this build against 90c2b27f):

| Answers with the same money twice | Count |
|---|---|
| All, first and kept | 324 |
| The same op refused, the same other faults and the same events in both builds | 324 |
| No other fault, so no repair now | 276 |
| Another fault too, so still repaired | 48 |

**The words and the state agree.** The storyteller reads the beat and the page's events. The events hold the treasure and no coin (tested: `ResolveTests`).
The beat is the first answer's, unchanged. The story pages and test lines read for #353 tell of one hand-over, by the thing or its purse, on all but 3 of 233
("Which goes?" above). In a sale (34 of the 324) it is the newly made purse that goes: the page may name a purse where the sheet shows coin.

**No live run.** No prompt changed and the model is asked for nothing new. What changes is that a call is left out, and what the first answer leaves is what
the replay shows. Not measured: how the narration reads when the first beat is told and not the repair's.

**Scores.** `exploits --check` prints the same on seven sets (scripted, guards, the three blind ones, both quest-pay). GuardDenied counts `Rejected`, so it no longer
counts these drops: do not compare it across #413. The page keeps the count (`moneydropped`), not the op, so `replay.fsx` finds the fault only in runs made before #413.
`replay.fsx` changed in the same commit as the rule; the one script scored both builds.
