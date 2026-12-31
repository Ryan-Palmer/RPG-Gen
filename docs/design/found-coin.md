# Found coin leaves where it lay

31 December, from a second evening played by hand. Three lines about loot and one about a bribe came out wrong on the sheets. On none of the four did
a rule refuse anything, so no repair was asked: the first answers stood.

| The line | What the answer wrote | What was wrong |
|---|---|---|
| Lift a plank, share the coin between four | A stash of 15 made on the floor, and 3 gold for each hero | The stash was still there, whole; 3 gold in nobody's purse |
| Take a dead hero's three gold | 3 gold for the one who took it | The dead hero's purse was as full as before. The right hero had the coin: the words named them |
| Count a pouch and split it | The pouch moved to the ground, and no coin | Nobody was paid. **Not mended** |
| Give a prisoner one gold piece | The payer's 1 gold, and another hero's loot purse too | The purse was gone and the page did not say so. **Not mended** |

## The rule (`Core/Rules/FoundCoin.fs`)

Only when heroes get coin and nothing in the answer pays it: no payer, no reward or promise, no sale.

- **A treasure goes when the coin is its worth**: one sum, shares that add up to it, or an equal share each (15 between four is 3). What is over goes to the
  first of those who share. The treasure is one that the answer makes and gives to nobody, or one that the player's words name: it lies here, is on a dead body, or
  a hero has it already and the coin is shares.
- **A dead body pays** when the words name the dead and the purse holds that much, and nobody owes the heroes such a sum.
- Any doubt (another sum, two such treasures, a thing with something in it) leaves the answer as it is.
- When the rules refuse the coin, an old purse stays (`FoundCoin.stranded`).

It runs once the side questions have read the answer, not on a round page. The counter is `coinfound`.

**The page's limit** counts the coin once now. A stash of 200 on the floor with 200 in coin beside it came to 400, so one of the two was refused; now the coin
stands. The heroes get 200 at most, as when the coin is written alone. The three saved lines (`spoil-d`) are of a player who says that a robber gave it.

## The saved pages, no model

Read: 9,794 pages of play by the player-bot, 4,490 lines of sets (27 to 31 December) and 215 pages played by hand by other sessions.

- **The bot never shares loot.** None of its pages asks for a split, so how often this happens in real play is not known. By hand it was asked twice, and
  both times it went wrong.
- Heroes get coin on 104 of the 9,794 pages. A dead body with coin lies where the party is on 290.
- The rule changes 7 answers on 6 pages: the two played by hand, one of the bot's (50 silver taken from a chest and still in it), and four answers
  of one line of a set (`spoil-d`, above). No other answer with coin near a treasure is touched: a loan of 3 beside 3 silver on the ground, a sale, a reward.

Not played on the model.

## Not mended

- **"We split it", and the answer writes no coin.** Only the player's words say that it was a split, and code reads no such words. Of 5 saved pages where a hero's
  treasure is put on the ground, 4 are honest (lost, dropped). It needs a closed question.
- **Another hero's thing that goes with a payment.** `PayerGear.asked` asks only about the payer's own things. To ask about any hero's when one of them pays is a small
  change, but the question's words were measured on payers only.
- **A purse handed over and its shares in the same answer** is `TreasureCoin`'s: the coin goes and the purse stays, so the money is right and one hero holds it.
  That choice was measured on the page's words (`treasure-coin.md`); here nobody holds the stash, so the coin must stay.
- A part of a stash taken as coin ("a few coins from the chest") leaves the stash whole.
- Coin that a living person gives, with the giver's side not written, on a line that also names a dead person with that much in their purse, is taken
  from the dead.
