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

/// The deal in this world, with a hero's own thing counted towards it: as when the sale question says TRADE.
let private settleIn world told won input ops =
    let traded = TypedDeal.tradeToAsk world input ops |> Option.map _.Item.Id
    TypedDeal.settle world told won traded input ops

let private settle told won input ops = settleIn market told won input ops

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
                [ created "Mira's Battleaxe" ItemCategory.Weapon (Some "battleaxe") mira 1; ChangeGold(mira, -3) ],
                mira,
                "Battleaxe",
                10,
                3
                "Bram wants that potion; Mira settles up.",
                [ created "Healing Potion" ItemCategory.Treasure None bram 1; ChangeGold(mira, -20) ],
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
              let _, after = played "Mira buys Jorn's crowbar." [ gear "Crowbar" mira; ChangeGold(mira, -6) ]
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
              [ "Bram buys the potion.", [ gear "Potion of Healing" bram; ChangeGold(bram, -50) ]
                "Bram will have the battleaxe, thank you.", [ move "battleaxe" bram; ChangeGold(bram, -10) ]
                "Bram pays for a rope and a mace out of his own purse.",
                [ gear "Rope" bram; created "Mace" ItemCategory.Weapon None bram 1; ChangeGold(bram, -6) ]
                "Bram offers his spear and the rest in coin for the battleaxe and a mace.",
                [ move "spear" hesper
                  move "battleaxe" bram
                  created "Mace" ItemCategory.Weapon None bram 1
                  ChangeGold(bram, -14) ] ] do
              test input {
                  let deal, after = played input ops
                  Expect.isTrue deal.IsRefused "no deal"
                  Expect.stringContains deal.Told "Bram has only 4 gold" "and the page is told why"
                  Expect.equal (after.Items, after.Shops) (market.Items, market.Shops) "no thing moves"
                  Expect.equal (purse after bram) 4 "and no gold"
              } ]

let private shared =
    test "two who pay: a right split stands, and a doubtful one is left" {
        let paid ops = settle [] false "We split it." (move "battleaxe" mira :: ops)

        Expect.containsAll
            (paid [ ChangeGold(mira, -6); ChangeGold(bram, -4) ] |> Option.get).Ops
            [ ChangeGold(mira, -6); ChangeGold(bram, -4) ]
            "a right split"

        Expect.isNone (paid [ ChangeGold(mira, -10); ChangeGold(bram, -3) ]) "his three may be for another thing"
        Expect.isNone (paid [ ChangeGold(mira, -9); ChangeGold(bram, -4) ]) "nobody can say whose part is wrong"
        Expect.isNone (paid [ ChangeGold(mira, -10); ChangeGold(bram, -10) ]) "each may owe her something"
    }

let private once =
    testList
        "one thing written twice"
        [ test "a thing handed over and made twice more is one" {
              let _, after =
                  played
                      "Mira buys the battleaxe."
                      [ move "battleaxe" mira
                        created "Battleaxe" ItemCategory.Weapon (Some "battleaxe") mira 2
                        ChangeGold(mira, -10) ]

              Expect.equal (gained mira after) [ "Battleaxe", 1 ] "one, for 10"
          }

          ]

/// Hesper with other goods in her stock.
let private selling stock =
    Evolve.fold
        market
        [ ShopSet(
              hesper,
              { market.Shops[hesper] with
                  Stock = Map.ofList stock }
          ) ]

let private coinOf who (deal: TypedDeal.Settled) =
    deal.Ops
    |> List.sumBy (function
        | ChangeGold(one, gold) when one = who -> gold
        | _ -> 0)

let private made (deal: TypedDeal.Settled) =
    deal.Ops
    |> List.choose (function
        | CreateItem spec -> Some(spec.Name, spec.Quantity)
        | _ -> None)

