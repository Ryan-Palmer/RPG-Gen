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
              Expect.equal
                  (QuestionPrompts.moveOrders PartyMove.stillWords)
                  [ [ "YES"; "NO" ]; [ "NO"; "YES" ] ]
                  "YES/NO"

              Expect.equal
                  (QuestionPrompts.moveOrders made.WhereWords)
                  [ [ "ONE"; "TWO"; "NEW" ]; [ "NEW"; "TWO"; "ONE" ] ]
                  "places made, then NEW"
          }

          test "with somebody told to wait here, the still question asks about the others by name (#582)" {
              let question =
                  QuestionPrompts.stillHereQuestion "The Mill" [ "Mira"; "Bram" ] "We go." "They go." [ "NO"; "YES" ]

              Expect.stringContains
                  question
                  "is Mira or Bram still at The Mill?\nNO: Mira and Bram are somewhere"
                  "named"

              Expect.isFalse (question.Contains "member") "nobody else is meant"

              Expect.stringContains
                  (QuestionPrompts.goneQuestion "The Mill" [ "Mira"; "Bram" ] "We go." "They go." [ "PLANNED"; "GONE" ])
                  "\nMira and Bram are away from The Mill. Have they actually gone"
                  "nor does the next say that he is away"
          }

          test "the still question asks whether any member is still here, here being that place only (#188)" {
              let question = QuestionPrompts.stillHereQuestion "The Cliff Foot" [] "We go." "They go." [ "NO"; "YES" ]
              let lines = question.Split('\n')
              Expect.equal lines[0] "The party was at: The Cliff Foot" "the place first"
              Expect.equal lines[2] "What happened: They go." "the beat"

              Expect.equal
                  lines[3]
                  "The Cliff Foot means that place only. A building, room, boat, path or ledge beside it is somewhere else."
                  "here defined"

              Expect.equal
                  lines[4]
                  "At the end of this, is any member of the party still at The Cliff Foot?"
                  "the question"

              Expect.equal lines[5] "NO: every member is somewhere else" "order kept"
              Expect.equal lines[6] "YES: at least one member is still at The Cliff Foot" "YES second here"
              Expect.equal lines[7] "Answer with one word: NO, YES." "the words"

              Expect.stringContains
                  QuestionPrompts.moveRule
                  "even if they have not arrived anywhere yet"
                  "leaving, not arriving"
          }

          test "the gone question asks gone or only planned (#188)" {
              let question =
                  QuestionPrompts.goneQuestion "The Cliff Foot" [] "We go." "They go." [ "PLANNED"; "GONE" ]

              let lines = question.Split('\n')
              Expect.equal lines[0] "The party was at: The Cliff Foot" "the place first"

              Expect.equal
                  lines[3]
                  "Every member of the party is away from The Cliff Foot. Have they actually gone, or have they only planned, arranged or tried to go?"
                  "the question"

              Expect.equal lines[4] "PLANNED: they only planned, arranged, waited or tried" "order kept"
              Expect.equal lines[5] "GONE: they have set off or got there" "GONE second here"
              Expect.equal lines[6] "Answer with one word: PLANNED, GONE." "the words"
          }

          test "the second question names the places made" {
              let question =
                  QuestionPrompts.whereQuestion "The Cliff Foot" [] "We go." "They go." made [ "NEW"; "TWO"; "ONE" ]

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

              let odds = Llm.parseOdds PartyMove.stillWords reply |> Option.get
              Expect.floatClose Accuracy.medium odds["YES"] (exp -0.1) "YES alone"
              Expect.floatClose Accuracy.medium odds["NO"] (exp -2.5) "NO without the one-letter piece"
          }

          test "the new place's schema asks the sketch's five fields" {
              let schema = Schema.newPlace

              for field in [ "Name"; "Description"; "Visual"; "WayThere"; "WayBack" ] do
                  Expect.stringContains schema $"\"{field}\"" field
          } ]
