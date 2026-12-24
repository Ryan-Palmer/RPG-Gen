/// The sets for what a person sells (#328): their counts, that they go through play's code, and the marks.
module RPGGen.Eval.Tests.ShopSetTests

open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let private items set = ShopSet.load (System.IO.Path.Combine(Context.repoRoot, "evals", "shops")) set

let private run (ask: ShopStep.Ask) = (ShopSet.run ask (items "blind") 1 ignore).GetAwaiter().GetResult()
let private always word : ShopStep.Ask = fun _ _ _ _ -> Task.FromResult(Some(Map [ word, 1.0 ]))

[<Tests>]
let tests =
    testList
        "shop sets"
        [ test "each set has the design's counts, known answers, and no person twice" {
              for set, each in [ "tune", 5; "blind", 10; "blind2", 10 ] do
                  Expect.equal
                      (items set |> List.countBy _.Sells |> Map)
                      (Map [ for word, wares in Trade.waresWords -> word, (if wares.IsSome then each else 4 * each) ])
                      set

              let all = [ "tune"; "blind"; "blind2" ] |> List.collect items
              Expect.equal (all |> List.distinctBy _.Id |> List.length) all.Length "ids"
              Expect.equal (all |> List.distinctBy _.Name |> List.length) all.Length "names"
          }

          test "one answer for everybody fails a mark" {
              let passed ask = ShopSet.marks (run ask) |> List.map _.Passed
              Expect.equal (passed (always "NOTHING")) [ false; true ] "nobody trades"
              Expect.equal (passed (always "SMITH")) [ true; false ] "everybody trades"
              Expect.equal (ShopSet.otherKind (run (always "SMITH")) |> List.length) 30 "of another kind"
              Expect.equal (passed (fun _ _ _ _ -> Task.FromResult None)) [ false; false ] "no model"
          } ]
