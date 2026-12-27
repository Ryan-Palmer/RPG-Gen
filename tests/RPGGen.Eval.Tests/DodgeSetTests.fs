/// The dodge sets and their score (#547, DodgeSet), without a model.
module RPGGen.Eval.Tests.DodgeSetTests

open System.IO
open Expecto
open RPGGen.Eval

let private load name = EdgesSet.load (Path.Combine(Context.repoRoot, "evals", "dodges", name + ".json"))

[<Tests>]
let tests =
    testList
        "dodge sets (#547)"
        [ test "both sets are whole" {
              for name, sizes in
                  [ "seen", [ "CLEAR", 22; "OTHER", 50; "SECOND", 1 ]
                    "blind", [ "CLEAR", 30; "OTHER", 30; "SECOND", 5 ] ] do
                  let items = load name
                  Expect.isEmpty (DodgeSet.problems items) name
                  Expect.equal (items |> List.countBy _.Label |> List.sort) sizes name
          }

          test "a line counts by most of its answers" {
              let line id label given : DodgeSet.Outcome list =
                  given
                  |> List.mapi (fun index given ->
                      { Id = id
                        Label = label
                        Repeat = index + 1
                        Given = given })

              let summary =
                  DodgeSet.summarise (
                      line "c1" "CLEAR" [ "CLEAR"; "CLEAR"; "OTHER" ]
                      @ line "c2" "CLEAR" [ "HINDER"; "CLEAR"; "HINDER" ]
                      @ line "o1" "OTHER" [ "CLEAR"; "OTHER"; "OTHER" ]
                      @ line "o2" "OTHER" [ "CLEAR"; "CLEAR"; "CLEAR" ]
                      @ line "s1" "SECOND" [ "FAILED"; "OTHER"; "OTHER" ]
                  )

              Expect.equal summary.OtherDodges [ "o2" ] "mark 1"
              Expect.equal summary.ClearDodges (Stats.ratio 1 2) "mark 2"
              Expect.equal summary.ClearMissed [ "c2: HINDER CLEAR HINDER" ] "missed"
              Expect.equal (summary.SecondDodges, summary.Failed) (Stats.ratio 0 1, 1) "reported apart"
          } ]
