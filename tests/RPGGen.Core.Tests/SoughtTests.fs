module RPGGen.Core.Tests.SoughtTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture
open RPGGen.Core.Tests.ArcTests

let private odds same fresh no = Some(Map [ "SAME", same; "NEW", fresh; "NO", no ])

let private name = "the airship dock"

[<Tests>]
let tests =
    testList
        "a place that nobody has told of (#502)"
        [ test "the words name a place that the story does not have" {
              let find = Sought.find [] world

              for words, place in
                  [ "Mira and Bram walk to the airship dock to catch a flight out.", "the airship dock"
                    "we go find the nearest inn, im soaked", "the nearest inn"
                    "We head for the glassworks.", "the glassworks"
                    "We walk to the fishing village and knock on doors.", "the fishing village"
                    "bram and mira go to the moon", "the moon" ] do
                  Expect.equal (find words) (Some place) words
          }
          test "a place of the story, a thing told of, one hero alone and other acts are left alone" {
              let told =
                  { blank with
                      Narration = "Smoke hangs over a bakery at the end of the lane." }

              for words in
                  [ $"We go to {World.placeName world world.PartyLocation}."
                    "Mira walks to the airship dock."
                    "We search the crates for the glassworks key."
                    "We go find the thief."
                    "Do we go to the airship dock?"
                    "We do not go to the airship dock." ] do
                  Expect.isNone (Sought.find [ told ] world words) words

              Expect.isNone (Sought.find [ told ] world "We go to the bakery.") "the players have read of it"
              Expect.isSome (Sought.find [] world "We go to the bakery.") "nobody has told of it"
          }
          test "a doubt plays the page as it was, and refuses nobody a place that could be there" {
              let read answers = Sought.read name answers

              Expect.equal (read [ odds 0.0 0.1 0.9; odds 0.1 0.1 0.8 ]) (Some(Sought.NotHere name)) "sure"

              Expect.equal
                  (read [ odds 0.0 0.1 0.9; odds 0.1 0.6 0.3 ])
                  (Some(Sought.MayBeNear name))
                  "one order says near"

              Expect.isNone (read [ odds 0.0 0.1 0.9; odds 0.7 0.1 0.2 ]) "one order knows it"
              Expect.isNone (read [ None; odds 0.0 0.0 1.0 ]) "no answer"
              Expect.isNone (read []) "not asked"
          } ]
