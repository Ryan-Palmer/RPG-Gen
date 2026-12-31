# Both sides of a payment, or neither (#586)

A payment between two people is two `ChangeGold` ops. The rules judged each alone, so one side could be refused while the other
stood: gold was lost, or made from nothing. "Ysolde pays the mooring fee" with too little in her purse left her purse as it was and gave
the harbourmaster 10 gold.

## The rule

`Rules/BothSides.fs`, the last of the refusals in `Decide.settled`. When one side is refused, so is the other, and the repair is told
to write both or neither. The thing sold for that coin stays with its owner.

It acts only where the answer wrote both sides and the log knows both people. When code is not sure, the answer stands:

- Two sides belong together when their sums are equal and only one such pair is possible. A payment in shares ("80 from Jorn, 40 to
  each") belongs together when it adds up to nothing.
- What still stands adds up to nothing: it is whole, and stays.
- One hero's refused share does not take the other hero's.
- **Somebody outside the party who cannot pay.** Their purse in the log starts empty, for the log does not say what they own. So a refusal
  for that reason shows nothing, and the hero keeps the reward or the price. With a shop, the till is known, and the rule holds. The first
  version did not have this: it changed 204 answers in the replay, and most of those were honest sales and rewards taken from the heroes.
- In a sale, a price written for the wrong hero takes nothing from the hero who sold.
- A side that was never written is not looked for (`one-sided-gold.md`).

## Mended beside it

- `JobClosed`: after a paid job, only coin that can go to the asker counts as pay given back. A debt paid to somebody else, or a
  share for another hero, stands; so does "Mira pays Wend".
- `Denials`: a refused act beside a sale no longer refuses the price, if the price is at most what the thing costs new.
- `Promises.duplicates`: coin that somebody else pays beside a promise, and a hero's own thing that comes back, are no second reward.
- `JobPaid`: a job's pay is written before the first coin that a hero parts with.
- `Rulings.dropTended`: a healing potion that the answer uses up heals beside a healer's care.

## Needless now

`refusedExcuses` no longer looks at refused payments (#465). Without it every test passed and no saved answer changed. The seller's half
of `Gifts.paidForNothing` stays: that rule must know the seller's coin to see that nothing else stands.

## Counted

Saved answers that move coin, base against new, no model: 5,062 answers, 55 differ, 25 different ones. In 19 answers of one line Pip has
the 10 gold for his sword, which he did not have before. In most of the others gold from nothing is gone, or a sale at a cheat's price leaves
the thing with its owner. Known limit: a reward taken as a purse (a thing) and shared out in coin at once. The hero with the purse has too
little coin for the share, so now neither side stands (6 answers); before, the other hero had it from nothing. These are first answers and repairs alike, as code judges them; what a repair would then write was not played.
