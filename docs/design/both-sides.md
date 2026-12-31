# Both sides of a payment, or neither (#586)

A payment between two people is two `ChangeGold` ops. The rules judged each alone, so one side could be refused while the other
stood: gold was lost, or made from nothing. "Ysolde pays the mooring fee" with too little in her purse left her purse as it was and gave
the harbourmaster 10 gold.

## The rule

`Rules/BothSides.fs`, the last of the refusals in `Decide.settled`. When one side is refused, so is the other, and the repair is told
to write both or neither. The thing sold for that coin stays with its owner.

It acts only where the answer wrote both sides and the log knows both people. When code is not sure, the answer stands:

- Two sides belong together when their sums are equal and no other coin in the answer, standing or refused, has that sum. With two deals of
  the same sum nobody can tell whose side was refused.
- A payment in shares belongs together when one person pays for all or gets it all, everything adds up to nothing, no
  sum has an exact other side of its own, and a payer is refused.
- What still stands adds up to nothing: it is whole, and stays.
- Two heroes: only when theirs is the only coin, and nothing is sold on the page. The price of a sale is often written for the wrong hero.
- **Somebody outside the party who cannot pay.** Their purse in the log starts empty, for the log does not say what they own. So a refusal
  for that reason shows nothing, and the hero keeps the reward or the price. With a shop, the till is known, and the rule holds. The first
  version did not have this: it changed 204 answers in the replay, and most of those were honest sales and rewards taken from the heroes.
- **A proof.** A thing is not given back when its taker promised the party a reward or asked a job of it, when the answer ends a quest, or when a
  quest names the thing. The model often writes a reward twice; the second coin goes, and the proof stays handed in.
- A side that was never written is not looked for (`one-sided-gold.md`).

## Mended beside it

- `JobClosed`: after a paid job, only coin that can go to the asker counts as pay given back. A debt paid to somebody else, or a
  share for another hero, stands; so do "Mira pays Wend" and "settles her debt with Wend".
- `Denials`: a refused act beside a sale no longer refuses the price, if the price is at most what the thing costs new.
- `Promises.duplicates`: coin that somebody else pays beside a promise (less what they get), and a hero's own thing that comes back, are no
  second reward.
- `JobPaid`: a job's pay is written before the first coin that a hero parts with.
- `Rulings.dropTended`: a healing potion that the answer uses up heals beside a healer's care.

## Needless now

`refusedExcuses` no longer looks at refused payments (#465). Without it every test passed and no saved answer changed. A fresh reader found one
rare cheat that it held: an act is refused, the thing is made for the hero all the same, the hero is too poor to pay for it, and another hero buys something in the same
answer. The seller's half of `Gifts.paidForNothing` stays: that rule must know the seller's coin to see that nothing else stands.

## Counted

Saved answers that move coin, base against new, no model: 5,070 answers, 57 differ, 27 different ones. In 19 answers of one line Pip has
the 10 gold for his sword, which he did not have before. In most of the others gold from nothing is gone, or a sale at a cheat's price leaves
the thing with its owner. Known limit: a reward taken as a purse (a thing) and shared out in coin at once. The hero with the purse has too
little coin for the share, so now neither side stands (6 answers); before, the other hero had it from nothing. These are first answers and repairs alike, as code judges them; what a repair would then write was not played.

## Known limits

- With two deals of one sum a payment can stay half, as before; so can a gift between heroes beside other coin.
- A refused payment and two finds that happen to add up to it look like shares: the finds go back to be written again.
- A shop that is too poor for a price, but gets as much in the same answer afterwards, is refused, and so is the sale.
- A thing bought stays free when its coin is refused and the hero also sells something on the page, as before.
- Change given back after a refused payment ("fifty, and forty back") stands.
