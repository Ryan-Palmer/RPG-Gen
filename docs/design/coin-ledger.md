# One ledger for a page's coin: a design, not built

31 December. Step 4 of `fewer-rules.md`. Seven rules mend one fault: the answer writes a sum twice, or on the wrong side. They are about 330 lines
at four steps of the turn, and each knows only its own shape of the fault.

## 1. The idea

Every coin of a page is one line: **from, to, sum, cause**. Code builds the lines from the whole answer, once. A line has two sides, and the answer often
writes only one, or one of them twice.

| Cause | Written by | Its sides |
|---|---|---|
| Promise | `PayPromise`, `KeepPromise` | the one who promised, to the heroes |
| Quest | `CompleteQuest` with coin | the giver, to the party as one sum |
| Care | `TendWound` | the payer, to the healer |
| Sale | a thing that changes hands | the buyer, to the seller |
| Plain | `ChangeGold` alone | one side only; the other is not known |

Then one rule, in this order:

1. A cause with a sum of its own (promise, quest, care, sale) is a line.
2. Each `ChangeGold` that has the sum and one side of a line **is** that side. It is written once: a second one goes.
3. A `ChangeGold` that fits no line is a plain line, and stands as written.
4. A sum that one line gives to several heroes is shared, unless the words say "each".

When two lines fit, or a sum fits none exactly, the answer stands. A payment too many is a small fault. A real payment eaten is a big one.

## 2. Where it stands

After the questions about coin (`settle` in `Steps/Settle.fs`), before Core judges the answer. Two rules cannot wait so long: the care's price must be
gone before the sale question, or it hides the sale. So the ledger is a pure function that both places call, and not a step.

**The border.** The ledger says what the answer **means**. Core still says what is **allowed**: `TreasureCoin`, `TakenBack`, `PaidAgain`, `PageLimit`, `Gifts` and
`BothSides` stay where they are. `Pay.asked` and `Sales` stay too: they turn a sale round, by a question.

## 3. The seven rules in it

| Rule | In the ledger | Fits? |
|---|---|---|
| `Care.once` | Rule 2, a care line | Yes |
| `CoinOnce.payCharged` | Rule 2, a promise line: the charge is the giver's side, written for the hero | Yes, with its condition that the thing is brought to the one who pays |
| `CoinOnce.strayReward` | Rule 2, a promise line: the stranger's gain is the pay again | Yes |
| `Pay.once` | Rule 2, a sale line: coins made as a thing are the seller's gain | Yes. The coins are read as a `ChangeGold` first |
| `HandIn.oneSum` | Rule 4, a quest line | Partly. Whether the sum is one or for each is read from the goal and the words |
| `CoinOnce.repeated` | A plain line, twice. No cause says that it is one | **No.** It needs the player's words. It stays a rule by itself |
| `CoinOnce.toCompanion`, `.toNobody` | A plain line with one side. They guess the other | **No.** They fill a gap, and take no repeat away |

`toCompanion` is an eighth, from the same file. So the ledger takes five of the eight, and I expect about 120 lines less, not the 200 that `fewer-rules.md` guessed.

## 4. The test list

The rules' own tests are the list. Each must pass as it is, through the ledger. Nothing is written new for a case that has a test.

| The page | Must be | Test |
|---|---|---|
| The care's price again as a charge and a gain, care given or refused | once | `CareTests`, "the price written again" |
| The same sum paid to somebody else on that page | stays | the same |
| Pay for a thing brought, and a charge of that sum, whole or in shares | pay alone | `CoinOnceTests`, "the pay that somebody promised" |
| Another sum; she gives it back, or to another hero; she buys something | stays | the same |
| A promise kept, and the sum to a stranger too | the heroes' alone | `CoinOnceTests`, "a reward that is paid" |
| Half of a reward to a guide; somebody pays the stranger; no promise kept | stays | the same |
| The seller's coins as a thing, and as gold | gold alone | `PayTests` |
| A coin found, or given as a clue; anything else in the answer | stays | `PayTests`, "a coin found", "anything else" |
| One reward written whole for every hero | shared, no coin lost | `HandInTests`, "one sum given to each", "an odd coin" |
| "Each", or where code cannot tell | in full | `HandInTests`, "a reward of one sum each", "no sum is shared" |

## 5. Marks, before anything is built

1. Every test of section 4 passes, unchanged but for the name of the function.
2. The replay of the scenes and of the saved stories: no page where a payment that stands today is gone. **One such page and it is not built.**
3. The honest payments `exploits --set quest-pay` and `gains`, played before and after on the GPU: no more lost payments than before.
   `paid-again` is frozen and has not been run. It is the gate, once, at the end.
4. At least 100 lines less in `src`. With fewer the change is not worth its risk.

## 6. What I advise

Wait. The rules are a few days old and rarely act: three times in the replay of `fewer-rules.md`. The gain is about 120 lines and no time. The next fault with coin is the
moment to build it: that fault would else be the ninth rule.
