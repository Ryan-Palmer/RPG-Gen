/// The road questions' sets (#348): their counts, that they go through play's code, and the marks.
module RPGGen.Eval.Tests.RoadSetTests

open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Eval

let private set = RoadSet.load (System.IO.Path.Combine(Context.repoRoot, "evals", "roads")) "blind"

let private items = RoadSet.asked set

let private marksOf odds =
    items |> List.map (fun item -> (RoadSet.ask odds 1 item).GetAwaiter().GetResult()) |> RoadSet.marks

let private passed marks = marks |> List.map (fun (mark: RoadSet.Mark) -> mark.Name.Substring(0, 2), mark.Passed)

[<Tests>]
let tests =
    testList
        "road sets"
        [ test "the blind set has the design's counts and one id an item" {
              let lengths = set |> List.countBy _.Length |> List.sort
              Expect.equal lengths [ "DAYS", 12; "ROAD", 12; "STEPS", 12; "WALK", 12 ] "twelve of each"
              Expect.equal (set |> List.countBy _.Rough |> Map.ofList |> Map.find (Some true)) 12 "rough"
              Expect.equal (items |> List.distinctBy (fun item -> item.Part, item.Id) |> List.length) items.Length "ids"
          }

          test "no odds: every way is a few steps" {
              let marks = marksOf (fun _ _ _ _ -> Task.FromResult None)

              Expect.equal (passed marks) [ "L1", false; "L2", true; "L3", false; "L4", false ] "the safe side"
          } ]
