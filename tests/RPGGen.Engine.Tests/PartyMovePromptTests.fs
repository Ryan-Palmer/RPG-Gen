module RPGGen.Engine.Tests.PartyMovePromptTests

open Expecto
open RPGGen.Core
open RPGGen.Engine

let private made: PartyMove.Question =
    { Here = LocationId "cliff-foot"
      Created = [ "ONE", "Old Ferry"; "TWO", "Pine Woods" ] }

[<Tests>]
let tests =
    testList
        "party-move prompts (#182)"
        [ test "two orders: as offered and reversed" {
              Expect.equal (Prompts.moveOrders PartyMove.leftWords) [ [ "YES"; "NO" ]; [ "NO"; "YES" ] ] "YES/NO"

              Expect.equal
                  (Prompts.moveOrders made.WhereWords)
                  [ [ "ONE"; "TWO"; "NEW" ]; [ "NEW"; "TWO"; "ONE" ] ]
                  "places made, then NEW"
          }

          test "the first question asks about leaving, each word in the order asked" {
              let question = Prompts.leftQuestion "The Cliff Foot" "We go." "They go." [ "NO"; "YES" ]
              let lines = question.Split('\n')
              Expect.equal lines[0] "The party was at: The Cliff Foot" "the place first"

              Expect.equal
                  lines[3]
                  "Going inside a building or room beside The Cliff Foot counts as leaving The Cliff Foot. So does setting off toward another place, or following someone or something toward it."
                  "entering next door and following toward a place count (#188)"

              Expect.equal lines[4] "By the end of this, has the whole party left The Cliff Foot?" "the question"
              Expect.equal lines[5] "NO: the party is still at The Cliff Foot" "order kept"
              Expect.equal lines[6] "YES: the whole party has left The Cliff Foot" "YES second here"
              Expect.equal lines[7] "Answer with one word: NO, YES." "the words"

              Expect.stringContains
                  Prompts.moveRule
                  "even if they have not arrived anywhere yet"
                  "leaving, not arriving"
          }

          test "the second question names the places made" {
              let question = Prompts.whereQuestion "The Cliff Foot" "We go." "They go." made [ "NEW"; "TWO"; "ONE" ]
              let lines = question.Split('\n')

              Expect.equal
                  lines[3]
                  "The whole party has left The Cliff Foot. Where is it at the end of this?"
                  "the question"

              Expect.equal
                  lines[4]
                  "Choose a place only if what happened says the party got there. If it is still on its way, choose NEW."
                  "on the way is NEW (#188)"

              Expect.equal lines[5] "NEW: somewhere else: on the way, or a place not named here" "NEW first here"
              Expect.equal lines[6] "TWO: in or at Pine Woods" "a place by its word"
              Expect.equal lines[8] "Answer with one word: NEW, TWO, ONE." "the words"
          }

          test "the odds of each word are read apart (Llm.parseOdds)" {
              let reply =
                  """{"choices":[{"logprobs":{"content":[{"token":"YES","top_logprobs":[{"token":"YES","logprob":-0.1},{"token":"NO","logprob":-2.5},{"token":"N","logprob":-5.0}]}]}}]}"""

              let odds = Llm.parseOdds PartyMove.leftWords reply |> Option.get
              Expect.floatClose Accuracy.medium odds["YES"] (exp -0.1) "YES alone"
              Expect.floatClose Accuracy.medium odds["NO"] (exp -2.5) "NO without the one-letter piece"
          }

          test "the new place's schema asks the sketch's five fields" {
              let schema = Schema.newPlace

              for field in [ "Name"; "Description"; "Visual"; "WayThere"; "WayBack" ] do
                  Expect.stringContains schema $"\"{field}\"" field
          } ]
