module RPGGen.Engine.Tests.PartyMovePromptTests

open Expecto
open RPGGen.Core
open RPGGen.Engine

let private question: PartyMove.Question =
    { Here = LocationId "cliff-foot"
      Walking = [ CharacterId "mira", "Mira"; CharacterId "bram", "Bram" ]
      Moved = None
      Places =
        PartyMove.withWords
            [ PartyMove.Made "Old Ferry", "Old Ferry"; PartyMove.Known(LocationId "pine-woods"), "Pine Woods" ]
      Apart = None }

let private here: Location =
    { Id = question.Here
      Name = "The Cliff Foot"
      Description = "A shingle beach."
      Visual = ""
      Exits = []
      Tags = Set.empty }

let private has (text: string) (line: string) = Expect.contains (text.Split '\n') line "the line"

[<Tests>]
let tests =
    testList
        "party-move prompts (#182, #391)"
        [ test "two orders: as offered and reversed" {
              Expect.equal
                  (QuestionPrompts.moveOrders PartyMove.stillWords)
                  [ [ "HERE"; "GONE" ]; [ "GONE"; "HERE" ] ]
                  "still there or gone"

              Expect.equal
                  (QuestionPrompts.moveOrders question.WhereWords)
                  [ [ "ONE"; "TWO"; "NEW" ]; [ "NEW"; "TWO"; "ONE" ] ]
                  "the places, then NEW"
          }

          test "the first question is about one hero, and shows the last pages and who was away" {
              let ask earlier away =
                  QuestionPrompts.stillHereQuestion
                      here
                      earlier
                      away
                      "We go."
                      "They go."
                      question
                      "Bram"
                      [ "GONE"; "HERE" ]

              let text = ask [] None
              has text "The notes have the heroes at: The Cliff Foot. A shingle beach."
              has text "What happened: They go."
              has text "At the end of what happened, is Bram still at The Cliff Foot?"
              has text "GONE: Bram is somewhere else, or on the way to somewhere else"
              has text "HERE: Bram is still there"
              Expect.stringEnds text "Answer with one word: GONE, HERE." "the words, order kept"
              Expect.isFalse (text.Contains "The pages before") "no page before"

              has text "Other places, not part of The Cliff Foot: Old Ferry, Pine Woods."

              let sent =
                  QuestionPrompts.stillHereQuestion
                      here
                      []
                      None
                      "x"
                      "x"
                      { question with
                          Moved = Some(LocationId "cave", "Cave") }
                      "Bram"
                      PartyMove.stillWords

              has sent "GONE: Bram is at Cave, on the way there, or somewhere else"
              has sent "Other places, not part of The Cliff Foot: Cave, Old Ferry, Pine Woods."

              let later = ask [ "They climbed."; "They found a cave." ] (Some "APART: x")
              has later "The pages before: They climbed. They found a cave."
              has later "APART: x"
          }

          test "the second question names the places" {
              let text =
                  QuestionPrompts.whereQuestion here [] None "We go." "They go." question "Bram" [ "NEW"; "TWO"; "ONE" ]

              has text "Where is Bram at the end of this? Not at The Cliff Foot any more."
              has text "NEW: somewhere else: on the way, or a place not named here"
              has text "TWO: in or at Pine Woods"
              Expect.stringEnds text "Answer with one word: NEW, TWO, ONE." "the words"

              let both =
                  QuestionPrompts.whereQuestion here [] None "x" "x" question "Mira and Bram" question.WhereWords

              has both "Where are Mira and Bram at the end of this? Not at The Cliff Foot any more."
          }

          test "the new place's schema asks the sketch's five fields" {
              let schema = Schema.newPlace

              for field in [ "Name"; "Description"; "Visual"; "WayThere"; "WayBack" ] do
                  Expect.stringContains schema $"\"{field}\"" field
          } ]
