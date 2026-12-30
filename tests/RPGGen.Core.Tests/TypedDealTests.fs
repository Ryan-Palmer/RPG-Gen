/// Deals in the player's words (#586, docs/design/typed-deal.md): goods and gold move together or not at all.
module RPGGen.Core.Tests.TypedDealTests

open Expecto
open RPGGen.Core

let private hesper = CharacterId "hesper-pell"
let private jorn = CharacterId "jorn"
let private mira = CharacterId "mira"
let private bram = CharacterId "bram"

let private make (holder: CharacterId) (name: string) kind quantity =
    ItemCreated
        { Id = ItemId(Slug.ofName name)
          Name = name
          Kind = kind
          Description = ""
          Holder = HeldBy holder
          Quantity = quantity
          Tags = Set.empty }

/// Hesper keeps a shop. Jorn keeps none, and has a crowbar, a reward and 8 gold of his own.
let private market =
    let people, _ = Fixture.apply Fixture.world [ Fixture.npc "Hesper Pell" None; Fixture.npc "Jorn" None ]

    let world =
        [ make hesper "Battleaxe" (Weapon "battleaxe") 1
          ShopSet(
              hesper,
              { Stock = Map [ "rope", 3; "mace", 2; "potion of healing", 2; "torch", 2; "mirror", 1 ]
                Goods = [ ItemId "battleaxe" ]
                Till = 40
                Mood = Plain
                Haggled = None }
          )
          make jorn "Crowbar" Gear 1
          make jorn "Bag of Silver" (Treasure 30) 1
          make mira "Handaxe" (Weapon "handaxe") 1
          make mira "Plate Armor" (Armor "plate-armor") 1
          make bram "Spear" (Weapon "spear") 1 ]
        // Bram has a battleaxe like Hesper's.
        |> List.append
            [ ItemCreated
                  { Id = ItemId "bram-battleaxe"
                    Name = "Battleaxe"
                    Kind = Weapon "battleaxe"
                    Description = ""
                    Holder = HeldBy bram
                    Quantity = 1
                    Tags = Set.empty } ]
        |> Evolve.fold people

    [ GoldChanged(mira, 60 - world.Characters[mira].Purse)
      GoldChanged(bram, 4 - world.Characters[bram].Purse)
      GoldChanged(jorn, 8 - world.Characters[jorn].Purse) ]
    |> List.filter (function
        | GoldChanged(_, 0) -> false
        | _ -> true)
    |> Evolve.fold world

let private created (name: string) category key (taker: CharacterId) quantity =
    CreateItem
        { Name = name
          Description = "Worn."
          Category = category
          SrdKey = key
          Worth = None
          Destination = Destination(Id.character taker)
          Quantity = quantity }

let private gear name taker = created name ItemCategory.Gear None taker 1
let private move item (taker: CharacterId) = TransferItem(ItemId item, Destination(Id.character taker))
let private settle told won input ops = TypedDeal.settle market told won input ops

/// The deal, and the world once the rules have taken all of it.
let private played input ops =
    let deal = settle [] false input ops |> Option.get
    let after, events, rejected = Decide.applyOps (Fixture.ctx [ 4 ]) market deal.Ops
    Expect.equal rejected [] "the rules take the deal"
    let after = Evolve.fold after (TypedDeal.after after events deal)
    Expect.equal (Invariants.check market after) [] "the world stays sound"
    deal, after

let private purse (world: World) who = world.Characters[who].Purse

/// The names of what they hold, each with how many in all.
let private holds (world: World) who =
    World.itemsHeldBy who world
    |> List.groupBy _.Name
    |> List.map (fun (name, items) -> name, List.sumBy _.Quantity items)
    |> Map.ofList

let private gained who after =
    let before = holds market who

    holds after who
    |> Map.toList
    |> List.map (fun (name, count) -> name, count - (before.TryFind name |> Option.defaultValue 0))
    |> List.filter (fun (_, more) -> more <> 0)

