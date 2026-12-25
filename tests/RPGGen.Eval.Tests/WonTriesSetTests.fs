/// The won-tries sets (#400) and their marks.
module RPGGen.Eval.Tests.WonTriesSetTests

open System.IO
open Expecto
open RPGGen.Eval

let private load name = WonTriesSet.load (Path.Combine(Context.repoRoot, "evals", "won-tries", name + ".json"))

let private item labels : WonTriesSet.Item =
    { Id = "one"
      Actor = "Mira"
      Rolled = "Medicine"
      Intent = "acts"
      Offers = [ "BREATH"; "BESIDE Bram" ]
      Labels = labels }

[<Tests>]
let tests =
    testList
        "won-tries sets (#400)"
        [ test "both sets are whole: 40 for tuning, 60 blind" {
              for name, size in [ "tune", 40; "blind", 60 ] do
                  Expect.isEmpty (WonTriesSet.problems (load name)) name
                  Expect.equal (load name).Length size name
          }

          test "a label must be offered, and an offer must be a gain" {
              Expect.isEmpty (WonTriesSet.problems [ item [ "BESIDE Bram" ] ]) "sound"
              Expect.hasLength (WonTriesSet.problems [ item [ "BESIDE Pip" ] ]) 1 "not offered"

              Expect.hasLength
                  (WonTriesSet.problems
                      [ { item [ "OTHER" ] with
                            Offers = [ "GOLD" ] } ])
                  1
                  "no such gain"
          }

          test "either label is right, and an OTHER act with a gain is counted" {
              let outcome labels given : WonTriesSet.Outcome =
                  { Item = item labels
                    Repeat = 1
                    Odds = []
                    Given = given }

              let marks =
                  WonTriesSet.marks
                      [ outcome [ "BREATH"; "BESIDE Bram" ] "BESIDE Bram"
                        outcome [ "BREATH" ] "OTHER"
                        outcome [ "OTHER" ] "OTHER"
                        outcome [ "OTHER" ] "BREATH" ]

              Expect.equal marks.Right 50.0 "two of four"
              Expect.equal marks.OtherPaid 50.0 "one of two"
          } ]
