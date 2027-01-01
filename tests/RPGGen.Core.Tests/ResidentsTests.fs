/// Who of a known world may be met here (#516). The names are made up.
module RPGGen.Core.Tests.ResidentsTests

open Expecto
open RPGGen.Core
open RPGGen.Core.Tests.Fixture

let private resident name place : Resident =
    { Name = name
      People = None
      Pronouns = Some Pronouns.She
      Trade = "baker"
      At = place
      Land = "The Vale" }

let private here = world.Locations[world.PartyLocation].Name

let private living residents = Evolve.fold world [ ResidentsKnown residents; PlaceJudged(world.PartyLocation, true) ]

let private names = List.map (fun (resident: Resident) -> resident.Name)

[<Tests>]
let tests =
    testList
        "Residents of a known world (#516)"
        [ test "a story of our own has none" {
              Expect.isEmpty (Residents.near 0 "" (Evolve.fold world [ PlaceJudged(world.PartyLocation, true) ])) "none"
          }

          test "they are told of only where the party is safe, those of this place first, and six at most" {
              let others = [ for number in 1..7 -> resident $"Baker{number}" (Some "The Far Mill") ]
              let all = others @ [ resident "Rowan Pell" (Some here) ]
              let near = Residents.near 0 "" (living all) |> names
              Expect.equal near.Length 6 "six"
              Expect.equal near.Head "Rowan Pell" "this place's"
              let unjudged = Evolve.fold world [ ResidentsKnown all ]
              Expect.equal (Residents.near 0 "" unjudged |> names) near "one of them lives here, so it is safe"

              Expect.isEmpty
                  (Residents.near 0 "" (Evolve.fold world [ ResidentsKnown others ]))
                  "nobody knows that it is safe"

              Expect.isEmpty
                  (Residents.near 0 "" (Evolve.fold unjudged [ PlaceJudged(world.PartyLocation, false) ]))
                  "it is not"
          }

          test "somebody of the story is not told of again, dead or by part of the name" {
              let living = living [ resident "Rowan Pell" None; resident "Ansel Pell" None ]
              Expect.equal (Residents.near 0 "" living |> names) [ "Rowan Pell"; "Ansel Pell" ] "before"
              let met, _ = apply living [ npc "Rowan" (Some "commoner") ]
              Expect.equal (Residents.near 0 "" met |> names) [ "Ansel Pell" ] "a kinsman is somebody else"
              let rowan = met.Characters.Values |> Seq.find (fun character -> character.Name = "Rowan")
              let dead = Evolve.fold met [ LifeChanged(rowan.Id, Dead) ]
              Expect.equal (Residents.near 0 "" dead |> names) [ "Ansel Pell" ] "dead"
          }

          test
              "whoever the words ask for is found, here or in the land at large, and not while another here does that work" {
              let asked said world = Residents.near 0 said world |> Residents.asked said world |> Option.map _.Name

              let one = living [ resident "Rowan Pell" (Some here); resident "Ansel Dow" None ]
              Expect.equal (asked "We look for the town's baker." one) (Some "Rowan Pell") "here"
              Expect.equal (asked "We look about us." one) None "nobody is asked for"

              Expect.equal
                  (asked "We look for a baker." (living [ resident "Ansel Dow" None ]))
                  (Some "Ansel Dow")
                  "at large"

              let far = living [ resident "Rowan Pell" (Some "The Far Mill") ]
              Expect.equal (asked "We look for a baker." far) None "lives elsewhere"
              let met, _ = apply one [ npc "Odile Marsh" (Some "commoner") ]
              let odile = met.Characters.Values |> Seq.find (fun character -> character.Name = "Odile Marsh")

              let baking =
                  { met with
                      Characters = met.Characters.Add(odile.Id, { odile with Concept = "a baker" }) }

              Expect.equal (asked "We ask the baker's name." baking) None "the words mean the baker who is here"
          }

          test "in another land they are not told of" {
              let living = living [ resident "Rowan Pell" None ]

              let inLand name =
                  Evolve.fold
                      living
                      [ RegionOpened
                            { Name = name
                              Places = Set.singleton world.PartyLocation
                              World = None
                              Weather = None } ]

              Expect.isNonEmpty (Residents.near 0 "" (inLand "The Vale")) "their own"
              Expect.isEmpty (Residents.near 0 "" (inLand "The Coast")) "another"
          } ]