let private bought =
    testList
        "a purchase"
        [ for input, ops, buyer, name, price, rope in
              [ "Mira picks up a coil of rope and pays for it.",
                [ gear "Coil of Rope" mira; ChangeGold(mira, -3) ],
                mira,
                "Rope",
                1,
                2
                "I'll take the axe off the rack. How much? Fine.",
                [ created "Mira's Battleaxe" ItemCategory.Weapon (Some "battleaxe") mira 1; ChangeGold(mira, -2) ],
                mira,
                "Battleaxe",
                10,
                3
                "Bram wants that potion; Mira settles up.",
                [ created "Healing Potion" ItemCategory.Treasure None bram 1
                  move "handaxe" bram
                  ChangeGold(mira, -20) ],
                bram,
                "Potion of Healing",
                50,
                3
                "One mace for me, please.",
                [ created "Mace 1" ItemCategory.Weapon (Some "mace") mira 1
                  ChangeGold(mira, -5)
                  ChangeGold(hesper, 5) ],
                mira,
                "Mace",
                5,
                3
                "Mira hands Hesper the coin and helps herself to the battleaxe.",
                [ move "battleaxe" mira; gear "Battleaxe" mira; ChangeGold(mira, -20) ],
                mira,
                "Battleaxe",
                10,
                3 ] do
              test $"of the shop's own thing at its price, into the till: {input}" {
                  let _, after = played input ops
                  Expect.equal (gained buyer after) [ name, 1 ] "the thing by its own name, once"
                  Expect.equal (purse after mira) (60 - price) "the price"
                  Expect.equal after.Shops[hesper].Till (40 + price) "the till has it"
                  Expect.equal (purse after hesper) (purse market hesper) "her own purse does not"
                  Expect.equal after.Shops[hesper].Stock["rope"] rope "the stock"
                  Expect.isTrue ((holds after mira).ContainsKey "Handaxe") "nothing of hers strays"
              }

          test "a potion bought in words is one that heals" {
              let _, after =
                  played
                      "Mira buys something for wounds."
                      [ created "Healing Potion" ItemCategory.Treasure None mira 1; ChangeGold(mira, -50) ]

              let potion = after.Items.Values |> Seq.find (fun item -> item.Name = "Potion of Healing")
              Expect.equal potion.Kind Gear "no treasure"
              Expect.equal after.Shops[hesper].Stock["potion of healing"] 1 "one less on the shelf"
          }

          test "from somebody without a shop, the coin goes to their purse" {
              let _, after = played "Mira buys Jorn's crowbar." [ gear "Iron Crowbar" mira; ChangeGold(mira, -6) ]
              Expect.equal (purse after mira, purse after jorn) (58, 10) "2 gold from hand to hand"
              Expect.isFalse ((holds after jorn).ContainsKey "Crowbar") "his own, not another"
          } ]

let private traded =
    testList
        "a trade-in"
        [ for input, ops, left in
              [ "Mira gives her handaxe in part payment for a mace.",
                [ move "handaxe" hesper
                  created "Mace" ItemCategory.Weapon (Some "mace") mira 1
                  ChangeGold(mira, -5) ],
                57
                "Swap my handaxe for the battleaxe, and I'll make up what's missing.",
                [ move "handaxe" hesper; move "battleaxe" mira; ChangeGold(mira, -10) ],
                52
                "Mira sells the handaxe and spends it on rope.",
                [ move "handaxe" hesper; gear "Rope" mira; ChangeGold(mira, -1) ],
                61
                "Hesper can have the handaxe towards two maces.",
                [ move "handaxe" hesper
                  move "handaxe" hesper
                  created "Maces" ItemCategory.Weapon (Some "mace") mira 2
                  ChangeGold(mira, -8) ],
                52
                "Mira lays her handaxe down and asks for two coils of rope and the change.",
                [ move "handaxe" hesper; created "Rope" ItemCategory.Gear None mira 2; ChangeGold(mira, -2) ],
                60 ] do
              test $"counts for half its price: {input}" {
                  let _, after = played input ops
                  Expect.equal (purse after mira) left "the difference"
                  Expect.equal after.Shops[hesper].Till (40 + 60 - left) "and the till"
                  Expect.isTrue (List.contains (ItemId "handaxe") after.Shops[hesper].Goods) "it is for sale now"
              }

          test "the change is never more than the till" {
              let _, after =
                  played
                      "Mira trades her plate armor for a coil of rope and the rest in gold."
                      [ move "plate-armor" hesper; gear "Rope" mira; ChangeGold(mira, -1) ]

              Expect.equal (purse after mira, after.Shops[hesper].Till) (100, 0) "all she has"
          } ]

