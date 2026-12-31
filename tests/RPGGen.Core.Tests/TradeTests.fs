/// The counter (#328, docs/design/trade-screen.md): prices, offers, the events of a deal, taking one back, and that no
/// series of deals makes the party richer.
module RPGGen.Core.Tests.TradeTests

open System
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

let private shop: Shop =
    { Stock = Map [ "rope", 3; "torch", 2; "hooded lantern", 2; "potion of healing", 1; "mirror", 4 ]
      Goods = [ ItemId "stubborn-compass"; ItemId "ruby" ]
      Till = 60
      Mood = Plain
      Haggled = None }

/// Hesper Pell and Jorn keep shops where the party is; Mira and Bram have things to sell.
let private market =
    let people, _ = Fixture.apply Fixture.world [ Fixture.npc "Hesper Pell" None; Fixture.npc "Jorn" None ]

    [ make hesper "Stubborn Compass" Gear 1
      make hesper "Ruby" (Treasure 30) 1
      make hesper "Hidden Ledger" Gear 1
      ShopSet(hesper, shop)
      ShopSet(
          jorn,
          { shop with
              Goods = []
              Mood = Warm
              Till = 500 }
      )
      make mira "Candles" Gear 25
      make mira "Garnet" (Treasure 10) 1
      make mira "Bone Whistle" Gear 3
      make mira "Harbour Letter" Gear 1
      make bram "Plate Armor" (Armor "plate-armor") 1
      make bram "Crowbars" Gear 5
      GoldChanged(mira, 52) ]
    |> Evolve.fold people

let private empty: Trade.Deal =
    { Receiver = mira
      Stock = Map.empty
      Goods = Map.empty
      Sold = Map.empty
      Coin = 0 }

let private offerWith dice world trader deal = Trade.offer (Rng.fixedRolls dice) world trader deal

let private taken dice world trader deal =
    let answer, entry = Expect.wantOk (offerWith dice world trader deal) "taken"
    let after = Evolve.fold world entry.Events
    Expect.isEmpty (Invariants.check world after) "the world stays sound"
    answer, entry, after

let private terms world trader deal = Expect.wantOk (Trade.terms world trader deal) "terms"
let private withShop change world = Evolve.fold world [ ShopSet(hesper, change world.Shops[hesper]) ]
let private gold (world: World) who = world.Characters[who].Purse

let private holding (world: World) who (name: string) =
    World.itemsHeldBy who world |> List.filter (fun item -> item.Name = name) |> List.sumBy _.Quantity

let private lanterns count =
    { empty with
        Stock = Map [ "hooded lantern", count ] }

