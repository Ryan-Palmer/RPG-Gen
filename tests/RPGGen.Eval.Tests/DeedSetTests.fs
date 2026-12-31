/// The deed sets and their score (docs/design/deed-turns.md, DeedSet), without a model.
module RPGGen.Eval.Tests.DeedSetTests

open System.IO
open Expecto
open RPGGen.Eval

let private load name = DeedSet.load (Path.Combine(Context.repoRoot, "evals", "deeds", name + ".json"))

[<Tests>]
let tests =
    testList
        "deed sets"
        [ test "both sets are whole" {
              for name, wanted, others, aside in [ "tune", 13, 20, 5; "blind", 49, 57, 15 ] do
                  let items = load name
                  Expect.isEmpty (DeedSet.problems items) name

                  Expect.equal
                      (items |> List.partition DeedSet.wanted |> fun (a, b) -> a.Length, b.Length)
                      (wanted, others)
                      name

                  Expect.equal
                      (items |> List.filter (fun item -> item.Act = "LAST" && item.Label = "ASIDE")).Length
                      aside
                      name
          }

          test "a line counts by most of its answers, and the last act's small deeds have their own count" {
              let line id act label wanted deeds : DeedSet.Outcome list =
                  deeds
                  |> List.mapi (fun index deed ->
                      { Id = id
                        Act = act
                        Label = label
                        Wanted = wanted
                        Repeat = index + 1
                        Deed = deed
                        Odds = [] })

              let summary =
                  DeedSet.summarise (
                      line "a" "LAST" "DEED" true [ Some true; Some true; Some false ]
                      @ line "b" "EARLIER" "ASIDE" true [ Some false; Some true; Some false ]
                      @ line "c" "LAST" "ASIDE" false [ Some true; Some true; Some true ]
                      @ line "d" "LAST" "OTHER" false [ None; Some false; Some false ]
                  )

              Expect.equal summary.Deeds (Stats.ratio 1 2) "mark 1a"
              Expect.equal summary.Wrong (Stats.ratio 1 2) "mark 1b"
              Expect.equal summary.LastAside (Stats.ratio 1 1) "mark 1c"
              Expect.equal (summary.Missed, summary.WrongIds) ([ "b EARLIER ASIDE" ], [ "c LAST ASIDE" ]) "ids"
              Expect.equal summary.Failed 1 "failed"
          } ]