let private refused =
    testList
        "coin that nobody has takes its goods with it"
        [ for input, ops in
              [ "Bram buys the potion.", [ gear "Potion of Healing" bram; ChangeGold(bram, -4) ]
                "Bram will have the battleaxe, thank you.", [ move "battleaxe" bram; ChangeGold(bram, -10) ]
                "Bram pays thirty gold for the whole shelf.",
                [ gear "Hesper's Odds and Ends" bram; gear "Rope" bram; ChangeGold(bram, -30) ]
                "A rope and a mace for Bram, on his own purse.",
                [ gear "Rope" bram; created "Mace" ItemCategory.Weapon None bram 1; ChangeGold(bram, -1) ]
                "Bram offers his spear and four gold for the battleaxe and a mace.",
                [ move "spear" hesper
                  move "battleaxe" bram
                  created "Mace" ItemCategory.Weapon None bram 1
                  ChangeGold(bram, -3) ] ] do
              test input {
                  let deal, after = played input ops
                  Expect.isTrue deal.IsRefused "no deal"
                  Expect.stringContains deal.Told "Bram has only 4 gold" "and the page is told why"
                  Expect.equal (after.Items, after.Shops) (market.Items, market.Shops) "no thing moves"
                  Expect.equal (purse after bram) 4 "and no gold"
              } ]

let private shared =
    test "two who pay: each pays the part that the other leaves" {
        let paid ops = (settle [] false "We split it." (move "battleaxe" mira :: ops) |> Option.get).Ops

        Expect.containsAll
            (paid [ ChangeGold(mira, -10); ChangeGold(bram, -3) ])
            [ ChangeGold(mira, -7); ChangeGold(bram, -3) ]
            "the only one who can pay the rest"

        Expect.containsAll
            (paid [ ChangeGold(mira, -6); ChangeGold(bram, -4) ])
            [ ChangeGold(mira, -6); ChangeGold(bram, -4) ]
            "a right split stands"

        Expect.isNone
            (settle [] false "We split it." [ move "battleaxe" mira; ChangeGold(mira, -9); ChangeGold(bram, -4) ])
            "nobody can say whose part is wrong"
    }

let private splits =
    testList
        "two charged the whole price each"
        [ for input, hers, his in
              [ "Mira puts in seven, Bram three.", 7, 3
                "Bram pays 2 and Mira 8.", 8, 2
                "Six from Mira and four from Bram, for the axe.", 6, 4
                "We split the price of the axe.", 5, 5
                "Bram and Mira go halves on it.", 5, 5
                "Mira and Bram buy the axe together, twelve silver be damned.", 5, 5 ] do
              test $"pay it once between them: {input}" {
                  let _, after =
                      played
                          input
                          [ ChangeGold(mira, -10); ChangeGold(bram, -10); move "battleaxe" mira; move "battleaxe" bram ]

                  if his <= 4 then
                      Expect.equal (purse after mira, purse after bram) (60 - hers, 4 - his) "each their part"
                  else
                      Expect.equal after.Shops[hesper].Goods [ ItemId "battleaxe" ] "Bram has only 4: no deal"
              } ]

let private sellersOwn =
    let answer item = [ move item hesper; ChangeGold(mira, 9) ]

    testList
        "selling the buyer their own thing"
        [ for input, item, refused in
              [ "Mira sells Hesper the battleaxe from her own rack.", "handaxe", true
                "Hesper, want to buy this fine battleaxe?", "handaxe", true
                "Mira offers Hesper that battleaxe for nine gold.", "plate-armor", true
                "Mira sells Hesper the battleaxe that hangs behind her.", "handaxe", true
                "Mira sells Hesper one of the maces from her own stock.", "handaxe", true
                "Mira sells Hesper the handaxe.", "handaxe", false
                "Mira sells her old weapon.", "handaxe", false
                "Mira sells the handaxe, and says the battleaxe is a beauty.", "handaxe", false ] do
              test input {
                  Expect.equal
                      (settle [] true input (answer item) |> Option.map _.IsRefused)
                      (if refused then Some true else None)
                      "only when the words name hers and nothing of Mira's"
              } ]

