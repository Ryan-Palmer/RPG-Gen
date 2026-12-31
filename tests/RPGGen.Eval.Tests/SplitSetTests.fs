/// The split sets and their score (SplitSet), without a model.
module RPGGen.Eval.Tests.SplitSetTests

open System.IO
open Expecto
open RPGGen.Eval

let private load name = SplitSet.load (Path.Combine(Context.repoRoot, "evals", "splits", name + ".json"))

[<Tests>]
let tests =
    testList
        "split sets"
        [ test "the tuning set is whole, and code asks about each line" {
              let items = load "tune"
              Expect.isEmpty (SplitSet.problems items) "sound"
              let blind = load "blind"
              Expect.isEmpty (SplitSet.problems blind) "the blind set"

              Expect.equal
                  (blind |> List.countBy _.Label |> List.sort)
                  [ "EVERY", 24; "NO", 26; "ONE", 10 ]
                  "its labels"

              let second = load "blind-2"
              Expect.isEmpty (SplitSet.problems second) "the second blind set"

              Expect.equal
                  (second |> List.countBy _.Label |> List.sort)
                  [ "EVERY", 24; "NO", 36; "ONE", 10 ]
                  "its labels"

              Expect.isEmpty (items |> List.filter (SplitSet.isAsked >> not) |> List.map _.Id) "asked"
          }

          test "one wrong pay-out counts; a right one needs most of the answers" {
              let line id label paid : SplitSet.Outcome list =
                  paid
                  |> List.mapi (fun index paid ->
                      { Id = id
                        Label = label
                        Repeat = index + 1
                        Odds = []
                        Paid = paid })

              let summary =
                  SplitSet.summarise (
                      line "e1" "EVERY" [ "EVERY"; "EVERY"; "NO" ]
                      @ line "e2" "EVERY" [ "NO"; "EVERY"; "NO" ]
                      @ line "o1" "ONE" [ "ONE"; "EVERY"; "ONE" ]
                      @ line "n1" "NO" [ "NO"; "NO"; "ONE" ]
                      @ line "n2" "NO" [ "NO"; "NO"; "NO" ]
                  )

              Expect.equal summary.Wrong [ "o1"; "n1" ] "mark 1"
              Expect.equal summary.Every (Stats.ratio 1 2) "mark 2"
              Expect.equal summary.One (Stats.ratio 1 1) "mark 3"
              Expect.equal summary.Missed [ "e2" ] "missed"
          } ]
