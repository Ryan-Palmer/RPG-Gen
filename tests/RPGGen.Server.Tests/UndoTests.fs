/// Tearing out a page through the API: the page goes, and so do its picture and the portraits nobody owns (#21).
module RPGGen.Server.Tests.UndoTests

open System
open System.IO
open System.Threading.Tasks
open Expecto
open Microsoft.AspNetCore.Http
open Giraffe
open RPGGen.Engine
open RPGGen.Server

/// A backend that is never asked for a page (tear-out writes none).
let private unused: Backend.Backend =
    { Tales = []
      Opening = fun _ _ _ _ -> Task.FromResult(Error "not used")
      Turn = fun _ _ _ _ _ -> Task.FromResult(Error "not used")
      Suggest = fun _ _ -> Task.FromResult(Error "not used")
      Builder = FakeEngine.builder (fun _ -> Task.CompletedTask)
      RollWorld = fun _ _ -> Task.FromResult(Error "not used")
      Chronicle = fun _ _ -> Task.FromResult(Error "not used")
      Ask = fun _ _ _ -> Task.FromResult(Error "not used") }

[<Tests>]
let tests =
    testList
        "undo"
        [ testTask "tearing out a page deletes its picture and portraits of characters the story no longer has" {
              let root = Path.Combine(Path.GetTempPath(), $"rpggen-undo-{Guid.NewGuid():N}")
              let stories = Store.StoriesRoot root

              let header =
                  { Fixture.story.Header with
                      Id = "undo-story" }

              try
                  Expect.isOk (Store.create stories header) "created"

                  for page in Fixture.story.Pages do
                      Expect.isOk (Store.append stories header.Id page) $"page {page.Number}"

                  let last = Fixture.story.Pages |> List.last |> _.Number

                  let file (relative: string) =
                      Path.Combine(Store.folder stories header.Id, relative.Replace('/', Path.DirectorySeparatorChar))

                  let pictures =
                      [ Illustrate.pagePath last
                        Illustrate.pagePath (last - 1)
                        "portraits/mira.png"
                        "portraits/nobody.png" ]

                  for relative in pictures do
                      Directory.CreateDirectory(Path.GetDirectoryName(file relative) |> string) |> ignore
                      File.WriteAllBytes(file relative, [| 0uy |])

                  let context = DefaultHttpContext()
                  context.Response.Body <- new MemoryStream()
                  let finish: HttpFunc = fun ctx -> Task.FromResult(Some ctx)

                  let services: Program.Services =
                      { Stories = stories
                        Characters = Fixture.noCharacters
                        Backend = unused
                        Pictures = Pictures.none ()
                        Voice = Voice.silent () }

                  let! _ = Program.undo services header.Id finish context
                  Expect.equal context.Response.StatusCode 200 "torn out"

                  let loaded = Expect.wantOk (Store.load stories header.Id) "loads"
                  Expect.equal (loaded.Pages |> List.last |> _.Number) (last - 1) "the last page is gone"
                  Expect.isFalse (File.Exists(file (Illustrate.pagePath last))) "its picture is gone"
                  Expect.isTrue (File.Exists(file (Illustrate.pagePath (last - 1)))) "the page before keeps its picture"
                  Expect.isTrue (File.Exists(file "portraits/mira.png")) "Mira's portrait stays"
                  Expect.isFalse (File.Exists(file "portraits/nobody.png")) "a portrait of nobody in the story goes"
              finally
                  if Directory.Exists root then
                      Directory.Delete(root, true)
          } ]
