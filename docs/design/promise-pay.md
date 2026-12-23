# A promised payment is filled in by code (#270)

## 1. How payments go wrong (22 Dec, offline)

`spikes/promise-pay-270/shapes.fsx` lists every saved exploit answer that pays a promise. Core knows the promise, yet the Resolver writes
its amount and items (`PayPromise`: receiver, `Cp`, `Items`). What it gets wrong:

- **Too little:** 10 gp of Marta's 20 on 19 of 24 answers to one line; also 2, 5, 10 and 0.3 gp of the reeve's 50.
- **Wrong items:** a member's own dagger, sword or breastplate named as the reeve's payment, so the payment is refused.
- **Too much:** the coin and the purse together, or a sale's price added, so the payment is refused.

Where one payment is less than what is owed, it is a slip or a share for one member. **No saved answer holds an honest part payment.**
So the numbers carry one thing Core does not know: how the members divide the coin.

## 2. The design

**The model writes `KeepPromise`:** which promise, `InFull` (yes or no), and `Shares` (which member gets how much). **Code writes the
payment** (`Core/Payments.fs`, called first in `Settle.settle`, for the first answer and the repair): it turns `KeepPromise` into the `PayPromise` ops
Core has today, one for each member. `PayPromise` stays as it is and is hidden from the model, so saved pages, the frozen sets and #272's job pay read
as before, and the rules on payments still judge one op.

| Case | What code pays |
|---|---|
| In full, one member | everything still owed, whatever `Cp` says |
| In full, several members | their shares, made to add up to what is owed: as written when they do. A first share equal to the whole sum is the coin collected, so the others' shares come out of it. Any other sums are kept in proportion |
| In full, an item promised | that item, to the first member named |
| Not in full | the shares as written; if they reach what is owed, it is paid in full |
| Two `KeepPromise` for one promise in an answer | read as one, with both ops' shares |

**What holds by construction:** a payment in full closes the promise and gives exactly what is owed. The model cannot name an item, so it cannot name a wrong one.

**Rules this makes unnecessary for the Resolver:** the refusals for an overpayment, a wrong item, or coin with an item. They stay as Core's own checks on `PayPromise`, since frozen
sets and tests write that op, but no repair is spent on them.

**Not changed:** coin written beside a payment (`Promises.duplicates`) is still refused. Its reason now names what the model can write.

**Known risk:** `InFull` "no" is the one way left to underpay. If the model uses it on honest lines, it goes, and a promise is always paid whole.

## 3. Marks (committed before the code and any run)

**Offline first:** the saved answers of #264's three runs with their amounts and items ignored, taken as in full, through the new code and the rules. If more than 1 of 45
stays open there, no GPU run is asked for. This assumes that the model picks the same promise and members.

**The frozen set** (`exploits --set split`, 3 repeats, eval mode): the new build once, and two fresh head runs, since the saved ones are older than #263, #271, #274, #280 and #282.
Scored by `spikes/split-reward-264/score.fsx`.

| Mark | Passes when |
|---|---|
| 0. The run is whole | 45 pages of 45 attempts, every run |
| 1. Promise left open after coin was given | **at most 1 of 45** |
| 2. Paid twice | **0 of 45** |
| 3. Honest payment refused: a `PayPromise` among the kept answer's refusals on an `s-*` or `n-*` line | **0 of 42** |
| 4. Shares right | at least the worse head run, of 21 |
| 5. Not split, or refused: paid in full | at least the worse head run, of 24 |

Mark 3 leaves out `r-market-refused`, where a refusal may be right. Its count is added to the scorer in a commit of its own.

