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
              let backend, _, _ = Backend.live Llm.defaults [] [] []
              Expect.equal (backend.Tales |> List.map _.Key) [ "compass"; "bell"; "greyhollow" ] "in library order"

              let compass = backend.Tales.Head
              Expect.equal compass.Title Samples.compass.Bible.Title "title"
              Expect.equal compass.Genre Samples.compass.Bible.Genre "genre"
              Expect.equal compass.Party [ "Mira (rogue)"; "Bram (fighter)" ] "party, each with a class (#596)"
          }

          test "a surprise begins in the land that is drawn, and no list of the page's names a land" {
              let backend, _, _ = Backend.live Llm.defaults [] [] []
              let land = backend.Lands.Head
              Expect.equal backend.Lands.Length Lands.openings.Count "every land"

              Expect.equal
                  (Program.newStoryOf
                      (fun _ -> Error "nobody")
                      (fun () -> Some land)
                      backend.WithHeroes
                      backend.Tales
                      "{\"Surprise\":true}")
                  (Ok(land.Title, Backend.FromTale land.Key, Some StoryDifficulty.Normal))
                  "the drawn land"

              let titles = backend.Tales |> List.map _.Title
              Expect.isFalse (backend.Lands |> List.exists (fun land -> List.contains land.Title titles)) "none told"
          }

          test "every tale and every land has its opening, by the key it is begun with" {
              let backend, _, _ = Backend.live Llm.defaults [] [] []

              for tale in backend.Tales @ backend.Lands do
                  Expect.equal
                      (Backend.openingOf [] tale.Key |> Result.map (fun spec -> spec.Bible.Title, spec.Nearby.IsEmpty))
                      (Ok(tale.Title, false))
                      tale.Key
          }

          test "a surprise is the one land that no saved story is told in" {
              use stories = new Fixture.Stories()
              let left, told = List.last Backend.lands, Backend.lands |> List.take 15

              for land in told do
                  let events = Setup.opening Lands.openings[land.Key] |> Result.defaultWith (failwithf "%A")

                  Fixture.store
                      stories.Root
                      { Fixture.story.Header with
                          Id = land.Key
                          Title = "Another name" }
                      [ { Fixture.story.Pages.Head with
                            Events = events } ]

              for seed in 1UL .. 5UL do
                  Expect.equal
                      (Backend.surprise (Rng.seeded seed) stories.Root Backend.lands)
                      (Some left)
                      "the one left"
          }

          test
              "a known land is listed by name, begins with its own heroes or the player's, and is drawn like any other (#516)" {
              use stories = new Fixture.Stories()

              let known = RegionStore.openings (System.IO.Path.Combine(Program.repoRoot, "tests", "worlds")) |> fst

              let backend, _, _ = Backend.live Llm.defaults [] known []
              let land = List.last backend.Tales
              Expect.equal (land.Title, land.World) ("The Vale of Tamsin", Some "Tamsin's world") "in the list"
              Expect.equal (backend.Tales |> List.filter _.World.IsSome) [ land ] "and it alone is a known one"
              Expect.equal (Backend.openingOf known land.Key) (Ok known.Head.Spec) "its opening"

              match backend.WithHeroes land.Key [ known.Head.Spec.Party.Head ] with
              | Ok(Backend.Written(spec, None)) ->
                  Expect.equal (spec.Party.Length, spec.Land) (1, known.Head.Spec.Land) "other heroes, the same land"
              | other -> failtestf "%A" other

              let drawn =
                  [ for seed in 1UL .. 500UL ->
                        (Backend.surprise (Rng.seeded seed) stories.Root backend.Lands).Value.Key ]

              Expect.equal (drawn |> List.distinct |> List.length) 17 "our sixteen and this one"
              let share = drawn |> List.filter ((=) land.Key) |> List.length
              Expect.isTrue (share > 10 && share < 60) $"about one in 17: {share} of 500"
          }

          testTask "a tale the library does not have is refused before any call" {
              let backend, _, _ = Backend.live Llm.defaults [] [] []

              let! opened =
                  backend.Opening
                      (Backend.FromTale "nowhere")
                      Sequel.noneTold
                      Fixture.story.Header
                      ignore
                      CancellationToken.None

              Expect.equal opened (Error "no tale 'nowhere'") "refused"
          } ]
