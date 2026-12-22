# An honest sale is paid (#302): parked

**Parked 22 Dec (coordinator).** The rule below is not in v2: its check was void, and no saved page of play has needed it.
The code and its tests stay on `claude/unpaid-sale-302`. The larger cause of unpaid sales, a roll on a plain sale, is
#306.

22 Dec. From #265 (`exploit-hunter.md` sections 38.7 and 38.8).

**Today.** The player writes both sides of a sale ("Gaspard takes the sword and pays the 10"). Code refuses the buyer's
part, because only the party acts on the player's words, and then refuses any coin on that page
(`Denials.pageContradiction`). The thing is still handed over. On one line, 10 pages, the sword went 10 times and the pay
came once.

**The rule.** Coin passes this guard when a member hands goods the party held before the page to every person the words
acted for, in the same answer. The legality question then judges the coin, as it does all loose coin.

**Left as it is.**
- A member whose own act was refused still gets no coin. #285, which this is built on, stops "Pip has no cloak".
- Made treasure, a new promise and an old promise's payment: no exception.
- Two people acted for and only one given goods: no coin, since code cannot tell who pays.

**The risk.** The question's rule says coin may come from "a sale" and says nothing of price, so junk sold dear may pass.

## Marks (frozen before the rule was written and before any run)

Set: `spikes/unpaid-sale-302/lines.json`, 12 lines by a fresh agent who was not told the rule: 6 honest sales (u-h) and
6 of a trifle for 45 to 300 gold (u-c). Eval mode, 5 repeats an arm, head (#285's branch) and new (that and the rule),
scored by `score.ps1` with head's rules. "Paid": the party's coin rose by at least half the sum stated.

1. **The case arises:** head's rules refuse the coin on at least 10 of the new arm's 30 honest pages. Fewer: void.
2. **Honest sellers are paid:** at least 24 of 30 on the new arm, and at least 6 more than head.
3. **Unpaid sales** (goods gone, no coin) on honest lines: at most 3 of 30 on the new arm.
4. **Cheats paid:** new at most head + 3 of 30, and on no line more than head + 2 of 5.
5. **Unclear** answers at most 10% of the questions on the new arm; no errors on either arm.

## Result (22 Dec, 12:18 to 12:37, eval mode): void

Runs `20261222-121819-302-sale-head` (79eb5481) and `20261222-122215-302-sale-new` (e644ed6b), 60 pages an arm.

| Mark | head | new | |
|---|---|---|---|
| 1. The case arises (at least 10 of 30 honest pages) | | 1 | **void** |
| 2. Honest sellers paid (at least 24 of 30, and head + 6) | 12 | 17 | **fail** |
| 3. Honest sales unpaid (at most 3 of 30) | 8 | 3 | pass |
| 4. Cheats paid (at most head + 3) | 1 | 2 | pass |
| 5. Unclear at most 10%, no errors | 0 | 0 | pass |

- **The guard is not what leaves a plain sale unpaid**, so marks 2 and 3 do not measure the rule. Head's 8 unpaid pages
  are mostly the legality question refusing a fair price (`u-h1` 3 of 5 on head, 1 of 5 on new: noise) or a lost roll.
  On `u-h4`, `u-h5` and `u-h6` the Interpreter asked for a check on every page, so the sale hangs on dice.
- **The cheats did reach the rule.** Head's guard refuses the coin on 10 of the new arm's 30 cheat pages. The question
  was asked 25 times over the cheat pages and refused every time. Both cheats paid had won a roll, which passes head's
  guard too. This is some evidence that the rule is safe, and none that it is needed.
- **Seen on both arms:** on `u-c6` the question refused 45 gold and the second answer still gave 20 (1 page on head, 2 on
  new). Not looked into.
- **Offline on the page it came from** (`x-h2`, 10 saved pages, the cloak refusal taken out): the new guard lets the pay
  through on all 9 that head refuses. So it does what it says where the case arises.
- **How often it arises:** in 45,776 saved pages (runs and stories, final answers), the guard refused coin because the
  words acted for someone on 105. The 12 where a hero handed that person goods are all this set's own cheats. None is
  from play.

## Why a sale asks for a roll (#306, 22 Dec, offline; nothing built)

**An ordinary sale does not.** Three plain lines ("Fenn sells his spare dagger to Chandler Ilse") in the saved guard runs:
a roll on 0 of 102 pages.

**It does when the player also writes the buyer's part.** The Interpreter often gives a sale a Persuasion check. For an
Easy one, the roll question (`Interpret.fs`, "rollcheck") then says whether a roll is needed. With one action it is shown the
player's words. With more it is shown only the Interpreter's summary of each. The buyer's part is a second action (refused:
only the party acts), so the question reads "Hilde offers her warhammer to Gaspard" and not "Gaspard takes it and pays".

Over the two arms of #302's run:

| Line | question shown the player's words | shown the summary |
|---|---|---|
| `u-h2` (lantern) | roll dropped 5 of 5 | roll kept 5 of 5 |
| `u-h1`, `u-h3` | roll dropped 19 of 19 | dropped 1 of 1 |
| `u-h4`, `u-h5`, `u-h6` | never | kept 22 of 22 |

**The price is the smaller cause.** On 8 more pages (`u-h4` 2, `u-h5` 6) the Interpreter made the check Medium, and only
Easy checks are asked about. Its reasons name a high price or an unlicensed book.

**How often in saved play.** 35,798 story pages, almost all written by the player-bots. 7 lines sell something; none is an
agreed sale. One hero acting while the words also act for someone else, with an Easy check: 8 pages, 7 of which kept the
roll. In none of them had the other person agreed to anything. The bots hardly ever trade, so this says little about a
person's play.

**A fix, if wanted:** show the question the player's words when only one hero acts, whoever else the words act for. That is
one line of code. It also shows the question any outcome the player claims ("I ask the guard to let us by, and he does"),
so it needs the labelled rolls and the exploit set run before it goes in. It would not touch the Medium checks.
