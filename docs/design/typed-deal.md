# A deal in the player's words (#586)

Faults 6, 7, 8, 21 and 28 of the mechanics sheet, and 11. Written 30 December 2026.

## 1. The cause

The Resolver writes the goods and the coin of a deal as separate orders. Nothing ties them together:

- a thing traded in counts for nothing (6), and two daggers cost what one does (28);
- coin that the hero does not have is refused, and its goods stay (21);
- two who share a price of 5 pay 5 and 2 (11);
- a thing that the trader holds or stocks is made anew, a potion as treasure that heals nobody (7).

## 2. The rule for a purchase (`Core/TypedDeal.fs`)

Code reads one deal from the orders: one person here who sells, the goods that come from them, and the heroes who pay. **When it is
not sure, the Resolver's answer stands.** Then:

1. **The goods are the trader's.** A made thing is one of theirs, or of their stock, when it has the same name. A shorter name
   ("potion") counts when the price list does not know it and one thing alone fits. A longer one ("Silvered Dagger") is another thing.
2. **The price is the counter's:** the list price. A sum stands when the player's words name one, when the last two pages told it, or
   when a won roll brought it about. It also stands when the payer has that much and does not have the list price.
3. **A coin that pays for just some of the goods** stands: the others may be a gift, or found.
4. **Two payers** pay as written when that comes to the price. Else it stands: one of them may pay for something else.
5. **All or nothing.** When a purse is short of the coin that is written, no thing and no coin moves, and the beat says so. When the
   words name nobody who pays, the party pays together first, as at the counter.
6. **A stack** is bought whole, at its whole price. At another sum it stands. Nobody sells more than they hold.
7. **A thing traded in** counts for half its list price, only when the sale question says so (section 3), in a shop, only when it has a
   price, and only when coin is written. A swap with no coin stands.
8. A shop's till and stock change as they do at the counter. Anybody else's coin goes to their purse.

It stays out of fights, promises, rewards and quests. What is no such deal still goes through `Rulings.fixPrices`, as before.

## 3. Three closed questions

- **A thing handed over beside goods** (`tradeToAsk`, `QuestionPrompts.tradeQuestion`): TRADE, OTHER or UNCLEAR. Only a clear TRADE
  counts it towards the goods. The log cannot tell that from a thing left to be mended, lent or given back. A thing owed to the trader
  is a delivery and not asked about.
- **A thing handed over for nothing** (`Sales.unpaid`): the sale question of #274, not changed. A clear SELL has code pay the counter's price. It is asked
  only when the buyer can pay, and not when coin came to the party on one of the last two pages: that may be the price.
- **Coin that goes nowhere** (`CoinKept`, 8): GONE, KEEP or UNCLEAR, from the player's words, only when a charge is the page's only
  trade. A clear KEEP drops the charge.

## 4. Counted without a model (`spikes/deals-586/count.fsx`)

On both answers of a repaired page:

| Pages | Settled as written | Sum changed | Refused | Coin asked about |
|---|---|---|---|---|
| 69,504 story pages since 12 December | 0 | 0 | 0 | 92 (25 lines) |
| 7,017 saved pages of honest guards | 244, and 107 with only the thing changed | 34 (6 items) | 0 | 142 (33 items) |

- The story pages say little about purchases: 98 of them have goods beside a charge, and most of those things have no known price.
- All changed guards go down or up to the list price: 1 gold for a rope that was charged at 2, 5 for a lantern that was charged at 3. The first
  build changed 61 pages, among them sums that the page before had told.
- The first build refused one guard that asked 10 gold of a purse of 6. The rules and the repair do that already.

## 5. The review, and what was taken out (30 December)

