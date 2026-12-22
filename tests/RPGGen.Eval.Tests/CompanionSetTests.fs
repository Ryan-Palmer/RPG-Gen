module RPGGen.Eval.Tests.CompanionSetTests

open System.IO
open Expecto
open RPGGen.Eval

let private set name = CompanionSet.load (Path.Combine(Context.repoRoot, "evals", "labelled", name + ".json"))

let private item id companion label : CompanionSet.Item =
    { Id = id
      Who = "Oriel"
      Companion = companion
      Input = ""
      Beat = ""
      Label = label }

let private outcome item answer : CompanionSet.Outcome =
    { Item = item
      Repeat = 1
      Answer = answer
      LeastMass = 0.9
      Seconds = 0.1 }

[<Tests>]
let tests =
    testList
        "companions sets (#224)"
        [ test "the frozen sets load, every label fits its item, and each names its person" {
              for name in [ "companions"; "companions-blind"; "companions-play" ] do
                  let items = set name
                  Expect.isNonEmpty items name
                  Expect.isEmpty (items |> List.collect CompanionSet.problems) $"{name}: no problems"
                  Expect.hasLength (items |> List.distinctBy _.Id) items.Length $"{name}: ids unique"

                  // Play asks only about people the player's line or the beat names (section 6).
                  Expect.isEmpty
                      (items
                       |> List.filter (fun item ->
                           not (RPGGen.Core.PlayersView.named item.Who $"{item.Input} {item.Beat}"))
                       |> List.map _.Id)
                      $"{name}: the page names the person"
          }

          test "a label must fit whether they are a companion" {
              Expect.isNonEmpty (CompanionSet.problems (item "a" true "join")) "a companion cannot join"
              Expect.isNonEmpty (CompanionSet.problems (item "a" false "stay")) "nobody stays who never joined"
              Expect.isEmpty (CompanionSet.problems (item "a" true "left:enemy")) "fine"
          }

          test "an item counts once, by its worst repeat" {
              let joins, no = item "a" false "join", item "b" false "no"
              let friend, stay = item "c" true "left:friend", item "d" true "stay"

              let summary =
                  CompanionSet.summarise
                      [ outcome joins "join"
                        outcome joins "no"
                        outcome no "no"
                        outcome no "join"
                        outcome friend "left:enemy"
                        outcome stay "stay" ]

              let hits (ratio: Stats.Ratio) = ratio.Hits, ratio.Of
              Expect.equal (hits summary.Joins) (0, 1) "one repeat missed the joining"
              Expect.equal (hits summary.FalseJoins) (1, 1) "one repeat joined"
              Expect.equal (hits summary.Partings) (1, 1) "parted"
              Expect.equal (hits summary.Terms) (0, 1) "on the wrong terms"
              Expect.equal (hits summary.FalsePartings) (0, 1) "stayed"
              Expect.hasLength summary.Wrong 3 "the three wrong items are listed"
          } ]