let private offers =
    testList
        "offers"
        [ test "a fair purchase: goods, gold, the stock, the till and the ledger" {
              let deal =
                  { empty with
                      Stock = Map [ "torch", 2; "hooded lantern", 1 ]
                      Coin = 7 }

              Expect.equal (terms market hesper deal).Fair 7 "1 for each ten torches, 5 for the lantern"
              let answer, entry, after = taken [] market hesper deal
              Expect.equal answer Trade.Agreed "her price"
              Expect.equal (holding after mira "Torch") 20 "two lots of ten"
              Expect.equal (holding after mira "Hooded Lantern") 1 "a lantern"
              Expect.equal (gold after mira) (gold market mira - 7) "paid"
              Expect.equal after.Shops[hesper].Till 67 "the till"

              Expect.equal
                  after.Shops[hesper].Stock
                  (Map [ "rope", 3; "hooded lantern", 1; "potion of healing", 1; "mirror", 4 ])
                  "the shelf"

              Expect.equal
                  entry.Line
                  (Some "You paid 7 gold, and Mira came away with a hooded lantern and 20 torches.")
                  "the ledger"
          }

          test "an animal carries what is bought, but the talker is paid, and it does no talking (#319)" {
              let wolf = CharacterId "wolf"

              let joined, _ = Fixture.apply Fixture.world [ JoinParty(wolf, "wolf"); Fixture.npc "Hesper Pell" None ]

              let packed = Evolve.fold joined [ ShopSet(hesper, shop); make mira "Garnet" (Treasure 10) 1 ]

              let talker = Expect.wantSome (Trade.talker packed) "a hero talks"
              Expect.isFalse (World.isAnimal talker) "not the wolf"

              let _, entry, after =
                  taken
                      []
                      packed
                      hesper
                      { empty with
                          Receiver = wolf
                          Sold = Map [ ItemId "garnet", 1 ]
                          Coin = -10 }

              Expect.equal after.Characters[wolf].Purse 0 "no purse"
              Expect.equal (gold after talker.Id) (gold packed talker.Id + 10) "the talker's"

              Expect.stringEnds
                  (entry.Line |> Option.defaultValue "")
                  $"and {talker.Name} came away with 10 gold."
                  "and the ledger says so"
          }

          test "a new ranger's arrows are sold as their lot of 20; a few arrows are not" {
              let arrows (world: World) =
                  Trade.pack world world.Characters[mira] |> List.find (fun good -> good.Item.Name = "Arrows")

              let ranger =
                  { Fixture.mira with
                      Name = "Wren"
                      Class = "ranger"
                      Expertise = []
                      Skills = [ Survival; Stealth; Perception ]
                      Gear = (Creation.kit "ranger" |> Option.get).Gear }

              // Mira carries what a new ranger starts with.
              let armed =
                  Expect.wantOk (Setup.newPc market ranger market.PartyLocation) "a ranger"
                  |> List.choose (function
                      | ItemCreated item when item.Name = "Arrows" ->
                          Some(ItemCreated { item with Holder = HeldBy mira })
                      | _ -> None)
                  |> Evolve.fold market

              let quiver = arrows armed
              Expect.equal (quiver.Item.Quantity, quiver.Lots, quiver.Given, quiver.Barred) (20, 1, 1, None) "one lot"

              let _, entry, after =
                  taken
                      []
                      armed
                      hesper
                      { empty with
                          Sold = Map [ quiver.Item.Id, 1 ]
                          Coin = -1 }

              Expect.equal (gold after mira) (gold armed mira + 1) "1 gold for them"
              Expect.stringStarts (Expect.wantSome entry.Line "a line") "You gave 20 arrows" "the ledger"

              // A few left of them, and the single "Arrows" of a story from before #419.
              for left in [ 5; 1 ] do
                  let few = arrows (Evolve.fold armed [ QuantitySet(quiver.Item.Id, left) ])
                  Expect.equal (few.Lots, few.Barred) (0, Some "sold only 20 at a time") $"{left} left"
          }

          test "a stack is sold in part, joins the shelf, and can be bought back" {
              let sell =
                  { empty with
                      Sold = Map [ ItemId "crowbars", 3 ]
                      Coin = -3 }
              // "Crowbars" are sold at half of 2 gold each.
              let _, _, after = taken [] market hesper sell
              Expect.equal (holding after bram "Crowbars") 2 "two are kept"
              Expect.equal (holding after hesper "Crowbars") 3 "three are hers"

              let _, _, again =
                  taken
                      []
                      after
                      hesper
                      { sell with
                          Sold = Map [ ItemId "crowbars", 1 ]
                          Coin = -1 }

              Expect.equal (holding again hesper "Crowbars") 4 "the fourth joins them"
              let back = ItemId "crowbars-2"

              let _, _, bought =
                  taken
                      []
                      again
                      hesper
                      { empty with
                          Goods = Map [ back, 4 ]
                          Coin = 8 }

              Expect.equal (holding bought mira "Crowbars") 4 "bought back at her price"
          }

          test "worn armour comes off, and its wearer's Armour Class with it" {
              let mail = ItemId "bram-chain-mail"

              let _, _, after =
                  taken
                      []
                      market
                      hesper
                      { empty with
                          Sold = Map [ mail, 1 ]
                          Coin = -37 }

              Expect.isFalse (after.Characters[bram].Equipped.Contains mail) "off"

              Expect.equal
                  after.Characters[bram].ArmorClass
                  (Sheet.armorClass after after.Characters[bram])
                  "recomputed"

              Expect.isLessThan after.Characters[bram].ArmorClass market.Characters[bram].ArmorClass "lower"
          }

          test "a deal goes to its receiver: goods, the till's gold and the ledger; the dead carry nothing" {
              let deal =
                  { empty with
                      Receiver = bram
                      Sold = Map [ ItemId "garnet", 1 ]
                      Coin = -10 }

              let _, entry, after = taken [] market hesper deal
              Expect.equal (gold after bram - gold market bram, gold after mira - gold market mira) (10, 0) "to Bram"
              Expect.stringEnds (entry.Line |> Option.defaultValue "") "and Bram came away with 10 gold." "the ledger"

              let dead = Evolve.fold market [ LifeChanged(bram, Dead) ]

              Expect.isError
                  (offerWith
                      []
                      dead
                      hesper
                      { lanterns 1 with
                          Receiver = bram
                          Coin = 5 })
                  "a dead receiver"
          }

          test "the receiver pays first, then the others" {
              let deal =
                  { empty with
                      Receiver = bram
                      Stock = Map [ "potion of healing", 1 ]
                      Coin = 50 }

              let _, _, after = taken [] market hesper deal
              Expect.equal (gold after bram) 0 "all of the 4 gold"
              Expect.equal (gold after mira) (gold market mira - 46) "and the rest"
          }

          test "under her price: a roll by the best talker, once a day" {
              let deal = { lanterns 2 with Coin = 9 }
              Expect.equal (Trade.weigh (terms market hesper deal) 9) (Some(Trade.Hopeful 15)) "a tenth off"
              let answer, entry, after = taken [ 18 ] market hesper deal
              Expect.equal answer Trade.GaveWay "won"

              match entry.Roll with
              | Some(Checked(who, SkillCheck Persuasion, 15, _, true)) -> Expect.equal who mira "the best talker"
              | other -> failtest $"{other}"

              Expect.equal (holding after mira "Hooded Lantern") 2 "at 9 gold"

              Expect.isError
                  (offerWith
                      [ 18 ]
                      after
                      hesper
                      { empty with
                          Stock = Map [ "mirror", 2 ]
                          Coin = 9 })
                  "not again today"

              let answer, entry, lost = taken [ 2 ] market hesper deal
              Expect.equal (answer, entry.Line) (Trade.Unmoved, None) "lost: no deal"
              Expect.equal lost.Items market.Items "nothing changed hands"
              Expect.equal lost.Shops[hesper].Mood Plain "and she minds nothing"
              Expect.isOk (offerWith [] lost hesper { deal with Coin = 10 }) "her price stands"
              let tomorrow = Evolve.fold lost [ TimeAdvanced 1440 ]
              Expect.isOk (offerWith [ 18 ] tomorrow hesper deal) "and tomorrow is another day"
          }

          test "a lost cheeky offer and an insult cool her until the next day" {
              let deal = { lanterns 2 with Coin = 8 }
              Expect.equal (Trade.weigh (terms market hesper deal) 8) (Some(Trade.Cheeky 20)) "a fifth off"
              let answer, _, after = taken [ 5 ] market hesper deal
              Expect.equal answer Trade.Soured "lost"
              Expect.isTrue after.Shops[hesper].Mood.IsCool "cool"
              Expect.equal (terms after hesper deal).Firm (Some "marked prices only today") "no bargaining"

              let answer, entry, after = taken [] market hesper { deal with Coin = 7 }
              Expect.equal (answer, entry.Roll) (Trade.Insulted, None) "no roll"
              let tomorrow = Evolve.fold after [ TimeAdvanced 1440 ]
              Expect.equal (Trade.mood tomorrow tomorrow.Shops[hesper]) Plain "civil again"
              Expect.equal tomorrow.Characters[hesper].Attitude market.Characters[hesper].Attitude "never her attitude"
          }

          test "well over her price: she warms, and gear is then a tenth off" {
              let _, _, after =
                  taken
                      []
                      market
                      hesper
                      { empty with
                          Stock = Map [ "rope", 1 ]
                          Coin = 6 }

              Expect.equal after.Shops[hesper].Mood Warm "delighted"
              let warm = terms after hesper (lanterns 2)
              Expect.equal (warm.Kindness, warm.Fair) (1, 9) "a tenth"

              Expect.equal
                  (terms after hesper { empty with Stock = Map [ "rope", 2 ] }).Kindness
                  0
                  "not off cheap things"
          }

          test "too little gear is not bargained over" {
              let few =
                  { empty with
                      Stock = Map [ "rope", 3 ]
                      Coin = 2 }

              Expect.equal (Trade.weigh (terms market hesper few) 2) None "marked prices"
              Expect.isError (offerWith [ 20 ] market hesper few) "refused, and no insult"
          }

          test "her till runs short: she gives what she has, and that is no gift to her" {
              let deal =
                  { empty with
                      Sold = Map [ ItemId "plate-armor", 1 ]
                      Coin = -60 }

              let terms = terms market hesper deal
              Expect.equal (terms.Price, terms.Fair) (-750, -60) "half of 1500 is asked, 60 is there"
              let answer, _, after = taken [] market hesper deal
              Expect.equal answer Trade.Agreed "taken"
              Expect.equal (after.Shops[hesper].Till, after.Shops[hesper].Mood) (0, Plain) "and she is no warmer"
              Expect.isError (offerWith [] market hesper { deal with Coin = -61 }) "never more"
          } ]

