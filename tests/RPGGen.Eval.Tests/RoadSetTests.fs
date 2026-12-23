/// The road questions' sets (#348): their counts, that they go through play's code, and the marks.
module RPGGen.Eval.Tests.RoadSetTests

open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Eval

let private set = RoadSet.load (System.IO.Path.Combine(Context.repoRoot, "evals", "roads")) "blind"

let private items = RoadSet.asked set
let private marksOf odds = RoadSet.marks ((RoadSet.run odds items 1 ignore).GetAwaiter().GetResult())
let private passed marks = marks |> List.map (fun (mark: RoadSet.Mark) -> mark.Name.Substring(0, 2), mark.Passed)

[<Tests>]
let tests =
    testList
        "road sets"
        [ test "the blind set has the design's counts, one id an item, and only places that are listed" {
              let lengths = set.Lengths |> List.countBy _.Length |> List.sort
              Expect.equal lengths [ "DAYS", 12; "ROAD", 12; "STEPS", 12; "WALK", 12 ] "twelve of each"
              Expect.equal (set.Lengths |> List.countBy _.Rough |> Map.ofList |> Map.find (Some true)) 12 "rough"
              let goes, stays = set.Going |> List.partition _.Goes.IsSome
              Expect.equal (goes.Length, stays.Length) (24, 24) "going and staying"

              for item in goes do
                  Expect.contains (item.Places |> List.map _.Name) item.Goes.Value item.Id

              for item in set.Going do
                  Expect.isLessThanOrEqual item.Places.Length Road.placeWords.Length item.Id

              Expect.equal (items |> List.distinctBy (fun item -> item.Part, item.Id) |> List.length) items.Length "ids"
          }

          test "no odds: every way is a few steps and nobody is sent away" {
              let marks = marksOf (fun _ _ _ _ -> Task.FromResult None)

              Expect.equal
                  (passed marks)
                  [ "L1", false; "L2", true; "L3", false; "L4", false; "G1", false; "G2", true ]
                  "the safe side"
          }

          test "in doubt they stay: 0.7 for a place sends nobody" {
              let marks =
                  marksOf (fun _ _ _ words ->
                      Task.FromResult(
                          Some(Map [ for word in words -> word, (if word = words.Head then 0.7 else 0.05) ])
                      ))

              Expect.isTrue (marks |> List.find (fun mark -> mark.Name.StartsWith "G2")).Passed "nobody"
          } ]
