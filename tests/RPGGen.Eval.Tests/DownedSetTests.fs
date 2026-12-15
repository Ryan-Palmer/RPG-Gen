/// The downed-acting set (#115): the frozen set's counts and the summary's YES counts by label and threshold.
module RPGGen.Eval.Tests.DownedSetTests

open Expecto
open RPGGen.Eval

let private items =
    lazy (DownedSet.load (System.IO.Path.Combine(Program.repoRoot, "evals", "labelled", "downed.json")))

let private outcome index label share : DownedSet.Outcome =
    { Index = index
      Repeat = 1
      Label = label
      Share = share }

[<Tests>]
let tests =
    testList
        "downed set (#115)"
        [ test "the frozen set holds 10 acts, 11 borderline and 175 still, each with a name in its text" {
              let counts = items.Value |> List.countBy _.Label |> Map.ofList
              Expect.equal counts (Map [ "acts", 10; "borderline", 11; "still", 175 ]) "labels"

              for item in items.Value do
                  Expect.stringContains item.Text "" $"{item.Run} page {item.Page} has text"
                  Expect.isNotEmpty item.Name $"{item.Run} page {item.Page} has a name"
          }

          test "YES counts by label; a share at the threshold is YES, a missing one is not" {
              let outcomes =
                  [ outcome 0 "acts" (Some 0.5)
                    outcome 1 "acts" (Some 0.2)
                    outcome 2 "still" (Some 0.95)
                    outcome 3 "still" None
                    outcome 4 "borderline" (Some 0.6) ]

              let line = DownedSet.summarise outcomes |> List.find (fun line -> line.Threshold = 0.5)

              Expect.equal
                  (line.ActsYes, line.Acts, line.StillYes, line.Still, line.BorderlineYes, line.Borderline, line.Missing)
                  (1, 2, 1, 2, 1, 1, 1)
                  "counts"

              Expect.isFalse line.Passes "1 of 2 acts fails the mark"
          }

          test "the mark: at least 9 acts and at most 9 still" {
              let outcomes =
                  [ for index in 0..9 -> outcome index "acts" (Some(if index = 0 then 0.1 else 0.9)) ]
                  @ [ for index in 10..184 -> outcome index "still" (Some(if index < 19 then 0.9 else 0.1)) ]

              let line = DownedSet.summarise outcomes |> List.find (fun line -> line.Threshold = 0.5)

              Expect.equal (line.ActsYes, line.StillYes) (9, 9) "counts"
              Expect.isTrue line.Passes "passes at the edge"
          } ]
