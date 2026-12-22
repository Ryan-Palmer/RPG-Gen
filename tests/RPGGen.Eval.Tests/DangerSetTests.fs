/// The danger questions' sets (#286): their counts, that they go through play's code, and the marks.
module RPGGen.Eval.Tests.DangerSetTests

open System.Threading.Tasks
open Expecto
open RPGGen.Eval

let private items set =
    DangerSet.load (System.IO.Path.Combine(Context.repoRoot, "evals", "dangers")) set |> DangerSet.asked

let private run odds = (DangerSet.run odds (items "gate") 1 ignore).GetAwaiter().GetResult()

[<Tests>]
let tests =
    testList
        "danger sets"
        [ test "the gate has the design's counts and one id an item" {
              let count part want =
                  items "gate" |> List.filter (fun item -> item.Part = part && item.Want = want) |> List.length

              Expect.equal
                  [ for part in [ "clock"; "threat"; "answer" ] -> count part true, count part false ]
                  [ 15, 25; 15, 15; 15, 15 ]
                  "yes and no of each"

              Expect.equal
                  (items "gate" |> List.distinctBy (fun item -> item.Part, item.Id) |> List.length)
                  100
                  "no id twice"
          }

          test "always yes says a foe comes and a threat stands, and never strikes: the marks see each side" {
              let outcomes =
                  run (fun _ _ _ -> let yes = Some(Map [ "YES", 1.0; "NO", 0.0 ]) in Task.FromResult [ yes; yes ])

              Expect.equal
                  (DangerSet.marks outcomes |> List.map (fun mark -> mark.Name, mark.Passed))
                  [ "clock: a wrong yes, at most 1", false
                    "clock: a right yes, at least 12 in 15", true
                    "threat: a wrong yes, at most 1", false
                    "threat: a right yes, at least 12 in 15", true
                    "answer: a wrong yes, at most 1", true
                    "answer: a right yes, at least 12 in 15", false ]
                  "an answered danger never strikes"
          }

          test "no odds: nothing begins and nothing strikes" {
              let outcomes = run (fun _ _ _ -> Task.FromResult [ None; None ])
              Expect.isFalse (outcomes |> List.exists _.Said) "all no"
          } ]
