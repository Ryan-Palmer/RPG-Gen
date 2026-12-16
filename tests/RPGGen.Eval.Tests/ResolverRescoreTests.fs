/// `resolver-rescore` (#133): a saved Resolver answer scored again with this build's rules and drops.
module RPGGen.Eval.Tests.ResolverRescoreTests

open System.IO
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let private items =
    lazy (ResolverSet.load (Path.Combine(Program.repoRoot, "evals", "labelled", "resolver.json")))

/// The set's first item: Mira opens the iron chest with a forced 18, labelled create:item.
let private opened () = items.Value |> List.find (fun item -> item.Labels = [ "create:item" ] && item.Dice = [ 18 ])

let private silverware =
    Destination "iron-chest"
    |> fun destination ->
        CreateItem
            { Name = "Silverware"
              Description = "Tarnished silver spoons."
              Category = ItemCategory.Treasure
              SrdKey = None
              ValueCp = Some 50
              Destination = destination
              Quantity = 1 }

let private saved (item: ResolverSet.Item) (ops: Op list) (error: string option) : ResolverSet.Outcome =
    { Item = item
      Repeat = 1
      Beat = "Mira works the lock."
      Ops = ops
      FirstOps = []
      SlipDropped = []
      Rejected = 0
      Results = item.Labels |> List.map (fun label -> label, false)
      Seconds = 2.0
      MoveChecks = None
      MoveMade = None
      Error = error }

[<Tests>]
let tests =
    testList
        "resolver rescore"
        [ test "the tracked set's first item is the opened chest" {
              Expect.equal (opened ()).Fixture "compass-beach" "fixture"
          }

          test "a saved answer that creates the treasure scores create:item again" {
              let rescored = ResolverSet.rescore [ saved (opened ()) [ silverware ] None ]
              Expect.equal rescored.Head.Results [ "create:item", true ] "created"
              Expect.equal rescored.Head.Rejected 0 "nothing rejected"
          }

          test "a saved answer with no ops fails create:item" {
              let rescored = ResolverSet.rescore [ saved (opened ()) [] None ]
              Expect.equal rescored.Head.Results [ "create:item", false ] "nothing created"
          }

          test "an op the rules refuse is counted as rejected" {
              let hurtNobody = Damage(CharacterId "nobody", "a cut", Nuisance, Slashing)
              let rescored = ResolverSet.rescore [ saved (opened ()) [ silverware; hurtNobody ] None ]
              Expect.equal rescored.Head.Rejected 1 "no such character"
              Expect.equal rescored.Head.Results [ "create:item", true ] "the rest still applies"
          }

          test "an outcome with an error is kept as it was" {
              let failed = saved (opened ()) [ silverware ] (Some "timeout")
              Expect.equal (ResolverSet.rescore [ failed ]) [ failed ] "unchanged"
          } ]
