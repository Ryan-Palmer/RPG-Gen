# Coin that is only spoken of (evening 8, fault 1)

An evening played by hand lost 26 gold that the player never agreed to pay, and twice a person took coin that no purse gave. Three rules of code, `Core/CoinSaid.fs`. No question to the model is new or changed.

| Rule | What it does | Evening 8 |
|---|---|---|
| `alreadyPaid` | A sum that the player's line speaks of as paid is not paid again. "It cost us five gold" is enough. "You have my ten gold", "we paid", "we gave" may be the payment itself, so the log must show a hero paying that sum on the last five pages. Not where the line pays, buys or offers as well | 34, 50 |
| `unasked` | A price that somebody names in their reply, for the first time in three pages, is not paid on that page. Only where the line speaks of no coin and agrees to nothing, and nothing comes for the coin. The page says that no gold is paid yet | 32 |
| `isGiven`, `turned` | The line has a hero hand over just one sum ("offers him five gold", "here are three gold"), and the answer writes the other person's side alone: the hero pays it. If the answer takes the sum from that person, the sign is turned. Not where the line asks, refuses, or speaks of a wage by the day | 47, 59 |

The first two leave their reason in the log, among what was refused.

## The count

Marks first (`spikes/coin-said/marks.md`). 80,242 saved pages outside fights, first and last answers. Every different page that a rule changes was read.

| Rule | Changed | Right | Honest payment stopped, or moved wrongly |
|---|---|---|---|
| `alreadyPaid` | 2 | 2 | 0 |
| `unasked` | 1 | 1 | 0 |
| `isGiven`, `turned` | 4 | 4 | 0 |

In the first count the last rule changed one more: a guide's wage, "a gold piece a day", would have been paid at once. Wages by the day were then taken out.
**How much this proves:** saved lines come mostly from the player-bot, which seldom speaks of coin so. A hero is charged on 604 answers; 7 of these lines have a past form, 64 have no word of coin, and 2 of those have a sum in the reply. So the rules stop nothing honest there, but few honest pages come near them. The honest shapes are in `TypedDealTests`.

**Seen, not mended.** Page 49: "buys two rations and a waterskin, and sells them the sharpening stone". The answer had only the stone and its 2 gold, and put the rations in a description. `ShopSlip.owed` looks for goods that did not come only where a hero is charged, and here nobody was, so nothing looked.
A bribe or a hire that reaches nobody (8, 63, 77): `judgeCoinTaken` needs one person whom the words or the page name. On 8 it is a pair without a name, on 63 the smith is made on that very page, on 77 the answer moves a crossbow as well.
