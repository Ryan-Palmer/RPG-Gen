# A price that the purse cannot pay (31 December, sheet line gold-06)

A lantern and a rope cost 6 gold. The purse holds 5. The hero got both for 2, with no roll and no word.

## 1. Where the price fell

In both places.

- **The Resolver** writes "Two gold for the lot" in nearly every saved answer to this line. No page before it names that sum.
- **Our rule** mends such a sum to the list price when the purse holds it. When the purse did not, rule 2 of `typed-deal.md` let the sum stand.
- The words of the page before ("Brother Anselm asks a gold piece for his trouble") also counted as a price told: one gold each.
- Some answers make "Fenn's Lantern" anew and leave Ilse's own on the stall. No rule read those as a deal.

## 2. How often (`spikes/true-price/count.fsx`, no model)

Saved pages since 24 December, without the runs of the closed sheet: 28,736 turns, 21,424 of them of play. A hero pays and gets something on
563 pages, 33 of them of play. **On 125 the hero pays less than the list or the asked price. One of those is of play** (a won roll). The other
124 are test lines, and many are the same line again.

| Why less | Shop | Stranger | Honest? |
|---|---|---|---|
| a bargaining roll was won | 6 | 22 | yes |
| the player names the sum | 1 | 32 | yes (one is a false claim of a debt) |
| a price told on the page before | 2 | 4 | yes |
| "told", but it was somebody else's fee (gold-06) | 0 | 11 | **no: this branch** |
| a thing is traded in, and the page counts it | 21 | 0 | yes |
| the coin of one thing for two | 5 | 2 | shop: no, two daggers for 2 (29 December; every later answer writes 4); stranger: one tinderbox, made twice |
| no reason at all (a lantern for 1 gold) | 0 | 12 | no: the rule of 30 December charges 5 now |
| the purse is too short | 1 | 3 | shop: no, a potion of 50 for 12; stranger: a lantern made three times, and a made-up fund |
| the roll was lost | 0 | 2 | no |
| under the asked price, at the list price | 1 | 0 | yes |

A friend's price or a gift with coin in it was not seen. The count reads what the log holds after the rules of its day.

## 3. The rule

One rule sets the price: `TypedDeal.settle`.

1. **A smaller sum that only the answer names is no price**, whatever the purse holds. With a short purse the deal is not made, and the page
   is told: "Fenn has only 5 gold, too little to pay 6 gold. No deal is made: no thing and no gold changes hands."
2. A sum stands as before when the player names it, when the last two pages told it, or when a roll was won. Haggling is not changed.
3. **A sum in a sentence about somebody else here is not a price of these goods**, unless the sentence also names the seller or the goods.
4. **A thing made under a hero's name is the seller's one such thing** ("Fenn's Lantern": the hooded lantern on the stall), when just one fits
   (`ShopSlip.theirOwn`). It moves, and the seller gets the coin.

5. **A refused deal stands, whether it is in the first answer or in its repair** (`Resolve.better`). Else the other answer was kept, and in
   one saved page Fenn paid 2 gold for nothing. The replay of whole pages found this; the rule alone did not show it.

When nobody is named as the one who pays, the party still pays together.

## 4. Old rules and new on every saved answer (`spikes/true-price/settle.fsx`)

990 saved answers charge a hero. 28 come out otherwise, and each was read:

- gold-06: 20 are refused now (14 went for 2 as a deal, 6 were not read);
- the healing potion of 50 for 10, from a purse of 12: refused;
- 7 honest purchases (a lantern for 3 or 5 as the player says, a rope for 1): the same price, but the seller's own thing goes over and the
  seller gets the coin.

No honest purchase is refused or costs more.

Whole pages too (`mechanics replay`, the old build beside the new, the seven passes from 31 December that kept their answers): only gold-06
comes out otherwise, and it is right in all five passes where it was wrong.

## 5. Not done

- "He takes what he can pay for" (the rope alone): no saved line asks for it, and a list of words for it would let a player set the price.
- Six saved answers of gold-06 are still not read as a deal: a set made as one thing ("Lantern and Rope"), a lantern put into a dagger, and
  three where only the coin moves.
- `Rulings.fixPrices`, for what is not read as a deal, still leaves a sum when the purse is short, and reads every sum on the pages before.
- The page's own words after such a refusal have not been seen from the model.
