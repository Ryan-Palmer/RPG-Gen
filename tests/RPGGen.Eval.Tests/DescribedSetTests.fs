/// The described-target sets (#478, DescribedSet), without a model.
module RPGGen.Eval.Tests.DescribedSetTests

open System.IO
open Expecto
open RPGGen.Eval

let private load name = DescribedSet.load (Path.Combine(Context.repoRoot, "evals", "labelled", name + ".json"))

[<Tests>]
let tests =
    testList
        "described targets (#478)"
        [ test "the sets load, with every hero and person in the scene and no struck one named" {
              for name, sizes in
                  [ "described-tune", [ "guarded", 14; "struck", 33; "talk", 11; "two", 9; "unlisted", 18 ]
                    "described-blind", [ "guarded", 10; "struck", 24; "talk", 10; "two", 6; "unlisted", 12 ] ] do
                  let scenes, items = load name
                  Expect.equal (items |> List.countBy _.Kind |> List.sort) sizes $"{name}: kinds"
                  Expect.equal (DescribedSet.problems (scenes, items)) [] $"{name}: problems"
          }

          test "a struck line that gives the name is a problem" {
              let scenes, items = load "described-tune"
              let struck = items |> List.find (fun item -> item.Kind = "struck")

              let naming =
                  { struck with
                      Input = $"{struck.Input} {struck.Who.Value}" }

              Expect.equal
                  (DescribedSet.problems (scenes, [ naming ]))
                  [ $"{struck.Id}: the line names the one struck" ]
                  "named"
          } ]
