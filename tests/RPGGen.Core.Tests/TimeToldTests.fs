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
    TimeTold.pageTime current input rested ops time
    |> List.sumBy (function
        | TimeAdvanced count -> count
        | _ -> 0)

[<Tests>]
let tests =
    testList
        "the time of a measured way (#587)"
        [ test "a walk takes its miles" {
              for written, expected in [ Minutes 15, 120; Minutes 89, 120; Minutes 90, 90; Hours 2, 120; Hours 4, 120 ] do
                  Expect.equal (walk far "We go to the cave" false [ MoveParty cave ] written) expected $"%A{written}"
          }

          test "a longer time stands where the words tell of more" {
              for input in
                  [ "We walk to the cave and wait there a while"
                    "To the cave, searching the ditch on the way"
                    "We spend the day on the road to the cave" ] do
                  Expect.equal (walk far input false [ MoveParty cave ] (Hours 3)) 180 input
                  Expect.equal (walk far input false [ MoveParty cave ] (Minutes 15)) 120 $"{input}: too short"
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
