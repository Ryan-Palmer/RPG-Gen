/// The night asked for by day, and the morning's words after one (docs/design/camp-by-day.md).
module RPGGen.Core.Tests.CampByDayTests

open Expecto
open RPGGen.Core

let private mira = CharacterId "mira"

/// The party woke at `woke` and it is `now` on the same day, both in minutes of the day.
let private day woke now =
    let world = Fixture.world
    let midnight = 1440 - World.minutes world.Clock % 1440
    let world = Evolve.fold world [ TimeAdvanced(midnight + woke) ]
    Evolve.fold world [ LongRestEnded world.Clock; TimeAdvanced(now - woke) ]

let private night: PlannedAction =
    { Actor = mira
      Intent = "Mira settles down"
      Kind = TakeRest LongRest }

let private play world input =
    let actions = CampByDay.onWaking world input [ night ]
    let answers = CampByDay.answers world input actions RulingAnswers.none
    Mechanics.runAnswered None answers (Rng.fixedRolls [ 5; 5; 5; 5 ]) world actions

let private isRefused (outcome: Mechanics.Outcome) = outcome.Rolls |> List.exists _.IsRefused

[<Tests>]
let tests =
    testList
        "a camp by day"
        [ for input in
              [ "We make camp here for the night. Pip takes the first watch."
                "We sit by the fire and tell stories till it is dark, and then we sleep, one always on watch."
                "We camp here."
                "We wait for the evening and go to bed."
                "We take a room for the night. Is there soup?"
                "We settle in and sleep until dawn." ] do
              test $"at two in the afternoon it lasts until the next morning: {input}" {
                  let world = day (6 * 60) (14 * 60)
                  let outcome = play world input
                  Expect.isFalse (isRefused outcome) "had"
                  let clock = World.minutes outcome.World.Clock
                  // Sleep may begin at 22:00.
                  Expect.equal (clock - World.minutes world.Clock) (16 * 60) "06:00"

                  Expect.isGreaterThanOrEqual
                      (World.minutes outcome.World.LastLongRest.Value)
                      (World.minutes world.LastLongRest.Value + 24 * 60)
                      "one long rest in 24 hours"
              }

          for input in
              [ "We sleep another eight hours."
                "We rest."
                "Mira takes a long rest."
                "We sleep until nightfall."
                "\"We make camp for the night,\" Mira tells the driver, and lies down."
                "We lie down. Shall we camp here for the night?" ] do
              test $"at two in the afternoon it is refused: {input}" {
                  Expect.isTrue (isRefused (play (day (6 * 60) (14 * 60)) input)) "healing by day"
              }

          test "in the morning only words that wait for the dark do" {
              let world = day (6 * 60) (9 * 60)

              Expect.isTrue
                  (isRefused (play world "They go up to the loft and sleep until dawn again."))
                  "a second night"

              Expect.isTrue (isRefused (play world "We make camp here for the night.")) "in doubt, as before"
              let outcome = play world "We wait till it is dark and then we sleep."
              Expect.isFalse (isRefused outcome) "they say it"
              Expect.equal (World.minutes outcome.World.Clock % 1440) (6 * 60) "the next morning"
          }

          for input in
              [ "Good morning. Mira pays for the beds and the soup. Did anything wake us in the night?"
                "After a good night's sleep we go down for breakfast."
                "\"I could sleep for a week,\" says Bram, and packs his bag." ] do
              test $"just up, nobody lies down again: {input}" {
                  let outcome = play (day (6 * 60) (6 * 60 + 15)) input
                  Expect.isFalse (isRefused outcome) "no refusal to tell"
                  Expect.isFalse outcome.Rested "and no rest"
              }

          test "just up, a second sleep that is asked for is refused" {
              for input in
                  [ "We sleep another eight hours."; "Mira goes back to bed."; "We go back to bed for the night." ] do
                  Expect.isTrue (isRefused (play (day (6 * 60) (6 * 60 + 15)) input)) input
          }

          test "with a rest that may begin at once nothing changes" {
              let world = day 0 (16 * 60 + 30)
              let input = "We make camp here for the night."
              Expect.isEmpty (CampByDay.answers world input [ night ] RulingAnswers.none) "no wait"
              Expect.equal (CampByDay.onWaking world input [ night ]) [ night ] "the rest stands"
          } ]
