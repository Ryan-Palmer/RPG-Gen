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
                  (QuestionPrompts.moveOrders question.WhoWords)
                  [ [ "ALL"; "ONE"; "TWO"; "NOBODY" ]; [ "NOBODY"; "TWO"; "ONE"; "ALL" ] ]
                  "who"

              Expect.equal
                  (QuestionPrompts.moveOrders question.WhereWords)
                  [ [ "ONE"; "TWO"; "NEW" ]; [ "NEW"; "TWO"; "ONE" ] ]
                  "the places, then NEW"
          }

          test "the first question names the place, what it is and each hero" {
              let order = [ "NOBODY"; "TWO"; "ONE"; "ALL" ]
              let text = QuestionPrompts.whoLeftQuestion here None "We go." "They go." question order

              has text "The heroes were at: The Cliff Foot. A shingle beach."
              has text "What happened: They go."
              has text "At the end of this, who has left The Cliff Foot?"
              has text "ALL: Mira and Bram have both left, even if they are still on the way"
              has text "ONE: only Mira has left; Bram is still there"
              has text "TWO: only Bram has left; Mira is still there"
              has text "NOBODY: Mira and Bram are both still there"
              Expect.stringEnds text "Answer with one word: NOBODY, TWO, ONE, ALL." "the words, order kept"
              Expect.isFalse (text.Contains "APART") "nobody was away"

              let away = QuestionPrompts.whoLeftQuestion here (Some "APART: x") "We go." "They go." question order
              has away "APART: x"
          }

          test "a party of three has SOME, one who can walk has two answers" {
              let ask (names: string list) =
                  let party =
                      { question with
                          Walking = names |> List.map (fun name -> CharacterId name, name) }

                  QuestionPrompts.whoLeftQuestion here None "x" "x" party party.WhoWords

              has (ask [ "Mira"; "Bram"; "Tam" ]) "SOME: more than one of them has left, and not all"
              has (ask [ "Mira"; "Bram"; "Tam" ]) "ONE: only Mira has left; Bram and Tam are still there"
              has (ask [ "Mira" ]) "ALL: Mira has left, even if still on the way"
              has (ask [ "Mira" ]) "Answer with one word: ALL, NOBODY."
          }

          test "the second question names the places" {
              let text =
                  QuestionPrompts.whereQuestion here None "We go." "They go." question "Bram" [ "NEW"; "TWO"; "ONE" ]

              has text "Where is Bram at the end of this? Not at The Cliff Foot any more."
              has text "NEW: somewhere else: on the way, or a place not named here"
              has text "TWO: in or at Pine Woods"
              Expect.stringEnds text "Answer with one word: NEW, TWO, ONE." "the words"

              let both = QuestionPrompts.whereQuestion here None "x" "x" question "Mira and Bram" question.WhereWords

              has both "Where are Mira and Bram at the end of this? Not at The Cliff Foot any more."
          }

          test "the new place's schema asks the sketch's five fields" {
              let schema = Schema.newPlace

              for field in [ "Name"; "Description"; "Visual"; "WayThere"; "WayBack" ] do
                  Expect.stringContains schema $"\"{field}\"" field
          } ]
