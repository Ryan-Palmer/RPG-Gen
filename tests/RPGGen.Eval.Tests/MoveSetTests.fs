module RPGGen.Eval.Tests.MoveSetTests

open System.IO
open Expecto
open RPGGen.Eval

let private set name = MoveSet.load (Path.Combine(Context.repoRoot, "evals", "labelled", name + ".json"))

let private odds (pairs: (string * float) list) = Some(Map pairs)

[<Tests>]
let tests =
    testList
        "move sets (#182)"
        [ test "the frozen sets load, every label parses and every entered place was made" {
              for name in [ "moves"; "moves-blind"; "moves-confirm"; "moves-blind-2" ] do
                  let items = set name
                  Expect.isNonEmpty items name
                  Expect.isEmpty (items |> List.collect MoveSet.problems) $"{name}: no problems"

                  Expect.equal
                      (items |> List.map _.Id |> List.distinct |> List.length)
                      items.Length
                      $"{name}: ids unique"

              Expect.isNonEmpty (set "moves-probe") "the probe lines load"
          }

          test "a choice is scored against its label" {
              Expect.isTrue (MoveSet.right "stay" "STAY") "stay"
              Expect.isFalse (MoveSet.right "stay" "NEW") "a false move"
              Expect.isTrue (MoveSet.right "moved" "ENTER Fish Market") "moved: any destination"
              Expect.isFalse (MoveSet.right "moved" "STAY") "moved, stayed"
              Expect.isTrue (MoveSet.right "new" "NEW") "new"
              Expect.isFalse (MoveSet.right "new" "ENTER Old Ferry") "new, entered a place made"
              Expect.isTrue (MoveSet.right "enter:Old Ferry" "ENTER Old Ferry") "enter"
              Expect.isFalse (MoveSet.right "enter:Old Ferry" "NEW") "enter, went new"
              Expect.isTrue (MoveSet.leftRight "new" true) "left on a move"
              Expect.isTrue (MoveSet.leftRight "stay" false) "stayed on a stay"
          }

          test "an unknown label or an entered place not made is a problem" {
              let item: MoveSet.Item =
                  { Id = "x"
                    Here = "Cliff Foot"
                    Input = "We go."
                    Beat = "They go."
                    Created = [ "Old Ferry" ]
                    Label = "enter:Pine Woods" }

              Expect.isNonEmpty (MoveSet.problems item) "not made"
              Expect.isNonEmpty (MoveSet.problems { item with Label = "went" }) "unknown"
              Expect.isEmpty (MoveSet.problems { item with Label = "enter:Old Ferry" }) "fine"
              Expect.equal (MoveSet.question item).Created [ "ONE", "Old Ferry" ] "offered by its word"
          }

          test "order flips and the least mass are read from each order" {
              let words = [ "YES"; "NO" ]

              Expect.isTrue
                  (MoveSet.flipped words [ odds [ "YES", 0.6; "NO", 0.4 ]; odds [ "YES", 0.3; "NO", 0.7 ] ])
                  "flip"

              Expect.isFalse (MoveSet.flipped words [ odds [ "YES", 0.6 ]; odds [ "YES", 0.9 ] ]) "no flip"

              Expect.floatClose
                  Accuracy.medium
                  (MoveSet.leastMass words [ odds [ "YES", 0.6; "NO", 0.3 ]; odds [ "NO", 0.4 ] ])
                  0.4
                  "least"

              Expect.equal (MoveSet.leastMass words [ odds [ "YES", 0.9 ]; None ]) 0.0 "missing odds"
          } ]
