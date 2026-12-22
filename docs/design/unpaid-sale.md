# An honest sale is paid (#302)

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
