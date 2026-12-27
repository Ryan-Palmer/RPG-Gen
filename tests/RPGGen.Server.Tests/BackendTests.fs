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
              let backend, _, _ = Backend.live ()
              Expect.equal (backend.Tales |> List.map _.Key) [ "compass"; "bell"; "greyhollow" ] "in library order"

              let compass = backend.Tales.Head
              Expect.equal compass.Title Samples.compass.Bible.Title "title"
              Expect.equal compass.Genre Samples.compass.Bible.Genre "genre"
              Expect.equal compass.Party (Samples.compass.Party |> List.map _.Name) "party"
          }

          test "a surprise begins in the land that is drawn, and no list of the page's names a land" {
              let backend, _, _ = Backend.live ()
              let land = backend.Lands.Head
              Expect.equal backend.Lands.Length Lands.openings.Count "every land"

              Expect.equal
                  (Program.newStoryOf
                      (fun _ -> Error "nobody")
                      (fun () -> Some land)
                      backend.Tales
                      "{\"Surprise\":true}")
                  (Ok(land.Title, Backend.FromTale land.Key, None))
                  "the drawn land"

              let titles = backend.Tales |> List.map _.Title
              Expect.isFalse (backend.Lands |> List.exists (fun land -> List.contains land.Title titles)) "none told"
          }

          testTask "a tale the library does not have is refused before any call" {
              let backend, _, _ = Backend.live ()

              let! opened =
                  backend.Opening
                      (Backend.FromTale "nowhere")
                      Sequel.noneTold
                      Fixture.story.Header
                      ignore
                      CancellationToken.None

              Expect.equal opened (Error "no tale 'nowhere'") "refused"
          } ]
