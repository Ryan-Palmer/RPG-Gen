module RPGGen.Core.Tests.SrdKeyTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private item category key : NewItem =
    { Name = "Thing"
      Description = ""
      Category = category
      SrdKey = key
      ValueCp = None
      Destination = Destination "here"
      Quantity = 1 }

let private madeAs (events: Event list) =
    events
    |> List.pick (function
        | CharacterCreated character -> character.StatBlock
        | _ -> None)

/// The Resolver's key enums (#184): the lists the schema offers, and how code reads what it writes.
[<Tests>]
let tests =
    testList
        "srd keys (#184)"
        [ test "the stat-block keys are every stat block's, once" {
              Expect.equal Srd.statBlockKeys (Srd.statBlocks |> List.map _.Key) "data order"
              Expect.equal (Srd.statBlockKeys |> List.distinct) Srd.statBlockKeys "no repeats"
              Expect.isFalse (Srd.statBlockKeys |> List.contains Srd.noKey) "none is not a key"
          }

          test "the item keys are weapons, armour and priced gear, once, and none is not one" {
              Expect.equal (Srd.itemKeys |> List.distinct) Srd.itemKeys "no repeats"
              Expect.isFalse (Srd.itemKeys |> List.contains Srd.noKey) "none is not a key"

              for weapon in Srd.weapons do
                  Expect.contains Srd.itemKeys weapon.Key weapon.Key

              for armour in Srd.armor do
                  Expect.contains Srd.itemKeys armour.Key armour.Key

              for key in [ "torch"; "rope"; "rations"; "hooded-lantern"; "backpack"; "iron-spikes"; "alchemist's-fire" ] do
                  Expect.contains Srd.gearKeys key key

              for key in [ "longsword"; "light-crossbow"; "chain-mail"; "shield" ] do
                  Expect.isFalse (Srd.gearKeys |> List.contains key) $"{key} is not gear"
          }

          test "every gear key reads back as its price, and iron spikes as a bundle" {
              for key in Srd.gearKeys do
                  Expect.isSome (Srd.priceOfKey key) key

              for key in Srd.itemKeys do
                  Expect.isSome (Srd.priceOfKey key) $"{key} has a price"

              Expect.equal (Srd.bundleOf "iron-spikes") 10 "ten to a bundle"
          }

          test "the keys the Resolver failed with in the #179 runs are in neither list" {
              for key in [ "null"; "thug"; "giant-crab"; "crossbow"; "commoner"; "none" ] do
                  Expect.isFalse (Srd.itemKeys |> List.contains key) $"item {key}"

              for key in [ "null"; "thug"; "giant-crab"; "none" ] do
                  Expect.isFalse (Srd.statBlockKeys |> List.contains key) $"stat block {key}"
          }

          test "none makes a commoner, as no key does" {
              let _, events = apply world [ npc "Fisher" (Some Srd.noKey) ]
              Expect.equal (madeAs events) Srd.commoner.Key "a commoner"
              let _, plain = apply world [ npc "Fisher" None ]
              Expect.equal (madeAs plain) Srd.commoner.Key "the same as None"
          }

          test "free strings in stored answers are still refused, as before" {
              for key in [ "null"; "thug"; "giant-crab" ] do
                  let result = Decide.decide (ctx [ 4 ]) world (npc "Stranger" (Some key))
                  Expect.isError result key

              Expect.isError
                  (Decide.decide (ctx [ 4 ]) world (CreateItem(item ItemCategory.Weapon (Some "crossbow"))))
                  "crossbow"
          }

          test "an item with none: gear and treasure are made; a weapon or armour still needs a key" {
              Expect.isOk (Decide.decide (ctx [ 4 ]) world (CreateItem(item ItemCategory.Gear (Some Srd.noKey)))) "gear"

              Expect.isOk
                  (Decide.decide (ctx [ 4 ]) world (CreateItem(item ItemCategory.Treasure (Some Srd.noKey))))
                  "treasure"

              Expect.isError
                  (Decide.decide (ctx [ 4 ]) world (CreateItem(item ItemCategory.Weapon (Some Srd.noKey))))
                  "weapon"

              Expect.isError
                  (Decide.decide (ctx [ 4 ]) world (CreateItem(item ItemCategory.Armor (Some Srd.noKey))))
                  "armour"

              Expect.isOk
                  (Decide.decide (ctx [ 4 ]) world (CreateItem(item ItemCategory.Weapon (Some "light-crossbow"))))
                  "a real key"
          }

          test "a bought thing keyed none is priced by its name" {
              let torches =
                  { item ItemCategory.Gear (Some Srd.noKey) with
                      Name = "Torch"
                      Destination = Destination "mira"
                      Quantity = 6 }

              let ops, _ =
                  Rulings.fixPrices
                      world
                      "Mira buys torches"
                      [ CreateItem torches; ChangeGold(CharacterId "mira", -100) ]

              Expect.equal ops [ CreateItem torches; ChangeGold(CharacterId "mira", -6) ] "6 torches at 1 CP"
          } ]
