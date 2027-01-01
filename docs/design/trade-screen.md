# The trade screen (#328)

23 December 2026. **Step 1a is built** (section 11 says what is there and what is not): one made-up trader, in the fake engine. No GPU, no model call. The idea is Ryan's: the
trader's things beside a hero's, buy and sell, make up the difference in gold, then close the sale; and barter, "with cheeky offers annoying them
and generous impressing them".

**Try it:** `dotnet run --project src/RPGGen.Server -- --urls http://127.0.0.1:5081 --fake`, make a story, and write "We go into Hesper Pell's shop". Press Trade under the page.

## 1. In short

- **This adds more than it removes.** The first step is about 1,400 lines and deletes nothing. Words that trade must still work. The deletion (at most 300 to 420 lines) could come much later, and is not proven.
  So the reason to build it is that it is good to play with.
- **A deal is one thing, and code settles it:** what goes each way and the coin. Core checks both sides and does all of it, or nothing.
- **Gold only, and 1 is the smallest** (Ryan, 23 December: "gold everywhere with 1 being smallest just makes it all easier"). #329 does that for the whole app. This note uses its price table.
- **Two trays tell the whole deal:** *You get* and *You give*. The gold lies in one of them. It fills itself in at the fair price, so a plain purchase is: pick, then shake on it. One slider bargains.
- **It takes no turn.** A closed deal is a line on the page the party is on. No model call is needed to trade; one short question is asked once for each trader.
- **It opens by a button** beside a person who is here. Later, by the player's own words.
- **Code rolls the stock** once, by the kind of trader, and keeps it. So it is the same when the party comes back.
- **Bargaining is a bet with a limit.** A fair try is easy, a cheeky one is hard and may sour her, and an insult always does. No price moves by more than three tenths, so buying and selling again never gains.
- **One thing must come first:** a sale *in words* can pay far more than the counter does. Until both roads pay the same, the counter is a way to make money (section 7).

## 2. Today

**A purchase.** "I buy a rope from Ilse."

