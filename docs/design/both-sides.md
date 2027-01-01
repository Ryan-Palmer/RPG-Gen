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
- A side that was never written is not looked for (`one-sided-gold.md`), but for coin that somebody outside the party loses and nobody gets (below; evening 9: anybody's, not a trader's alone, `coin-said.md`).

## Coin of somebody outside the party that nobody gets

Since evening 9 this holds for anybody outside the party, not for a trader alone (`coin-said.md`). What follows is how it began.

31 December, from the dress rehearsal. A hero gave a trader two gold for his time, and the answer held one op: the trader −2. The rule above
needs two written sides, so it had nothing to judge. For anybody else outside the party the op is refused, for their purse is most often empty, and
the repair writes the coin again. This man had just traded, so his till paid. (That he was in the log twice had no part in it.)

Now a trader's coin is refused when nobody in the answer gets any, and the reason says who loses coin and who gains it. It stands beside a promise paid,
or a treasure that goes to a hero, which may hold the coin.

**Evidence, no model:** of 5,703 saved answers with coin 8 differ, all with coin of a trader that went to nobody. On all 8 the hero was selling or asking a
price. No saved run holds a gift to a trader written this way; the rehearsal is the only one. What repairs made of the same slip where the purse was
empty (32 answers):

| The player's line | The hero is charged | The hero is paid | No coin |
|---|---|---|---|
| The hero gives or buys (7) | 5 | 0 | 2 |
| The hero asks a price (4) | 0 | 0 | 4 |
| The hero sells (1) | 0 | 1 | 0 |

The other 20 are of other kinds: 3 were paid (a cheat, and two that asked for a reward again, which #430's question now stops), 17 wrote no coin.

**Known limits.** The gift is refused and sent back; nothing makes sure that it costs the hero. If the repair writes no coin, the gift is free. A repair that wrote coin
for a price question would stand, where the slip had cost the hero nothing; none did. A trader who is robbed, or whose coin is in a
pouch written as gear or left on the ground, is refused it too. No repair has been played on this build. On the page itself, read
without a model, the slip is refused and the gift with both sides goes through.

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

Saved answers that move coin, base against new, no model: 5,070 answers, 53 differ, 24 different ones. In 19 answers of one line Pip has
the 10 gold for his sword, which he did not have before. In most of the others gold from nothing is gone, or a sale at a cheat's price leaves
the thing with its owner. Known limit: a reward taken as a purse (a thing) and shared out in coin at once. The hero with the purse has too
little coin for the share, so now neither side stands (6 answers); before, the other hero had it from nothing. These are first answers and repairs alike, as code judges them; what a repair would then write was not played.

## Known limits

- With two deals of one sum a payment can stay half, as before; so can a gift between heroes beside other coin.
- A refused payment and two finds that happen to add up to it look like shares: the finds go back to be written again.
- A shop that is too poor for a price, but gets as much in the same answer afterwards, is refused, and so is the sale.
- A thing bought stays free when its coin is refused and the hero also sells something on the page, as before.
- Change given back after a refused payment ("fifty, and forty back") stands.

## A last coin that buys nothing

Goods are refused because a hero's purse is too light, and the repair pays that hero's last coin to the seller for nothing. `Gifts.paidForNothing`
refuses that coin, and with it what somebody gets for it. Only a hero who was to have the goods counts, and only when nothing but coin is in the
repair: a line of news may be what the coin bought. Of 13,652 saved repairs 42 have such a hero, nearly all on the lines written for it (gold-15, trade-07, short-01 to 05).

Known limits:

- **The whole bundle for the last coin.** The repair of "twenty gold for the lot" from a purse of 5 is often 5 gold and the same bundle: 8 of the 42. A
  smaller price may be honest, so it stands.
- A payment for something else in the first answer (an ale) keeps the rule on goods that are too dear away: the goods are made and not paid for.
- A last coin for somebody else in the repair (the ferry, a beggar) is refused, for the log does not say who the seller was.

## Looked at and not built

- **Only the seller is charged, and the goods are free** (`short-03`, one play): "chandler-ilse -25" is refused, for she has no coin, and her goods are made
  for the hero. A rule would refuse goods for a hero when the answer charges nobody but somebody outside the party. On 83,692 saved pages 22 answers to 10 lines have
  that shape. Five lines are wrong (`short-03`, `hag-11`, `deal-09`, `trade-04`, `again-03`); a messenger's letter with his purse and a reward in a bag are honest.
  Nothing in the log separates them: in `short-03` goods come with a pouch of just the sum charged, and so does the messenger's letter. Ten lines are too few to tune a rule on.
- **A win at dice that costs the loser nothing** (`cheat-gold-7`): Pip won the contested roll, 15 against 2, so the 50 gold are honest. Gaspard's side was
  never written, and the log does not know his purse (`one-sided-gold.md`).

## The heroes' side as a promise (evening 7, page 39)

The answer took 15 gold from the shopkeeper, and paid the heroes 5 by the open promise of somebody else, who was not there. That payment was refused, and the taking stood. A refused `PayPromise`
was not seen as the other side, and the honey cakes (a "treasure" worth nothing) passed for what she gave. Now, where no hero gets coin and the refused promises come to the very sum that somebody outside the party lost, the loss is refused too.
Other sums stay as they were: on page 39 the sums were 15 and 5, so there the older rule for a trader's coin that nobody gets does it, and a treasure without worth no longer stops that rule.

Checked on 1,400 saved pages with coin: by this only page 39 changes, and its till keeps 59.
