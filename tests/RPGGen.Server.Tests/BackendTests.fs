/// The live backend's library and its refusal of a tale it does not have, without calling LM Studio.
module RPGGen.Server.Tests.BackendTests

open System.Threading
open Expecto
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server

[<Tests>]
let tests =
    testList
        "backend"
        [ test "the library lists the three sample tales, each with its title, genre and party" {
              let backend, plotter = Backend.liveWith false false true
              Expect.isNone plotter "pacing off: no plot step"
              Expect.isSome (snd (Backend.liveWith true false true)) "pacing on: a plot step"
              Expect.equal (backend.Tales |> List.map _.Key) [ "compass"; "bell"; "greyhollow" ] "in library order"

              let compass = backend.Tales.Head
              Expect.equal compass.Title Samples.compass.Bible.Title "title"
              Expect.equal compass.Genre Samples.compass.Bible.Genre "genre"
              Expect.equal compass.Party (Samples.compass.Party |> List.map _.Name) "party"
          }

          testTask "a tale the library does not have is refused before any call" {
              let backend, _ = Backend.liveWith false false true

              let! opened =
                  backend.Opening (Backend.FromTale "nowhere") Fixture.story.Header ignore CancellationToken.None

              Expect.equal opened (Error "no tale 'nowhere'") "refused"
          } ]