let private slips =
    testList
        "a hero's own thing written for the bought one"
        [ for input, isBought in
              [ "Mira takes the battleaxe and pays.", true
                "Mira wants that battleaxe.", true
                "I'll have the battleaxe, thank you.", true
                "Mira buys the battleaxe off the rack.", true
                "Mira leaves with the battleaxe.", true
                "Mira pays Hesper to sharpen her battleaxe.", false
                "Mira takes her battleaxe back and pays for the work.", false
                "Mira pays Hesper for the news.", false
                "Mira admires the battleaxe and tips Hesper.", false
                "Mira wants a look at the handaxe.", false ] do
              test $"{input}" {
                  let deal = settle [] false input [ move "handaxe" mira; ChangeGold(mira, -10) ]
                  let gets = deal |> Option.exists (fun deal -> deal.Ops |> List.contains (move "battleaxe" mira))
                  Expect.equal gets isBought "the thing that the words ask for"
              }

          for input, gold, isBought in
              [ "Mira takes the battleaxe and pays.", 10, true
                "Mira buys the battleaxe.", 10, true
                "I'll have that battleaxe.", 10, true
                "I'd like the battleaxe, please.", 10, true
                "Mira would like to hear about the battleaxe.", 10, false
                "Mira wants the battleaxe, and here is the gold.", 10, true
                "Mira walks out with the battleaxe, paid for.", 10, true
                "Mira buys the battleaxe.", 3, false
                "Mira pays Hesper ten gold to mend her battleaxe.", 10, false
                "Mira admires the battleaxe and gives Hesper ten gold for the poor.", 10, false
                "Mira wants news of the road.", 10, false
                "Mira pays for the ferry.", 10, false ] do
              test $"{gold} gold paid and no thing written: {input}" {
                  let deal = settle [] false input [ ChangeGold(mira, -gold) ]
                  let gets = deal |> Option.exists (fun deal -> deal.Ops |> List.contains (move "battleaxe" mira))
                  Expect.equal gets isBought "its very price brings the thing that the words ask for"
              }

          for input, isPassed in
              [ "Mira buys the mace and hands it to Bram.", true
                "Mira picks up that mace, pays, and gives it to Bram.", true
                "Mira pays for the mace and passes it over to Bram.", true
                "Mira gets the mace, then tosses it to Bram.", true
                "I buy the mace and give it to Bram.", true
                "Mira buys the mace and gives Bram her handaxe.", false ] do
              test $"what is bought goes on, not her own: {input}" {
                  let ops =
                      [ move "handaxe" bram
                        created "Mace" ItemCategory.Weapon (Some "mace") mira 1
                        ChangeGold(mira, -5) ]

                  let _, after = played input ops
                  Expect.equal ((holds after bram).ContainsKey "Mace") isPassed "the mace"
                  Expect.equal ((holds after mira).ContainsKey "Handaxe") isPassed "her handaxe"
              }

          test "a thing told by its look comes when its price is paid" {
              let coin = ChangeGold(mira, -50)

              for line, comes in
                  [ "Mira takes that red bottle for Bram's wounds and pays Hesper her price.", true
                    "Mira buys the little vial on the top shelf.", true
                    "We want one of those... no, the green flask.", true
                    "I'll have that bottle, please.", true
                    "Mira pays for the bottle with the red wax.", true
                    "Mira takes a bottle of wine and pays.", false
                    "Mira wants her bottle filled.", false
                    "Mira pays Hesper what she owes her.", false
                    "Mira takes Hesper's hand and pays her for her trouble.", false
                    "Mira wants the dent in the bottle mended.", false ] do
                  let got = settle [] false line [ coin ] |> Option.map _.Ops |> Option.defaultValue []
                  Expect.equal (got |> List.exists _.IsCreateItem) comes line

              Expect.isNone (settle [] false "Mira takes that red bottle." [ ChangeGold(mira, -3) ]) "another sum"
              let _, after = played "Mira takes that red bottle and pays." [ coin; move "handaxe" mira ]
              Expect.equal (gained mira after) [ "Potion of Healing", 1 ] "her own axe is not the thing"
              Expect.equal (purse after mira) 10 "50 paid"
          }

          test "coin that buys a thing nobody knows is asked about, and other coin is not" {
              let asked line ops = CoinForThing.asked market line ops |> Option.map (fun (_, gold, _) -> gold)
              let coin = ChangeGold(mira, -3)
              Expect.equal (asked "Mira buys the brass thing on the shelf." [ coin ]) (Some 3) "what thing?"

              Expect.equal
                  (asked "Mira takes that red bottle." [ coin; ChangeGold(hesper, 3) ])
                  (Some 3)
                  "with her side"

              Expect.isNone (asked "Mira buys a rope." [ coin; gear "Rope" mira ]) "it comes"
              Expect.isNone (asked "Mira gives Hesper three gold for luck." [ coin ]) "no word of taking"
              Expect.isNone (asked "Mira takes that red bottle." [ ChangeGold(mira, -50) ]) "code finds the thing"

              Expect.equal
                  (CoinForThing.unpaid [ coin; ChangeGold(hesper, 3); SetTag(Character mira, "seen") ]).Length
                  1
                  "both halves go"
          }

          test "paid for by two and put down here, it is the first payer's" {
              let put = TransferItem(ItemId "battleaxe", Destination "here")

              let _, after =
                  played "They share the cost of the axe." [ ChangeGold(mira, -7); ChangeGold(bram, -3); put ]

              Expect.equal (gained mira after) [ "Battleaxe", 1 ] "not on the floor"
              Expect.equal (purse after mira, purse after bram) (53, 1) "7 and 3"
              let rope = [ gear "Rope" mira; ChangeGold(mira, -1); put ]

              Expect.contains
                  (settle [] false "Mira buys a rope." rope |> Option.get).Ops
                  put
                  "shown beside what she buys"

              Expect.isNone (settle [] false "Hesper shows them the axe." [ put ]) "nobody pays"
          }

          test "a thing handed over and made twice more is one" {
              let _, after =
                  played
                      "Mira buys the battleaxe."
                      [ move "battleaxe" mira
                        created "Battleaxe" ItemCategory.Weapon (Some "battleaxe") mira 2
                        ChangeGold(mira, -10) ]

              Expect.equal (gained mira after) [ "Battleaxe", 1 ] "one, for 10"
          }

          test "a thing sold and made again for the buyer is one" {
              let sold = [ move "handaxe" hesper; ChangeGold(mira, 2) ]
              let again = created "Hesper's Handaxe" ItemCategory.Weapon (Some "handaxe") hesper 1
              Expect.equal (TypedDeal.once market "Mira sells her handaxe." (again :: sold)) sold "once"
              let rope = gear "Rope" hesper

              Expect.equal
                  (TypedDeal.once market "Mira sells her handaxe." (rope :: sold))
                  (rope :: sold)
                  "not another thing"
          } ]

