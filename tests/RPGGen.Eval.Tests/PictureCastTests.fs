/// The picture cast set (#183; docs/evals.md "Picture cast"): the frozen set loads and labels everyone outside the
/// standing party exactly once, the scoring rules, and the name match's numbers on the set (the baseline).
module RPGGen.Eval.Tests.PictureCastTests

open System.IO
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let private items =
    lazy (PictureCast.load (Path.Combine(Program.repoRoot, "evals", "labelled", "cast.json")))

let private stories =
    lazy (PictureCast.stories Program.repoRoot items.Value |> Result.defaultWith failwith)

let private caseOf (item: PictureCast.Item) = PictureCast.case stories.Value item |> Result.defaultWith failwith

let private choice (cast: Character list) : PictureCast.Choice =
    { Cast = cast
      Asked = true
      Answered = true
      Seconds = 0.1 }

[<Tests>]
let tests =
    testList
        "picture cast set"
        [ test "the set loads; every item labels everyone outside the standing party once" {
              let items = items.Value
              Expect.isEmpty (items |> List.collect (PictureCast.problems stories.Value)) "problems"
              Expect.equal (items |> List.filter (PictureCast.isTrap >> not) |> List.length) 127 "natural items"
              Expect.equal (items |> List.filter PictureCast.isTrap |> List.length) 8 "traps"
          }

          test "an unlabelled person or a label for someone absent is a problem" {
              let item = items.Value |> List.find (fun item -> item.Shown = Some [ "chapel-keeper" ])

              let unlabelled = { item with Shown = None }

              let stranger =
                  { item with
                      Absent = Some [ "nobody-here" ] }

              Expect.hasLength (PictureCast.problems stories.Value unlabelled) 1 "unlabelled"
              Expect.hasLength (PictureCast.problems stories.Value stranger) 1 "stranger"
          }

          test "Missed and Wrong count labelled people; Either is never counted" {
              let item =
                  items.Value
                  |> List.find (fun item -> item.Scenario = "bell-trouble" && item.Page = 12 && item.Source = "images")

              let case = caseOf item
              let person id = case.World.Characters[CharacterId id]
              let party = case.World.Party |> List.map (fun id -> case.World.Characters[id])

              let right = PictureCast.outcome case 1 (choice (party @ [ person "customs-official" ]))
              Expect.isTrue right.Right "the official alone is right"

              let wrong =
                  PictureCast.outcome case 1 (choice (party @ [ person "customs-official"; person "city-watchman" ]))

              Expect.equal wrong.Wrong [ "city-watchman" ] "the watchman is wrong"
              let missed = PictureCast.outcome case 1 (choice party)
              Expect.equal missed.Missed [ "customs-official" ] "the official is missed"

              let eitherItem = items.Value |> List.find (fun item -> item.Either = Some [ "shadow-skulker" ])
              let eitherCase = caseOf eitherItem
              let all = PictureCast.outcome eitherCase 1 (choice (Illustrate.outsideParty eitherCase.World))
              Expect.isTrue all.Right "casting an Either person is right"
          }

          test "flips count items whose verdict differs between repeats" {
              let case = caseOf (items.Value |> List.find (fun item -> item.Shown = Some [ "chapel-keeper" ]))
              let party = case.World.Party |> List.map (fun id -> case.World.Characters[id])
              let keeper = case.World.Characters[CharacterId "chapel-keeper"]

              let summary =
                  PictureCast.summarise
                      [ PictureCast.outcome case 1 (choice (party @ [ keeper ]))
                        PictureCast.outcome case 2 (choice party) ]

              Expect.equal summary.Flips 1 "one flip"
              Expect.equal summary.Repeats[1].Natural.Missed 1 "repeat 2 missed the keeper"
          }

          testTask "the name match on the set (the #183 baseline): natural 124 of 127, traps 0 of 8" {
              let cases = items.Value |> List.map caseOf
              let! outcomes = PictureCast.run PictureCast.byName cases 1
              let summary = PictureCast.summarise outcomes
              let repeat = summary.Repeats.Head
              Expect.equal (repeat.Natural.Right, repeat.Natural.Missed, repeat.Natural.Wrong) (124, 1, 2) "natural"
              Expect.equal (repeat.Traps.Right, repeat.Traps.Missed, repeat.Traps.Wrong) (0, 3, 6) "traps"
          } ]
