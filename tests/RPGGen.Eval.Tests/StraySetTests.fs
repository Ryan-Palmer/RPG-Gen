module RPGGen.Eval.Tests.StraySetTests

open System.IO
open Expecto
open RPGGen.Core
open RPGGen.Eval

let private folder = Path.Combine(Context.repoRoot, "evals", "labelled")
let private set name = StraySet.load (Path.Combine(folder, name + ".json"))

[<Tests>]
let tests =
    testList
        "strays (#319)"
        [ test "the sets load with the sizes the marks name, and play would ask about each" {
              for name, animals, people in [ "strays", 10, 5; "strays-blind", 20, 10 ] do
                  let items = set name
                  Expect.hasLength (items |> List.filter _.Animal) animals name
                  Expect.hasLength (items |> List.filter (_.Animal >> not)) people name

                  for item in items do
                      Expect.isTrue (CompanionCheck.mayBeStray item.Person) item.Id
                      Expect.equal item.Animal (not item.Blocks.IsEmpty) $"{item.Id}: blocks for an animal alone"

              Expect.hasLength (StraySet.people folder) 113 "all but the mouse"
          }

          test "an animal counts by its worst repeat, and a person ever read as one is false" {
              let items = set "strays"
              let animal = items |> List.find _.Animal
              let person = items |> List.find (_.Animal >> not)

              let right: StraySet.Read =
                  { Animal = true
                    Block = Some animal.Blocks.Head }

              let summary =
                  StraySet.summarise
                      [ animal, right
                        animal, { right with Block = None }
                        person, { Animal = false; Block = None }
                        person, { Animal = true; Block = None } ]

              Expect.equal (summary.Animals.Hits, summary.Animals.Of) (1, 1) "an animal both times"
              Expect.equal (summary.Blocks.Hits, summary.Blocks.Of) (0, 1) "no block once"
              Expect.equal (summary.FalseAnimals.Hits, summary.FalseAnimals.Of) (1, 1) "once is enough"
          } ]
