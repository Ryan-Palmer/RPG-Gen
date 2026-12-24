module RPGGen.Core.Tests.GoldPricesTests

open Expecto
open RPGGen.Core

/// What the SRD 5.2.1 prices below 1 GP, in copper for one piece.
let private belowOneGold =
    [ "club", 10
      "greatclub", 20
      "javelin", 50
      "quarterstaff", 20
      "dart", 5
      "sling", 10
      "basket", 40
      "blanket", 50
      "bucket", 5
      "candle", 1
      "flask", 2
      "ink pen", 2
      "jug", 2
      "ladder", 10
      "lamp", 50
      "oil", 10
      "paper", 20
      "parchment", 10
      "pole", 5
      "pouch", 50
      "rations", 50
      "sack", 1
      "signal whistle", 5
      "string", 10
      "tinderbox", 50
      "torch", 1
      "waterskin", 20
      "ale", 4
      "bread", 2
      "cheese", 10
      "wine", 20 ]

let private price name = Srd.listed name |> Option.defaultWith (fun () -> failtest $"{name} has no price")

[<Tests>]
let tests =
    testList
        "prices in whole gold (#329)"
        [ test "names are read as they were, and give a price and a lot" {
              Expect.equal (Srd.listed "Bundle of Torches") (Some { Gold = 1; Lot = 10 }) "a bundle word"
              Expect.equal (Srd.listed "a Potion of Healing") (Some { Gold = 50; Lot = 1 }) "an article"
              Expect.equal (Srd.listed "Days of Rations") None "only whole names"
              Expect.equal (Srd.listedKey "chain-mail") (Some { Gold = 75; Lot = 1 }) "a key"
              Expect.equal (Srd.listed "Weathered Nautical Supplies") None "not in the table"
          }

          test "each name is in the table once, at 1 gold or more" {
              Expect.hasLength (Srd.goldPrices |> List.distinctBy fst) Srd.goldPrices.Length "no name twice"

              for name, price in Srd.goldPrices do
                  Expect.isTrue (price.Gold >= 1 && price.Lot >= 1) name
          }

          test "a cheap thing costs 1 gold, and its lot is worth no more than that in the SRD" {
              for name, copper in belowOneGold do
                  Expect.equal (price name).Gold 1 name
                  Expect.isTrue ((price name).Lot * copper <= 100) $"{name}: a lot of {(price name).Lot}"
          }

          test "everything in a starting kit has a price" {
              let unpriced =
                  [ for entry in Srd.classes do
                        for thing in (Creation.kit entry.Key |> Option.get).Gear do
                            let found =
                                match thing.Kind with
                                | Weapon key
                                | Armor key -> Srd.listedKey key
                                | _ -> Srd.listed thing.Name

                            if found.IsNone then
                                thing.Name ]

              Expect.isEmpty unpriced "all twelve classes"
          }

          test "what a starting kit holds that is sold in lots is whole lots, and sells for at least 1 gold" {
              let sold =
                  [ for entry in Srd.classes do
                        for thing in (Creation.kit entry.Key |> Option.get).Gear do
                            let found =
                                match thing.Kind with
                                | Weapon key
                                | Armor key -> Srd.listedKey key
                                | _ -> Srd.listed thing.Name

                            match found with
                            | Some price when price.Lot > 1 ->
                                Expect.equal (thing.Count % price.Lot) 0 $"{entry.Key}: {thing.Name} in whole lots"
                                (entry.Key, thing.Name), Srd.salePrice thing.Count price
                            | _ -> () ]

              Expect.equal
                  (Map sold)
                  (Map
                      [ ("fighter", "Javelins"), 4
                        ("paladin", "Javelins"), 3
                        ("ranger", "Arrows"), 1
                        ("rogue", "Arrows"), 1 ])
                  "every such thing in the twelve kits (#419)"
          }

          test "buying is by whole lots, rounded up; selling is half, by whole lots, and at least 1 gold for each" {
              Expect.equal
                  ([ 1; 10; 11 ] |> List.map (fun count -> Srd.buyPrice count (price "torch")))
                  [ 1; 1; 2 ]
                  "torches"

              Expect.equal
                  ([ 1; 9; 10; 25 ] |> List.map (fun count -> Srd.salePrice count (price "torch")))
                  [ 0; 0; 1; 2 ]
                  "sold"

              Expect.equal (Srd.salePrice 1 (price "rope")) 1 "a rope is sold for what it cost"
              Expect.equal (Srd.salePrice 1 (price "hooded lantern")) 2 "half of 5, rounded down"
          }

          testProperty
              "bought at once or in parts and sold in any parts, nothing makes a profit"
              (fun (parts: FsCheck.PositiveInt list) ->
                  let parts = parts |> List.map _.Get
                  let count = List.sum parts

                  count = 0
                  || Srd.goldPrices
                     |> List.forall (fun (_, price) ->
                         let sold = parts |> List.sumBy (fun part -> Srd.salePrice part price)
                         sold <= Srd.salePrice count price && Srd.salePrice count price <= Srd.buyPrice count price)) ]