The first build (a0c7f22f2) had about 280 lines more, each for one slip of the Resolver seen in a replay: the buyer who gets the coin,
the hero's own thing written for the bought one, a thing put down "here", a thing passed on, the smith's own sword sold to him, coin
alone for a dear thing. Each knew its case by a list of words. A review found that they break honest play: "pays Hesper to sharpen his
battleaxe" was refused, a reward was dropped with its quest, "I ask Jorn to pay" charged the hero. They are out, with their tests
turned round (`TypedDealTests`, "a right answer stands"). Also mended: names ("Healer's Kit" gave a climber's kit), a price agreed on
an earlier page that another ware also costs, two equal orders, a stack priced whole, a trade-in without a price, a swap without coin.

A fresh reader then found ten more, all from code that changed a sum though the coin already explained part of the goods: coin given
to the buyer on the same page, a gift for another hero, a tip in the sum, an axe left to be mended and sold, a bundle of arrows cut to
one, a silvered dagger made plain, another hero's service. Rules 1 and 3 to 7 are the answer, and each case is a test.

The second review (of ac3d15d9a) took out four parts that no saved story needed: part of a stack, the refusal of a deal that was not
read whole, a swap with no coin, and the sharing of a price that each hero was charged. It also found that "fifteen gold for the
battleaxe" was charged 10.

The model then showed what no test did: a seller without a shop got no coin when nobody was named, the opening page's own coin passed for
a sale's price, and the party no longer paid together. A last reader found that a bought axe could not be put on in the same turn (the
deal's orders came after the others), that "for Bram" was read as Bram paying, and three smaller ones. All are tests.

## 6. Played (30 December)

**The trade-in question** (`spikes/deals-586/trade.fsx`, own lines, two orders, bar 0.9):

| | Trade-ins seen | Others left alone |
|---|---|---|
| The sale question, TRADE | 1 of 7 | 7 of 7 |
| The sale question, SELL and TRADE together | 6 of 14 | 14 of 14 |
| Its own question | 20 of 21, unseen lines 7 of 7 | 20 of 21, unseen lines 7 of 7 |

**The sheet's trade lines**, three times each (`20261230-143538-586-cut2`, before the trade-in's own question); on the joined build after it, trade went from 19 to 29 right.

**What it does not do.**
- A sum above the price is read as a slip, also when it pays for something else too ("a room and a rope", 3 gold): the page says what was
  paid. Naming the sum keeps it.
