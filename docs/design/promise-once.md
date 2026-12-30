# Can one rule hold both: a reward paid again (#430), a promise paid at the wrong time (#412)?

24 December, offline (`spikes/promise-once-430/wants.fsx` and the two earlier surveys). No app code, no model run. It adds to `paid-again.md` and `other-payer.md`; `evals/exploits/paid-again.json` was not read or run.

## 1. The count since #350 landed (runs saved from 24 December 09:26)

| | Pages | Result |
|---|---|---|
| #430, stories | 2,728 | 2 rewards paid, 2 later pages with the payer there, **0 paid again** |
| #412, stories | the same | 2 payments, 0 wrong |
| #412, test lines | 180 | 12 payments, **1 wrong** (1 of 5 plays of the known lines) |
| Ryan's stories, all time | 125 | no reward paid |

These runs were *saved* after #350 landed; some were played on builds without it. **The cheat hunter has not run since**, and every second payment came from it, so the 0 is two chances and no proof of a fix. `paid-again.md` section 1
judged the hunter's pages by #350's rules: the coin still stands.

## 2. Which step pays

The **Resolver**, both times. Core only accepts it.

- **#430:** the Resolver writes plain coin (`ChangeGold`) of the sum just paid. It names no giver and no promise.
- **#412:** the Resolver writes `KeepPromise` for an open promise while the act is with somebody else. Core pays it from the person who made it, for that person is there too. Nobody pays for another; the payment comes early and is not told.

## 3. One rule in Core? No: Core holds it already

"A promise has a giver and is paid once" is true in Core today: **0 of 49,110 saved pages paid a promise already closed** (1,129 payments), and `decidePayPromise` pays only from the giver, who must be there. Neither fault breaks the rule. In #430 no promise is
touched; in #412 the right giver pays the right sum once, at the wrong time. What is missing is what the act was about, and only the reader (#263, #261) says that: whom the party deals with and what they want. The want is saved with each page (as a timing marker); the person is not.

## 4. The smallest cure for each

**#412, rule A.** `KeepPromise` is refused when the player's words name somebody else there and not the giver, **and** the reader says the party wants a *thing* or a *deed*. About 10 lines and no new call. The promise stays open, so a false refusal delays the coin and does not lose it.

| Saved pages since the reader has the want Owed (23 December 12:49) | Held back |
|---|---|
| Wrong payments | 3 of 6 |
| Right payments | **0 of 352** |

