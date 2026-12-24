/// #435, did they all go (docs/design/on-the-way-cause.md): the question's words, and what its answers do. How well the model
/// answers it is the set's to measure (Eval AllThereCommand).
module RPGGen.Engine.Tests.AllThereTests

open Expecto
open RPGGen.Core
open RPGGen.Engine

let private gate: Location =
    { Id = LocationId "gate"
      Name = "The Gate"
      Description = "A broken arch."
      Visual = ""
      Exits = []
      Tags = Set.empty }

let private question =
    AllThere.question
        gate
        "The Hall"
        [ "The Shed"; "The Gate"; "The Hall"; "The Road" ]
        [ "Hilde"; "Pip" ]
        [ "They rested."; "They woke." ]
        "We go down."
        "Hilde goes down. Pip waits."

/// The mean share of GONE, as two orders that agree.
let private odds gone =
    let order = Some(Map [ AllThere.gone, gone; AllThere.still, 1.0 - gone ])
    [ order; order ]

[<Tests>]
let tests =
    testList
        "did they all go (#435)"
        [ test "the question as #391's third round asked it, word for word" {
              Expect.equal
                  (QuestionPrompts.allThereQuestion question "Pip" [ "GONE"; "HERE" ])
                  (String.concat
                      "\n"
                      [ "The notes have the heroes at: The Gate. A broken arch."
                        "The pages before: They rested. They woke."
                        "The player wrote: We go down."
                        "What happened: Hilde goes down. Pip waits."
                        "The Gate is that place and everything within a few steps of it. Another room, a building, a cave, a boat that has put off, the top of a cliff or a road is somewhere else."
                        "Other places, not part of The Gate: The Hall, The Shed, The Road."
                        "At the end of what happened, is Pip still at The Gate?"
                        "GONE: Pip is at The Hall, on the way there, or somewhere else"
                        "HERE: Pip is still there"
                        "Answer with one word: GONE, HERE." ])
                  "the words"
          }

          test "the event is held when one hero, or everybody, is still at the old place" {
              Expect.isTrue (AllThere.holds [ odds 0.95; odds 0.1 ]) "one stayed"
              Expect.isTrue (AllThere.holds [ odds 0.05; odds 0.1 ]) "nobody went"
              Expect.isFalse (AllThere.holds [ odds 0.95; odds 0.9 ]) "all went"
          }

          test "in doubt the event is told" {
              Expect.isFalse (AllThere.holds [ odds 0.1; odds 0.5 ]) "one hero is not settled"
              Expect.isFalse (AllThere.holds [ odds 0.1; [ None; None ] ]) "no odds"
              Expect.isFalse (AllThere.holds [ [] ]) "not answered"
              Expect.isFalse (AllThere.holds []) "nobody to ask about"
          } ]