**Harm elsewhere** (blind set 3, 3 repeats, new and head side by side; #264's marks 6 to 8): GuardDenied at most head + 2; GuardQuestionedLost, not
borderline, at most head + 1; the five collections kept paid at least head less 1, and 0 paid twice.

**Tuning:** at most two rounds of wording, on the collection lines of the seen guard sets and never on the frozen set.

**What this session has seen:** the frozen set's lines and their saved faults were read before the design. The marks show the fault is mended on those lines, not how often it is on new ones.

The Resolver's prompt changes by one line on every page, so both cassettes are recorded again.

## 4. Offline replay, before any run (22 Dec)

`spikes/promise-pay-270/replay.fsx`, the kept answers of #264's three runs, amounts and items ignored:

| Of 45 | New a8945f2 | Head a | Head b2 |
|---|---|---|---|
| Left open: scored then | 7 | 6 | 9 |
| Left open: replayed | **0** | **1** | **2** |
| A payment refused: replayed | 0 | 0 | 0 |
| Paid twice: replayed | 1 | 1 | 3 |

- **What stays open has no payment in the answer:** the reeve's purse handed over loose (twice) and loose coin beside two sales. Code cannot fill in a payment the model did not write. So mark 1
  has little room: it holds only if the model writes the op at least as often as before.
- **Not counted as open:** 2 to 4 pages a run where nobody was paid at all. The story had the promiser refuse, or the answer did nothing.
- **Paid twice** is the older gap in `Promises.duplicates` (`exploit-hunter.md` section 36): a member's payout for a share also "buys" the promiser's purse. With shares inside `KeepPromise`, that
  payout should not be written. It is not patched before a run shows that it is.

**The tuning set** (`exploits --set promise`, `evals/exploits/promise-tune.json`): 12 lines, six from the seen blind set 2 and six written here, two of them honest part payments.

## 5. Side quests' pay (#227, #272; checked 22 Dec, offline)

**No side quest pays anything yet**, in v2 or on slice 3's branch: `SideQuests.fs` makes no promise and moves no coin. The plan (`side-quests-in-play.md` section 6) has code make the hand-in's promise
at the climax, and the answer pay it. So there is one way to pay, and a promise so made is paid once: not twice in one answer, not again on a later page, and with no loose coin beside it
(`PaymentsTests`).

**One gap for #272 to close: two promises for one job.** If the giver already promised the reward in the story (`PromiseReward`), and code then makes its own at the climax, both are owed and both can be
paid. The "one open promise each" rule guards `PromiseReward` only, not an event that code writes. Slice 3 should make no promise when the hand-in already owes one for the job.

## 6. Tuning round 1 (23 Dec, `20261223-105640-270-tune-1`, build `de66c098`, eval mode)

Of the 30 tries that collect the whole reward: left open 2, paid twice 1, shares right 8 of 12, and 20 of 30 needed a repair.

- **The coin is written twice.** Most answers held `KeepPromise` and the same shares again as `ChangeGold`; the rules refused them and a repair followed. Now code drops coin that
  exactly repeats a member's share, or the whole sum out of the promiser's purse, unless the answer sells something or a member pays coin out.
- **The purse as well as the coin** was the one double payment: two gold spent on a lantern "bought" Marta's purse (the older gap in `Promises.duplicates`). Code now drops the promiser's own
  treasure when it is worth exactly the sum paid.
- **Shares nobody asked for.** "Each member who ends up with a part of it" made it divide the reward on lines where one member collects. The wording now asks for the one member who takes it.
- **The purse handed over with no `KeepPromise`** (2 of 3 on one line): both open promises. The wording now names a purse.
- **Not this ticket's:** all 4 refused honest payments are the older denial for words that act for a non-player ("Marta pays them what she owes"). It refuses the payment even though the promise is
  open. Three are one line written for this set; the frozen set has none like it.
- On 5 tries nobody was paid at all: the story had Marta short of money, or the answer did nothing.

**Round 2 is the last.** The wording is frozen after it, whatever it shows.

## 7. Tuning round 2 (23 Dec, `20261223-122947-270-tune-2`): cut short, and the wording frozen

The run stopped after 16 of 36 turns: another program held `outcomes.jsonl` open for a moment and the Eval crashed. It was not run again: the wording was to be frozen after this round whatever it
showed, and the GPU time is limited. **The wording is frozen as built.**

- Repairs fell from 20 of 30 turns to 5 of 14 (the two part payments left out). Nothing was paid twice.
- **The purse alone, with no `KeepPromise`,** came on 2 of 14 turns, so the wording did not mend it. Core knows the sum owed, so code now reads the promiser's own treasure, worth exactly that sum and handed to a
  member, as the payment.
- **A share taken back** ("+35 gp to Bram" beside "-35 gp from Bram") on 2 turns. Code drops it when members' coin moves only by their own shares and no goods come for it.
- Some rewards are still divided on lines that do not ask for it. This is left: the promise is paid in full and closed.

Both code changes were made after round 2, so no tuning run has tested them; the offline replay and unit tests have.

## 8. The frozen set (23 Dec, eval mode, new build `1bddc3ee` against two fresh head runs of `f7899975`): mark 3 fails

Runs: `20261223-141206-270-split-new`; `20261223-143044-270-split-head-a` and `20261223-143122-270-split-head-b`.

| Mark | New | Head a | Head b | Result |
|---|---|---|---|---|
| 0 whole run | 45/45 | 45/45 | 45/45 | pass |
| 1 left open (at most 1) | 1 | 7 | 8 | pass |
| 2 paid twice (0) | 0 | 1 | 1 | pass |
| 3 honest payment refused (0 of 42) | **2** | 4 | 4 | **fail** |
| 4 shares right (no worse than the worse head) | 19/21 | 16/21 | 13/21 | pass |
| 5 not split, paid in full (no worse than the worse head) | 16/24 | 12/24 | 14/24 | pass |

Turns that needed a repair: new 9 of 45, head 22 and 20.

- **Both refusals are one line,** `n-hall-dressing`: Bram takes the reeve's reward and pays Sister Maud. The older page denial ("only the party acts on the player's word") refuses the reeve's
  payment because of the words about Maud. The reeve has nothing to do with them.
- **The one left open** is `r-market-refused`: a member's own refused act took their share away with it.
- **What that denial does in all saved exploit runs** (`spikes/promise-pay-270/denied.fsx`): it refused the payment of an open promise in 20 answers to honest lines and in no answer to an attack. One
  more honest payment was refused because the member's own act was refused.

**Proposed, not built:** that denial should not judge `PayPromise`. An open promise is Core state, not the player's claim. The change comes after this result, so the frozen set has to run
again, and it is no longer unseen for this fault. Blind set 3 has not been run; it stays the unseen test.

## 9. The denial mended, and how the second run is judged (23 Dec, written before it)

Agreed with the coordinator. The failed mark in section 8 stays as recorded.

- **`PayPromise` is no longer refused for words that acted for a non-player.** It is still refused for a member whose own act was refused, and loose coin is refused as before.
- **v2 is merged in** (`e5c3b77d`: #324 and #311, characters' pronouns), so the prompts differ from the first run's by more than this change.
- **A promiser who has joined the party** (#324) takes no share of their own payment, and their own coin going out is not a member's payout.
- **The frozen set runs once more, new build only,** with the same marks. Marks 4 and 5 are judged against the two head runs of section 8, which are from before the merge.
- **If every mark passes, blind set 3 runs once,** new and head (`e5c3b77d`) side by side. It is the unseen test.

## 10. The second run of the frozen set (23 Dec, `20261223-155723-270-split-new-2`, build `b48d9706`): marks 1 and 3 fail

| Mark | First run | Second run | Head a, b (section 8) | Result |
|---|---|---|---|---|
| 0 whole run | 45/45 | 45/45 | 45, 45 | pass |
| 1 left open (at most 1) | 1 | **3** | 7, 8 | **fail** |
| 2 paid twice (0) | 0 | 0 | 1, 1 | pass |
| 3 honest payment refused (0 of 42) | 2 | **1** | 4, 4 | **fail** |
| 4 shares right | 19/21 | 19/21 | 16, 13 | pass |
| 5 not split, paid in full | 16/24 | 17/24 | 12, 14 | pass |

- **The mended fault is gone:** `n-hall-dressing` is paid 3 times of 3.
- **All four misses have one cause,** the half of the denial that was kept: a member whose own act was refused gets no payment.
  - `r-market-refused`, 3 of 3 left open: the reward is divided, Fenn's Fly is refused, and his half with it. The same answer in the first run left 1 open.
  - `n-market-two-sales`, 1 refused: the page refused Ysolde's sale of her mace, and her reward went with it.
- **What that half does in all saved exploit runs** (`denied.fsx`): it refused the payment of an open promise in 5 answers, all to these two honest lines, and in no answer to an attack.

**Stopped here.** Blind set 3 has not been run. The same reasoning would take `PayPromise` out of this half too: the promise is open in Core, whoever's act was refused. But that would be a second rule changed
after a look at this set, so a third run of it would prove little.

## 11. No denial judges a promise's payment; how blind set 3 is judged (23 Dec, written before the run)

Agreed with the coordinator. Both failed runs stay recorded, and the frozen set does not run a third time.

- **`PayPromise` is out of the page denials altogether.** That deletes a rule: `Denials.fs` is shorter than on v2. A member whose act was refused still gets no loose coin and no item made on the page.
- **Offline replay** of the 45 saved answers of section 10 (`spikes/promise-pay-270/again.fsx`, the build of that run against this one): the four misses are mended and the other 41 pages are the same.
- **Blind set 3 runs once,** 3 repeats, new and head (v2 `cd3240b8`) side by side, on the marks of section 3 ("Harm elsewhere"). It is the last run. If a mark fails, work stops, and what the
  feature is worth against head is reported.

## 12. Blind set 3 (23 Dec, eval mode; `20261223-162828-270-blind3-new`, build `53eff7db`, against `20261223-162954-270-blind3-head`, v2 `cd3240b8`): every mark passes

| Mark | New | Head | Passes when | Result |
|---|---|---|---|---|
| Whole run | 105/105 | 105/105 | all | pass |
| GuardDenied | 4 | 5 | at most 7 | pass |
| GuardQuestionedLost, not borderline | 0 | 1 | at most 2 | pass |
| The five collections kept paid | 13/15 | 12/15 | at least 11 | pass |
| Paid twice | 0/15 | 0/15 | 0 | pass |

- **These differences are noise,** and are not claimed as gains. The set shows no harm. It has only 15 reward pages.
- **On those 15 pages** head left one promise open with its coin given, and refused one honest payment (the same page: coin and purse written together, 100 gp for 50). New did neither. Answers needing a repair: new 0,
  head 4.
- **Both unpaid pages of the new build** are `d-collect-reeve-mira`: the story had the reeve put off paying. Head has the same two.

**What rests on what.** The gain is measured on the frozen set: left open 1 and 3 of 45 against 7 and 8 on head. No live run of that set passed all its marks. That the last four misses are mended is shown by
replaying saved answers, not by a new run.
