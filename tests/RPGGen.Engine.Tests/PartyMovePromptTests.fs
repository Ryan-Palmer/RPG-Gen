module RPGGen.Engine.Tests.PartyMovePromptTests

open Expecto
open RPGGen.Core
open RPGGen.Engine

let private shore: PartyMove.Question =
    { Here = LocationId "cliff-foot"
      Created = [] }

let private made: PartyMove.Question =
    { Here = LocationId "cliff-foot"
      Created = [ "ONE", "Old Ferry"; "TWO", "Pine Woods" ] }

[<Tests>]
let tests =
    testList
        "party-move prompts (#182)"
        [ test "two orders: as offered and reversed" {
              Expect.equal (Prompts.moveOrders shore) [ [ "STAY"; "NEW" ]; [ "NEW"; "STAY" ] ] "STAY/NEW"

              Expect.equal
                  (Prompts.moveOrders made)
                  [ [ "STAY"; "ONE"; "TWO" ]; [ "TWO"; "ONE"; "STAY" ] ]
                  "places made"
          }

          test "the question lists each word in the order asked and names the places" {
              let question = Prompts.moveQuestion "The Cliff Foot" "We go." "They go." made [ "TWO"; "ONE"; "STAY" ]

              let lines = question.Split('\n')
              Expect.equal lines[0] "The party was at: The Cliff Foot" "the place first"
              Expect.equal lines[4] "TWO: the whole party has gone into Pine Woods" "order kept"
              Expect.equal lines[6] "STAY: the party is still at The Cliff Foot" "STAY last here"
              Expect.equal lines[7] "Answer with one word: TWO, ONE, STAY." "the words"
          }

          test "the odds of each word are read apart (Llm.parseOdds)" {
              let reply =
                  """{"choices":[{"logprobs":{"content":[{"token":"NEW","top_logprobs":[{"token":"NEW","logprob":-0.1},{"token":"STAY","logprob":-2.5},{"token":"ST","logprob":-5.0}]}]}}]}"""

              let odds = Llm.parseOdds [ "STAY"; "NEW" ] reply |> Option.get
              Expect.floatClose Accuracy.medium odds["NEW"] (exp -0.1) "NEW alone"
              Expect.floatClose Accuracy.medium odds["STAY"] (exp -2.5 + exp -5.0) "STAY with its piece"
          }

          test "the new place's schema asks the sketch's five fields" {
              let schema = Schema.newPlace

              for field in [ "Name"; "Description"; "Visual"; "WayThere"; "WayBack" ] do
                  Expect.stringContains schema $"\"{field}\"" field
          } ]
