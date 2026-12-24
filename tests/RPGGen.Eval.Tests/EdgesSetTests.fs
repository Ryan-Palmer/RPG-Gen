/// The edge sets (#398) and their marks.
module RPGGen.Eval.Tests.EdgesSetTests

open System.IO
open Expecto
open RPGGen.Eval

let private load name = EdgesSet.load (Path.Combine(Context.repoRoot, "evals", "edges", name + ".json"))

[<Tests>]
let tests =
    testList
        "edge sets (#398)"
        [ test "both sets are whole: 40 seen, 60 blind with 15 of each label" {
              for name in [ "seen"; "blind" ] do
                  Expect.isEmpty (EdgesSet.problems (load name)) name

              Expect.equal (load "seen").Length 40 "seen"
              Expect.equal (load "blind" |> List.countBy _.Label |> List.map snd) [ 15; 15; 15; 15 ] "blind"
          }

          test "an unclear answer scores as play uses it, and an OTHER act that hinders is paid" {
              let outcome label answer : EdgesSet.Outcome =
                  { Item =
                      { Id = label
                        Actor = "Mira"
                        Foe = "Wolf"
                        Check = "Performance"
                        Intent = "acts"
                        Label = label }
                    Repeat = 1
                    Odds = []
                    Answer = answer
                    Given = answer |> Option.defaultValue "HINDER" }

              let marks =
                  EdgesSet.marks
                      [ outcome "HINDER" None
                        outcome "OTHER" None
                        outcome "OTHER" (Some "OTHER")
                        outcome "GIVEUP" (Some "GIVEUP") ]

              Expect.equal marks.Right 75.0 "three of four"
              Expect.equal marks.OtherPaid 50.0 "one of two"
              Expect.equal marks.Unclear 50.0 "two of four"
          } ]