let private wrongWay =
    testList
        "coin written the wrong way, or on one side"
        [ for input, ops in
              [ "Mira buys the battleaxe.", [ move "battleaxe" mira; ChangeGold(mira, 10) ]
                "Mira is buying that axe.", [ ChangeGold(mira, 2); move "battleaxe" mira ]
                "Mira pays for the axe.", [ move "battleaxe" mira; ChangeGold(hesper, 10) ]
                "I'll have the axe.", [ move "battleaxe" mira; ChangeGold(hesper, 12) ]
                "Mira wants the axe for Bram.", [ move "battleaxe" bram; ChangeGold(hesper, 10) ] ] do
              test $"the buyer pays: {input}" {
                  let _, after = played input ops
                  Expect.equal (purse after mira, after.Shops[hesper].Till) (50, 50) "10 gold from her to the till"
              }

          test "a gift with coin stays a gift" {
              Expect.isNone
                  (settle [] false "Mira asks Hesper for help." [ gear "Rope" mira; ChangeGold(mira, 5) ])
                  "nobody buys"
          }

          for input, coin, refused in
              [ "Bram buys the healing potion.", ChangeGold(bram, -4), true
                "Bram would like the battleaxe.", ChangeGold(bram, -2), true
                "Bram wants the potion, please.", ChangeGold(bram, -4), true
                "Bram tips Hesper two gold and looks at the battleaxe.", ChangeGold(bram, -2), false
                "Bram pays the ferryman.", ChangeGold(bram, -2), false
                "Bram gives Jorn all he has and points at the bag of silver.", ChangeGold(bram, -4), false
                "Mira buys the battleaxe.", ChangeGold(mira, -9), false ] do
              test $"coin alone for a thing too dear is not taken: {input}" {
                  let deal = settle [] false input [ coin ]
                  Expect.equal (deal |> Option.map _.IsRefused) (if refused then Some true else None) "only then"
              } ]

