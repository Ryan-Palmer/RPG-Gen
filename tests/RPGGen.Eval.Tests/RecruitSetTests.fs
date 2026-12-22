module RPGGen.Eval.Tests.RecruitSetTests

open System.IO
open Expecto
open RPGGen.Core
open RPGGen.Eval

let private set name = RecruitSet.load (Path.Combine(Context.repoRoot, "evals", "labelled", name + ".json"))

let private count tier (items: RecruitSet.Item list) =
    items |> List.filter (fun item -> item.Label = Some tier) |> List.length

[<Tests>]
let tests =
    testList
        "recruit sets (#224)"
        [ test "the frozen sets load with the sizes the marks name" {
              for name, each in [ "recruit", 6; "recruit-blind", 12 ] do
                  let items = set name

                  Expect.equal
                      ([ Recruit.Eager; Recruit.Persuadable; Recruit.Unwilling ]
                       |> List.map (fun tier -> count tier items))
                      [ each; each; each ]
                      name

              let people = set "recruit-people"
              Expect.hasLength (people |> List.distinctBy _.Id) 60 "sixty people"
              Expect.isTrue (people |> List.forall _.Label.IsNone) "no labels"
          }

          test "an item is right only when every repeat is, and opposites are named" {
              match set "recruit" |> List.groupBy _.Label |> List.map (snd >> List.head) with
              | [ first; second; third ] ->
                  let labelled tier = [ first; second; third ] |> List.find (fun item -> item.Label = Some tier)

                  let eager, held = labelled Recruit.Eager, labelled Recruit.Unwilling

                  let summary =
                      RecruitSet.summarise
                          [ eager, Recruit.Eager
                            eager, Recruit.Persuadable
                            held, Recruit.Unwilling
                            held, Recruit.Eager ]

                  Expect.equal (summary.Right.Hits, summary.Right.Of) (0, 2) "each missed once"
                  Expect.equal summary.Opposite [ held.Id ] "only the one read the other way"
                  Expect.equal (summary.Eager.Hits, summary.Eager.Of) (2, 2) "ever eager"
              | _ -> failtest "three labels"
          } ]
