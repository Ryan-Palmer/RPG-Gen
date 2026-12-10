module RPGGen.Core.Tests.EvolveTests

open Expecto
open RPGGen.Core

let private bible = Evolve.emptyBible
let private shore = LocationId "shore"
let private cave = LocationId "cave"
let private tower = LocationId "tower"
let private mira = CharacterId "mira"

let private place id =
    { Id = id
      Name = Id.location id
      Description = ""
      Visual = ""
      Exits = []
      Tags = Set.empty }

[<Tests>]
let tests =
    testList
        "evolve"
        [ test
              "visited holds the start and every place the party moved to, not places only created or reached by others" {
              let events =
                  [ StoryBegan(bible, shore)
                    LocationCreated(place shore)
                    LocationCreated(place cave)
                    LocationCreated(place tower)
                    ExitAdded(
                        shore,
                        { To = tower
                          Label = "a path"
                          Tags = Set.empty }
                    )
                    PartyMoved(cave, [ mira ])
                    CharacterMoved(mira, tower) ]

              let visited = Evolve.visited events
              Expect.equal visited (set [ shore; cave ]) "the start and the cave; the tower only heard of"
              Expect.isTrue (visited.Contains (Evolve.fold Evolve.empty events).PartyLocation) "here is visited"
          }

          test "visited of no events is empty" { Expect.isEmpty (Evolve.visited []) "nothing yet" } ]
