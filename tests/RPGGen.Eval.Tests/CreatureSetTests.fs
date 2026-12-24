/// The creature questions' sets (#406): their counts, their words, and the marks.
module RPGGen.Eval.Tests.CreatureSetTests

open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Eval

let private items = CreatureSet.load (System.IO.Path.Combine(Context.repoRoot, "evals", "creatures"))

let private marked (said: CreatureSet.Item -> string option) =
    items "tune"
    |> List.map (fun item ->
        { CreatureSet.Item = item
          CreatureSet.Repeat = 1
          CreatureSet.Said = said item
          CreatureSet.Odds = [ "kindcheck", Some Map.empty ]
          CreatureSet.Seconds = 0.1 })
    |> CreatureSet.marks
    |> List.map _.Passed

[<Tests>]
let tests =
    testList
        "creature sets"
        [ test "both halves have the design's counts, and no item is in both" {
              for set in [ "tune"; "blind" ] do
                  let count group = items set |> List.filter (fun item -> item.Group = group) |> List.length

                  Expect.equal
                      ([ "lacking"; "served"; "person"; "likeness"; "reach" ] |> List.map count)
                      [ 28; 20; 15; 12; 34 ]
                      set

                  Expect.isGreaterThanOrEqual (count "none") 10 set

              let all = items "tune" @ items "blind"
              Expect.equal (all |> List.distinctBy _.Id |> List.length) all.Length "ids"
              Expect.equal (all |> List.distinctBy (fun item -> item.Name, item.Look) |> List.length) all.Length "texts"

              let words = Creatures.all |> List.map _.Word |> Set.ofList
              Expect.isTrue (all |> List.forall (fun item -> item.Want |> List.forall words.Contains)) "known words"
          }

          test "the marks see each side: the wanted word, silence, and always a wolf" {
              Expect.equal (marked (fun item -> List.tryHead item.Want)) [ true; true; true; true; true; true ] "right"
              Expect.equal (marked (fun _ -> None)) [ true; false; true; true; true; false ] "silence changes nothing"

              Expect.equal
                  (marked (fun _ -> Some "wolf"))
                  [ true; false; false; false; false; false ]
                  "a wolf in every bush"
          }

          test "no odds: every block stays" {
              let outcomes =
                  (CreatureSet.run (fun _ _ _ _ -> Task.FromResult(None, 0.0)) (items "tune") 1 ignore)
                      .GetAwaiter()
                      .GetResult()

              Expect.isTrue (outcomes |> List.forall _.Said.IsNone) "nobody"
              Expect.isFalse (CreatureSet.marks outcomes).Head.Passed "and the run is not clean"
          } ]