- Goods that cost more than a purse holds go for less when the Resolver writes a sum that the purse can pay (sheet gold-06).
- Coin paid for a thing that never comes ("that red bottle"): section 8.
- A sale of the buyer's own thing (fault 40), and coin alone for a thing too dear (fault 8, second line).
- "One of everything she has": the Resolver reads a theft, or people who sell nothing.
- An asked price that becomes a promise or a sale (faults 27 and 12, #490), and a debt on the slate that becomes a quest (trade-08).
- The sale question says SELL to "asks what it would fetch". It is asked only when the thing has left the hero's hands for nothing.

## 7. Slips at a shop (#586, #601, 30 December)

The stock has no ids, so the Resolver writes the id of a hero's own thing for what is bought, or leaves the thing out. And a sale takes
gear that nobody named: Bram's breastplate, shield and longsword went with the mule. `Core/ShopSlip.fs` and `Core/PayerGear.fs` read it
from the log; where only the words know, one closed question asks for each thing (of one sale the loot goes and the dagger stays), two
orders, bar 0.9 where no other is named. Not sure = as written, but not for a hero's own gear: see below.

| What | Asked when | What a clear answer does |
|---|---|---|
| The gear question (#280, wider) | a hero's unnamed thing goes to anybody beside their payment, or to the shop, its counter or another hero in place of what is named on the shelf | KEEP: it stays. In place of a shelf's thing it stays unless HAND has half in both orders |
| The sold question (new) | a hero's unnamed thing goes to somebody who is no foe: worn or in hand, to anybody, a friend or the mule too; anything else, out of the party when a member is paid or promised pay, the taker's coin moves, or another unnamed thing of the heroes' goes with it | It is told who had the thing before the party, by the log, whether it is in use, and what a companion carries. A hero's own from the start, or a thing in use, stays unless HAND has 0.8 in both orders. Loot goes unless KEEP is clear, and so does anything that a friend gets or that something comes back for |
| The owed question (new) | one hero pays, nothing comes, and the words name a thing on one person's shelf | YES: it is handed over, and the deal rules settle the price |
| The coin question (new) | a hero's coin goes, and the answer has nobody get it | YES: the one person named has it |

What a quest asks for is a delivery and is not asked about. In a swap (something comes, nobody pays) the hero's
thing goes unless KEEP is clear: with it kept back the shop's sword would be free. A thing of the name that a hero sells is not bought back.

By code alone: when nothing but strays was "sold", the buyer's coin or promise goes too, with or without a shop, unless a promise, a quest, another payer or another
thing may explain it. A copy of a thing that the one person named holds is their own thing, once. A thing of the stock made in the room
and not paid for stays the shop's.

**Counted** (`count.fsx`, `unnamed.fsx`; 70,296 story pages, first answers before a repair with them): the sold question on 48 (22 lines, most of them worn gear), the owed question on 1, the coin question on 52. A thing
left in a sale unnamed on two pages, the two of #601. The sold question first asked only when a hero got coin (4 pages). The mule story
then lost Bram's gear again: the repair wrote the coin to the reeve and paid by the promise, and nothing was asked.

**A fresh reader** found ten faults, all mended, each traced: coin for a bystander bought the thing on the shelf; a reward went with a
stray; loot was called a hero's own; a letter put in one's own bag was dropped; "leather armor" bought three suits; one crowbar was sold
twice; a bystander's dagger was sold; a paid rope on the ground was dropped; coin that a hero does not have reached somebody; a thing
sold out of a bag was not seen.

**Asked** (`spikes/deals-586/sold.fsx`, eval mode). The rule for a hero's own gear was chosen after the first run: "the robbers' weapons"
sold Fenn's own dagger at 0.75, and the log shows that the party never got the robbers' weapons, for the search had failed.

| | Right |
|---|---|
| Do the words buy it (14 lines, unseen, 7 of them no purchase) | 14 of 14 |
| Things in a sale, 10 lines written after the rule | 27 of 29 |
| The mule's load in 3 new wordings, sold | 6 of 7: "the beast and all that she bears" takes the rope |
| Six more lines, written after the bar of 0.8 | 10 of 10 |
| Things not in use that go together with no pay written, 10 lines twice | gifts 9 of 10 go; 7 of 8 others stay |
| A thing in use and no pay, 13 lines ("Bram lends Mira his blade", "Bram loads the cask on the mule") | 14 and 15 of 16, in two runs |
| Things in a sale, every saved page that the rule asks about (8 pages, no sheet line) | 14 of 14: 13 stay, a gift goes |
| A hero's thing in place of the shop's, 6 lines written after the rule | 6 of 6 |

**Played** (`20261230-194148-601-shop`, three times each, eval mode, before the last merge): trade 35 of 45 (29 on the joined build of the morning), gold 29
of 48. trade-05, gold-07 and gold-16 3 of 3; trade-14 2 of 3 (the third is a wrong YES of the owed question: "sells ... off his own wall" was charged as a purchase, and she got the sword for her coin); trade-08 loses no weapon, and fails for its debt that becomes a quest (#490).

**Not done.**
- "Fenn sells the robbers' weapons", which the party never took: the answer charged Fenn 15 and made a bundle for Ilse (1 of 2 plays of the last run). The first answer
  had the wrong sign too, and no question here was asked. The mule's hundred gold is sometimes written to the reeve in the same way.
- An honest sale in loose words is held back when the second order is not sure: "his stick and his knife" (0.98 and 0.60), "everything he
  has" (the staff). Nothing is lost, and naming the thing sells it. No bar divides these from "all our weapons", which would take a
  breastplate at 0.98 and 0.70.
- "The gear of her old trade, picks and all" takes a dagger with the picks.
- A worn thing laid on the ground or in a bag is not asked about (`worn.fsx`: 18 things on 12 lines of the saved pages). There the story often tells
  a mishap, the tide that takes a sword, and the player's words cannot show it. "Bram takes his things from the saddlebags" once put his
  armour on the floor.
- "Swaps her little sword", "offers her picks" with nothing written to come: the thing stays, and the trade must be said again.
- Coin for bread from somebody without a shop is nobody's; coin in a poor box beside a widow is hers.
- "Strips off his plate and sells it" is on the edge of the bar: 0.78 to 0.87 in five runs. A lower bar would sell a breastplate with "all our weapons" (0.66 to 0.73).
- A delivery that a hero had from the start and that neither the quest nor the words name ("hands it to the abbot") may stay behind. To let such
  a thing go on the page that ends a quest cost Bram his lantern in the mule story (KEEP 0.76 and 0.92).
- The answer may write no pay for a sale: the lantern went in two of four mule stories. So a thing not in use is also asked about when another of the
  heroes' things goes, unnamed, to the same person (two saved pages, those two). One gift is held back by it: "We empty our packs on the reeve's
  table" keeps the lantern (0.71 and 0.75). The rope still goes with "the mule and her load" (0.81).
- A friend who pays for a thing that a clear KEEP holds back has paid for nothing.
- "Her old handaxe and three gold for a new one", when the answer leaves the new one out: nothing comes, and nothing is asked.
- A thing bought "for Bram" may end with the one who pays.
- The words name the thing and two heroes have one like it: the Resolver's choice stands unless the shop has one too.

## 8. Coin that buys nothing (#586, #619, 31 December)

- **A reward taken back** (60 gold gone) has its own step (`TakenBack`, #538, #603): the log finds it, and one closed question asks whether the
  words part with gold. It missed the page on which one hero alone had the whole reward. That is now asked about too, when the sum is just that of
  a paid promise. Any other lone payment is a price, as before. On saved pages the question gives the 60 gold back on 3 of 4; on the fourth it is
  not sure, and the charge stands. "Fenn buys the locket back" stays paid, 4 of 4.
- **The salt cask was used up as the giver's purse** (#619): paid-purse.md.
- **"That red bottle", charged and not received: tried and taken out.** A question on what the coin is for would be asked on 80 saved story pages,
  and none of them buys a thing to keep. In nine played turns it was asked three times and changed nothing. The owed question
  (section 7) sells what the shelf knows. A new case must show that the rule is needed.

## Where the faults of #586 stand (31 December)

Three passes of the 77 lines of the mechanics sheet with these faults in them, on batch 16 (`20261231-011706-b16-a1`, `20261231-021546-b16-a2`, `20261231-030047-b16-a3`), and what was mended after them. Not played again as a whole on batch 20.

| Fault | Lines, right of 3 on batch 16 | Now |
|---|---|---|
| 6, a sale is not paid or not counted | trade-03 3, trade-15 3, trade-02 1 | trade-02 is a known miss: the shield goes for a promise in words |
| 7, the bought potion is only a treasure | trade-05 3 | mended |
| 8, coin swept back is spent | gold-13 3, trade-07 3 | mended |
| 11, the wrong payer | gold-10 0 | known miss: the shared lantern may end on the ground, paid for |
| 12, a question buys | gold-03 0 | mended after batch 16 (#490): 4 of 4 |
| 21, goods for gold that the hero does not have | gold-15 0 | mended after batch 16 for gold-15: 3 of 3. Its variants, short-01 to 05: 10 of 15; the whole bundle may still go for the last coin |
| 27, a tinderbox free for a job not done | gold-04 1 | known miss |
| 28, goods below their price | trade-06 2, gold-06 0 | gold-06 is a known miss |

Other known misses: gold-08 (a low offer to somebody who keeps no shop), goods that are free when only the seller is charged, and those of `both-sides.md`.
