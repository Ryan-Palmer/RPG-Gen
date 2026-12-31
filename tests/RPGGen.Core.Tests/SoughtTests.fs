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
                    "bram and mira go to the moon", "the moon"
                    // In a later sentence, too.
                    "Is there a rope anywhere, Tam? We run down to the fishing village.", "the fishing village"
                    "\"Leave it. Shall we go to the inn?\" Mira shuts the box. We head for the glassworks.",
                    "the glassworks" ] do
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
                    "Mira shuts the box. Head for the glassworks."
                    "Mira shuts the box. \"We go to the glassworks,\" she says."
                    "Mira shuts the box. We go to the glassworks tomorrow."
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
          }
          test
              "a known place in other words is walked to by the rules for its name, and a doubt leaves things as they are (#589)" {
              let places = Sought.places world
              let letter, place = places.Head

              let sure word share = Some(Map [ word, share; Sought.none, 1.0 - share ])

              Expect.isFalse (places |> List.exists (fun (_, place) -> place.Id = world.PartyLocation)) "not here"

              let which = Sought.which "the shed" places

              Expect.equal
                  (which [ sure letter 0.95; sure letter 0.9 ])
                  (Some(Sought.KnownAs("the shed", place.Id)))
                  "sure"

              Expect.isNone (which [ sure letter 0.95; sure letter 0.6 ]) "one order in doubt"
              Expect.isNone (which [ sure Sought.none 0.9; sure Sought.none 0.9 ]) "none of these"
              Expect.isNone (which [ None; sure letter 0.95 ]) "no answer"

              let named line =
                  let words = Sought.inItsName world line "the shed" place.Id
                  words, PartyMove.walkFor [] world words

              let words, walk = named "We go to the shed and look for a rope."
              Expect.stringContains words $"to {StoryArc.bareName place.Name} and look" "its own name stands there"

              Expect.equal
                  walk
                  (PartyMove.walkFor [] world $"We go to {place.Name} and look for a rope.")
                  "the rules of a named going"
          }
          test "an order to somebody named is not the party's going" {
              for words in
                  [ "Go to the harbour, Bram, and warn them!"
                    "Run to the harbour, lad, and bring help."
                    "Go to the harbour and warn them, Bram." ] do
                  Expect.isNone (Sought.find [] world words) words

              for words in
                  [ "Go to the harbour and warn them!"
                    "Go to the harbour, quickly, and warn them!"
                    "We go to the harbour, Bram, and warn them." ] do
                  Expect.equal (Sought.find [] world words) (Some "the harbour") words
          }
          test "a name with a word in -ing or -ly is whole, and an act after it is no part of it" {
              for words, place in
                  [ "We go to the forest clearing.", "the forest clearing"
                    "We walk to the nearest building and knock.", "the nearest building"
                    "We head for the hot spring to wash.", "the hot spring"
                    "We go to the old assembly hall.", "the old assembly hall"
                    "We go to the harbour looking for the captain.", "the harbour"
                    "We go to the harbour hoping to find a boat.", "the harbour"
                    "We go to the harbour quietly.", "the harbour" ] do
                  Expect.equal (Sought.find [] world words) (Some place) words
          }
          test "a place that nobody has told the players of is no known place, and is not made a second time" {
              let there =
                  { world.Locations[world.PartyLocation] with
                      Id = LocationId "sunken-crypt"
                      Name = "The Sunken Crypt"
                      Description = "Where smugglers sleep."
                      Exits = [] }

              let way tags : Exit =
                  { To = there.Id
                    Label = "a crack"
                    Tags = tags }

              let behind tags = Evolve.fold world [ LocationCreated there; ExitAdded(world.PartyLocation, way tags) ]

              let hidden = behind (Set.singleton "hidden")
              Expect.isFalse ((Sought.known [] hidden).Locations.ContainsKey there.Id) "not known"
              Expect.isTrue (Sought.isUndiscovered [] hidden "the sunken crypt") "its own name"
              Expect.isFalse (Sought.isUndiscovered [] hidden "the harbour") "another name"

              Expect.equal
                  (Sought.find [] (Sought.known [] hidden) "We go to the sunken crypt.")
                  (Some "the sunken crypt")
                  "asked about"

              Expect.isTrue ((Sought.known [] (behind Set.empty)).Locations.ContainsKey there.Id) "an open way shows it"
          }
          test "a page that does not name the place that is not there gets the sentence" {
              let below text = Sought.leftOut text (Some(Sought.NotHere "the skate park"))

              Expect.equal
                  (below "Mira ties the rope.")
                  [ "There is no such place as the skate park here, and nobody here knows of one." ]
                  "left out"

              Expect.isEmpty (below "No park of any kind stands on this cliff.") "the page says it"

              Expect.isEmpty
                  (Sought.leftOut "Mira ties the rope." (Some(Sought.MayBeNear "the mill")))
                  "a place that is made"

              Expect.isEmpty (Sought.leftOut "Mira ties the rope." None) "no such name"
          }
          test "what an earlier page told of such a place goes into the question" {
              let page text = { blank with Narration = text }
              let pages = [ page "Gulls cry. A broken tower stands on the hill. Rain falls."; page "The tide turns." ]

              Expect.equal
                  (Sought.toldBefore pages "the ruined tower")
                  (Some "A broken tower stands on the hill.")
                  "the tower"

              Expect.isNone (Sought.toldBefore pages "the harbour") "never told"
              Expect.isNone (Sought.toldBefore [ pages.Head ] "the ruined tower") "it is on the last page"
          } ]