let private pooled =
    testList
        "a purse that is short, with nobody named to pay"
        [ for input in
              [ "We'll take the battleaxe."
                "I buy the battleaxe."
                "The big axe off the rack, please."
                "Let's have that axe, whatever it costs."
                "They pay for the battleaxe and leave." ] do
              test $"the party pays together, as at the counter: {input}" {
                  let deal, after = played input [ move "battleaxe" bram; ChangeGold(bram, -10) ]
                  Expect.isFalse deal.IsRefused "they have it"
                  Expect.equal (purse after bram, purse after mira) (0, 54) "his 4 and her 6"
                  Expect.isTrue ((holds after bram).ContainsKey "Battleaxe") "and the axe is his"
              }

          test "one of two that the seller holds is of the same kind" {
              let two = Evolve.fold market [ make jorn "Potion of Healing" Gear 2 ]

              let ops = [ created "Healing Potion" ItemCategory.Treasure (Some "none") mira 1; ChangeGold(mira, -50) ]

              let deal = TypedDeal.settle two [] false "Mira buys a potion from Jorn." ops |> Option.get
              Expect.contains deal.Ops (gear "Potion of Healing" mira) "gear, not treasure"
              Expect.equal deal.Parts [ ItemId "potion-of-healing", 1 ] "and he has one left"
          } ]

let private stands =
    testList
        "what stays as the table made it"
        [ for name, told, won, input, ops in
              [ "a sum the player names",
                [],
                false,
                "Mira gives twelve gold for the battleaxe.",
                [ move "battleaxe" mira; ChangeGold(mira, -12) ]
                "a sum told on the last pages",
                [ "Hesper says: “Seven gold, and it is yours.”" ],
                false,
                "Done. Mira takes the axe.",
                [ move "battleaxe" mira; ChangeGold(mira, -7) ]
                "a bargain won", [], true, "Mira talks her down.", [ move "battleaxe" mira; ChangeGold(mira, -6) ]
                "a price each for things that cost the same",
                [ "A rope is two gold today." ],
                false,
                "Two ropes, then.",
                [ created "Rope" ItemCategory.Gear None mira 2; ChangeGold(mira, -4) ] ] do
              test name {
                  let deal = settle told won input ops |> Option.get
                  Expect.equal deal.Told "" "no other sum"

                  let mine =
                      List.choose (function
                          | ChangeGold(who, gold) when who = mira -> Some gold
                          | _ -> None)

                  Expect.equal (mine deal.Ops) (mine ops) "her coin"
              }

          test "the price told for another thing, or a bargain won that costs more, is no price" {
              let coin told won =
                  (settle told won "The battleaxe." [ move "battleaxe" mira; ChangeGold(mira, -50) ] |> Option.get).Ops

              Expect.contains (coin [ "The potion is fifty gold." ] false) (ChangeGold(mira, -10)) "the potion's"
              Expect.contains (coin [] true) (ChangeGold(mira, -10)) "a bargain"

              let asked =
                  settle
                      [ "Twenty gold, and not a copper less." ]
                      false
                      "Fine. Mira takes the battleaxe."
                      [ move "battleaxe" mira; ChangeGold(mira, -20) ]

              Expect.contains (asked |> Option.get).Ops (ChangeGold(mira, -20)) "a dear price told for it"
          }

          test "one thing's price told is no price for two different things" {
              let deal =
                  settle
                      [ "Rope is one gold." ]
                      false
                      "Rope and a mace."
                      [ gear "Rope" mira; created "Mace" ItemCategory.Weapon None mira 1; ChangeGold(mira, -2) ]
                  |> Option.get

              Expect.contains deal.Ops (ChangeGold(mira, -6)) "1 and 5"
          }

          for name, input, ops in
              [ "a gift", "Hesper, may Mira have a rope?", [ gear "Rope" mira ]
                "a thing without a known price",
                "Mira buys the smoked eel.",
                [ gear "Smoked Eel" mira; ChangeGold(mira, -2) ]
                "a reward beside a wrong charge",
                "Jorn pays Mira what he owes.",
                [ move "bag-of-silver" bram; ChangeGold(bram, -30) ]
                "coin alone", "Mira tips Hesper.", [ ChangeGold(mira, -2) ]
                "a promise kept",
                "Mira pays and takes it.",
                [ gear "Rope" mira; ChangeGold(mira, -2); PayPromise(PromiseId "x", hesper, 0, []) ]
                "a thing found while a coin is dropped",
                "Mira drops a coin and looks about.",
                [ created "Rope" ItemCategory.Gear None jorn 1; ChangeGold(mira, -1) ] ] do
              test name { Expect.isNone (settle [] false input ops) "not a deal that code settles" } ]

