module RPGGen.Engine.Tests.NoMagicPromptTests

open Expecto
open RPGGen.Engine

[<Tests>]
let tests =
    testList
        "no-magic prompts (#129)"
        [ test "the rule carries the world's Magic line, or none" {
              Expect.equal
                  (QuestionPrompts.noMagicRule "rare, old and feared; folk charms work.")
                  "You help run a D&D storybook game. In this world, magic is rare, old and feared; folk charms work. You read one action and say whether a person could do it without magic."
                  "with a Magic line"

              Expect.equal
                  (QuestionPrompts.noMagicRule " ")
                  "You help run a D&D storybook game. You read one action and say whether a person could do it without magic."
                  "a world with no Magic line"
          }

          test "the question: the action, Ryan's words, each option in the order asked" {
              let question order =
                  QuestionPrompts.noMagicQuestion "Hilde lifts the cart." order |> fun text -> text.Split('\n')

              Expect.equal
                  (question [ "YES"; "NO" ])
                  [| "Action: Hilde lifts the cart."
                     "Can a person do this without magic?"
                     "YES: a person could do it without magic, even if it is hard or might fail"
                     "NO: only magic could do it"
                     "Answer with one word: YES, NO." |]
                  "YES first"

              let reversed = question [ "NO"; "YES" ]
              Expect.equal reversed[2] "NO: only magic could do it" "NO first"
              Expect.equal reversed[4] "Answer with one word: NO, YES." "the word list follows"
          } ]