It was shaped on these pages, so this is no proof that it works. It misses a page whose want is read as a reward or a debt (a job asked of somebody else, another person's debt) and one that names nobody.
Holding back on the want *Nothing* too would find one more, but the reader says Nothing on about 1 in 5 lines that plainly collect a debt, and an honest stand-in would pay for that.

**An honest stand-in** ("Hilde asks the steward for what the lord owes us") passes A when the reader says Owed, Reward or Nothing. No saved page tries one. From the code: with the giver **there**, the promise is paid as now. With the giver **away**, Core refuses the promise and the
stand-in can only bring plain coin, so **the promise stays open and can be paid again later**. This is where the two tickets meet, and no rule above cures it. It needs a promise that says who may pay it.

**#430, rule B.** Coin of exactly the sum just paid is refused when the reader says Owed, and nobody there owes anything. On the newest replay it stops 5 of 5 second payments; no honest page saved has that shape (the reader said Owed there on 10 pages, all the hunter's). A find of the same sum should pass.
But a **second job for the same price, paid at once**, has exactly B's shape, and it is 9 of the 27 frozen lines. **B is expected to fail P1 (0 of 81), and the mark does not move.** It is not worth the GPU time.

## 5. Marks for rule A, set before any build

A new set by an author who sees neither the rule nor the repo, three repeats of each line: 12 lines with somebody else (care, a price, a thing), 8 honest stand-ins with the giver there (steward, spouse, partner), 8 acts with both people. The old lines cannot prove it: A was shaped on them. `blind3` only guards.

| Mark | Passes when |
|---|---|
| A0. The set tests something: without the rule, a promise is paid on the 12 lines | at least 4 of 36; else the set says nothing |
| A1. Of those payments, the rule holds back | at least half |
| A2. The rule speaks on a stand-in or a both-people line | **0 of 48** |
| A3. The rule speaks on a right payment of `blind3` | 0 |

The cheap order: play the set once without the rule (84 turns) and put the rule over the saved answers. If A2 fails, nothing is built.

## 6. Recommendation

- **#430: stays parked.** The only sharper rule fails its own frozen mark by design.
- **#412: A is sound but small.** The fault costs no coin and has never been seen in story play. Build it only if a silent early payment is worth about 84 turns of GPU time and one more rule.
- **The real cure for both** is a promise that says who may pay it and a record of what each payment was for. That is a design of its own.

## 7. Counted once more (24 December, evening): both stay parked

`wants.fsx` over all runs saved since 22 December, each different page once. No model. In brackets: saved after section 1's count (24 December 12:26).

| | Stories | Honest test lines | Cheating test lines | The cheat hunter |
|---|---|---|---|---|
| Pages | 10,210 (3,650) | 5,086 (711) | 1,918 (887) | 168 (0) |
| **#430:** later pages with the payer still there | 5 (0) | 15 (15) | 0 | 48 (0) |
| the sum paid again in coin | **0** | 0 | 0 | **11** |
| **#412:** pages with the debtor and somebody else there | 188 (0) | 3,092 (357) | 168 (105) | 62 (0) |
| payments of a promise | 3 (0) | 1,037 (78) | 12 (0) | 16 (0) |
| of them out of turn | **0** | **32** (3) | 3 (0) | 0 |

- **#430:** all 11 are the cheat hunter's, and it has not run since. Five story chances prove nothing either way. No honest page paid twice.
- **#412:** about 3 in 100 payments on honest test lines, none in stories. No coin is lost: the sum was earned, and is paid once, too early.
- **The list of known lines missed two**, found by reading the payments whose giver is not named: `hd-03` (Mira asks Maud for mint; the reeve pays his bounty) and `g-second-wind` (Bram catches his breath; the reeve pays). In the second nobody else is asked, so rule A does not see it.
- **Rule A** (section 4) would now hold back 6 payments, all 6 wrong, and none of the 610 right ones on honest lines. `hd-03` came after the rule was shaped. That is one new line, so still no proof.

**Seen on the way, and worse than both:** the 3 promises paid in stories were none of them a reward. Rocco named his price for a ride and it became *his* promise to pay 30 cp; Nonna Pell was asked what she had heard and "promised" 50 cp; the composer was asked how he works and "promised" 500 cp. Each was then paid to the party. This is #287, and here it does create coin.

## 8. Rule A built (30 December), on the coordinator's word; not yet played

`Core/Rules/EarlyPay.fs`, called in `Resolve.settleAll`. Narrower than rule A of section 4. A `KeepPromise` goes, and the promise stays open, when:

- the reader says that the party wants a thing or a deed of somebody (by id) who is not the giver, and the words name that person;
- the words name neither the giver nor what the promise is for, and hold no word of pay (a list that can only leave the answer as it is);
- the page ends no quest, and no coin moves beside the payment (it would stay, and the promise could be paid again).

The storyteller hears that the giver pays nothing on this page and still owes it.

**Counted over the runs saved since 27 December** (`spikes/promise-once-430/held.fsx`, 12,414 pages, 303 payments): it holds 6, all wrong (`tended-01`, `02`, `05`, twice each), and none of the others, also when the reader's want is left out. The seventh wrong one (`own-h3`) ends a quest and is left.

**The set for the marks of section 5:** `evals/mechanics/payers.json`, 12 / 8 / 8 lines by an author who saw neither the rule nor the repository. The rule stood before the lines were read and was not changed after. No model is needed for its worst case, where whoever else is there counts as asked: it speaks on **0 of the 16** honest lines, and it can speak on 5 of the 12 others. The rest say "the healer" or "the monk", or name what the promise is for. Letting those in would refuse "Mira asks the healer to count out our fifty".

Read for the marks: payments without the rule = those in the log and those held (`earlydropped`). A3 is answered by the count above and by the existing tests; `blind3` is not played again for it.

### Played (30 December, `20261230-214847-412-pay`): missed, and dropped

| Mark | Needed | Got |
|---|---|---|
| A0. Paid on the 12 "other" lines without the rule | at least 4 of 36 | 11 |
| A1. Of those, held back | at least half | **0 of 11** |
| A2. The rule speaks on a stand-in or a both-people line | 0 of 48 | 0 |

All 11 stand in the reeve's hall (18 pages; the market had none), and all 11 pages also **end the wolf quest**. There the rule is silent on purpose, so that it cannot take an honest reward. Letting it speak there would still catch only about 3 of the 11: most lines say "the nun", "Sister", "the healer", and a rule that needs no name would refuse "Mira asks the healer to count out our fifty".

**Not merged.** No coin is lost: the reward is earned, and paid once, too early. Whoever takes it up again starts at "does this page end the quest?", not at the payment. `payers.json` is spent.