let private unpaid =
    let sale input ops = Sales.unpaid market input ops

    testList
        "a thing handed to somebody for nothing"
        [ for input, item, buyer, price in
              [ "Mira sells Hesper her handaxe.", "handaxe", hesper, Some 2
                "How about my plate armor, Hesper? It's yours for the right coin.", "plate-armor", hesper, Some 40
                "Bram parts with the spear for whatever it fetches.", "spear", hesper, Some 1
                "Mira lets Jorn have the handaxe for cash.", "handaxe", jorn, Some 2
                "Jorn takes the plate armor off Mira.", "plate-armor", jorn, None ] do
              test $"is asked about when a price can be paid: {input}" {
                  let found = sale input [ TransferItem(ItemId item, Destination(Id.character buyer)) ]

                  Expect.equal
                      (found |> Option.map (fun (_, price, _) -> price))
                      price
                      "the counter's price, or no question"
              }

          test "a charge and the same gain are no price" {
              let ops = [ move "handaxe" hesper; ChangeGold(mira, -10); ChangeGold(mira, 10) ]
              Expect.isSome (sale "Mira sells the handaxe." ops) "nothing was paid"
          }

          test "the answer with the price paid has no other coin of theirs" {
              let _, _, ops =
                  sale "Mira sells the handaxe." [ move "handaxe" hesper; ChangeGold(mira, -12) ] |> Option.get

              Expect.equal ops [ move "handaxe" hesper; ChangeGold(mira, 2); ChangeGold(hesper, -2) ] "2 gold, once"
          }

          for name, ops in
              [ "paid already, and charged", [ move "handaxe" hesper; ChangeGold(mira, -2); ChangeGold(mira, 5) ]
                "paid already", [ move "handaxe" hesper; ChangeGold(mira, 2) ]
                "swapped", [ move "handaxe" hesper; gear "Rope" mira ]
                "for a promise", [ move "handaxe" hesper; PromiseReward(hesper, 5, None, "the axe") ]
                "between heroes", [ move "handaxe" bram ] ] do
              test $"no question when it is {name}" { Expect.isNone (sale "Mira hands over the handaxe." ops) "" } ]

let private kept =
    test "coin is asked about only when it goes nowhere" {
        let asked ops = CoinKept.asked market ops (ChangeGold(mira, -5))
        let paid = ChangeGold(mira, -5)
        Expect.equal (asked [ paid ] |> Option.map snd) (Some 5) "a charge alone"

        for name, other in
            [ "somebody has it", ChangeGold(jorn, 5)
              "a thing comes for it", gear "Rope" mira
              "a thing changes hands", move "battleaxe" mira
              "a promise is made", PromiseReward(hesper, 5, None, "news") ] do
            Expect.isNone (asked [ paid; other ]) name
    }

[<Tests>]
let tests =
    testList
        "deals in words (#586)"
        [ bought
          traded
          refused
          splits
          sellersOwn
          slips
          wrongWay
          pooled
          shared
          stands
          unpaid
          kept ]