1. The Interpreter turns the words into an action. The reader of who is asked (#263) may ask Ilse YES or NO.
2. The Resolver writes the page's beat and loose ops: `CreateItem` rope to Mira, `ChangeGold` Mira -100. A trader has no stock, so the
   Resolver makes the rope up, and the price too.
3. `Rulings.fixPrices` sets the charge to the SRD price, if every thing has one and the words name no sum.
4. `Settle.settle` runs `Care.once`, then the hostile, quest and slip checks, the gear question and the sale question.
5. Core judges each op alone. The legality question and the page limits follow. A refused op can mean a repair.

**A sale.** "Fenn sells his staff to the chandler." The same way, but the Resolver often writes it backwards, and Fenn is charged (14 of 30 tries in #274). Ilse has no coin in Core, so
when it is written the right way round, her payment is refused.

**The pieces that repair loose trades**, counted in lines at `29399a0b`:

| Piece | What it repairs | `src` |
|---|---|---|
| `fixPrices` with `namedSum` and `acquired` | A made-up price. It ignores an agreed one (#324 mends that now, and it grows) | 98 |
| `Sales.fs` (#274) | A sale written backwards | 65 |
| `Pay.fs` (#282) | Pay written as an item | 56 |
| The sale question: its calls and its words | Is it a sale or a payment? | 50 + 32 |
| `PayerGear.fs` (#280) | The payer's own gear goes along with the coin | 43 |
| The gear question: its calls and its words | Did they hand it over? | 50 + 27 |
| **Together** | | **421** |

Beside them are 421 lines of eval code and 547 lines of tests. Three more things are near, but are no trade repairs:

- `Care.once` (#250) drops a care price written twice. It is part of paid care and stays.
- The page limits (#271, #312, #261) bound any gain. They stay.
- **A question about a price makes the seller promise to pay** (#287, 29 of 42 turns, two designs failed, parked). Nothing repairs it. With prices on a screen,
  the player seldom needs to ask.

## 3. The deal

```fsharp
type Deal =
    { Trader: CharacterId
      Receiver: CharacterId       // who gets what is bought
      Bought: (Ware * int) list   // a line of the stock, or a real thing on the shop's list
      Sold: (ItemId * int) list   // from any member who is here
      Coin: int }                 // gold from the party; below 0, from the till
```

`Trade.settle world deal` gives the events, or every reason why not. It is pure. It checks that:

- the trader is in the party's company (`Asked.company`: here, able to act and to talk, and **not in the party**), is not Hostile and keeps a shop; no fight is on;
- the trader has what is bought, and the members have what is sold, in those numbers;
- the purses or the till hold the coin; the coin is enough for the trader (section 7).

**In the log.** What happened at the counter (a deal, a lost haggle, an insult) is stored on the latest page, in a file of its own beside the pages, as asides are (#120). It copies that pattern; it does not come free:
the file must be read on load, cut by a tear-out, copied by a fork, and get its field on `Page`. It must not be an `Aside`, or it would show up as a question to the DM.

- **Its events fold last,** after the page's arc and notebook events (`Evolve.pageEvents`), because the deal was judged on that world.
- The events are today's (`ItemCreated`, `ItemTransferred`, `Unequipped`, `ArmorClassSet`, `GoldChanged`) and two new ones. `ShopSet`: the shop record after the change. `QuantitySet`: part of a stack changes hands, as today a stack moves only whole.

**Browsing needs no pen; closing does.** After a page, the story's pen is held until the picture, the reading and the plot step are done. So the screen opens at once from the stored world, and only an offer waits for the
pen, as a turn does: the counter says "The ink is still wet", the deal is struck by itself when the page is done, and leaving takes the offer back. (It was refused at first. The plot step runs on after the picture shows, so an offer in that gap was refused for no reason the reader could see.) The browser sends the page number and the shop it saw. If either has changed, the offer is refused and the screen is drawn again (#324's second bug is this fault).

**The whole party stands at the counter.** Goods may come from any member who is here. **Who carries it is a choice of its own** (Ryan: "I can't tell who will receive items we buy?"), apart from whose pack is in view: "carried by Mira | Bram". That hero gets the goods and the till's gold, pays first, then the others, and is named in the deal's line. The dead carry nothing, though their packs can be sold from. One hero has nothing to choose; more than three choose from a list. The best talker does the talking. Otherwise a fighter with 11 gold must leave,
write a turn to borrow coin, and come back.

**Undo.** "Undo the last deal" is there until the next page is written, since selling costs half and one click can put worn mail on the counter. Goods, coin and mood go back. A roll that was made stays made.

**A companion's own things** (#224) are greyed out: "it is Ilse's own". They go with her when she leaves, so the party cannot sell them. It also stops the trick of recruiting somebody, selling their kit and parting.

## 4. Opening it

| Way | When | Cost |
|---|---|---|
| A **Trade** button on a person's card on the page | They are here, can talk, are not Hostile, and no fight is on | none, but for the question below |
| **The player's words**: "I'd like to see what you have", "I buy a rope" | Step 2 | none, or one question |

**Who is a trader, and how does code know?** A person has only a line of prose ("a wary chandler"). Three ways:

- A word list over that line. No model, but it takes "the merchant's widow" for a merchant, and it is one more list of words.
- A question about each new person. It costs something on many pages for something few players press.
- **Recommended: ask when the button is first pressed.** One closed question, once for each person, kept in the log: does this person keep GENERAL goods, a SMITH's, an
  APOTHECARY's, an INN, or NOTHING? It takes about 0.2 s (other questions of this kind take 0.16 to 0.2 s in play).

**Changed in 1b** (`trade-1b.md`): the question is asked behind the page, so the button stands only beside people who keep a shop, and nobody presses it for nothing. As first planned, the button stood beside everyone who can be dealt with, until the answer was NOTHING. Then it goes, with "Old Tam keeps no shop. Ask him in your own words."
An unclear answer is NOTHING, but it is not kept, so the player may press again. A person rolled by #327 brings their kind of shop and is not asked about.

**A sale in words.** In step 1 it stays as today. In step 2 the reader of #263, which already runs on such pages, gets one more choice of what is wanted: to trade. Then,
before any dice, the page asks as it does for a companion (#224): **"Trade with Hesper?"** with **Open the counter** and **Carry on**.

- *Open the counter:* the screen opens. Things that the words name are laid on it. If the words hold more than the trade ("...and tie it to the well"), they stay in the quill.
- *Carry on:* the page plays the words as today.
- **Never by surprise:** opening the screen without asking would break a sentence that only mentions a shop.
- It asks only about a person known to keep a shop. So a beggar who sells a secret never opens a shop.

## 5. What a trader has

| | Code rolls it from SRD tables | The model writes it |
|---|---|---|
| Prices | Always known | Need a repair, as today |
| The same on return | Yes, once stored | Yes, once stored |
| Wait | None | About 2 to 4 s, by estimate |
| Cheats | None | A magic sword for 1 gold |
| Interest | Little by itself | More |

**Recommended: code rolls the goods; the model may later name a few.**

- **Plain goods** are lines in the shop record: an SRD name and a count. They are not items in the world, so they add nothing to the Resolver's view. A line becomes an item when it is
  bought. Each kind has about 7 things it always has and rolls about 4 more from about 15.
- **Finer things**, one or two in each shop. In step 1 they are dearer SRD goods (a mirror, a magnifying glass, a potion of healing). In step 2 code rolls the type and the worth, and the model writes
  the name and one line of history, as #327 does for its things. The mock-up shows two.
- **Things from #327** that are "with a trader" are real items he holds.
- **A held thing is for sale only when code put it on the list in the shop record.** The rest is private: a ledger that he took and hid (#327) must not show up on the shelf. A thing that a secret or an event names never gets on the list.
- **It works without #327:** a trader whom a page invents, and no rolled things at all, is the usual case.
- **What the party sells** goes on the shelf, and can be bought back at the shop's price.

**Where stock and price live** (agreed with #327 on 23 December):

- An item's price has one home. Plain gear: the SRD table, by key or name. Treasure: its own worth. A thing with a story name: a new optional field, `Item.Worth`, written by code when it is made and worth at most half of the page limit (100 gold at levels 1 to 4). `PageLimit` does not count gear, so a high worth would be a way round it.
- The stock is one `Shop` record for each trader, on the World.

**The till.** A trader can run out of coin. The till is a sum in the shop record, rolled when the shop first opens: 50 to 100 gold at levels 1 to 4, 250 to 500 at 5 to 10, 2,500 to 5,000 at 11 to 16, and 10,000 to 20,000 above. It is not
the trader's own `Gold`: a person who joins the party keeps their `Gold`, so a rolled purse would be a present. When the coin is gone, the party takes goods instead, which is what barter is for.
Nothing on the shelf costs more than twice the most a till can hold at that level.

**Later:** after seven days of story time the plain goods and the till are back to what they were. What the party sold stays.

## 6. Prices

- **One price table, in gold, agreed with #329,** which writes it in `Srd.fs`: a name, a price, and how many pieces (a lot) that price buys. No price is below 1 gold.
- **Buying:** the SRD price. What costs less than 1 gold there costs 1 gold here.
- **Cheap things come in bundles for 1 gold:** "Candle, 10 for 1 gold". One press takes a bundle. Bundles are for things that are used up, and never more than ten, as nobody wants a hundred candles:

  | For 1 gold | |
  |---|---|
  | 10 | candle, torch, oil, parchment, dart, flask, sack, string, bread, cheese, ale (and iron spikes, as in the SRD) |
  | 5 | paper, wine |
  | 2 | rations, javelin |
  | 1 | club, greatclub, quarterstaff, sling, basket, blanket, bucket, ink pen, jug, ladder, lamp, pole, pouch, signal whistle, tinderbox, waterskin |

  *Why bundles, and not "1 gold each":* ten torches would then cost 10 gold, a fifth of a purse of 45, and the SRD asks 1 sp. Oil, rations, parchment and javelins in bundles cost just what the SRD says.
- **Selling gear:** half the price, rounded down, but at least 1 gold for each whole lot. So a rope sells for 1 gold, a lantern (5 gold) for 2, ten torches for 1, and one torch for nothing. The rule is #329's: my first one added small sales up and rounded once, and then one rope sold for nothing.
- **Nobody bargains over a 1-gold thing,** and warmth does not change it, in both directions. It is bought at 1 and sold at 1. Without this, ten ropes bought for 7 gold would sell one by one for 10 (section 12).
- **Treasure:** its full worth, both ways. A stack has one worth and is sold whole.
- **No price known: 1 gold for the whole stack,** however many are in it. This is the usual case, not a rare one. In 25 saved eval runs only 484 of 2,021 plain things have an SRD price (24%): 438 of 1,182 on opening pages, 46 of 839 later. Many of the rest are scenery (a crate, a
  gondola), but a spellbook, a holy symbol, thieves' tools and every hero's pack are not. Greying them all out would refuse honest players. So: **first add the starting kits' prices to the table**, then a stack that is still unknown brings 1 gold.
  The screen says so, so nobody sells an heirloom by mistake.
- **A quest's thing:** greyed out when an open quest that the player can see names it. If only the hidden story needs it, the screen must not say so. It can be sold, and it stays on the shelf to be bought back.
- **A container** is sold only when it is empty. **Four handaxes** made as one item with no count are a fault in the starting kit, to mend first.
- **Treasure on the shelf** is bought with coin or treasure only, not with gear. Gear can come into the story for next to nothing ("I buy the plate armour for 5 gold" stands, as the player named the price), and the page limits count only coin and treasure.
  The till bounds what such gear brings in coin; this rule stops the way round it.
- **Stolen goods:** Core keeps no record of where a thing came from. In the first step a trader does not ask. A real answer needs the earlier owner on the item, and is a ticket of its own.
- **Each card says what the thing does,** from the SRD table: "1d8 slashing", "Armour Class 16".

## 7. Bartering

**The gold fills itself in** at the fair price each time a thing is added or taken away. To bargain, the player drags **one slider**: *Cheeky, Hopeful, Fair, Generous*. The gold, the scales, her face and her words all move with it, **before** the offer is made. An arrow key moves it by 1 gold, and the
number on the gold can be typed over.

- The slider stops at the last cheeky offer. **Only a typed number can be an insult,** so nobody insults her by a slip.
- When she does not bargain, the left half is dark and says why: "marked prices only today", "no more bargaining today", "too little here to bargain over", "she has no more gold".
- One button does it all. It says what it will do: "Shake on it", "Ask: roll 12 or more", "Say it anyway", "Not enough gold".
- **No gold needed** (both sides worth the same): no gold in either tray, and "Fair as it is: no gold needed".
- **She cannot pay it all:** her whole till goes into *You get*. "She has only 62 gold. Fair is 84 gold", and the button says "Take 62 gold". That is no generous offer, so it earns nothing. Or the player takes goods for the rest, and the gold falls to the fair sum.
- **The party cannot pay:** the gold turns red, "You have only 45 gold: ask for less, or add something".

"Gear" below is the price of all gear in the deal, both sides, without treasure and without 1-gold things.

| The offer | The trader |
|---|---|
| Her price | Closes the deal |
| A fifth or more over it, and at least 5 gold: *generous* | **Delighted.** Closes it, and thinks better of the party |
| Under it by up to a tenth of the gear: *hopeful* | Persuasion, DC 10 up to a twentieth, else 15. Won: the deal closes at the offer. Lost: her price stands |
| Under it by up to a fifth: *cheeky* | Persuasion, DC 20. Won: it closes. **Lost: she thinks less of the party** |
| Lower: *an insult* | No roll. She thinks less of the party |

**Small deals are not bargained over.** Under 5 gold of gear, 1 gold is more than a fifth, so each try would be an insult. So the slider does not go there. The first hopeful offer is 1 gold off 10 gold. Things that cost 1 gold do not count as gear here (section 6).

One roll a day for the whole party with each trader. So the player must choose what to spend it on: a safe small gain or a bold large one. (In the first draft a cheeky offer could only lose, and the best play was always the same.)

**What lasts** is one word in the shop record, how she feels about the party's trade:

- **Warm:** a tenth off the gear, in whole gold, so it shows from 10 gold up. A trader who is Friendly starts here.
- **Plain:** the marked price.
- **Cool:** the marked price and no haggling. It is Plain again the next day.

Each delight is one step up, each insult or lost cheek one step down. It never touches `Attitude`: 5 gold should not buy a friend who gives gifts and joins the party (#224, #261), and a bad joke about a lantern should not
turn the smith into an enemy. **This is a choice for Ryan** (section 13).

**No money machine at the counter.** The most that can come off is a tenth for warmth and a fifth for the roll.

- Gear is then bought at 0.7 of its price or more, and sold at 0.65 or less. Treasure and 1-gold things never move. So no round trip gains, even at the best of luck.
- It holds for each thing alone, so small deals, mixed deals and several traders change nothing.
- As a test: *coin, plus treasure at its worth, plus gear at the most a trader could give for it, never goes up in a deal.* It held in 1,000,000 random deals over the SRD's list (section 12). It breaks above a third off.

**The hole is between the counter and the words.** These are limits in #312's code (`PageLimit`, its own branch), not things seen in play:

| Bought at the counter | A sale in words may bring, on one page |
|---|---|
| Rope, 1 gold | 51 gold: its full price and 50 gold more |
| A garnet, 10 gold | 60 gold |
| A thing whose worth only `Item.Worth` knows, 30 gold | 200 gold, as that code reads only the SRD table |

The first two are there today, with no screen. **Before the counter ships, a sale in words must pay what the counter pays:** the rules of section 6, and nothing on top. A won roll may add the same fifth, but not on 1-gold things.
#329 uses the same table for words, so both roads round the same way.

**#329 closes most of this:** a sale in words brings at most the listed price, and the extra 50 gold goes. That is right while there is no counter. With one, a gap is left: a warm trader sells mail listed at 75 gold for 68, and words can then bring 75. So step 1b must lower the most in words to the counter's sale price, 37 for that mail (`Srd.salePrice`).

**What the trader says.**

| | Seconds for each offer | |
|---|---|---|
| Lines written by hand, about four for each answer | 0 | Step 1. The same for every trader, so they soon repeat |
| A model line for each offer | About 0.5 to 1 | Lively, but the player waits at each click, and it can say a wrong sum |
| **One call at the first opening** that writes six lines in this trader's voice | 0 for each offer; about 1 to 2 once, while the shelves are already shown | **Recommended for step 2.** Kept in the shop record. A line with a number in it is not used |

The times are estimates from the narrator's call (0.89 s a page in play).

## 8. On the page

- **One line for each closed deal,** under the page's text, in the hand of a ledger: "You gave a crowbar and paid 4 gold, and came away with a hooded lantern." Code writes it.
- **No turn, and no story time.** Clocks do not move, nobody attacks, and no picture is drawn. A slow player may browse for an hour.
- It is in the Journal and in the bound book too.
- **The next page is told** in one line: what changed hands at the counter, and that it is settled. Without that the storyteller would not know. With it, there is a risk that the Resolver charges for it again. That is the main thing step 1 has to measure.
- To make a scene of it, the player writes one: "I tell her what the compass did."

## 9. What it deletes

| Step | Goes | `src` lines |
|---|---|---|
| 1. The screen | nothing | 0 |
| 2. Words open it | nothing. The repairs run less often | 0 |
| 3. Words settle through it | `fixPrices`, `Sales`, `Pay`, the sale question | at most 301 |
| | `PayerGear` and the gear question | at most 120 more |

**Step 3.** The Resolver writes one `Trade` op (person, member, things bought, things sold, and a sum only if the page agreed on one), and `Trade.settle` does the rest. It is item 9 of the audit. With the sale and gear
questions go up to 421 lines of eval code and 547 of tests.

**What must stay for words, even then:**

- coin for things that are no goods: a toll, a bribe, a bed, a rumour. `ChangeGold` stays;
- trade with a person who keeps no shop: a ferryman who buys a dagger. **`Sales`, `Pay` and `PayerGear` mend that too,** and they do not know a shopkeeper from a ferryman;
- the page limits, `Care.once` and promised pay (#270).

So the 280 lines of the audit go only if the `Trade` op is used for *every* sale of goods, to anybody. Count that offline on the saved trades before step 3 is planned. Until then, claim nothing.

## 10. The look

Ryan tried two mock-ups on 23 December. Of the first: "Jorla takes" and "The party gives" were muddled, and the plus and minus buttons were janky. So there are two trays, *You get* and *You give*, with the gold in them, and one slider. Of the second: "almost perfect", but the slider and buttons
"could maybe be laid out a little better, like filling the space or aligned with other elements above". So the counter has three columns: Leave is as wide as *You get*, the offer button is as wide as *You give*, and Fair stands under the scales. On a phone there are two columns with the same edges,
and the slider goes from one side to the other. On a desktop the slider is half the counter's width, in the middle (Ryan); its width is one line, `.haggle` in `web/trade.css`.

The mock-up is deleted, as the screen is in the app (it is in git, `cabc9ca5`). Its candle light and its controls for trying things were not built.

## 11. The first step

**1a. Play with it. No GPU, no model.** Core's `Trade.fs` (the shop, the roll, the settling, the bargaining, undo), the counter's file, two routes, the screen and the button in the real app, with one trader in the fake engine. Her lines are written by hand. The starting kits get their prices.
By guess 350 lines of Core with tables, 250 of server and store, 800 of web, and tests on top.

**1b. Real stories.** The kind-of-shop question, sales in words at the counter's prices, and the line for the next page.

**What 1a has, and how it differs from the plan above:**

- `Core/Rules/Trade.fs` (shop, stock, prices, offers, undo), `counter.jsonl` beside the pages, four routes in `Server/Counter.fs`, `web/src/trade.ts` and `web/trade.css`, and Hesper Pell in `Server/FakeTrader.fs`. Deals show under the page, in the Journal, in the bound book and on the DM screen.
- The size: 1,120 lines of `src` and 1,002 of web, against a guess of 600 and 800. Tests are about 1,000 more. It deletes nothing.
- The Trade button is only beside a person who already has a shop. In a real story nobody has one until 1b asks its question, so 1a changes nothing there.
- After a lost bargain or an insult the goods stay on the counter, at her price.
- Only general goods. The other kinds come with the question.
- The faces are the newest portraits, as on the Party and People pages: the trader and every hero (31 December). A drawing stands where nobody has been drawn yet, and a portrait that comes while the screen is open takes its place.
  A drawn trader's face follows the offer; a portrait's does not, so there only the words under the name tell the mood.
- A trader has a portrait only if a page's picture has shown them. By the engraver's own choice of who is in each picture, over 117 traders of the saved stories: when the button first shows, 7 have one from an earlier page, 44 get one with that page's
  own picture, and 66 have none (10 of the 15 in stories played by hand). It is a count of who would be drawn; most of those stories were never illustrated. `spikes/trade-portraits/count.fsx`, no model.
  Putting them in the page's picture would not do: 95 of the 117 shops open after it.
- **So a trader without a portrait is painted when the reader presses Trade** (31 December), and the portrait takes the drawing's place while they browse (`Pictures.paintPortrait`, `POST .../counter/portrait`).
  - It begins only when no page is being written, drawn, read aloud or noted. Left before that: not painted. Once begun it is finished, also when the reader leaves.
  - It does not see another story's turn, as a page's picture does not.
  - Once for each look, and only for a trader with no portrait at all: one whose look changed after their portrait keeps the older one until a page's picture shows them.
    A page's picture later finds it on the disk, and it is the picture that page would have made of them first.
  - A turn waits for a painting under way, and no longer. A deal does not wait for it at all: it needs no GPU.
  - The voice is parked and FLUX is evicted after it, as for a page's picture. No picture, no ComfyUI or no room: the drawing stays, and the next press tries again.
  - With the voice on, a press just as a page comes waits for the whole reading. The time of a real press is not measured yet.
- Handaxes and arrows in a starting kit are one item with no count, so they sell as one piece. Mended in 1b, for new heroes.
- Treasure for gear is refused as soon as it is laid down.
- A thing bought and then described by the DM (`/ask`) on the same page loses that description on a reload, as asides fold before deals. Text only.
- **The next page is not told of a deal** (1b), and a sale in words still pays by its own rules. So 1a must not be given to real traders.

So Ryan can turn it down after 1a, before anything touches the story.

**Marks,** to be frozen before any run:

| # | Mark | Pass | Step | GPU |
|---|---|---|---|---|
| 0 | Ryan trades with it and wants it in their stories | yes | 1a | no |
| 1 | Random *series* of deals through `Trade.settle` on a world (several traders, moods, days, stacks, undo): the measure of section 7 never goes up; a refused deal changes nothing | always | 1a | no |
| 2 | A story with deals reloads, forks and tears out to the same world | always | 1a | no |
| 3 | A stale tab, a double click, or a trader who has left or joined the party: refused, nothing changes | always | 1a | no |
| 4 | Playwright: buy, sell, bargain, insult, undo, phone width, keyboard only; browsing while the picture is drawn | all | 1a | no |
| 5 | The share of a new hero's kit, all 12 classes, that has a real price | at least 95% | 1a | no |
| 6 | The kind-of-shop question, 40 unseen traders: one who gets NOTHING | at most 2 of 40 | 1b | about 2 minutes, with 7 |
| 7 | The same, 40 people who are no traders: one who gets a shop | at most 6 of 40 | 1b | |
| 8 | The page after a deal, 40 different scenes once each: it charges for the deal or hands the goods over again. Beside it, the same scenes without the line | 0 with the line | 1b | about 10 minutes, both arms |
| 9 | The same pages: the text speaks against the deal (read by hand) | at most 2 of 40 | 1b | with 8 |

- Marks 6 and 7: a trader refused costs more than a shop too many, so its limit is lower.
- Mark 8: 0 of 40 says that the true rate is below about 7%. If it fails, the line goes to the narrator only, and the Resolver sees just the new packs and purses.
- The minutes are estimates from the seconds a question and a page take in play.

**Then:** step 2 (words open it, the trader's own voice, named finer things, restocking), and perhaps step 3. Step 3 needs new blind sets first, as the sale and gear sets are spent, and about 150 minutes of GPU by the audit's estimate.

## 12. Evidence

`spikes/trade-screen-328/machine.fsx`, on the SRD's things at the gold table's prices, at the best terms (a warm trader and a won cheeky roll in every deal).

**One deal,** the largest gain in 1,000,000 random ones:

| Rule | Gain, in gold |
|---|---|
| Three tenths off, 1-gold things left alone (this design) | 0 |
| A third off, 1-gold things left alone | 0 |
| Two fifths off, 1-gold things left alone | 1,500 |
| Three tenths off all gear | 57 |

**Bought and sold again.** Every thing in the table, 1 to 40 of it, sold in heaps of every size: 102,500 ways.

| Rule | Ways that make a profit | The best |
|---|---|---|
| This design | **0** | no gain, no loss (1-gold things) |
| Bargaining over all gear | 27,504 | 24 gold on 40 waterskins |

It tests the price rules alone. Tills, days and undo are mark 1.

`spikes/trade-screen-328/priced.fsx`: how many plain things have an SRD price, in the 25 newest dev and long eval runs that hold pages (section 6).

## 13. What Ryan must decide

1. **The look:** is the second mock-up, with two trays and one slider, the screen you had in mind?
2. **No turn and no story time** for a deal, with one line on the page?
3. **Words that trade:** ask "Trade with Hesper?" first (proposed), open the screen at once, or never open it from words?
4. **How she feels:** only her prices (proposed), or also her attitude in the story? You asked for offers that annoy and impress; this decides how far that reaches.
5. **Selling at half price,** as the SRD says, and in words too? It must be the same in both, or the counter makes money.
6. **How far a price can move:** three tenths at the very best (a tenth for a friend, a fifth for a cheeky win)?
7. **Build 1a now?** You can play with it in the app, and nothing touches your stories. It is also the point to say no.

## 14. What I am least sure of

- That the Resolver leaves a settled deal alone (mark 8).
- That a button beside everybody is not a nuisance. The other way is the word list.
- That rolled SRD goods are interesting enough to browse before step 2 names a few.
- That the code is as small as I guess.

## 15. Read against by a fresh agent

One fresh agent read the draft, the mock-up's script and the code. It changed this note in these ways:

- **Cheats:** the till left the trader's `Gold`; traders in the party are refused; companions' own things are not for sale; words and counter must pay the same; treasure is not sold for gear.
- **Honest play:** most plain gear had no price and would have been greyed out; undo; the whole party's packs and purses; browsing while the page is finished.
- **Bargaining:** a cheeky offer is now a real bet.
- **Honesty of the note:** the deletion is no longer claimed, the size went from 900 to 1,400 lines, the first step was split, and the marks were made harder.

**Not taken:** it would cut the moods, the scales and the kinds of offer from the first step, and keep one "Talk her down" button. They are what Ryan asked for, they are little code, and 1a needs no GPU to try them. If 1a
feels like too much, that button is the simpler design. It would also put new armour on at once; that is left for the turn that follows.

## 16. The code read against by a fresh agent

It found no way to gain wealth and no replay fault in goods or gold. Mended after it: gear the party could not pay for was offered as an insult; leaving while an answer was on its way hid the deal; a full chest on the trader's shelf went with its contents; "Bring" in a quest's goal barred a ring; a dead hero was the first carrier;
treasure for gear was refused too late; a typed sum changed the button only when the field was left; one trader could undo another's deal.

## Words that open the counter (Ryan, 1 January 2027)

Question 3 above is answered: a line that is a purchase or a sale and nothing else opens the counter by itself. No question first, and no hint: who wants the counter presses **Trade**, and an obvious line saves the press.

- **By code in the page** (`counterFor` in `web/src/trade.ts`), no model. The line has one plain deal and no second act; one shopkeeper alone is here, or the line names them; nobody else is named as the other side. Otherwise the line is played as before.
- **A wrong guess costs little.** The words stay in the quill, and sent once more they are a page. After an offer at the counter they go, so that they do not buy again.
- **Count** over 98,201 saved lines: 2 different ones would open it, and both are real sales. The saved lines are mostly those of bots, who seldom trade plainly, so this shows that it does not open by mistake, not how often it catches a player.
