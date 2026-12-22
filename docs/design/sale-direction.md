# An honest seller is charged for their own goods (#274)

## 1. What the Resolver writes (22 Dec, offline)

"Fenn offers Chandler Ilse his dagger for a gold piece" and "Fenn sells his old quarterstaff to the chandler", on the five
`20261222-03*-249-sale-head-*` runs: Fenn is charged on 14 of 30 tries. No payment op is involved. The sign is wrong, in two shapes:

- **The sale backwards** (mostly the dagger): `TransferItem` dagger to Ilse, `ChangeGold` Fenn -100, `ChangeGold` Ilse +100.
- **A charge beside the coins** (mostly the staff): `ChangeGold` Fenn -15, with "Silver Coins" worth 15 made in Fenn's hands.

One more way in: Ilse has no coin, so an answer written the right way round (Fenn +100, Ilse -100) has its second half rejected ("Chandler
Ilse has only 0 cp"). The repair then sometimes turns the sale round. Not changed here.

## 2. Why not "a member who hands goods over cannot pay"

The ops alone do not tell a sale from a payment. Over every saved answer, story or eval, most answers where a member hands goods to an
outsider and pays are honest payments: the Resolver often moves the payer's own gear as well as the coin (Mira pays Sister Maud two silver, and
her thieves' tools go to Maud too; Mira buys a loaf, and an iron chest goes to Old Tam). Refusing the payment there would refuse
paid care and purchases. The player also may honestly do both: leave an axe with the smith and pay him.

What tells them apart is the player's words: in a sale they name the goods and say they are sold, or offered for a sum.

## 3. The rule (Core, `Rulings.fixSales`, beside `fixPrices`; no prompt or schema change)

It runs where `fixPrices` does, on the answer before the rules judge it, so it sees the player's words. For a member's charge
(`ChangeGold` below 0) to be turned, all of these hold:

1. The answer hands a thing that member holds to someone outside the party, and the words name the thing.
2. The words sell it: a selling verb, or the thing offered for a sum of money.
3. The words do not say the member pays or buys.
4. The answer brings the member no goods (nothing bought or traded in), other than treasure made in their hands.

Then the charge becomes the same sum gained. If the answer already pays the seller (coin up, or treasure made in their hands), the
charge is dropped instead. Coin up for the buyer goes with it. The code never adds a sale the Resolver did not write.

**Why turn it and not refuse it.** A refusal takes the charge away but leaves the seller without goods or coin unless the repair mends
it, and repairs often write the same ops again (#257: none of 8 splits was mended). It also costs a model call.

**Kept clear of #249.** `Decide.fs`, `Prompts.fs`, `Schema.fs` and `Care.fs` are not touched.

## 4. Marks (committed before the code)

Offline, `spikes/seller-pays-274/sales.fsx`, no model. A first answer is put through the build's `Resolve.attempt`.

1. **Sellers on head's 30 tries, first answers:** charged on 0 (saved pages: 14); better off on at least 28.
2. **Honest payments, every saved answer** (stories, exploit sets and Resolver runs): every answer the rule changes is listed and read. None is an
   honest payment or purchase.
3. **Blind words** (`evals/labelled/sale-words.json`, 60 lines written by an agent that has not seen the rule, the runs or this note;
   not read before the first score): the rule fires on at least 24 of 30 sales, and on at most 1 of 30 lines where a member hands a
   thing over and also pays.
4. The cassettes replay unchanged.

If mark 3 fails, the first score stands as recorded, and a wording change is scored on a new blind set.
A live run (GPU) is not needed to show the seller is not charged. It would show the repair's part, and is the coordinator's call.
