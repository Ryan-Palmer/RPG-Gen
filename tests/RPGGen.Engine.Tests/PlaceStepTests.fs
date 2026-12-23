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

let private after choose world events =
    let last: Page =
        { NotebookPromptTests.blank 1 with
            Events = events }

    (PlaceStep.after choose world last).GetAwaiter().GetResult()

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

          test "the place the party is in and the new places are asked once, but no stop on the road" {
              let events = [ made "cave" []; made "stop" [ World.roadside ] ]
              let world = world (made "here" [] :: made "old" [] :: events)
              let choose _ _ _ _ = Task.FromResult [ sure "UNDER"; sure "UNDER" ]
              let judged = after choose world events

              Expect.equal
                  judged
                  [ KindJudged(LocationId "here", PlaceKind.Under); KindJudged(LocationId "cave", PlaceKind.Under) ]
                  "two places"

              Expect.isEmpty (after choose (Evolve.fold world judged) events) "not asked again"
              Expect.isEmpty (after (fun _ _ _ _ -> Task.FromResult [ None ]) world events) "no answer, no event"
          } ]
