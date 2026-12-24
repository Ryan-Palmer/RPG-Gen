/// What is asked once about a new place (#349, PlaceStep), with a fake model.
module RPGGen.Engine.Tests.PlaceStepTests

open System.Threading.Tasks
open Expecto
open RPGGen.Core
open RPGGen.Engine

let private sure word = Some(Map [ word, 0.9 ])

let private made name tags =
    LocationCreated
        { Id = LocationId name
          Name = name
          Description = $"about {name}"
          Visual = ""
          Exits = []
          Tags = Set.ofList tags }

let private world events =
    { Evolve.fold Evolve.empty events with
        PartyLocation = LocationId "here" }

let private after ask world events =
    let last: Page =
        { NotebookPromptTests.blank 1 with
            Events = events }

    (PlaceStep.after ask world last).GetAwaiter().GetResult()

[<Tests>]
let tests =
    testList
        "what a new place is (#349)"
        [ test "the first two letters of each answer tell it from the others" {
              let starts = PlacePrompts.kindWords |> List.map (fun word -> word.Substring(0, 2))
              Expect.equal (List.distinct starts) starts "Llm.parseOdds reads the first piece"
          }

          test "both orders must agree, and a failed call gives no kind" {
              Expect.equal (PlaceStep.kind [ sure "UNDER"; sure "UNDER" ]) (Some PlaceKind.Under) "agreed"
              Expect.equal (PlaceStep.kind [ sure "UNDER"; sure "ROAD" ]) (Some PlaceKind.Other) "not agreed"
              Expect.isNone (PlaceStep.kind [ sure "UNDER"; None ]) "failed"
              Expect.isNone (PlaceStep.kind []) "not asked"
          }

          test "a ledge or a path that only leads under the ground is under the ground" {
              let under, water = Some PlaceKind.Under, Some PlaceKind.Water
              Expect.equal (PlaceStep.settle [ under ] PlaceKind.Height) PlaceKind.Under "a ledge on the stair"
              Expect.equal (PlaceStep.settle [ under; water ] PlaceKind.Height) PlaceKind.Height "a way to the shore"
              Expect.equal (PlaceStep.settle [ under; None ] PlaceKind.Road) PlaceKind.Road "one not known"
              Expect.equal (PlaceStep.settle [] PlaceKind.Road) PlaceKind.Road "no way"
              Expect.equal (PlaceStep.settle [ under ] PlaceKind.Water) PlaceKind.Water "a lake down there"

              let events = [ made "stair" []; made "ledge" [] ]

              let way =
                  ExitAdded(
                      LocationId "ledge",
                      { To = LocationId "stair"
                        Label = "up"
                        Tags = Set.empty }
                  )

              let ask _ _ (question: string) _ =
                  Task.FromResult(sure (if question.StartsWith "Place: ledge" then "HEIGHT" else "UNDER"))

              Expect.contains
                  (after ask (world (made "here" [] :: events @ [ way ])) events)
                  (KindJudged(LocationId "ledge", PlaceKind.Under))
                  "made on the same page as the stair"
          }

          test "the place the party is in and the new places are asked once, but no stop on the road" {
              let events = [ made "cave" []; made "stop" [ World.roadside ] ]
              let world = world (made "here" [] :: made "old" [] :: events)
              let ask _ _ _ _ = Task.FromResult(sure "UNDER")
              let judged = after ask world events

              Expect.equal
                  judged
                  [ KindJudged(LocationId "here", PlaceKind.Under); KindJudged(LocationId "cave", PlaceKind.Under) ]
                  "two places"

              Expect.isEmpty (after ask (Evolve.fold world judged) events) "not asked again"
              Expect.isEmpty (after (fun _ _ _ _ -> Task.FromResult None) world events) "no answer, no event"
          } ]
