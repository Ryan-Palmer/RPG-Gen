/// The time of a walk over a measured way (#587).
module RPGGen.Core.Tests.TimeToldTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private cave = LocationId "ledge-cave"

/// Six miles of open land: 120 minutes at the normal pace, 90 at the fast one.
let private far =
    { world with
        Ways =
            [ { One = world.PartyLocation
                Other = cave
                Miles = 6
                Terrain = Terrain.Open } ] }

let private walk current input rested ops time =
    TimeTold.pageTime current input rested (if rested then Some ShortRest else None) ops time
    |> List.sumBy (function
        | TimeAdvanced count -> count
        | _ -> 0)

[<Tests>]
let tests =
    testList
        "the time of a measured way (#587)"
        [ test "a walk takes its miles" {
              for written, expected in [ Minutes 15, 120; Minutes 89, 120; Minutes 90, 90; Hours 4, 240 ] do
                  Expect.equal (walk far "We go to the cave" false [ MoveParty cave ] written) expected $"%A{written}"
          }

          test "a walk that something carries keeps its time" {
              for input in [ "We ride to the cave"; "The ferry takes us over"; "We go there in Tam's cart" ] do
                  Expect.equal (walk far input false [ MoveParty cave ] (Minutes 30)) 30 input
          }

          test "a walk over two measured ways takes both" {
              let village = LocationId "village"

              let beyond =
                  { far with
                      Locations =
                          far.Locations
                              .Add(
                                  village,
                                  { far.Locations[cave] with
                                      Id = village
                                      Name = "Village"
                                      Exits = [] }
                              )
                              .Add(
                                  cave,
                                  { far.Locations[cave] with
                                      Exits =
                                          [ { To = village
                                              Label = "road"
                                              Tags = Set.empty } ] }
                              )
                      Ways =
                          { far.Ways.Head with
                              One = cave
                              Other = village }
                          :: far.Ways }

              Expect.equal (walk beyond "We walk to the village" false [ MoveParty village ] (Minutes 15)) 240 "both"
              Expect.equal (walk beyond "We walk to the village" false [ MoveParty village ] (Hours 5)) 300 "longer"
              Expect.equal (walk beyond "We go back" false [ MoveParty village ] (Minutes 15)) 240 "back"

              // Written as a new place, but it is the one there is (#626).
              let again name enters =
                  CreateLocation
                      { Name = name
                        Description = "Told again."
                        Visual = "v"
                        ConnectTo = Some(Place "here")
                        WayThere = "on"
                        WayBack = "back"
                        PartyEntersNow = enters }

              Expect.equal
                  (walk beyond "We walk to the village" false [ again "The Village" true ] (Minutes 15))
                  240
                  "known"

              Expect.equal
                  (walk beyond "We walk to the village" false [ again "The Village" false ] (Minutes 15))
                  15
                  "named"

              Expect.equal
                  (walk beyond "We walk to the hut" false [ again "The Hut" true ] (Minutes 15))
                  15
                  "really new"

              for input in
                  [ "We walk back"
                    "Let's head straight back"
                    "Mira and Bram make their way back through the rain"
                    "Back to the others, quickly"
                    "We take the road back"
                    "Back the way we came"
                    "We find our way back"
                    "We double back"
                    "We return" ] do
                  Expect.equal (walk beyond input false [ MoveParty village ] (Minutes 15)) 240 input

              for input in
                  [ "Mira slowly advances into the darkness ahead"
                    "Mira steps back from the edge"
                    "Mira looks back once and goes on"
                    "Bram glances back to the light and goes on"
                    "We slip in by the back door"
                    "Mira goes to the back door"
                    "Bram walks on with his back to the wall"
                    "Mira walks back a step"
                    "Mira looks back the way we came and goes on"
                    "Bram returns the lantern to Mira and we advance into the dark"
                    "There's no way back, so we press on" ] do
                  Expect.equal (walk beyond input false [ MoveParty village ] (Minutes 2)) 2 input

              let gap = [ AddExit(beyond.PartyLocation, village, "a gap in the hedge"); MoveParty village ]
              Expect.equal (walk beyond "We slip through the hedge" false gap (Minutes 15)) 15 "a new way of its own"
          }

          test "the name of the place they walk to is nothing that carries them" {
              let named =
                  { far with
                      Locations =
                          far.Locations.Add(
                              cave,
                              { far.Locations[cave] with
                                  Name = "Ferry House" }
                          ) }

              let go input = walk named input false [ MoveParty cave ] (Minutes 15)
              Expect.equal (go "We walk to the Ferry House") 120 "on foot"
              Expect.equal (go "We walk from the Ferry House to the mill") 120 "from it"
              Expect.equal (go "We take the ferry to the Ferry House") 15 "by boat"
              Expect.equal (go "We get into the ferry house's boat") 15 "not said to go to it"
          }

          test "nothing else is changed" {
              let go = [ MoveParty cave ]
              Expect.equal (walk far "We wait" false [] (Minutes 15)) 15 "nobody goes"

              Expect.equal
                  (walk far "There and back" false (go @ [ MoveParty world.PartyLocation ]) (Minutes 15))
                  15
                  "back again"

              Expect.equal (walk world "We go to the cave" false go (Minutes 15)) 15 "nobody has measured it"

              Expect.equal
                  (walk far "We go there and rest" true go (Minutes 15))
                  (walk far "" true [] (Minutes 15))
                  "a rest"
          } ]