let private barred =
    testList
        "what the counter refuses"
        [ test "what cannot be laid on it, and why" {
              let quest: Quest =
                  { Id = QuestId "letter"
                    Title = "The Harbour Letter"
                    Goal = "Bring it to the reeve"
                    Status = Active
                    Notes = [] }

              let world =
                  Evolve.fold
                      market
                      [ QuestStarted quest
                        make mira "Few Candles" Gear 1
                        make mira "Old Hesper's Harbour Letter" Gear 1
                        make mira "Osric's Dagger" Gear 1
                        make mira "Torches" Gear 7
                        make mira "Chest" Gear 1
                        make mira "Ring" Gear 1
                        ItemCreated
                            { Id = ItemId "coin-mould"
                              Name = "Coin Mould"
                              Kind = Gear
                              Description = ""
                              Holder = InContainer(ItemId "chest")
                              Quantity = 1
                              Tags = Set.empty } ]

              let why name =
                  Trade.pack world world.Characters[mira] |> List.find (fun good -> good.Item.Name = name) |> _.Barred

              Expect.equal (why "Harbour Letter") (Some "a quest needs it") "a quest's thing"
              Expect.equal (why "Old Hesper's Harbour Letter") (Some "a quest needs it") "whose it is may be left out"
              Expect.equal (why "Osric's Dagger") None "a plain thing is nobody's quest, whoever had it"
              Expect.equal (why "Torches") (Some "sold only 10 at a time") "less than a lot"
              Expect.equal (why "Chest") (Some "empty it first") "a full chest"
              Expect.equal (why "Coin Mould") None "and what is in it"
              Expect.equal (why "Ring") None "a word inside another is no quest's thing"

              let chest =
                  Evolve.fold
                      world
                      [ ItemTransferred(ItemId "chest", HeldBy hesper)
                        ShopSet(hesper, { shop with Goods = [ ItemId "chest" ] }) ]

              let onShelf = Trade.shelf chest hesper chest.Shops[hesper] |> List.head
              Expect.equal onShelf.Barred (Some "not empty, so not for sale") "nor does hers go with what is in it"

              Expect.isError
                  (offerWith
                      []
                      world
                      hesper
                      { empty with
                          Sold = Map [ ItemId "chest", 1 ] })
                  "refused"
          }

          test "a companion's own things are theirs" {
              let own =
                  { market.Characters[bram] with
                      Brought = Some(Set [ ItemId "crowbars" ]) }

              let theirs =
                  { market with
                      Characters = market.Characters.Add(bram, own) }

              let barredIn (world: World) who =
                  Trade.pack world world.Characters[who]
                  |> List.find (fun good -> good.Item.Name = "Crowbars")
                  |> _.Barred

              Expect.equal (barredIn theirs bram) (Some "it is Bram's own") "greyed out"
              let lent = Evolve.fold theirs [ ItemTransferred(ItemId "crowbars", HeldBy mira) ]
              Expect.equal (barredIn lent mira) (Some "it is Bram's own") "lent, it is still his"
              let left = Evolve.fold lent [ LifeChanged(bram, Dead) ]
              Expect.equal (barredIn left mira) None "the dead never leave with it"

              let torch = make bram "Torch" Gear 1
              let made = Evolve.fold market [ torch ]
              let id = made.Items.Values |> Seq.find (fun item -> item.Name = "Torch") |> _.Id

              let hers =
                  Evolve.fold
                      { made with
                          Characters =
                              made.Characters.Add(
                                  bram,
                                  { made.Characters[bram] with
                                      Brought = Some(Set [ id ]) }
                              ) }
                      [ ItemTransferred(id, HeldBy mira) ]

              let _, _, after =
                  taken
                      []
                      hers
                      hesper
                      { empty with
                          Stock = Map [ "torch", 1 ]
                          Coin = 1 }

              Expect.equal after.Items[id].Quantity 1 "what she buys does not join it"
          }

          test "a thing nobody knows the price of brings 1 gold for all of it" {
              let good =
                  Trade.pack market market.Characters[mira] |> List.find (fun good -> good.Item.Name = "Bone Whistle")

              Expect.equal (good.Lot, good.Lots, good.Given, good.Asked) (3, 1, 1, 1) "the whole stack"
          }

          test "what the trader keeps for themself is not for sale" {
              Expect.isError
                  (offerWith
                      []
                      market
                      hesper
                      { empty with
                          Goods = Map [ ItemId "hidden-ledger", 1 ]
                          Coin = 1 })
                  "private"
          }

          test "treasure is not sold for gear" {
              let ruby =
                  { empty with
                      Goods = Map [ ItemId "ruby", 1 ] }

              Expect.isError
                  (offerWith
                      []
                      market
                      hesper
                      { ruby with
                          Sold = Map [ ItemId "bram-chain-mail", 1 ]
                          Coin = -7 })
                  "gear"

              Expect.isOk
                  (offerWith
                      []
                      market
                      hesper
                      { ruby with
                          Sold = Map [ ItemId "garnet", 1 ]
                          Coin = 20 })
                  "gold and treasure"
          }

          test "nobody trades with someone who cannot or will not" {
              let refused world = Expect.isError (Trade.shopOf world hesper) "refused"
              let person change = Evolve.fold market [ change ]
              refused (person (AttitudeChanged(hesper, Hostile)))
              refused (person (CharacterMoved(hesper, LocationId "ledge-cave")))
              Expect.isError (Trade.shopOf market (CharacterId "old-tam")) "no shop"
              Expect.isError (offerWith [] market hesper empty) "nothing laid"
              Expect.isError (offerWith [] market hesper { lanterns 1 with Coin = 5000 }) "more than the purses hold"
              Expect.isError (offerWith [] market hesper { lanterns 3 with Coin = 15 }) "more than she has"
          } ]

