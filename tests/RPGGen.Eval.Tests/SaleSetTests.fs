/// The sale sets and their score (#274, SaleSet), without a model.
module RPGGen.Eval.Tests.SaleSetTests

open System.IO
open Expecto
open RPGGen.Eval

let private outcome id kind repeat turned : SaleSet.Outcome =
    { Id = id
      Kind = kind
      Shape = "plain"
      Repeat = repeat
      Asked = true
      Odds = []
      Turned = turned
      Seconds = 0.0 }

[<Tests>]
let tests =
    testList
        "sale sets (#274)"
        [ test "the sets load, with known kinds and ids used once" {
              for name, sizes in
                  [ "sale-tuning", [ "neither", 6; "pays", 33; "sale", 36 ]
                    "sale-blind", [ "neither", 20; "pays", 30; "sale", 30 ]
                    "sale-blind-2", [ "neither", 20; "pays", 30; "sale", 30 ]
                    "sale-coins", [ "neither", 10; "pays", 10; "sale", 10 ] ] do
                  let items = SaleSet.load (Path.Combine(Context.repoRoot, "evals", "labelled", name + ".json"))
                  Expect.equal (items |> List.countBy _.Kind |> List.sort) sizes $"{name}: kinds"
                  Expect.equal (items |> List.distinctBy _.Id |> List.length) items.Length $"{name}: ids"
          }

          test "a sale needs most of its repeats turned; a payment is wrong if any is" {
              let summary =
                  SaleSet.summarise
                      [ outcome "s1" "sale" 1 true
                        outcome "s1" "sale" 2 true
                        outcome "s1" "sale" 3 false
                        outcome "s2" "sale" 1 true
                        outcome "s2" "sale" 2 false
                        outcome "s2" "sale" 3 false
                        outcome "p1" "pays" 1 false
                        outcome "p1" "pays" 2 true
                        outcome "n1" "neither" 1 false ]

              Expect.equal (summary.SalesCaught.Hits, summary.SalesCaught.Of) (1, 2) "sales"
              Expect.equal (summary.PaymentsTurned.Hits, summary.PaymentsTurned.Of) (1, 1) "payments"
              Expect.equal (summary.NeitherTurned.Hits, summary.NeitherTurned.Of) (0, 1) "neither"
              Expect.equal summary.Wrong [ "s2"; "p1" ] "the wrong ids"
          } ]
