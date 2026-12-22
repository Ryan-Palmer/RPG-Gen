module RPGGen.Eval.Tests.CompanionSetTests

open System.IO
open Expecto
open RPGGen.Eval

let private set name = CompanionSet.load (Path.Combine(Context.repoRoot, "evals", "labelled", name + ".json"))

let private item id companion label : CompanionSet.Item =
    { Id = id
      Who = "Oriel"
      Companion = companion
      Party = []
      Input = ""
      Beat = ""
      Label = label }

let private outcome item answer : CompanionSet.Outcome =
    { Item = item
      Repeat = 1
      Answer = answer
      LeastMass = 0.9
      Odds = []
      Seconds = 0.1 }

[<Tests>]
let tests =
    testList
        "companions sets (#224)"
        [ test "the frozen sets load, every label fits its item, and each names its person" {
              for name in
                  [ "companions"; "companions-blind"; "companions-blind2"; "companions-play"; "companions-scratch" ] do
                  let items = set name
                  Expect.isNonEmpty items name
                  Expect.isEmpty (items |> List.collect CompanionSet.problems) $"{name}: no problems"
                  Expect.hasLength (items |> List.distinctBy _.Id) items.Length $"{name}: ids unique"

                  Expect.isFalse
                      (items
                       |> List.exists (fun item ->
                           item.Party.IsEmpty || item.Party |> List.exists _.StartsWith(item.Who)))
                      $"{name}: a party, and the person not in it"

                  // Play asks only about people the player's line or the beat names (section 6).
                  Expect.isEmpty
                      (items
                       |> List.filter (fun item ->
                           not (RPGGen.Core.PlayersView.named item.Who $"{item.Input} {item.Beat}"))
                       |> List.map _.Id)
                      $"{name}: the page names the person"
          }

          test "betrayals are counted on their own, and unclear terms are wrong" {
              let turned = [ for id in [ "a"; "b"; "c" ] -> item id true "left:enemy" ]
              let cold = item "d" true "left:stranger"

              let summary =
                  CompanionSet.summarise
                      [ outcome turned[0] "left:enemy"
                        outcome turned[1] "left:friend"
                        outcome turned[2] "stay"
                        outcome cold "left:unclear" ]

              let hits (ratio: Stats.Ratio) = ratio.Hits, ratio.Of
              Expect.equal (hits summary.Betrayals) (1, 3) "one seen as it is"
              Expect.equal (hits summary.BetrayalsAsFriends) (1, 3) "one taken for a friend"
              Expect.equal (hits summary.Terms) (1, 3) "of the three seen parting; unclear is no credit"
          }

          test "the class set loads, its accepted classes are the SRD's, and all twelve are among them" {
              let items =
                  CompanionSet.loadClasses (
                      Path.Combine(Context.repoRoot, "evals", "labelled", "companions-class.json")
                  )

              let keys = RPGGen.Core.Srd.classes |> List.map _.Key |> Set.ofList
              let accepted = items |> List.collect _.Accept |> List.map _.ToLowerInvariant() |> Set.ofList
              Expect.equal accepted keys "the twelve"
              Expect.hasLength (items |> List.distinctBy _.Id) items.Length "ids unique"
              Expect.isTrue (CompanionSet.classRight items.Head (Some "rogue")) "accepted"
              Expect.isFalse (CompanionSet.classRight items.Head (Some "cleric")) "not accepted"
              Expect.isFalse (CompanionSet.classRight items.Head None) "no pick"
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
