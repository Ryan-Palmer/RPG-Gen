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
              Expect.equal Srd.commoner.Key "commoner" "the default person's block is in the data (#193)"
          }

          test "free strings in stored answers are still refused, as before" {
              for key in [ "null"; "thug"; "giant-crab" ] do
                  let result = Decide.decide (ctx [ 4 ]) world (npc "Stranger" (Some key))
                  Expect.isError result key

              Expect.isError
                  (Decide.decide (ctx [ 4 ]) world (CreateItem(item ItemCategory.Weapon (Some "crossbow"))))
                  "crossbow"
          }

          test "none in any case is no key, for a stat block and an item" {
              for key in [ "none"; "None"; " NONE " ] do
                  Expect.equal (Srd.chosen (Some key)) None key

              Expect.equal (Srd.chosen (Some "torch")) (Some "torch") "a key"
              Expect.equal (Srd.chosen None) None "no key"
              let _, events = apply world [ npc "Fisher" (Some "None") ]
              Expect.equal (madeAs events) Srd.commoner.Key "None makes a commoner"
          }

          test "an item keyed none is made as unkeyed gear, and a weapon keyed none is refused (#184)" {
              Expect.isOk (Decide.decide (ctx [ 4 ]) world (CreateItem(item ItemCategory.Gear (Some "none")))) "gear"

              Expect.isOk
                  (Decide.decide (ctx [ 4 ]) world (CreateItem(item ItemCategory.Treasure (Some "None"))))
                  "treasure"

              match Decide.decide (ctx [ 4 ]) world (CreateItem(item ItemCategory.Weapon (Some "none"))) with
              | Error messages ->
                  Expect.isTrue
                      (messages |> List.exists (fun message -> message.Contains "a weapon needs an SRD key"))
                      "the needs-a-key message"
              | Ok _ -> failtest "a weapon keyed none was made"
          } ]
