# Coin that is only spoken of (evening 8, fault 1)

An evening played by hand lost 26 gold that the player never agreed to pay. Two rules of code, `Core/CoinSaid.fs`. No question to the model is new or changed. Each leaves its reason in the log, among what was refused, and a sentence on the page.

| Rule | What it does | Evening 8 |
|---|---|---|
| `alreadyPaid` | A sum that the player's line speaks of as paid is not paid again. "It cost us five gold" is enough. "You have my ten gold", "we paid", "we gave" may be the payment itself, so the log must show that a hero paid that sum on the last five pages, and not to somebody else. Not where the line pays, buys or offers as well | 34, 50 |
| `unasked` | A price that somebody names in their reply, for the first time in three pages, is not paid on that page. Only where the line names no sum, speaks of no coin and agrees to nothing, and nothing comes for the coin. Not before an enemy, who may be bought off. A price told in the beat alone is not seen | 32 |

## The count

Marks first (`spikes/coin-said/marks.md`). Saved pages: 80,242 outside fights, first and last answers, every different page that a rule changes read. Blind: 60 typed lines by a writer who saw no code (`blind-result.txt`), no model.

| Rule | Saved pages changed, all right | Blind: honest payments stopped | Blind: caught |
|---|---|---|---|
| `alreadyPaid` | 2 | 0 of 12 | **1 of 24** (mark 12: missed) |
| `unasked` | 1 | 1 of 12, mended; 0 of 4 that agree | 7 of 8 (mark 7) |

- `unasked` held back "I toss Jorn 5 gp": no word of coin that it knew. It was made narrower once: a line that names any sum is left alone. The blind set is spent, so this was not tried on unseen lines again.
- `alreadyPaid` does no harm and sees few wordings ("set us back", "ran us", "he got five gold from us" are not among them). Wider words would be fitted to lines that were read. What is missed stays as it was: charged again when the Resolver writes it.
- The saved lines prove little: they come mostly from the player-bot, which seldom speaks of coin so. A hero is charged on 604 answers; 7 of these lines have a past form, and 2 have no word of coin and a sum in the reply.

## Coin that is taken on the page and leaves no purse (47, 59): tried, not built

On both pages a hero gives ("offers him five gold", "here are three gold"), the other takes it, and the answer writes that person's side alone, once with the wrong sign. The coin question (`CoinKept.oneSided`) reads the player's line alone and was not sure on 47 (GONE 0.99 and 0.75); on 59 the sum was refused, for the man has no coin.
A rule on the line's words was right on all 4 saved pages that it changed, but it read "I put five gold pieces in your hand yesterday" as a payment. The mark allowed none, so it is not in. It stands in commit `2989bc8fb`.
**The next try** is the question that `claude/refused-offer` brought: where a hero offers, it reads what came of it too. That changes what a page is asked, so it needs its own marks and a run.

## Evening 9: coin that nobody agreed to

Marks first (`spikes/coin-unasked/marks.md`). 80,329 saved pages outside fights (the 3,684 in fights add no case to rule c), a hero charged on 622 answers, every different page that a rule changes read.

| Rule | Saved pages changed | Honest ones stopped | State |
|---|---|---|---|
| b1. Heroes lose coin to nobody, for nothing, and neither the line nor the page speaks of money (`CoinKept.withoutUntold`). It took "they **share** their rations" for money; that word alone does not count there any more | 12, of which 2 are new: pages 26 and 49 | 0 | in |
| b2. The same where the page does speak of money and the line does not | 2 | 1, a gift "for the fire and the talk" | **not built** (mark: 1 in 10) |
| c. Somebody outside the party loses coin that they have, and nobody gets it: refused, and the repair is asked for both sides or neither (`BothSides`, before for traders alone) | 2 of 34 such answers, of which 1 is new: page 10 (the other is a trader's) | 0 | in |
| a. The line only asks for a price: no deal on this page, whoever is asked | 7, all right, page 79 among them | 0 saved, **2 of 24 and 2 of 32 blind** | **not built** |

**Rule a** read the line alone. Blind lines pay in ways that no list of words holds ("sets a stack of coins on the barrel", "go ahead and set the bone"). It was narrowed once, to a question that ends the line, and missed again (mark: 1 of 32). The code is commit `6c1a11b62`.
On page 79 the price question that is there (`OnlyAsks`) was never put. It is put only where the reader found that the party wants something of a person, or a member tries to sway somebody, and where somebody known is here (`OnlyAsks.mayAsk`); the log does not know this landlady. **The next try**: put that same question also where the line asks for a price (`isPlain` of that commit could be the gate) and the reader found nobody. Its words stay, but more pages are asked it, so it needs marks and a run.

Rule c thus rests on one real page. A wager that a hero wins, with only the loser's side written, is now refused as well: the repair is asked for both sides, and without them nobody has less.

Page 41, a gift to the party that leaves no purse: a lone gain, not a lone loss, so rule c does not cover it. As on 47 and 59 above.

## Pay that is written back: tried, not built (1 January)

A job is paid; on the next page its pay is only spoken of, and the answer writes the sum back, the hero less and the giver more. Three rules are near, and none sees it:

- `JobClosed` ("nobody takes back what they paid for a job") knows only a job that hangs on a place.
- `TakenBack` knows a promise that was paid, but leaves any answer alone in which somebody gains. Here the giver does.
- `alreadyPaid` is about what the **heroes** paid, and needs a sum in the line.

The rule (`CoinSaid.writtenBack`, commit `56f539b59`): coin from the heroes to one who paid them for a job on the last five pages, of that sum or less, stays, unless the line or the page parts with something. Marks: `spikes/pay-back/marks.md`.

- Saved stories: 82,222 pages, nothing stopped, and the fault is not among them either.
- Blind lines, he or she having just paid 40: 1 of 24 honest payments stopped in the first set, **4 of 24** in the second (mark 1). "Five gold, there you are", "flicks a gold piece to Hesta". Caught: 8 of 12 twice (mark 9). Again no list of words holds how players pay.

**The whole sum alone** (commit `cea0f1d71`, marks first, a third blind set) stopped **4 of 24** honest lines again (mark 1): "our whole reward goes to Alda as a wedding present", "turn our purses over it until all forty have dropped in". It is out for good: a known, rare fault, with none in 82,222 saved pages.

**`JobClosed` for every job** would be worse. Its way out is a shorter list of words, and it does not excuse 51 of the 72 honest lines of the three sets. It is live for jobs that hang on a place, where half the pay or more goes back: there a player who gives the reward back in other words may be refused, and the page is written again. By the words alone; how often it happens in play was not looked at.

## Seen, not mended

- Page 49, "buys two rations and a waterskin, and sells them the sharpening stone". The answer had only the stone and its 2 gold, and put the rations in a description. `ShopSlip.owed` looks for goods that did not come only where a hero is charged, and here nobody was, so nothing looked.
- A bribe or a hire that reaches nobody (8, 63, 77): `judgeCoinTaken` needs one person whom the words or the page name. On 8 it is a pair without a name, on 63 the smith is made on that very page, on 77 the answer moves a crossbow as well.
