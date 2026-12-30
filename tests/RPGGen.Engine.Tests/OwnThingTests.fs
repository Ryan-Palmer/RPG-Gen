/// #442: what the storyteller reads of an ordinary person's own thing: nothing before a fight, its name from then on.
module RPGGen.Engine.Tests.OwnThingTests

open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Engine.Tests.NotebookPromptTests

let private wenna = CharacterId "wenna-pike"

let private baker concept : NewCharacter =
    { Name = "Wenna Pike"
      Concept = concept
      Pronouns = Some Pronouns.She
      Visual = "a stout woman in a floury apron"
      Description = "She is setting out loaves."
      StatBlock = None
      Attitude = Hostile
      Place = Place "here"
      Carrying = [] }

/// Her line and the facts of the page that made her, then those of the page on which a fight with her begins.
let private told concept =
    let made = Samples.withSetup [ CreateCharacter(baker concept) ] { blank 1 with Events = setupEvents }

    let events = (Expect.wantOk made "she is made").Events |> List.skip setupEvents.Length
    let met = Evolve.fold world events
    let began, _ = Combat.ambush 7UL 2 met [ StartFight([ wenna ], false, "she sets on them") ]
    let after = Evolve.fold met began

    let line world' = (Slice.stateSlice world' []).Split '\n' |> Array.find _.Contains("- Wenna Pike [")
    let facts before after events = Slice.facts before after events |> String.concat "\n"
    (line met, facts world met events), (line after, facts met after began)

[<Tests>]
let tests =
    testList
        "an ordinary person's own thing, as told (#442)"
        [ test "nothing before the fight, then its name" {
              let (line, facts), (fighting, began) = told "a baker"
              Expect.isFalse (line.Contains "carrying") "empty hands, hostile or not"
              Expect.isFalse (facts.Contains "readies" || facts.Contains "Club") "no club in the facts"
              Expect.stringContains fighting "carrying Rolling Pin" "in her line"
              Expect.stringContains began "Wenna Pike fights with Rolling Pin" "in the facts"
          }

          test "bare hands are said, so that no weapon is made up" {
              let _, (fighting, began) = told "a stranger"
              Expect.isFalse (fighting.Contains "carrying") "nothing held"
              Expect.stringContains began "Wenna Pike fights with bare hands" "said"
          }

          test "what is in the bag that somebody carries is in their line" {
              let made name destination =
                  CreateItem
                      { Name = name
                        Description = name
                        Category = ItemCategory.Gear
                        SrdKey = None
                        Worth = None
                        Destination = Destination destination
                        Quantity = 1 }

              let page =
                  Samples.withSetup
                      [ CreateCharacter(baker "a baker")
                        made "Flour Sack" "wenna-pike"
                        made "Chapel Bell" "flour-sack" ]
                      { blank 1 with Events = setupEvents }

              let after = Evolve.fold world ((Expect.wantOk page "it is made").Events |> List.skip setupEvents.Length)
              let line = (Slice.stateSlice after []).Split '\n' |> Array.find _.Contains("- Wenna Pike [")

              Expect.stringContains
                  line
                  "carrying Flour Sack (in it: Chapel Bell [chapel-bell])"
                  "the bell is there to be taken"
          } ]
