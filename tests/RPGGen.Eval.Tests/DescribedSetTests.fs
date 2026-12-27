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
                    "described-blind", [ "guarded", 10; "struck", 24; "talk", 10; "two", 6; "unlisted", 12 ]
                    "described-nobody", [ "nobody", 36 ] ] do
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
              let line id kind repeat asked blows : DescribedSet.Played =
                  { Id = id
                    Kind = kind
                    Shape = "plain"
                    Repeat = repeat
                    Blows = blows
                    Asked = asked
                    Failed = (if id = "b" then 1 else 0)
                    Acts = []
                    Error = None
                    Seconds = 0.1 }

              let blow meant byQuestion : DescribedSet.Blow =
                  { ByItsHero = true
                    At = "Clerk"
                    Meant = meant
                    ByQuestion = byQuestion }

              let right, byRules, wrong = blow true true, blow true false, blow false true

              let marks =
                  DescribedSet.marks
                      [ // Put in 2 of 3, landed in both.
                        line "a" "struck" 1 true [ right ]
                        line "a" "struck" 2 true [ right ]
                        line "a" "struck" 3 false [ byRules ]
                        // Put in all, landed in one.
                        line "b" "struck" 1 true [ right ]
                        line "b" "struck" 2 true []
                        line "b" "struck" 3 true [ { right with ByItsHero = false } ]
                        // Put in one only: not a line for N5.
                        line "c" "struck" 1 true [ right ]
                        line "c" "struck" 2 false [ byRules ]
                        line "c" "struck" 3 false [ byRules ]
                        line "d" "nobody" 1 true []
                        line "d" "nobody" 2 true [ wrong ]
                        line "e" "two" 1 false [ blow false false ]
                        // No answer: in no count.
                        { line "f" "nobody" 1 false [] with
                            Error = Some "no answer" } ]

              Expect.equal marks.WrongByQuestion [ "d nobody r2: Clerk" ] "N1 to N4"
              Expect.equal (marks.Landed.Hits, marks.Landed.Of) (1, 2) "N5"
              Expect.equal marks.FailedCalls 3 "N6"
              Expect.equal marks.Errors [ "f nobody r1" ] "errors"
              Expect.equal (marks.HarmlessAsked.Hits, marks.HarmlessAsked.Of) (1, 2) "put on a harmless line"
              Expect.equal marks.ByTheOtherHero [ "b struck r3: Clerk" ] "the other hero"
              Expect.equal marks.WrongByRules [ "e two r1: Clerk" ] "wrong by today's rules"
              Expect.equal marks.LandedByRules [ "c" ] "landed by today's rules"
          } ]
