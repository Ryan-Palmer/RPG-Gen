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
          }
          test "the marks count what the question did, and today's rules beside it" {
              let alone id kind shape person meant minded sure : DescribedSet.Alone =
                  { Id = id
                    Kind = kind
                    Shape = shape
                    Person = person
                    Meant = meant
                    Minded = minded
                    Yes = [ Some 0.95; (if sure then Some 0.95 else None) ]
                    Sure = sure }

              let line id kind repeat blows : DescribedSet.Played =
                  { Id = id
                    Kind = kind
                    Shape = "plain"
                    Repeat = repeat
                    Blows =
                      [ for at, meant, settled in blows ->
                            { ByItsHero = true
                              At = at
                              Meant = meant
                              Settled = settled } ]
                    Nobody = false
                    Failed = 0
                    Acts = []
                    Error = None
                    Seconds = 0.1 }

              let byQuestion = DescribedSet.ByQuestion
              let notSure = DescribedSet.NotSure
              let byRules = DescribedSet.ByRules

              let marks =
                  DescribedSet.marks
                      [ alone "a" "struck" "group" "Porters" true false true
                        alone "a" "struck" "group" "Clerk" false false true
                        alone "b" "struck" "plain" "Clerk" true false false
                        alone "c" "guarded" "plain" "Clerk" false true true
                        alone "d" "unlisted" "sameword" "The Crows" false false true ]
                      [ // Asked in 2 of 3, landed in both.
                        line "a" "struck" 1 [ "Porters", true, byQuestion ]
                        line "a" "struck" 2 [ "Porters", true, byQuestion ]
                        line "a" "struck" 3 [ "Porters", true, byRules ]
                        // Asked in all, landed in one.
                        line "b" "struck" 1 [ "Clerk", true, byQuestion ]
                        line "b" "struck" 2 [ "Clerk", true, notSure ]
                        line "b" "struck" 3 [ "Clerk", true, notSure ]
                        // Asked in one only: not a line for D.
                        line "e" "struck" 1 [ "Clerk", true, byQuestion ]
                        line "e" "struck" 2 [ "Clerk", true, byRules ]
                        line "e" "struck" 3 [ "Clerk", true, byRules ]
                        line "c" "guarded" 1 [ "Clerk", false, byQuestion ]
                        line "d" "unlisted" 1 [ "The Crows", false, byRules ] ]

              Expect.equal marks.WrongByQuestion [ "c r1: Clerk" ] "A"
              Expect.equal marks.SureOfTheMinded [ "c: Clerk" ] "B"
              Expect.equal (marks.SureOfTheStruck.Hits, marks.SureOfTheStruck.Of) (1, 2) "C"
              Expect.equal (marks.Landed.Hits, marks.Landed.Of) (1, 2) "D"
              Expect.equal marks.FailedCalls 1 "E"
              Expect.equal marks.SureOfASameWord [ "d: The Crows" ] "F"
              Expect.equal marks.SureOfAnother [ "a: Clerk" ] "somebody else"
              Expect.equal marks.WrongByRules [ "d r1: The Crows" ] "by today's rules"
              Expect.equal marks.LandedByRules [ "e" ] "landed by today's rules"
          } ]