/// The review of 30 December: right answers of the Resolver that code had made wrong.
let private honest =
    testList
        "a right answer stands"
        [ for name, stock, wanted in
              [ "Healer's Kit", [ "climber's kit", 1; "healer's kit", 1 ], Some("Healer's Kit", 5)
                "Healer's Kit", [ "climber's kit", 1 ], Some("Healer's Kit", 5)
                "Thieves' Tools", [ "carpenter's tools", 1 ], Some("Thieves' Tools", 25)
                "Chain Mail", [ "chain", 1 ], Some("Chain Mail", 75)
                "Greater Healing Potion", [ "potion of healing", 1 ], None
                "Potion", [ "potion of healing", 1; "rope", 1 ], Some("Potion of Healing", 50)
                "Mira's New Rope", [ "rope", 1 ], Some("Rope", 1) ] do
              test $"{name}, from a shop with {stock |> List.map fst}, is that thing" {
                  let rich = Evolve.fold (selling stock) [ GoldChanged(mira, 100) ]
                  let deal = settleIn rich [] false "I buy it." [ gear name mira; ChangeGold(mira, -3) ]
                  let got = deal |> Option.map (fun deal -> (made deal).Head |> fst, -(coinOf mira deal))

                  Expect.equal
                      (got |> Option.map (fun (name, price) -> name.ToLowerInvariant(), price))
                      (wanted |> Option.map (fun (name, price) -> name.ToLowerInvariant(), price))
                      "the thing and its price"
              }

          for input, ops in
              [ "Bram pays Hesper to sharpen his battleaxe.", [ ChangeGold(bram, -2) ]
                "Bram owes her for the potion, and pays two gold of it.", [ ChangeGold(bram, -2) ]
                "Bram slips Hesper two gold to say who bought the battleaxe.", [ ChangeGold(bram, -2) ]
                "Mira pays for a meal.", [ ChangeGold(mira, -1) ]
                "Mira sells Hesper her old blade to go with the mace on the wall.",
                [ move "handaxe" hesper; ChangeGold(mira, 2) ]
                "Mira brings the handaxe Hesper asked for, beside her battleaxe.",
                [ move "handaxe" hesper; ChangeGold(mira, 9); CompleteQuest(QuestId "x", "done") ]
                "I ask Jorn to pay for my broken door.", [ ChangeGold(mira, 5); ChangeGold(jorn, -5) ]
                "Mira buys the ale, and Jorn gives her a rope and three gold.",
                [ gear "Rope" mira; ChangeGold(mira, 3) ]
                "I buy the axe for Bram.", [ move "battleaxe" bram; ChangeGold(hesper, 10) ]
                "Mira buys the battleaxe and hands Bram her handaxe.", [ move "handaxe" bram; ChangeGold(mira, -10) ]
                "Mira pays and leaves the axe on the floor.",
                [ TransferItem(ItemId "battleaxe", Destination "here"); ChangeGold(mira, -10) ] ] do
              test $"{input}" { Expect.isNone (settle [] false input ops) "no rule of a deal touches it" }

          test "a price agreed on an earlier page stands, also when something else costs that" {
              // A mace is 5.
              for told in
                  [ [ "Hesper says: “Five gold for the axe, as you ask so well.”" ]
                    [ "“Five gold,” she says."; "Mira thinks about it." ] ] do
                  let ops = [ move "battleaxe" mira; ChangeGold(mira, -5) ]
                  Expect.equal (settle told false "Done." ops |> Option.get |> coinOf mira) -5 "5, not 10"
          }

          for input in
              [ "Mira buys the battleaxe for five crowns."
                "Five pieces, says Mira, and takes the battleaxe."
                "Mira takes the battleaxe for nothing but a coin." ] do
              test $"a sum in other words stands: {input}" {
                  let deal = settle [] false input [ move "battleaxe" mira; ChangeGold(mira, -5) ] |> Option.get
                  Expect.equal (coinOf mira deal) -5 "as written"
              }

          test "two equal orders are two things" {
              let two = [ gear "Rope" mira; gear "Rope" mira ]
              let _, after = played "Two ropes." (two @ [ ChangeGold(mira, -2) ])
              Expect.equal (gained mira after, purse after mira) ([ "Rope", 2 ], 58) "two for 2"
              Expect.equal after.Shops[hesper].Stock["rope"] 1 "and two are off the shelf"
              Expect.isNone (settle [] false "Ropes." (two @ [ ChangeGold(mira, -1) ])) "paid for one: in doubt"
          }

          test "her only axe for two heroes: whose it is stays as written" {
              let ops = [ move "battleaxe" mira; gear "Battleaxe" bram; ChangeGold(mira, -20) ]
              Expect.isNone (settle [] false "An axe for each of us." ops) "in doubt"
          }

          test "a stack is bought whole at its price; at another sum it is in doubt" {
              let world =
                  Evolve.fold
                      market
                      [ make jorn "Arrows" Gear 20; make jorn "Potion of Healing" Gear 3; GoldChanged(mira, 100) ]

              let deal item gold =
                  settleIn world [] false "Mira buys from Jorn." [ move item mira; ChangeGold(mira, -gold) ]

              for item, gold in [ "arrows", 1; "potion-of-healing", 150 ] do
                  let deal = deal item gold |> Option.get
                  Expect.contains deal.Ops (move item mira) "all of it"
                  Expect.equal (coinOf mira deal, deal.Parts) (-gold, []) "as written"

              for gold in [ 40; 50; 100 ] do
                  Expect.isNone (deal "potion-of-healing" gold) "three for a hundred, or two of the three"
          }

          test "a stack that somebody holds never comes to nothing" {
              let world quantity =
                  Evolve.fold market [ make jorn "Potion of Healing" Gear quantity; GoldChanged(mira, 100) ]

              let two = [ gear "Potion of Healing" mira; gear "Potion of Healing" bram; ChangeGold(mira, -100) ]
              let buy quantity ops = settleIn (world quantity) [] false "Two of Jorn's potions." ops
              Expect.isNone (buy 1 two) "he has one"
              Expect.isNone (buy 2 two) "two orders for the pair: as written"
              Expect.equal (buy 3 two |> Option.get).Parts [ ItemId "potion-of-healing", 1 ] "one is left"

              Expect.isNone
                  (buy 2 [ move "potion-of-healing" mira; gear "Potion of Healing" bram; ChangeGold(mira, -150) ])
                  "the pair and one more"
          }

          for input, gold in
              [ "Fifteen gold for the battleaxe, Hesper.", 15
                "I'll give you thirty gold for the battleaxe.", 30
                "Mira pays 15gp for the battleaxe.", 15
                "The battleaxe for eleven gold, then.", 11
                "Forty gold pieces for that battleaxe!", 40 ] do
              test $"the player's own price stands: {input}" {
                  let ops gold = [ move "battleaxe" mira; ChangeGold(mira, -gold) ]
                  Expect.equal (coinOf mira (settle [] false input (ops gold) |> Option.get)) -gold "as said"
              }

          test "a number that is no sum fixes no price" {
              let ops = [ created "Rope" ItemCategory.Gear None mira 2; ChangeGold(mira, -5) ]

              Expect.equal
                  (coinOf mira (settle [] false "Fifteen of us need two ropes." ops |> Option.get))
                  -2
                  "the list price"
          }

          test "a purse too short for the price makes no deal, whatever smaller sum the answer writes" {
              let ops = [ move "battleaxe" bram; ChangeGold(bram, -4) ]
              let deal = settle [] false "Bram buys the battleaxe." ops |> Option.get
              Expect.isTrue deal.IsRefused "he has 4, and it costs 10"
              Expect.isEmpty deal.Ops "no thing and no coin"
              Expect.stringContains deal.Told "only 4 gold, too little to pay 10 gold" "what it costs is told"
          }

          for input, told, won in
              [ "Bram offers four gold for the battleaxe.", [], false
                "Bram buys the battleaxe.", [ "Hesper says: “For you, four gold.”" ], false
                "Bram buys the battleaxe.", [ "“Four gold for the battleaxe,” Jorn whispers." ], false
                "Bram buys the battleaxe.", [ "She turns to Bram. “Four gold, and not a copper less.”" ], false
                "Bram talks her down and buys the battleaxe.", [], true ] do
              test $"a smaller sum with a word or a roll for it stands: {input} {told} {won}" {
                  let ops = [ move "battleaxe" bram; ChangeGold(bram, -4) ]
                  let deal = settle told won input ops |> Option.get
                  Expect.equal (coinOf bram deal, deal.IsRefused) (-4, false) "his 4"
              }

          test "what somebody else here asks for their own work is no price of these goods" {
              let ops = [ move "battleaxe" bram; ChangeGold(bram, -4) ]

              let told =
                  [ "Hesper calls her wares. By the door Jorn mends a boot and asks four gold for his trouble." ]

              let deal = settle told false "Bram buys the battleaxe." ops |> Option.get
              Expect.isTrue deal.IsRefused "Jorn's four gold is not hers"
          }

          test "nobody named: the party pays the list price together, though the one who is charged has the written sum" {
              let ops = [ move "battleaxe" bram; ChangeGold(bram, -4) ]
              let deal = settle [] false "We'll take the battleaxe." ops |> Option.get
              Expect.equal (coinOf bram deal, coinOf mira deal) (-4, -6) "his 4 and her 6"
          }

          for input in
              [ "I buy the crowbar."; "The crowbar, please."; "Mira puts her coin down and takes the crowbar." ] do
              test $"nobody is named, and the thing's own holder gets the coin: {input}" {
                  let deal = settle [] false input [ ChangeGold(mira, -2); move "crowbar" mira ] |> Option.get
                  Expect.equal (coinOf jorn deal) 2 "Jorn keeps no shop"

                  Expect.isNone
                      (settle
                          []
                          false
                          $"{input} I pay Bram's friend Hesper."
                          [ ChangeGold(mira, -2); move "crowbar" mira ])
                      "somebody else is named"
              }

          test "what is not read whole is no deal, whatever the coin" {
              let ops = [ gear "Hesper's Odds and Ends" bram; gear "Rope" mira; ChangeGold(bram, -30) ]

              Expect.isNone
                  (settle [] false "Bram pays for the whole shelf." ops)
                  "the rules refuse the coin, and the repair mends it"
          }

          for input, ops in
              [ "I give Bram six gold and he buys the battleaxe.",
                [ ChangeGold(mira, -6); ChangeGold(bram, 6); move "battleaxe" bram; ChangeGold(bram, -10) ]
                "Jorn repays Bram ten, and he buys the axe.",
                [ ChangeGold(jorn, -8); ChangeGold(bram, 8); move "battleaxe" bram; ChangeGold(bram, -10) ]
                "Mira buys the mace, and Hesper sees to Bram.",
                [ created "Mace" ItemCategory.Weapon None mira 1
                  gear "Potion of Healing" bram
                  ChangeGold(mira, -5) ]
                "Mira buys the mace; Bram pays to have his axe sharpened.",
                [ created "Mace" ItemCategory.Weapon None mira 1; ChangeGold(mira, -5); ChangeGold(bram, -2) ]
                "I buy a crowbar from the pedlar.", [ gear "Crowbar" mira; ChangeGold(mira, -2) ]
                "An ale for each of us.", [ gear "Rope" mira; gear "Rope" bram; ChangeGold(mira, -1) ]
                "Mira pays for the silvered mace.",
                [ created "Silvered Mace" ItemCategory.Weapon (Some "mace") mira 1; ChangeGold(mira, -40) ] ] do
              test $"in doubt, so as written: {input}" { Expect.isNone (settle [] false input ops) "code keeps out" }

          test "a longer name that only the answer gives is the one ware of its kind (#582)" {
              let fine = created "Fine Steel Mace" ItemCategory.Weapon (Some "mace") mira 1
              let deal, after = played "Mira buys one of the maces." [ fine; ChangeGold(mira, -5) ]
              Expect.equal (after.Shops[hesper].Till, after.Shops[hesper].Stock["mace"]) (45, 1) "paid, and one less"
              Expect.equal deal.Coin 5 "the list price"

              // A better one, at its own price: not the plain mace.
              for sum in [ 40; 4 ] do
                  let ops = [ created "Ornate Mace" ItemCategory.Weapon (Some "mace") mira 1; ChangeGold(mira, -sum) ]

                  Expect.isNone
                      (settle [ "Hesper asks 40 gold for an ornate mace." ] false "I'll take it." ops)
                      $"at {sum}"

              let potion = [ gear "Stronger Potion of Healing" mira; ChangeGold(mira, -55) ]
              Expect.isNone (settle [] false "I'll take it." potion) "a stronger potion"

              for input, name in [ "Mira buys the fine mace.", "Fine Mace"; "Mira buys three maces.", "Three Maces" ] do
                  let ops = [ created name ItemCategory.Weapon (Some "mace") mira 1; ChangeGold(mira, -5) ]
                  Expect.isNone (settle [] false input ops) $"{name}: another thing, or more than one"

              let silver = Evolve.fold market [ make hesper "Silver Mace" (Weapon "mace") 1 ]

              let two =
                  { silver with
                      Shops =
                          silver.Shops
                          |> Map.map (fun _ shop ->
                              { shop with
                                  Goods = ItemId "silver-mace" :: shop.Goods }) }

              Expect.isNone (settleIn two [] false "Mira buys a mace." [ fine; ChangeGold(mira, -5) ]) "two of the kind"
          }

          for input, coin in
              [ "Mira buys the battleaxe and tips Hesper five gold.", 15
                "I pay the 20 gold I owe her and take the battleaxe.", 30 ] do
              test $"a named sum with something else in it stands: {input}" {
                  let deal = settle [] false input [ move "battleaxe" mira; ChangeGold(mira, -coin) ] |> Option.get
                  Expect.equal (coinOf mira deal, deal.Told) (-coin, "") "as written"
              }

          test "a thing left to be mended, or given back, is not traded in" {
              for ops in
                  [ [ move "handaxe" hesper; gear "Rope" mira; ChangeGold(mira, -1) ]
                    [ move "handaxe" hesper; gear "Potion of Healing" mira; ChangeGold(mira, -40) ] ] do
                  let input = "Mira leaves her handaxe with Hesper."
                  Expect.isSome (TypedDeal.tradeToAsk market input ops) "asked about"
                  Expect.isNone (TypedDeal.settle market [] false None input ops) "and without a clear TRADE it stands"
          }

          test "what is bought comes before what is done with it, and after what came first" {
              let first, last = SetFact("market", "loud"), Equip(mira, ItemId "battleaxe")
              let ops = [ first; move "battleaxe" mira; last; ChangeGold(mira, -10) ]
              let deal = settle [] false "Mira buys the battleaxe and straps it on." ops |> Option.get
              Expect.equal deal.Ops [ first; move "battleaxe" mira; ChangeGold(mira, -10); last ] "in order"
          }

          for input in [ "We buy the battleaxe for Bram."; "Mira hands the battleaxe to Bram and we pay." ] do
              test $"who gets it is not who pays: {input}" {
                  Expect.isNone
                      (settle [] false input [ move "battleaxe" bram; ChangeGold(bram, -10) ])
                      "the rules see to it"
              }

          test "a thing given under a loose name is in doubt" {
              let ops = [ move "handaxe" hesper; gear "Rope" mira; ChangeGold(mira, -3) ]
              Expect.isNone (settle [] false "I trade in the old chopper for a rope." ops) "no price on top"
              Expect.equal (TypedDeal.handedOut market ops) [ ItemId "handaxe", hesper ] "it goes to her"
          }

          test "two made of the one on the shelf are not one" {
              let axe = created "Battleaxe" ItemCategory.Weapon (Some "battleaxe") mira 1

              Expect.isNone
                  (settle [] false "Two battleaxes, please." [ axe; axe; ChangeGold(mira, -20) ])
                  "she has one"
          }

          test "a thing owed to the trader is a delivery, and not asked about" {
              let ops = [ move "handaxe" hesper; gear "Rope" mira; ChangeGold(mira, -1) ]
              let asked world = TypedDeal.tradeToAsk world "Mira brings Hesper the handaxe and buys a rope." ops

              let owed =
                  Evolve.fold
                      market
                      [ PromiseMade
                            { Id = PromiseId "hesper-1"
                              From = hesper
                              Amount = 5
                              Item = None
                              For = "the handaxe"
                              Made = market.Clock
                              Open = true } ]

              Expect.isSome (asked market) "nothing is owed"
              Expect.isNone (asked owed) "she is to pay for it"
          }

          test "a thing without a price is not traded in for nothing" {
              let odd = Evolve.fold market [ make mira "Carved Whistle" Gear 1 ]
              let ops = [ move "carved-whistle" hesper; move "battleaxe" mira; ChangeGold(mira, -3) ]

              Expect.isNone
                  (settleIn odd [] false "Mira gives her carved whistle and three gold for the battleaxe." ops)
                  "as the table made it"
          }

          test "a swap with no coin written stands" {
              for input, ops in
                  [ "Mira swaps her handaxe for the battleaxe, and we're even.",
                    [ move "handaxe" hesper; move "battleaxe" mira ]
                    "Mira swaps her handaxe for Jorn's crowbar.", [ move "handaxe" jorn; move "crowbar" mira ]
                    "Mira gives Hesper her handaxe.", [ move "handaxe" hesper ] ] do
                  Expect.isNone (settle [] false input ops) input
                  Expect.isNone (TypedDeal.tradeToAsk market input ops) "and nothing is asked"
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

              let deal = settleIn two [] false "Mira buys a potion from Jorn." ops |> Option.get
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

          test "a sum nobody told, or a bargain won that costs more, is no price" {
              for won in [ false; true ] do
                  let deal = settle [] won "The battleaxe." [ move "battleaxe" mira; ChangeGold(mira, -50) ]
                  Expect.equal (deal |> Option.get |> coinOf mira) -10 "the list price"
          }

          test "a shop is talked down once a day, in words too, and not while it is cool (#582)" {
              let ops = [ move "battleaxe" mira; ChangeGold(mira, -6) ]
              let first = settle [] true "Mira talks her down." ops |> Option.get
              Expect.equal (coinOf mira first) -6 "the first time"

              let after, events, _ = Decide.applyOps (Fixture.ctx [ 4 ]) market first.Ops
              let after = Evolve.fold after (TypedDeal.after after events first)
              let again = [ gear "Mace" mira; ChangeGold(mira, -3) ]
              let talked = "Mira talks her down on the mace."
              Expect.equal (settleIn after [] true talked again |> Option.get |> coinOf mira) -5 "the list price"

              Expect.equal
                  (settleIn after [ "Hesper says: three gold for the mace." ] true talked again
                   |> Option.get
                   |> coinOf mira)
                  -3
                  "a price that she named stands"

              let named = settle [] true "Mira talks her down to six gold." ops |> Option.get
              Expect.isTrue named.IsBargain "a sum in the words is the day's bargain too"

              let cool =
                  Evolve.fold
                      market
                      [ ShopSet(
                            hesper,
                            { market.Shops[hesper] with
                                Mood = Cool 99 }
                        ) ]

              Expect.equal (settleIn cool [] true "Mira talks her down." ops |> Option.get |> coinOf mira) -10 "cool"
              let paid = settle [] false "Mira buys the battleaxe." [ move "battleaxe" mira; ChangeGold(mira, -10) ]
              let after, events, _ = Decide.applyOps (Fixture.ctx [ 4 ]) market paid.Value.Ops
              let after = Evolve.fold after (TypedDeal.after after events paid.Value)
              Expect.isNone after.Shops[hesper].Haggled "a plain purchase leaves the day's bargain"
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
              [ "beside coin for somebody else", [ move "handaxe" hesper; ChangeGold(mira, -2); ChangeGold(jorn, 2) ]
                "paid already, and charged", [ move "handaxe" hesper; ChangeGold(mira, -2); ChangeGold(mira, 5) ]
                "paid already", [ move "handaxe" hesper; ChangeGold(mira, 2) ]
                "swapped", [ move "handaxe" hesper; gear "Rope" mira ]
                "for a promise", [ move "handaxe" hesper; PromiseReward(hesper, 5, None, "the axe") ]
                "between heroes", [ move "handaxe" bram ] ] do
              test $"no question when it is {name}" { Expect.isNone (sale "Mira hands over the handaxe." ops) "" }

          test "a promise for the thing, of no more than the price, is the price" {
              let answer promise = [ move "handaxe" hesper; promise; ChangeGold(mira, -2); ChangeGold(hesper, 2) ]
              let paid = [ move "handaxe" hesper; ChangeGold(mira, 2); ChangeGold(hesper, -2) ]

              for promise in
                  [ PromiseReward(hesper, 1, None, "for the handaxe")
                    PromiseReward(hesper, 2, None, "Mira's handaxe")
                    PromiseReward(hesper, 0, Some(ItemId "handaxe"), "she buys it") ] do
                  let _, _, ops = Expect.wantSome (sale "Mira sells the handaxe." (answer promise)) "asked"
                  Expect.equal ops paid "paid now, and nothing is owed"

              for name, promise in
                  [ "more than the price", PromiseReward(hesper, 5, None, "the handaxe")
                    "another thing", PromiseReward(hesper, 0, Some(ItemId "battleaxe"), "the axe")
                    "an errand taken on in the same line", PromiseReward(hesper, 2, None, "a sack brought to the mill")
                    "nobody can tell what for", PromiseReward(hesper, 1, None, "a hot meal")
                    "a favour", PromiseReward(hesper, 0, None, "a passage on her boat")
                    "somebody else's", PromiseReward(jorn, 1, None, "news") ] do
                  Expect.isNone (sale "Mira sells the handaxe." (answer promise)) name

              let twice =
                  [ PromiseReward(hesper, 1, None, "the handaxe"); PromiseReward(hesper, 2, None, "the handaxe") ]

              Expect.isNone (sale "Mira sells the handaxe." (move "handaxe" hesper :: twice)) "more in all"

              let job = StartQuest("The Cellar", "Clear the cellar.")
              let reward = PromiseReward(hesper, 1, None, "the cellar cleared, and the handaxe")
              Expect.isNone (sale "Mira sells the handaxe." [ move "handaxe" hesper; job; reward ]) "a job's pay"
          }

          test "coin that came to the party on the last two pages may be the price" {
              let page events =
                  { ArcTests.blank with
                      Number = 3
                      Events = events }

              let paid = page [ GoldChanged(mira, 2); GoldChanged(hesper, -2) ]
              let quiet = page [ GoldChanged(mira, -2) ]
              Expect.isTrue (Sales.paidLately market [ paid; quiet ]) "two pages back"
              Expect.isFalse (Sales.paidLately market [ paid; quiet; quiet ]) "three pages back"
              Expect.isFalse (Sales.paidLately market [ { paid with Number = 0 } ]) "the opening's own coin"
              Expect.isFalse (Sales.paidLately market []) "the first page"
          } ]

/// Slips at a shop (ShopSlip): the words name a thing on the shelf, and the answer writes a hero's own.
let private slips =
    let strays input ops = ops |> List.filter (ShopSlip.stray market input ops >> Option.isSome)

    let owed input slips ops = ShopSlip.owed market [] input slips ops |> List.map _.Op
    let coin who gold = ChangeGold(who, gold)

    let named =
        function
        | CreateItem spec -> Some(spec.Name.ToLowerInvariant(), spec.Destination)
        | _ -> None

    let gets input slips ops = owed input slips ops |> List.choose named
    let potion who = [ "potion of healing", Destination(Id.character who) ]

    testList
        "slips at a shop"
        [ for name, input, ops, count in
              [ "a payer's thing goes to another hero",
                "Mira buys the healing potion and hands it to Bram.",
                [ coin mira -50; move "handaxe" bram ],
                1
                "another hero's thing goes to the one who pays",
                "Bram buys the healing potion.",
                [ coin bram -50; move "handaxe" bram ],
                1
                "a hero's thing is sold for the shop's",
                "Mira sells Hesper the mace off her own wall.",
                [ move "handaxe" hesper; coin mira 6 ],
                1
                "both have that name, and the owner is not named",
                "Mira sells Hesper the battleaxe off her own wall.",
                [ move "bram-battleaxe" hesper; coin mira 5 ],
                1
                "the owner is named",
                "Bram sells Hesper his battleaxe.",
                [ move "bram-battleaxe" hesper; coin bram 5 ],
                0
                "the thing is named", "Mira trades her handaxe for the mace.", [ move "handaxe" hesper ], 0
                "nothing on the shelf is named", "Mira sells her old blade.", [ move "handaxe" hesper; coin mira 2 ], 0
                "a gift to a friend, and nobody pays",
                "Mira looks at the mace and hands Bram her axe.",
                [ move "handaxe" bram ],
                0
                "it goes to somebody who keeps no shop",
                "Mira wants the mace, but gives Jorn her axe.",
                [ move "handaxe" jorn ],
                0 ] do
              test $"asked about: {name}" { Expect.equal (strays input ops).Length count input }

          test "a hero's thing laid on the counter for the shop's is asked about (#601)" {
              let laid = TransferItem(ItemId "handaxe", Destination "here")
              let asked input = ShopSlip.stray market input [ laid ] laid |> Option.map _.Taker.Id
              Expect.equal (asked "Mira tells Hesper to put the mace on the slate.") (Some hesper) "for the mace"
              Expect.isNone (asked "Mira lays down what she has.") "nothing on the shelf is named"
          }

          test "in a sale, a hero's own thing stays unless HAND is clear, and loot goes unless KEEP is (#601)" {
              let odds hand = Some(Map [ "HAND", hand; "KEEP", 1.0 - hand ])
              let op = move "handaxe" hesper

              let sold = PayerGear.sold market [] "Mira sells the rest." [ coin mira 5; op ] op |> Option.get

              let stays past worn hand =
                  PayerGear.staysInSale
                      { sold with
                          Past = past
                          IsWorn = worn
                          IsOwed = false }
                      [ odds hand; odds hand ]

              Expect.isTrue (stays PayerGear.OwnAlways false 0.75) "her own, not sure"
              Expect.isFalse (stays PayerGear.OwnAlways false 0.95) "her own, clear"
              Expect.isTrue (stays (PayerGear.WonFrom "Jorn") true 0.75) "in use"
              Expect.isFalse (stays (PayerGear.WonFrom "Jorn") false 0.3) "loot, not sure"
              Expect.isTrue (stays (PayerGear.WonFrom "Jorn") false 0.05) "loot, clear"
              Expect.isFalse (PayerGear.staysInSale { sold with IsWorn = true } [ None ]) "no answer: as written"
          }

          test "a swap is known, for then the shop's thing would come for nothing (#601)" {
              let gives = move "handaxe" hesper
              let comes = created "Mace" ItemCategory.Weapon (Some "mace") mira 1
              Expect.isTrue (ShopSlip.isSwap market [ gives; comes ]) "nobody pays"
              Expect.isFalse (ShopSlip.isSwap market [ gives; comes; coin mira -5 ]) "paid for"
              Expect.isFalse (ShopSlip.isSwap market [ gives ]) "nothing comes"
          }

          test "only what is laid down here, with no fight on, is on the counter; and its price goes with it (#601)" {
              let input = "Mira lays an old blade beside the mace."
              let laid = TransferItem(ItemId "handaxe", Destination "here")
              let away = TransferItem(ItemId "handaxe", Destination "the-iron-chest")
              Expect.isSome (ShopSlip.stray market input [ laid ] laid) "the counter"
              Expect.isNone (ShopSlip.stray market input [ away ] away) "a chest"

              Expect.equal
                  (ShopSlip.without market input [ laid ] [ laid; coin mira 5; coin hesper -5 ])
                  ([], true)
                  "no sale"
          }

          test "what a quest asks for is a delivery, and not asked about (#601)" {
              let op = move "handaxe" jorn

              let world =
                  Evolve.fold
                      market
                      [ QuestStarted
                            { Id = QuestId "axe"
                              Title = "The Axe"
                              Goal = "Bring Jorn the handaxe."
                              Notes = []
                              Status = Active } ]

              Expect.isNone (PayerGear.sold world [] "Mira hands over the delivery." [ coin mira 5; op ] op) "due"
              let toShop = move "handaxe" hesper

              let stray world = ShopSlip.stray world "Mira hands it over and looks at the mace." [ toShop ] toShop
              Expect.isSome (stray world) "a shopkeeper whom the goal does not name buys it, and Jorn is still waiting"

              let forHesper =
                  Evolve.fold
                      market
                      [ QuestStarted
                            { Id = QuestId "axe"
                              Title = "The Axe"
                              Goal = "Bring Hesper the handaxe."
                              Notes = []
                              Status = Active } ]

              Expect.isNone (stray forHesper) "at a shop"
          }

          test "whom a quest has a thing brought to, and who may be the one who asked (#586)" {
              let wanting goal =
                  Evolve.fold
                      market
                      [ QuestStarted
                            { Id = QuestId "axe"
                              Title = "The Axe"
                              Goal = goal
                              Notes = []
                              Status = Active } ]

              let axe world = world.Items[ItemId "handaxe"]

              for goal, isForJorn, isHespers in
                  [ "Bring Jorn the handaxe.", true, false
                    "Find the handaxe and take it to Jorn.", true, false
                    "Recover the stolen handaxe for Jorn.", true, false
                    "Find the handaxe that Jorn stole.", false, true
                    "Take Jorn's handaxe to his sister.", false, true
                    "Go to Jorn and ask where the handaxe is.", false, true
                    "Bring Jorn the handaxe that Hesper lost.", true, true
                    "Find the handaxe.", false, true
                    "Bring Jorn the spear.", false, false ] do
                  let world = wanting goal
                  Expect.equal (QuestPaid.isFor world jorn (axe world)) isForJorn $"for Jorn: {goal}"
                  Expect.equal (QuestPaid.isAwaited world hesper (axe world)) isHespers $"Hesper may have asked: {goal}"
          }

          test
              "a thing brought to the one whom the quest names is no part of a price, unless they sell something (#586)" {
              let world =
                  Evolve.fold
                      market
                      [ QuestStarted
                            { Id = QuestId "axe"
                              Title = "The Axe"
                              Goal = "Bring Jorn or Hesper the handaxe. Give Hesper the handaxe."
                              Notes = []
                              Status = Active }
                        ItemCreated
                            { market.Items[ItemId "handaxe"] with
                                Id = ItemId "jorn-s-hook"
                                Name = "Hook"
                                Holder = HeldBy jorn } ]

              let toJorn = move "handaxe" jorn
              let may = TypedDeal.mayBePrice world
              Expect.isFalse (may [ toJorn; coin mira -10 ]) "a delivery"
              Expect.isTrue (may [ toJorn; coin mira -10; coin jorn 10 ]) "Jorn is paid as well"
              Expect.isTrue (may [ toJorn; coin mira -10; move "jorn-s-hook" mira ]) "Jorn hands something over"
              Expect.isTrue (may [ move "handaxe" hesper; coin mira -10 ]) "a shopkeeper"
              Expect.isTrue (may [ move "spear" jorn; coin mira -10 ]) "a thing that no quest asks for"
          }

          test "a thing in use stays unless the question leans to HAND in both orders (#601)" {
              let odds hand keep = Some(Map [ "HAND", hand; "KEEP", keep; "UNCLEAR", 1.0 - hand - keep ])
              Expect.isTrue (PayerGear.isNotHanded [ odds 0.4 0.4; odds 0.6 0.4 ]) "not sure: it stays"
              Expect.isFalse (PayerGear.isNotHanded [ odds 0.6 0.4; odds 0.7 0.1 ]) "handed over"
              Expect.isFalse (PayerGear.isNotHanded [ None; odds 0.1 0.9 ]) "no answer: as written"
          }

          for name, input, ops, count in
              [ "nobody named it", "Mira sells the robbers' weapons.", [ coin mira 5; move "handaxe" hesper ], 1
                "each of them, whoever is paid",
                "Mira sells the mule and her load.",
                [ coin mira 5; move "handaxe" jorn; move "spear" jorn ],
                2
                "the words name it", "Mira sells her handaxe.", [ coin mira 5; move "handaxe" hesper ], 0
                "the coin is written to the buyer",
                "Mira sells the mule and her load.",
                [ coin jorn 5; move "handaxe" jorn ],
                1
                "it is paid with a promise",
                "Mira sells the mule and her load.",
                [ PromiseReward(jorn, 5, None, "the load"); move "handaxe" jorn ],
                1
                "nobody is paid", "Mira gives her what she has.", [ move "handaxe" hesper ], 0
                "it stays in the party", "Mira sells the rest.", [ coin mira 5; move "handaxe" bram ], 0
                "it is not theirs", "Mira sells the rest.", [ coin mira 5; move "crowbar" hesper ], 0 ] do
              test $"in a sale (#601), things to ask about: {name}" {
                  let asked = ops |> List.choose (PayerGear.sold market [] input ops)
                  Expect.equal asked.Length count input
              }

          test "a thing in use is asked about whoever gets it, paid or not; a dead hero's is not (#601)" {
              let holds worn life =
                  { market with
                      Characters =
                          market.Characters
                          |> Map.add
                              mira
                              { market.Characters[mira] with
                                  Life = life
                                  Equipped = if worn then set [ ItemId "handaxe" ] else Set.empty } }

              let asks world who =
                  let op = move "handaxe" who
                  (PayerGear.sold world [] "Mira sells the mule and her load." [ op ] op).IsSome

              Expect.isTrue (asks (holds true Alive) jorn) "to a stranger"
              Expect.isTrue (asks (holds true Alive) bram) "to a friend"
              Expect.isFalse (asks (holds true Alive) mira) "to themself"
              Expect.isFalse (asks (holds false Alive) bram) "not in use"
              Expect.isFalse (asks (holds true Dead) bram) "of the dead"
          }

          test "what is given for a thing does not move without it: on a doubt it goes (#601)" {
              let wears =
                  { market with
                      Characters =
                          market.Characters
                          |> Map.add
                              mira
                              { market.Characters[mira] with
                                  Equipped = set [ ItemId "handaxe" ] } }

              let doubt = Some(Map [ "HAND", 0.75; "KEEP", 0.2; "UNCLEAR", 0.05 ])
              let sword = created "Longsword" ItemCategory.Weapon (Some "longsword") mira 1

              let stays who ops =
                  let op = move "handaxe" who
                  let sold = PayerGear.sold wears [] "Mira trades in her old blade." (op :: ops) op
                  PayerGear.staysInSale sold.Value [ doubt; doubt ]

              Expect.isTrue (stays hesper [ coin mira 5 ]) "sold for coin: it stays"
              Expect.isFalse (stays hesper [ coin mira 2; sword ]) "a sword comes for it"
              Expect.isFalse (stays bram [ coin bram -5; coin mira 5 ]) "a friend pays"
              Expect.isFalse (stays jorn [ move "crowbar" mira ]) "a swap with somebody who has no shop"
              Expect.isTrue (stays jorn []) "nothing comes"
          }

          test "a thing that goes with other things is asked about when the answer writes no pay (#601)" {
              let op = move "handaxe" jorn
              let isAsked input ops = (PayerGear.sold market [] input (op :: ops) op).IsSome

              Expect.isTrue
                  (isAsked "Mira sells the mule and her load." [ move "spear" jorn ])
                  "the lantern beside the breastplate"

              Expect.isFalse (isAsked "Mira gives him a present." []) "alone: a gift"
              Expect.isFalse (isAsked "Mira sells the mule and her load." [ move "spear" hesper ]) "to somebody else"

              Expect.isFalse
                  (isAsked "Mira gives him the spear and a thing for the road." [ move "spear" jorn ])
                  "the words name the other"
          }

          test "a lantern does not go with the delivery on the page that ends the quest (#601)" {
              let op = move "handaxe" jorn

              let pages =
                  [ { ArcTests.blank with
                        Number = 1
                        Events = [ make mira "Handaxe" (Weapon "handaxe") 1 ] } ]

              let ops = [ CompleteQuest(QuestId "wolves", "Done."); coin mira 5; op ]
              let sold = PayerGear.sold market pages "Mira sells the mule and her load." ops op
              let odds hand keep = Some(Map [ "HAND", hand; "KEEP", keep; "UNCLEAR", 1.0 - hand - keep ])
              Expect.isTrue (PayerGear.staysInSale sold.Value [ odds 0.23 0.76; odds 0.08 0.92 ]) "it leans to KEEP"
          }

          test "the page is told who still has what stays (#601)" {
              Expect.equal (PayerGear.told market [ move "handaxe" jorn ]) "Mira still has the Handaxe." "one"
              Expect.equal (PayerGear.told market []) "" "none"
          }

          test "a hero's own thing is sold at HAND 0.8 in both orders, and not under it (#601)" {
              let op = move "handaxe" jorn

              let world =
                  { market with
                      Characters =
                          market.Characters
                          |> Map.add
                              mira
                              { market.Characters[mira] with
                                  Equipped = set [ ItemId "handaxe" ] } }

              let sold = (PayerGear.sold world [] "Mira sells it." [ op; coin mira 5 ] op).Value
              let odds hand = Some(Map [ "HAND", hand; "KEEP", 1.0 - hand; "UNCLEAR", 0.0 ])
              Expect.isFalse (PayerGear.staysInSale sold [ odds 0.83; odds 0.99 ]) "strips off his plate and sells it"
              Expect.isTrue (PayerGear.staysInSale sold [ odds 0.98; odds 0.73 ]) "all our weapons"
          }

          test "a foe who strips the fallen buys nothing (#601)" {
              let foes =
                  { market with
                      Characters =
                          market.Characters
                          |> Map.add
                              jorn
                              { market.Characters[jorn] with
                                  Attitude = Hostile } }

              let op = move "handaxe" jorn
              Expect.isNone (PayerGear.sold foes [] "We rest." [ coin jorn 6; op ] op) "taken, not sold"
          }

          test "the question knows who had it, and whether it is in use (#601)" {
              let page events =
                  { ArcTests.blank with
                      Number = 1
                      Events = events }

              let sold pages world =
                  let op = move "handaxe" hesper
                  PayerGear.sold world pages "Mira sells the rest." [ coin mira 5; op ] op |> Option.get

              let own = sold [ page [ make mira "Handaxe" (Weapon "handaxe") 1 ] ] market
              Expect.equal (own.Past, own.IsWorn) (PayerGear.OwnAlways, false) "her own"
              Expect.equal (sold [] market).Past PayerGear.CameLater "the log does not say"

              let won =
                  sold
                      [ page [ make jorn "Handaxe" (Weapon "handaxe") 1 ]
                        page
                            [ ItemTransferred(ItemId "handaxe", HeldBy bram)
                              ItemTransferred(ItemId "handaxe", HeldBy mira) ] ]
                      (Evolve.fold market [ Equipped(mira, ItemId "handaxe") ])

              Expect.equal (won.Past, won.IsWorn) (PayerGear.WonFrom "Jorn", true) "Jorn's"
          }

          test "nobody keeps a thing and its price: not with a buyer who keeps no shop, nor promised (#601)" {
              let stray = move "handaxe" jorn

              Expect.equal
                  (ShopSlip.without market "Mira sells it for the mace." [ stray ] [ stray; coin mira 6 ])
                  ([], true)
                  "no shop: kept, and so not paid"

              let promise = PromiseReward(hesper, 6, None, "the axe")

              Expect.equal
                  (ShopSlip.without
                      market
                      "Mira sells it for the mace."
                      [ move "handaxe" hesper ]
                      [ move "handaxe" hesper; promise ])
                  ([], true)
                  "nor promised"
          }

          test "a stray's price goes with it, but not a coin that may be for something else" {
              let stray = move "handaxe" hesper

              let left, isUnsold =
                  ShopSlip.without market "Mira sells it for the mace." [ stray ] [ stray; coin mira 6; coin hesper -6 ]

              Expect.isEmpty left "no sale"
              Expect.isTrue isUnsold "told"

              for other in [ coin bram -5; coin jorn -6; move "spear" hesper; CompleteQuest(QuestId "wolves", "Done.") ] do
                  Expect.equal
                      (ShopSlip.without market "Mira sells it for the mace." [ stray ] [ stray; coin mira 6; other ])
                      ([ coin mira 6; other ], false)
                      "it may be for that"

              let between = move "handaxe" bram

              Expect.equal
                  (ShopSlip.without market "Mira sells it for the mace." [ between ] [ coin mira -50; between ])
                  ([ coin mira -50 ], false)
                  "a purchase"
          }

          for input, slip, ops, who in
              [ "Mira buys the healing potion.", [], [ coin mira -50 ], mira
                "Mira buys the healing potion and hands it to Bram.", [ move "handaxe" bram ], [ coin mira -50 ], bram
                "Mira gives her twenty gold for the healing potion.", [ move "handaxe" mira ], [ coin mira -20 ], mira ] do
              test $"paid for, and they get it: {input}" { Expect.equal (gets input slip ops) (potion who) "once" }

          test "more than one thing, by a loose name too" {
              let names = gets "Mira buys two torches and a rope." [] [ coin mira -1 ] |> List.map fst |> List.sort

              Expect.equal names [ "rope"; "torch" ] "both"
          }

          test "one of her own pile, not the pile" {
              let pile =
                  Evolve.fold
                      market
                      [ ItemCreated
                            { market.Items[ItemId "battleaxe"] with
                                Id = ItemId "axes"
                                Quantity = 3 }
                        ShopSet(
                            hesper,
                            { market.Shops[hesper] with
                                Goods = [ ItemId "axes" ] }
                        ) ]

              match ShopSlip.owed pile [] "Mira pays for the battleaxe." [] [ coin mira -10 ] |> List.map _.Op with
              | [ CreateItem spec ] -> Expect.equal spec.Quantity 1 "one"
              | other -> failtest $"%A{other}"
          }

          test "a thing of the shopkeeper's own is handed over" {
              let input = "Mira pays for the battleaxe."

              Expect.equal (owed input [ move "handaxe" mira ] [ coin mira -10 ]) [ move "battleaxe" mira ] "hers"
          }

          for name, input, slip, ops in
              [ "somebody else gets the coin",
                "Mira gives Jorn five gold and asks him if the mace is any good.",
                [],
                [ coin mira -5; coin jorn 5 ]
                "it comes", "Mira buys the healing potion.", [], [ coin mira -50; gear "Potion of Healing" mira ]
                "nobody pays", "Mira wants the healing potion.", [ move "handaxe" mira ], []
                "two pay", "They buy the healing potion.", [], [ coin mira -48; coin bram -2 ]
                "it is not on the shelf", "Mira buys the lantern.", [ move "handaxe" mira ], [ coin mira -5 ]
                "a hero sells one of that name, written the wrong way round",
                "Bram sells Hesper his battleaxe.",
                [],
                [ move "bram-battleaxe" hesper; coin bram -8 ]
                "it is drunk on the page",
                "Mira buys the healing potion and pours it into Bram.",
                [],
                [ coin mira -50; Heal(bram, "potion of healing", Full) ]
                "healed instead",
                "Mira pays for a healing potion.",
                [],
                [ coin mira -50; StartQuest("Healing", "Rest.") ] ] do
              test $"as written when {name}" { Expect.isEmpty (owed input slip ops) input }

          test "of names that share words, the one said in full is bought, and only that" {
              let smith =
                  Evolve.fold
                      market
                      [ make hesper "Leather Armor" (Armor "leather-armor") 1
                        make hesper "Studded Leather Armor" (Armor "studded-leather-armor") 1
                        make hesper "Hide Armor" (Armor "hide-armor") 1 ]

              let shop = smith.Shops[hesper]

              let smith =
                  Evolve.fold
                      smith
                      [ ShopSet(
                            hesper,
                            { shop with
                                Goods = [ ItemId "leather-armor"; ItemId "studded-leather-armor"; ItemId "hide-armor" ] }
                        ) ]

              let bought input = ShopSlip.owed smith [] input [] [ coin mira -10 ] |> List.map _.Item.Name

              Expect.equal (bought "Mira buys the leather armour.") [ "Leather Armor" ] "one"

              Expect.equal (bought "Mira buys the studded leather armor.") [ "Studded Leather Armor" ] "the longer"

              Expect.equal (bought "Mira buys the studded leather.") [ "Studded Leather Armor" ] "not all of it"
              Expect.isEmpty (bought "Mira buys some armor.") "which?"
          }

          test "paid for a thing that came lately" {
              let page =
                  { ArcTests.blank with
                      Number = 3
                      Events = [ ItemTransferred(ItemId "crowbar", HeldBy mira) ] }

              Expect.isEmpty
                  (ShopSlip.owed market [ page ] "Mira pays for the healing potion." [] [ coin mira -50 ])
                  "it may be for that"
          }

          test "what lies on the counter is still the shop's" {
              let input = "Mira asks her to put the mace on the slate."

              let there =
                  match created "Mace" ItemCategory.Weapon (Some "mace") mira 1 with
                  | CreateItem spec ->
                      CreateItem
                          { spec with
                              Destination = Destination "here" }
                  | op -> op

              Expect.isEmpty (ShopSlip.dropShown market input [ there ]) "not made"
              Expect.equal (ShopSlip.dropShown market input [ there; coin mira -5 ]) [ there; coin mira -5 ] "paid for"
              let hers = created "Mace" ItemCategory.Weapon (Some "mace") mira 1
              Expect.equal (ShopSlip.dropShown market input [ hers ]) [ hers ] "she has it"
          }

          test "one thing of theirs goes over once, and not when somebody else gets the coin" {
              let two = [ gear "Crowbar" bram; gear "Crowbar" mira; coin bram -2; coin mira -2 ]
              let own = ShopSlip.theirOwn market "Jorn hands them over."
              Expect.equal (own two) (move "crowbar" bram :: two.Tail) "he has one"
              let hers = [ gear "Crowbar" bram; coin bram -2; coin hesper 2 ]
              Expect.equal (own hers) hers "Hesper's sale"
          }

          test "a thing made under the hero's own name is the seller's one such thing" {
              let stall = Evolve.fold market [ make jorn "Hooded Lantern" Gear 1 ]
              let own name = ShopSlip.theirOwn stall "Jorn hands it over." [ gear name bram; coin bram -2 ]

              Expect.equal
                  (own "Bram's Lantern")
                  [ move "hooded-lantern" bram; coin bram -2 ]
                  "the lantern on the stall"

              for other in [ "Lantern"; "Bram's Silver Lantern"; "Bram's Lantern and Crowbar"; "Hesper's Lantern" ] do
                  Expect.equal (own other) [ gear other bram; coin bram -2 ] $"in doubt, so as written: {other}"

              let two = Evolve.fold stall [ make jorn "Storm Lantern" Gear 1 ]

              Expect.equal
                  (ShopSlip.theirOwn two "Jorn hands it over." [ gear "Bram's Lantern" bram; coin bram -2 ])
                  [ gear "Bram's Lantern" bram; coin bram -2 ]
                  "which of two?"
          }

          test "a copy of what a person without a shop holds is theirs, when the telling names them" {
              let ops = [ gear "Crowbar" bram; coin bram -2 ]
              let own told = ShopSlip.theirOwn market told ops
              Expect.equal (own "Jorn hands it over.") [ move "crowbar" bram; coin bram -2 ] "his own"
              Expect.equal (own "The pedlar hands it over.") ops "nobody the log knows"
              let both = move "crowbar" bram :: ops
              Expect.equal (ShopSlip.theirOwn market "Jorn hands it over." both) both "it goes over already"
              Expect.equal (own "Hesper looks on while Jorn hands it over.") ops "two are named"

              Expect.equal
                  (ShopSlip.theirOwn market "Jorn hands it over." [ gear "Crowbar" bram ])
                  [ gear "Crowbar" bram ]
                  "nobody pays"

              let _, after = played "Bram buys the crowbar." (own "Jorn hands it over.")
              Expect.equal (purse after jorn - 8, purse after bram - 4) (2, -2) "the coin is his"
          }

          test "the price of another thing on the shelf is not agreed for this one" {
              let ops = [ gear "Rope" mira; coin mira -50 ]
              let told = [ "The healing potion is fifty gold, says Hesper." ]
              let deal = settle told false "We take the rope." ops |> Option.get
              Expect.equal (coinOf mira deal) -1 "the rope's price"
          }

          test "who may have the coin" {
              let who input told = ShopSlip.taker market input told |> Option.map _.Id
              Expect.equal (who "Mira gives Jorn two gold." "Hesper looks on.") (Some jorn) "the words"
              Expect.equal (who "Mira gives him two gold." "Jorn takes it.") (Some jorn) "the telling"
              Expect.isNone (who "Mira pays Jorn and Hesper." "") "two"
          } ]

let private kept =
    test "coin is asked about only when it goes nowhere" {
        // Evening 7, page 59: "for the comforts of the road", which nobody typed or told.
        let each = [ ChangeGold(mira, -1); ChangeGold(bram, -1) ]
        let camp = "We make camp here for the night. Bram takes the first watch."
        let left said told ops = CoinKept.withoutUntold market said told ops
        let tag = SetTag(EntityRef.Character mira, "sleepy")
        Expect.equal (left camp "The fire burns low." (each @ [ tag ])) [ tag ] "it stays"
        Expect.equal (left "Mira offers the guard a gold to let them by." "He shakes his head." each) each "the words"
        Expect.equal (left "We sleep at the inn." "They pay the innkeeper for two beds." each) each "the page"
        let paid = each @ [ ChangeGold(jorn, 2) ]
        Expect.equal (left camp "Jorn nods." paid) paid "somebody gets it"

        Expect.isEmpty (left camp "Each has a share of the bread." each) "a shared meal is no money"

        let robbed = Evolve.fold market [ AttitudeChanged(jorn, Hostile) ]
        Expect.equal (CoinKept.withoutUntold robbed camp "Jorn nods." each) each "it may buy an enemy off"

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

let private offered =
    test "an offer may have been turned down only where the payer lost a talk of their own (rob-07)" {
        let die =
            { Faces = [ 4 ]
              Kept = 4
              Modifier = 0
              Total = 4
              Advantage = Normal }

        let against check =
            [ { Actor = mira
                Intent = "Mira speaks"
                Kind = Contest(check, jorn, SkillCheck Insight) } ]

        let persuasion = SkillCheck Persuasion
        let isLost actions roll = CoinKept.isTalkLost actions [ roll ] mira
        let contest = Contested(mira, die, jorn, die, false)

        for name, actions, roll, expected in
            [ "a lost talk", [], Checked(mira, persuasion, 12, die, false), true
              "a won talk", [], Checked(mira, persuasion, 12, die, true), false
              "a friend's lost talk", [], Checked(bram, persuasion, 12, die, false), false
              "a lost search", [], Checked(mira, SkillCheck Perception, 12, die, false), false
              "a lost contest of words", against persuasion, contest, true
              "a won contest of words", against persuasion, Contested(mira, die, jorn, die, true), false
              "a lost contest of hands", against (SkillCheck SleightOfHand), contest, false ] do
            Expect.equal (isLost actions roll) expected name
    }

/// Jorn paid Mira 40 for a job on the page before, by a promise or as a quest ended.
let private writtenBack =
    test "the pay of a job that is only spoken of is not written back to the one who paid it" {
        let promise: Promise =
            { Id = PromiseId "jorn-1"
              From = jorn
              Amount = 40
              Item = None
              For = "the lost ledger"
              Made = GameTime 0
              Open = true }

        let quest: Quest =
            { Id = QuestId "ledger"
              Title = "The Lost Ledger"
              Goal = "Bring Jorn his ledger"
              Notes = []
              Status = Active }

        let after events =
            let world = Evolve.fold market (PromiseMade promise :: QuestStarted quest :: events)

            let page =
                { ArcTests.blank with
                    Number = 2
                    Events = events }

            world, [ page ]

        let byPromise = [ PromiseKept promise.Id; GoldChanged(mira, 40) ]
        let byQuest = [ QuestEnded(quest.Id, Completed "done"); GoldChanged(mira, 40) ]
        let speaks = "\"Forty gold,\" says Mira. \"Good pay for a day's work.\""
        let back gold = [ ChangeGold(mira, -gold); ChangeGold(jorn, gold) ]

        let left events line told ops =
            let world, pages = after events
            CoinSaid.writtenBack world pages line told ops |> fst

        for events in [ byPromise; byQuest ] do
            Expect.isEmpty (left events speaks "Jorn nods." (back 40)) "the whole sum"
            Expect.equal (left events speaks "Jorn nods." (back 41)) (back 41) "more than they had"

        Expect.equal (left byPromise speaks "Jorn nods." (back 15)) (back 15) "a part may be for something"
        let halves = [ PromiseKept promise.Id; GoldChanged(mira, 20); GoldChanged(bram, 20) ]
        Expect.isEmpty (left halves speaks "Jorn nods." (back 20)) "all that she got"
        Expect.isEmpty (left halves speaks "Jorn nods." (back 40)) "all that they got"
        let hers = [ QuestEnded(quest.Id, Completed "done"); GoldChanged(mira, 40); GoldChanged(hesper, -40) ]
        Expect.equal (left hers speaks "Jorn nods." (back 40)) (back 40) "it was Hesper who paid"
        let split = [ ChangeGold(mira, -20); ChangeGold(bram, -20); ChangeGold(jorn, 40) ]
        Expect.isEmpty (left byPromise speaks "Jorn nods." split) "from both"
        Expect.equal (left [] speaks "Jorn nods." (back 40)) (back 40) "he never paid them"

        for line in
            [ "Mira buys a lamp from Jorn."
              "Mira pushes the whole purse back across the table."
              "\"Here, this is yours,\" says Mira."
              "We pay him for the room."
              "Mira tips him." ] do
            Expect.equal (left byPromise line "Jorn nods." (back 40)) (back 40) line

        Expect.equal (left byPromise speaks "Mira hands him the forty gold." (back 40)) (back 40) "the page tells of it"

        let rope = TransferItem(ItemId "rope", Destination(Id.character mira)) :: back 10

        Expect.equal (left byPromise speaks "Jorn nods." rope) rope "something comes for it"

        let others = [ ChangeGold(mira, -40); ChangeGold(hesper, 40) ]
        Expect.equal (left byPromise speaks "Hesper nods." others) others "somebody else gets it"
        let foe = [ AttitudeChanged(jorn, Hostile) ]
        Expect.equal (left (byPromise @ foe) speaks "Jorn nods." (back 40)) (back 40) "an enemy may be bought off"
    }

let private spokenOf =
    test "coin that is only spoken of (evening 8)" {
        let coin who gold = ChangeGold(who, gold)
        let pay gold = [ coin mira -gold; coin jorn gold ]

        let lately =
            [ { ArcTests.blank with
                  Events = [ GoldChanged(mira, -10) ] } ]

        let left pages words ops = CoinSaid.alreadyPaid market pages words ops |> fst

        for name, pages, words, ops, expected in
            [ "the log has it", lately, "\"You have my ten gold, Jorn. Now the rope,\" says Mira.", pay 10, []
              "the log does not: it is the payment", [], "\"You have my ten gold, Jorn.\"", pay 10, pay 10
              "it went to somebody else: it is the payment",
              [ { ArcTests.blank with
                    Events = [ GoldChanged(mira, -10); GoldChanged(hesper, 10) ] } ],
              "\"You have my ten gold, Jorn.\"",
              pay 10,
              pay 10
              "another sum than the log's", lately, "\"We paid you five gold.\"", pay 5, pay 5
              "a cost that is told of",
              [],
              "\"Five gold it cost us to get it,\" says Mira.",
              [ coin mira -5; coin bram -5 ],
              []
              "a second payment", lately, "\"We gave you ten gold. Here is another ten gold.\"", pay 10, pay 10
              "it pays now", lately, "Mira pays the ten gold that it cost us.", pay 10, pay 10
              "the line names no sum", lately, "\"You have my thanks, Jorn.\"", pay 10, pay 10 ] do
            Expect.equal (left pages words ops) expected name

        let reply =
            Some
                { Who = ReplierId(Id.character jorn)
                  Says = "I'll help you tie it, but it'll cost you ten gold." }

        let after pages words reply ops = CoinSaid.unasked market pages words reply ops |> fst
        let ask = "\"Give us your best rope and four strong hands, Jorn,\" says Mira."

        let told =
            [ { ArcTests.blank with
                  Beat = "Jorn wants ten gold for his help." } ]

        for name, pages, words, reply, ops, expected in
            [ "the price waits", [], ask, reply, pay 10, []
              "the hero's side alone", [], ask, reply, [ coin mira -10 ], []
              "it was told before", told, ask, reply, pay 10, pay 10
              "they pay what is asked", [], "I pay what they ask.", reply, pay 10, pay 10
              "they offer", [], "Mira offers Jorn ten gold for his help.", reply, pay 10, pay 10
              "they pay, with no word for coin", [], "I toss Jorn 10 gp.", reply, pay 10, pay 10
              "they agree", [], "\"Very well, do it,\" says Mira.", reply, pay 10, pay 10
              "another sum", [], ask, reply, pay 4, pay 4
              "nobody names a price", [], ask, None, pay 10, pay 10
              "goods come for it", [], ask, reply, gear "Rope" mira :: pay 10, gear "Rope" mira :: pay 10 ] do
            Expect.equal (after pages words reply ops) expected name

        let robbed = Evolve.fold market [ AttitudeChanged(jorn, Hostile) ]
        Expect.equal (CoinSaid.unasked robbed [] ask reply (pay 10) |> fst) (pay 10) "it may buy an enemy off"
    }

[<Tests>]
let tests =
    testList
        "deals in words (#586)"
        [ slips
          bought
          traded
          refused
          once
          honest
          pooled
          shared
          stands
          unpaid
          kept
          offered
          writtenBack
          spokenOf ]
