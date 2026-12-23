/// The place sets and their marks (#349, PlaceSet), without a model.
module RPGGen.Eval.Tests.PlaceSetTests

open System.IO
open Expecto
open RPGGen.Core
open RPGGen.Eval

[<Tests>]
let tests =
    testList
        "place sets (#349)"
        [ test "the sets load, each place has a kind, and no place is in both" {
              let load name = PlaceSet.load (Path.Combine(Context.repoRoot, "evals", "places", name + ".json"))
              let tuning, blind = load "kinds", load "kinds-blind"
              Expect.equal (tuning.Length, blind.Length) (87, 67) "sizes"
              Expect.isTrue (tuning @ blind |> List.forall (_.Kinds.IsEmpty >> not)) "kinds"
              let names = tuning @ blind |> List.map _.Name.ToLowerInvariant()
              Expect.equal (List.distinct names).Length names.Length "names"
          }

          test "the marks count the worst repeat, and a plain mark is not wrong" {
              let outcome id repeat wanted said : PlaceSet.Outcome =
                  { Id = id
                    Repeat = repeat
                    Wanted = wanted
                    Said = said
                    Odds = [] }

              let cave, inn = [ PlaceKind.Under ], [ PlaceKind.Building; PlaceKind.Town ]

              let outcomes =
                  [ outcome "a" 1 cave (Some PlaceKind.Under)
                    outcome "b" 1 inn (Some PlaceKind.Town)
                    outcome "a" 2 cave (Some PlaceKind.Wood)
                    outcome "b" 2 inn (Some PlaceKind.Other)
                    outcome "a" 3 cave None
                    outcome "b" 3 inn (Some PlaceKind.Under) ]

              Expect.equal (PlaceSet.marks outcomes |> List.map _.Found) [ "0 of 2"; "1 of 2"; "1" ] "found"
              Expect.equal (outcomes |> List.filter PlaceSet.underWrong |> List.length) 2 "both ways"
          } ]
