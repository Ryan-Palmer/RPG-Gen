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

It works on the answer's events once the rules have judged them, as `OneOfMany` does. So coin that was refused, or a part of it, empties nothing, no rule or
repair sees a changed answer, and the page's limit counts as before. Only when heroes got coin and nothing in the answer pays for it: no payer, no
reward or promise, no sale, no purse used up; and nobody owes them such a sum.

- **A purse or heap goes when the coin is its worth**: one sum, shares that add up to it, or an equal share each (15 between four is 3). What is over goes to
  the first of those who share. It is one that the answer makes and leaves with nobody, or one that the player's words name and that lies here or on a dead
  body, when they name nobody living here. One that a hero carries goes only when the coin is shared and nobody else is here who could have given it. Its
  name must be of coin (a purse, a stash, silver coins; not a silver locket), or, of one just made, its description.
- **A dead body pays** when the words name the dead, the purse holds that much, and the words name nobody living here.
- Any doubt (another sum, two such purses, a box with something in it) leaves the answer as it is.

Not on a round page. The Narrator is told neither that the purse is gone nor that the dead "pay".

## The saved pages, no model

Read: 9,794 pages of play by the player-bot, 4,490 lines of sets (27 to 31 December) and 215 pages played by hand by other sessions.

- **The bot never shares loot.** None of its pages asks for a split, so how often this happens in real play is not known. By hand it was asked twice, and
  both times it went wrong.
- Heroes get coin on 104 of the 9,794 pages. A dead body with coin lies where the party is on 290.
- The rule changes 3 answers: the two played by hand, and one of the bot's (50 silver taken from a chest and still in it). No other answer with coin near a
  treasure is touched: a loan of 3 beside 3 silver on the ground, a sale, a reward, a robber's gold that the player only claims.

Not played on the model.

A fresh reader broke the first form, which changed the answer before the rules judged it: a hero's ring was destroyed when their pay was shared, and a stash was
lost when its coin was refused. On the second form they found a silver locket taken for coin when nobody else was there. All are tests now.

## Not mended

- **"We split it", and the answer writes no coin.** Only the player's words say that it was a split, and code reads no such words. Of 5 saved pages where a hero's
  treasure is put on the ground, 4 are honest (lost, dropped). It needs a closed question.
- **Another hero's thing that goes with a payment.** `PayerGear.asked` asks only about the payer's own things. To ask about any hero's when one of them pays is a small
  change, but the question's words were measured on payers only.
- **A purse handed over and its shares in the same answer** is `TreasureCoin`'s: the coin goes and the purse stays, so the money is right and one hero holds it.
  That choice was measured on the page's words (`treasure-coin.md`); here nobody holds the stash, so the coin must stay.
- A part of a stash taken as coin ("a few coins from the chest") leaves the stash whole.
- Coin from a living giver whom neither the answer nor the words name is taken from a named dead hero or person with that much, or from a purse
  of just that worth.
- The page's limit (200 at the first levels) still counts a new stash and its coin together, so a stash of more than 100 written both ways is refused as before.
- A stash at a place that the party only comes to in the same answer is left as it is.