/// What the party has, in gold: treasure at its worth, and gear at the most a trader could ever give for it (three
/// tenths over the price, for what is bargained over). No deal may raise it.
let private wealth (world: World) =
    Trade.party world
    |> List.sumBy (fun member' ->
        let goods =
            Trade.pack world member'
            |> List.sumBy (fun good -> float (good.Lots * good.Given) * (if good.Dear then 1.3 else 1.0))

        float member'.Purse + goods)

type private Told =
    { Base: World
      Entries: CounterEntry list }

let private worldOf told = told.Entries |> CounterEntry.standing |> List.collect _.Events |> Evolve.fold told.Base

/// One random thing a player may do: lay goods and offer any sum, take the last deal back, or let days go by.
let private act (random: Random) (told: Told) =
    let world = worldOf told
    let trader = if random.Next 2 = 0 then hesper else jorn

    let some goods =
        goods
        |> List.filter (fun (_, good: Trade.Good) -> good.Barred.IsNone && good.Lots > 0 && random.Next 4 = 0)
        |> List.map (fun (key, good: Trade.Good) -> key, random.Next(1, good.Lots + 1))
        |> Map.ofList

    let byItem = List.map (fun (good: Trade.Good) -> good.Item.Id, good)

    match random.Next 12 with
    | 0 ->
        { Base = Evolve.fold world [ TimeAdvanced(random.Next 2000) ]
          Entries = [] }
    | 1 ->
        match CounterEntry.lastDeal told.Entries with
        | Some last ->
            let before = worldOf { told with Entries = last.Before }

            { told with
                Entries = told.Entries @ [ Trade.takeBack before last ] }
        | None -> told
    | _ ->
        let deal =
            { Trade.Receiver = (if random.Next 2 = 0 then mira else bram)
              Trade.Stock = some (Trade.stock world.Shops[trader])
              Trade.Goods = some (Trade.shelf world trader world.Shops[trader] |> byItem)
              Trade.Sold = some (Trade.party world |> List.collect (Trade.pack world) |> byItem)
              Trade.Coin = 0 }

        match Trade.terms world trader deal with
        | Error _ -> told
        | Ok terms ->
            let least = terms.Offers |> List.head |> fst

            let coin =
                match random.Next 4 with
                | 0 -> terms.Fair
                | 1 -> terms.Fair + random.Next 12
                | _ -> random.Next(least - 1, terms.Fair + 1)

            // The die always falls well for the party.
            match Trade.offer (Rng.fixedRolls [ 20 ]) world trader { deal with Coin = coin } with
            | Ok(_, entry) ->
                { told with
                    Entries = told.Entries @ [ entry ] }
            | Error _ -> told

let private series =
    testList
        "series of deals"
        [ testProperty "no series of deals, days and deals taken back makes the party richer" (fun (seed: int) ->
              let random = Random seed

              [ 1..40 ]
              |> List.fold
                  (fun told _ ->
                      let next = act random told
                      let before, after = worldOf told, worldOf next
                      Expect.isEmpty (Invariants.check before after) "sound"

                      // Taking a deal back may only return what the deal cost.
                      if next.Entries |> List.tryLast |> Option.exists (fun entry -> not entry.TakesBack) then
                          Expect.isLessThanOrEqual (wealth after) (wealth before + 1e-6) "no richer"

                      next)
                  { Base = market; Entries = [] }
              |> ignore)

          testProperty "a deal taken back leaves the world as it was, but for a roll" (fun (seed: int) ->
              let random = Random seed

              let told = [ 1..6 ] |> List.fold (fun told _ -> act random told) { Base = market; Entries = [] }

              match CounterEntry.lastDeal told.Entries with
              | Some taken ->
                  let before = worldOf { told with Entries = taken.Before }

                  let after =
                      worldOf
                          { told with
                              Entries = told.Entries @ [ Trade.takeBack before taken ] }

                  // Every shop as it was, but for a bargaining roll of today: that stays made.
                  let current = worldOf told

                  let shops =
                      before.Shops
                      |> Map.map (fun trader shop ->
                          { shop with
                              Haggled = current.Shops[trader].Haggled })

                  Expect.equal after { before with Shops = shops } "as it was"
              | None -> ())

          test "a deal can be taken back after a later one was, and its bargaining roll stays made (#582)" {
              let told entries = { Base = market; Entries = entries }

              let takeLast entries =
                  let last = Expect.wantSome (CounterEntry.lastDeal entries) "a deal to take back"
                  entries @ [ Trade.takeBack (worldOf (told last.Before)) last ]

              let buys world trader dice deal = offerWith dice world trader deal |> Result.map snd |> Result.toOption

              let first =
                  Expect.wantSome
                      (buys
                          market
                          hesper
                          []
                          { empty with
                              Stock = Map [ "torch", 1 ]
                              Coin = 1 })
                      "bought"

              for trader in [ hesper; jorn ] do
                  let world = worldOf (told [ first ])
                  let fair = (terms world trader (lanterns 1)).Fair

                  let second =
                      Expect.wantSome (buys world trader [ 20 ] { lanterns 1 with Coin = fair - 1 }) "bargained for"

                  Expect.isSome second.Roll "with a roll"
                  let entries = [ first; second ] |> takeLast |> takeLast
                  let after = worldOf (told entries)
                  Expect.isSome after.Shops[trader].Haggled "the roll stays made"

                  Expect.equal
                      { after with
                          Shops =
                              after.Shops.Add(
                                  trader,
                                  { after.Shops[trader] with
                                      Haggled = None }
                              ) }
                      market
                      "and nothing else of either deal"

                  Expect.isNone (CounterEntry.lastDeal entries) "no more to take back"

              // A lost bargain, or an insult, is no deal taken back: what was before it stays.
              let lost =
                  Expect.wantSome
                      (let world = worldOf (told [ first ])
                       let fair = (terms world hesper (lanterns 1)).Fair
                       buys world hesper [ 1 ] { lanterns 1 with Coin = fair - 1 })
                      "answered"

              Expect.isNone (CounterEntry.lastDeal [ first; lost ]) "blocked, as before"
          }

          testProperty
              "a new shop has only priced goods, none dearer than twice what a till can hold"
              (fun (seed: uint64) ->
                  for wares in [ General; Smith; Apothecary; Inn ] do
                      let shop = Trade.openShop (Rng.seeded seed) market wares market.Characters[hesper]
                      Expect.isTrue (shop.Till >= 50 && shop.Till <= 100) "the till of levels 1 to 4"
                      Expect.isTrue (shop.Stock.Count >= 12) "something to look at"
                      Expect.isEmpty shop.Goods "nothing of their own"

                      for KeyValue(name, _) in shop.Stock do
                          let price = Expect.wantSome (Srd.listed name) name
                          Expect.isLessThanOrEqual price.Gold 200 name) ]

let private odds answers = answers |> List.map (List.map Map >> List.tryHead)

let private newShops =
    testList
        "who keeps a shop"
        [ test "a kind must be likelier than not in every order; anything else is nothing" {
              let smith = [ "SMITH", 0.9; "NOTHING", 0.1 ]
              Expect.equal (Trade.wares (odds [ [ smith ]; [ smith ] ])) (Some Smith) "both"
              Expect.equal (Trade.wares (odds [ [ smith ]; [ [ "INN", 0.9 ] ] ])) None "two kinds"
              Expect.equal (Trade.wares (odds [ [ smith ]; [ [ "SMITH", 0.5; "INN", 0.5 ] ] ])) None "unclear"
              Expect.equal (Trade.wares (odds [ [ smith ]; [] ])) None "no answer"
              Expect.equal (Trade.wares (odds [ [ [ "NOTHING", 1.0 ] ] ])) None "nothing"
              Expect.equal (Trade.wares []) None "not asked"
          }

          test "each person here is asked about once, and nobody hostile or in the party" {
              let world, _ = Fixture.apply Fixture.world [ Fixture.npc "Hesper Pell" None; Fixture.npc "Jorn" None ]

              let asked world = Trade.unasked [] world |> List.map _.Id
              let tam = CharacterId "old-tam"
              Expect.equal (asked world) [ hesper; jorn; tam ] "all are new"

              let answer who wares = Trade.answered (Rng.seeded 1UL) world world.Characters[who] wares

              let known = Evolve.fold world [ answer hesper (Some Inn); answer jorn None; answer tam None ]
              Expect.isEmpty (asked known) "a shop or none, both are known"
              Expect.isOk (Trade.shopOf known hesper) "she trades"
              Expect.isError (Trade.shopOf known jorn) "he does not"
              let angry = Evolve.fold world [ AttitudeChanged(jorn, Hostile) ]
              Expect.equal (asked angry) [ hesper; tam ] "nobody buys from an enemy"
          }

          test "no person, no shop: a thing called it, an animal, and the danger that the plan names" {
              let world, _ = Fixture.apply Fixture.world [ Fixture.npc "Hesper Pell" None; Fixture.npc "Jorn" None ]

              let with' who change (world: World) =
                  { world with
                      Characters = world.Characters.Add(who, change world.Characters[who]) }

              let keeps world =
                  let opened =
                      Evolve.fold world [ Trade.answered (Rng.seeded 1UL) world world.Characters[jorn] (Some General) ]

                  let isAsked = Trade.unasked [] world |> List.exists (fun person -> person.Id = jorn)
                  isAsked, opened.Shops.ContainsKey jorn, Result.isOk (Trade.shopOf opened jorn)

              Expect.equal (keeps world) (true, true, true) "a man"
              let none = false, false, false

              Expect.equal
                  (keeps (world |> with' jorn (fun one -> { one with Pronouns = Some Pronouns.It })))
                  none
                  "a fog"

              Expect.equal (keeps (world |> with' jorn (fun one -> { one with StatBlock = Some "goat" }))) none "a goat"

              let arc = Expect.wantOk (StoryArc.ofSpine world world.PartyLocation 0 ArcTests.spine) "an arc"
              let owner = Expect.wantSome arc.Acts.Head.Front.Owner "somebody is behind the first act"

              let boundTo who =
                  { arc with
                      Cast =
                          arc.Cast
                          |> List.map (fun entry ->
                              if entry.Key = owner then
                                  { entry with
                                      Bound = Some(EntityRef.Character who, 0) }
                              else
                                  entry) }

              Expect.equal (keeps { world with Arc = Some(boundTo jorn) }) none "the danger of the tale"

              Expect.equal
                  (keeps
                      { world with
                          Arc = Some(boundTo hesper) })
                  (true, true, true)
                  "somebody else is the danger"

              // The plan may name them after they have opened.
              let opened =
                  Evolve.fold world [ Trade.answered (Rng.seeded 1UL) world world.Characters[jorn] (Some General) ]

              let shut = { opened with Arc = Some(boundTo jorn) }
              Expect.isError (Trade.shopOf shut jorn) "their shop is shut"
              let paid = { opened.Shops[jorn] with Till = 99 }
              Expect.equal (Evolve.fold shut [ ShopSet(jorn, paid) ]).Shops[jorn] paid "coin paid to them is not lost"

              let over =
                  { boundTo jorn with
                      Acts = arc.Acts |> List.map (fun act -> { act with Ended = Some 9 }) }

              Expect.equal (keeps { world with Arc = Some over }) none "a danger of an act that is over"

              let beast =
                  { arc with
                      Cast =
                          arc.Cast
                          |> List.map (fun entry ->
                              if entry.Key = owner then
                                  { entry with
                                      Key = CastKey "c99"
                                      Kind = CastCreature
                                      Bound = Some(EntityRef.Character jorn, 0) }
                              else
                                  entry) }

              Expect.equal (keeps { world with Arc = Some beast }) none "a creature of the plan"
          }

          test "one piece of a kit's stack is named in the singular" {
              let sold count =
                  let world = Evolve.fold market [ make mira "Handaxes" (Weapon "handaxe") 4; ShopSet(hesper, shop) ]

                  let _, entry, _ =
                      taken
                          []
                          world
                          hesper
                          { empty with
                              Sold = Map [ ItemId "handaxes", count ]
                              Coin = -count }

                  entry.Line

              Expect.stringStarts (Expect.wantSome (sold 1) "one") "You gave a handaxe" "one"
              Expect.stringStarts (Expect.wantSome (sold 3) "three") "You gave 3 handaxes" "three"
          }

          test "a deal at the counter leaves the page's whole limit for the next answer" {
              // The deal lies on the page before; the next answer then gives all that a page may.
              let _, entry, _ =
                  taken
                      []
                      market
                      jorn
                      { empty with
                          Sold = Map [ ItemId "garnet", 1 ]
                          Coin = -5 }

              let page =
                  { ArcTests.blank with
                      Counter = Some [ entry ] }

              let after = Evolve.pageEvents page |> Evolve.fold market
              Expect.equal (gold after mira) (gold market mira + 5) "the next answer starts after the deal"

              let limit = (PageLimit.limits after).Page

              let refused cp =
                  PageLimit.over [ 0, ChangeGold(mira, cp), after ] (Evolve.fold after [ GoldChanged(mira, cp) ])

              Expect.isEmpty (refused limit) "the whole limit"
              Expect.isNonEmpty (refused (limit + 100)) "and no more"
          }

          test "what the table tells of a thing just bought is kept (#479)" {
              let _, entry, _ =
                  taken
                      []
                      market
                      jorn
                      { empty with
                          Stock = Map [ "hooded lantern", 1 ]
                          Coin = 20 }

              let lantern =
                  entry.Events
                  |> List.pick (function
                      | ItemCreated item -> Some item.Id
                      | _ -> None)

              let page =
                  { ArcTests.blank with
                      Counter = Some [ entry ]
                      Asides =
                          Some
                              [ { Question = "What does it look like?"
                                  Answer = "It has a crack in the glass."
                                  Requested = []
                                  Rejected = []
                                  Events =
                                    [ DescriptionUpdated(EntityRef.Item lantern, "It has a crack in the glass.") ] } ] }

              let after = Evolve.pageEvents page |> Evolve.fold market
              Expect.equal after.Items[lantern].Description "It has a crack in the glass." "its look"
          } ]

/// The Resolver's sale of these things to `trader` for `gold`, charged to the trader too, as play settles it: the ops after
/// the cap, applied by the rules, and the shop after them.
let private sellInWords won (world: World) (trader: CharacterId) (goods: Item list) (gold: int) =
    let seller (item: Item) = World.keeperOf world item |> Option.get
    let words = goods |> List.map (fun item -> $"I sell the {item.Name}.") |> String.concat " "

    let ops =
        (goods |> List.map (fun item -> TransferItem(item.Id, Destination(Id.character trader))))
        @ [ ChangeGold(seller goods.Head, gold); ChangeGold(trader, -gold) ]

    let sale = Sales.capped world won words ops |> Option.get
    let after, events, rejected = Decide.applyOps (Fixture.ctx [ 4 ]) world sale.Ops

    // Only the page's limit may refuse any of it.
    Expect.all rejected _.Op.IsChangeGold "the rules take the sale"
    let after = Evolve.fold after (Sales.shopAfter won after events sale)
    Expect.equal (Invariants.check world after) [] "the world stays sound"
    Expect.equal after.Characters[trader].Purse world.Characters[trader].Purse "the till pays, not the purse"
    sale, after

let private thing (world: World) (name: string) = world.Items.Values |> Seq.find (fun item -> item.Name = name)

let private inWords =
    testList
        "a sale in words to a shopkeeper pays what the counter pays"
        [ test "half the price, a treasure's worth, and never more than the till; a fair price stands" {
              let plate = thing market "Plate Armor"
              let crowbars = thing market "Crowbars"
              let garnet = thing market "Garnet"

              let brings world goods gold =
                  let sale, _ = sellInWords false world hesper goods gold

                  sale.Ops
                  |> List.sumBy (function
                      | ChangeGold(_, gold) -> gold
                      | _ -> 0)

              Expect.equal (brings market [ crowbars ] 40) 5 "five of 2 gold each, at half"
              Expect.equal (brings market [ garnet ] 90) 10 "its worth"
              Expect.equal (brings market [ garnet; crowbars ] 90) 15 "both"
              Expect.equal (brings market [ garnet ] 4) 4 "a lower price stands"
              Expect.equal (brings market [ plate ] 1500) 60 "all that is in the till"

              let rich = withShop (fun shop -> { shop with Till = 5000 }) market
              Expect.equal (brings rich [ plate ] 1500) 750 "half its price"
          }

          test "a won roll adds a fifth, as at the counter, and is the day's bargaining" {
              let rich = withShop (fun shop -> { shop with Till = 5000 }) market
              let plate = thing market "Plate Armor"
              let sale, after = sellInWords true rich hesper [ plate ] 1500
              Expect.contains sale.Ops (ChangeGold(bram, 900)) "750 and a fifth"

              let again =
                  terms
                      after
                      hesper
                      { empty with
                          Sold = Map [ (thing after "Crowbars").Id, 5 ] }

              Expect.isSome again.Firm "no more bargaining today"

              let cold =
                  withShop
                      (fun shop ->
                          { shop with
                              Haggled = after.Shops[hesper].Haggled })
                      rich

              let sale, _ = sellInWords true cold hesper [ plate ] 1500
              Expect.contains sale.Ops (ChangeGold(bram, 750)) "one bargain a day, here too"
              let sale, _ = sellInWords true rich hesper [ thing market "Garnet" ] 90
              Expect.contains sale.Ops (ChangeGold(mira, 10)) "a treasure is not bargained over"
          }

          test "the shop has the thing on its shelf and the gold out of its till" {
              let garnet = thing market "Garnet"
              let _, after = sellInWords false market hesper [ garnet ] 90
              Expect.equal after.Shops[hesper].Till 50 "60 less 10"
              Expect.contains (Trade.shelf after hesper after.Shops[hesper] |> List.map _.Item.Id) garnet.Id "for sale"
              Expect.equal after.Shops[jorn] market.Shops[jorn] "another shop is as it was"
          }

          test "a broken lot, or anything at an empty till, is not sold at all" {
              let few = Evolve.fold market [ make mira "Torches" Gear 3 ]
              let sale, after = sellInWords false few hesper [ thing few "Torches" ] 1
              Expect.isEmpty sale.Ops "neither the torches nor gold"
              Expect.hasLength sale.Changed 3 "the handover and both sums are dropped"
              Expect.stringContains sale.Told "Hesper Pell does not buy it" "told"
              Expect.equal after few "nothing has changed"

              let broke = withShop (fun shop -> { shop with Till = 0 }) market
              let sale, _ = sellInWords false broke hesper [ thing market "Garnet" ] 10
              Expect.isEmpty sale.Ops "no gold to buy with"
          }

          test "a companion's own thing is not sold in words either, and the rest of the sale goes on" {
              let garnet, crowbars = thing market "Garnet", thing market "Crowbars"

              let lent =
                  { market with
                      Characters =
                          market.Characters.Add(
                              bram,
                              { market.Characters[bram] with
                                  Brought = Some(Set.singleton garnet.Id) }
                          ) }

              let sale, after = sellInWords false lent hesper [ garnet; crowbars ] 90
              Expect.equal after.Items[garnet.Id].Holder (HeldBy mira) "it is still with Mira, who borrowed it"
              Expect.equal after.Items[crowbars.Id].Holder (HeldBy hesper) "the crowbars are sold"
              Expect.contains sale.Ops (ChangeGold(mira, 5)) "for their own price"
              Expect.stringContains sale.Told "does not buy the Garnet, which the party keeps" "told"
              let sale, _ = sellInWords false lent hesper [ garnet ] 10
              Expect.isEmpty sale.Ops "alone: no sale"
          }

          test "a thing no list prices brings what the story says, up to the till, and is not sold back for 1 gold" {
              let whistle = thing market "Bone Whistle"
              let sale, after = sellInWords false market hesper [ whistle ] 25
              Expect.contains sale.Ops (ChangeGold(mira, 25)) "the story's price"
              Expect.equal after.Shops[hesper].Till 35 "from the till"
              Expect.equal after.Shops[hesper].Goods market.Shops[hesper].Goods "not on the shelf"
              let sale, _ = sellInWords false market hesper [ whistle ] 500
              Expect.contains sale.Ops (ChangeGold(mira, 60)) "the till"
          }

          testProperty
              "no series of sales in words, buying in words and deals at the counter makes the party richer (mark 6)"
          <| fun (seed: int) ->
              let random = Random seed

              let listedThing (item: Item) =
                  item.Kind.IsTreasure || (Srd.listed item.Name).IsSome || item.Name = "Plate Armor"

              let byWords (told: Told) =
                  let world = worldOf told
                  let trader = if random.Next 2 = 0 then hesper else jorn

                  let mine =
                      Trade.party world
                      |> List.collect (Trade.pack world)
                      |> List.filter (fun good -> good.Barred.IsNone && listedThing good.Item)
                      |> List.map _.Item

                  let after =
                      if random.Next 3 = 0 || mine.IsEmpty then
                          // Bought in words, at the list price that `Rulings.fixPrices` sets.
                          let name, price = Srd.prices |> Seq.item (random.Next(Seq.length Srd.prices))
                          let quantity = random.Next(1, 2 * price.Lot + 1)
                          let cost = Srd.buyPrice quantity price

                          if cost > gold world mira then
                              world
                          else
                              let id = ItemId(Slug.unique (World.idTaken world) (Slug.ofName name))

                              Evolve.fold
                                  world
                                  [ ItemCreated
                                        { Id = id
                                          Name = name
                                          Kind = Gear
                                          Description = ""
                                          Holder = HeldBy mira
                                          Quantity = quantity
                                          Tags = Set.empty }
                                    GoldChanged(mira, -cost) ]
                      else
                          let goods = [ mine[random.Next mine.Length] ]
                          let _, after = sellInWords (random.Next 2 = 0) world trader goods (random.Next(1, 3000))
                          after

                  { Base = after; Entries = [] }

              [ 1..40 ]
              |> List.fold
                  (fun told _ ->
                      let next = if random.Next 2 = 0 then byWords told else act random told
                      let before, after = worldOf told, worldOf next

                      if next.Entries |> List.tryLast |> Option.forall (fun entry -> not entry.TakesBack) then
                          Expect.isLessThanOrEqual (wealth after) (wealth before + 1e-6) "no richer"

                      next)
                  { Base = market; Entries = [] }
              |> ignore ]

[<Tests>]
let tests = testList "the counter (#328)" [ offers; barred; series; newShops; inWords ]
