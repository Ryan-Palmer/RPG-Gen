/// The time that the player's own words give an act (#587).
module RPGGen.Core.Tests.TimeToldTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private at hour =
    { world with
        Clock = GameTime(3 * 1440 + hour * 60) }

let private minutes hour input rested isStopped time =
    TimeTold.pageTime (at hour) input rested isStopped [] time
    |> List.sumBy (function
        | TimeAdvanced count -> count
        | _ -> 0)

[<Tests>]
let tests =
    testList
        "the time the words give (#587)"
        [ test "a short rest lasts the hours that the words name" {
              for input, extra in
                  [ "We sleep for four hours and walk on in the dark.", 180
                    "Mira naps two hours", 60
                    "We take 3 hours of rest by the fire", 120
                    "They camp here for five hours, then go on", 240
                    "We get six hours' sleep", 300
                    // The hour that a short rest always has.
                    "We take a short rest.", 0
                    "We rest for an hour", 0
                    "We walk for three hours. Then we rest.", 0
                    "We sleep for eight hours", 0
                    "We rest, and in two hours the tide turns", 0 ] do
                  Expect.equal (minutes 20 input (Some ShortRest) false (Minutes 5)) extra input

              Expect.equal
                  (minutes 20 "We sleep for four hours" (Some LongRest) false (Minutes 5))
                  0
                  "a night has its own"
          }

          test "an act through the night lasts until the morning" {
              for input in
                  [ "We walk on through the night and don't stop."
                    "We keep watch all night."
                    "They ride straight through the night"
                    "Bram sits by her bed until dawn"
                    "We wait on the wall till first light" ] do
                  Expect.equal (minutes 20 input None false (Minutes 15)) 600 input

              Expect.equal (minutes 2 "We walk until dawn" None false (Hours 1)) 240 "from two in the morning"
              Expect.equal (minutes 20 "We walk all night" None false (Hours 11)) 660 "the page says more"
          }

          test "nothing lasts the night when it is stopped, by day, or in words that only speak of it" {
              Expect.equal (minutes 20 "We walk on through the night" None true (Minutes 15)) 15 "a foe"
              Expect.equal (minutes 9 "We walk all night" None false (Minutes 15)) 15 "in the morning"

              for input in
                  [ "Has he been here all night?"
                    "Mira asks where he was until dawn"
                    "We tell the reeve that we walked all night"
                    "If we wait until morning, will he come"
                    "We don't wait until morning."
                    "We look at the night sky" ] do
                  Expect.equal (minutes 20 input None false (Minutes 15)) 15 input
          }

          test "a walk over a measured way takes its miles, less in a hurry" {
              let cave = LocationId "ledge-cave"

              let far =
                  { at 10 with
                      Ways =
                          [ { One = world.PartyLocation
                              Other = cave
                              Miles = 6
                              Terrain = Terrain.Open } ] }

              let walk input ops time =
                  TimeTold.pageTime far input None false ops time
                  |> List.sumBy (function
                      | TimeAdvanced count -> count
                      | _ -> 0)

              for input, expected in
                  [ "We go to the cave", 120
                    "We walk over to the cave.", 120
                    "We hurry to the cave as fast as we can", 90
                    "They run most of the way to the cave", 90
                    "Quickly, to the cave!", 90 ] do
                  Expect.equal (walk input [ MoveParty cave ] (Minutes 15)) expected input

              Expect.equal (walk "We go to the cave" [ MoveParty cave ] (Hours 4)) 120 "a guess too long"

              for input in
                  [ "We walk to the cave and wait there a while"; "To the cave, searching the ditch on the way" ] do
                  Expect.equal (walk input [ MoveParty cave ] (Hours 3)) 180 input
                  Expect.equal (walk input [ MoveParty cave ] (Minutes 15)) 120 input


              Expect.equal
                  (walk "We hurry" [ MoveParty cave; MoveParty world.PartyLocation ] (Minutes 15))
                  15
                  "back again"

              Expect.equal (walk "We hurry" [] (Minutes 15)) 15 "nobody goes"
          } ]
