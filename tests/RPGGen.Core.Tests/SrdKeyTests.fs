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

/// The Resolver's stat-block enum (#184): the list the schema offers, and how code reads what it writes.
[<Tests>]
let tests =
    testList
        "srd keys (#184)"
        [ test "the stat-block keys are every stat block's, once" {
              Expect.equal Srd.statBlockKeys (Srd.statBlocks |> List.map _.Key) "data order"
              Expect.equal (Srd.statBlockKeys |> List.distinct) Srd.statBlockKeys "no repeats"
              Expect.isFalse (Srd.statBlockKeys |> List.contains Srd.noKey) "none is not a key"
          }

          test "the keys the Resolver failed with in the #179 runs are not stat blocks" {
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
          } ]