let private at hour minute =
    { world with
        Clock = GameTime(1440 + hour * 60 + minute) }

let private minutesOf events =
    events
    |> List.sumBy (function
        | TimeAdvanced count -> count
        | _ -> 0)

[<Tests>]
let saidTests =
    testList
        "an act lasts until the hour that the words say (docs/design/said-hours.md)"
        [ test "the hour of the day" {
              for now, input, expected in
                  [ at 6 15, "We wait until dark and keep watch on the chapel.", 13 * 60 + 45
                    at 22 0, "Bram sits up by the fire till dawn", 8 * 60
                    at 21 0, "we talk all night", 9 * 60
                    at 13 30, "We wait for the evening.", 3 * 60 + 30
                    at 19 0, "We hide in the loft until the sun is up.", 11 * 60
                    at 23 0, "We watch the door until midnight, then go in.", 60 ] do
                  Expect.equal (walk now input false [] (Hours 1)) expected input
          }

          test "a longer answer stands" {
              Expect.equal (walk (at 18 0) "We wait until dark, then dig." false [] (Hours 5)) (5 * 60) "five hours"
          }

          test "words that are no long act by the answer change nothing" {
              for input in
                  [ "We ask him to wait until dark."
                    "If he is not back we wait until dawn"
                    "The guard stands there all night." ] do
                  Expect.equal (walk (at 18 0) input false [] (Minutes 5)) 5 input
          }

          test "nor do words of another day, another thing, or somebody's speech, or an hour that it is already" {
              for now, input in
                  [ at 9 0, "We wait until tomorrow evening"
                    at 9 0, "We look around until the night watchman comes"
                    at 9 0, "\"We wait until dark,\" says Bram, and we dig."
                    at 22 0, "We wait until dark"
                    at 9 0, "We search until the morning is over"
                    at 9 0, "We talk all night" ] do
                  Expect.equal (walk now input false [] (Hours 1)) 60 input
          }

          test "a rest is as long as the words say" {
              let rest now input kind = TimeTold.pageTime now input true (Some kind) [] (Minutes 5) |> minutesOf

              // The first hour has passed already.
              Expect.equal (rest (at 9 0) "We sleep for four hours and walk on in the dark." ShortRest) 180 "four hours"

              Expect.equal
                  (rest (at 15 0) "We camp and sleep until morning" ShortRest)
                  0
                  "no night passes for an hour's healing"

              Expect.equal (rest (at 9 0) "We rest. The ferry leaves in four hours." ShortRest) 0 "not the rest"
              Expect.equal (rest (at 9 0) "We rest for an hour" ShortRest) 0 "an hour is what it has"
              Expect.equal (rest (at 3 0) "We sleep until morning" LongRest) 0 "a night has its own time"
          }

          test "a journey is long by itself, so the words are not believed" {
              let input = "We go to the cave. Bram means to dig until dark."

              Expect.equal
                  (walk
                      { far with
                          Clock = GameTime(1440 + 9 * 60) }
                      input
                      false
                      [ MoveParty cave ]
                      (Hours 2))
                  120
                  "a walk"

              Expect.equal (walk (at 9 0) input false [] (Travel(6, Pace.Normal, Terrain.Open))) 120 "a journey"
          }

          test "a night that was refused keeps its time" {
              Expect.equal
                  (TimeTold.pageTime (at 14 0) "We sleep until morning" false (Some LongRest) [] (Hours 8) |> minutesOf)
                  480
                  "refused"
          }

          test "what ends in that time is over" {
              let hour = GameTime(1440 + 10 * 60)

              let charmed = Evolve.fold (at 9 0) [ ConditionAdded(world.Party.Head, Charmed, Some hour) ]

              let after =
                  TimeTold.pageTime charmed "We wait until dark" false None [] (Hours 1) |> Evolve.fold charmed

              Expect.isFalse (after.Characters[world.Party.Head].Conditions.ContainsKey Charmed) "over"
          } ]
