/// The rest question where one of the party keeps watch (docs/design/night-watch.md).
module RPGGen.Engine.Tests.NightWatchTests

open Expecto
open RPGGen.Core
open RPGGen.Engine

let private saysWatch (input: string) =
    (QuestionPrompts.restQuestion input QuestionPrompts.restOrders.Head).Contains "while one keeps watch"

[<Tests>]
let tests =
    testList
        "a night with somebody on watch"
        [ test "the choices say that one may keep watch, where somebody lies down and somebody does not" {
              for input in
                  [ "Bram keeps watch through the night so that Mira can sleep."
                    "We take turns on watch until sunrise."
                    "I take first watch, you take second."
                    "We set a watch and turn in." ] do
                  Expect.isTrue (saysWatch input) input

              for input in
                  [ "We make camp for the night."
                    "Bram keeps watch while Mira searches the room."
                    "Bram keeps his watch while Mira nurses Elara through the night."
                    "Mira watches the road." ] do
                  Expect.isFalse (saysWatch input) input
          }

          test "lying down in plain words is asked about" {
              for input in [ "Time to bunk down. Bram watches first."; "We set a watch and turn in." ] do
                  Expect.isTrue (Mechanics.mayRest input) input

              Expect.isFalse (Mechanics.mayRest "Bram keeps watch while Mira searches the room.") "a guard alone is not"
          } ]
