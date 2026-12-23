/// Forking a story through the API: a new story holding the pages up to the chosen one, with the pictures they use (#36).
module RPGGen.Server.Tests.ForkTests

open System
open System.IO
open System.Text
open System.Threading.Tasks
open Expecto
open Microsoft.AspNetCore.Http
open Giraffe
open Microsoft.Extensions.DependencyInjection
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server

/// A backend that is never asked for a page (a fork writes none).
let private unused: Backend.Backend =
    { Tales = []
      Opening = fun _ _ _ _ -> Task.FromResult(Error "not used")
      Turn = fun _ _ _ _ _ -> Task.FromResult(Error "not used")
      Suggest = fun _ _ -> Task.FromResult(Error "not used")
      Builder = FakeEngine.builder (fun _ -> Task.CompletedTask)
      RollWorld = fun _ _ -> Task.FromResult(Error "not used")
      Chronicle = fun _ _ -> Task.FromResult(Error "not used")
      Ask = fun _ _ _ -> Task.FromResult(Error "not used") }

/// POST the fork route's handler with `body`: the status and the reply's text.
let private post (stories: Store.StoriesRoot) (id: string) (body: string) =
    task {
        let context = DefaultHttpContext()
        context.Request.Body <- new MemoryStream(Encoding.UTF8.GetBytes body)
        context.Request.ContentType <- "application/json"

        context.RequestServices <-
            ServiceCollection()
                .AddSingleton<Giraffe.Json.ISerializer>(Giraffe.Json.Serializer(Json.options))
                .BuildServiceProvider()

        context.Response.Body <- new MemoryStream()
        let finish: HttpFunc = fun ctx -> Task.FromResult(Some ctx)

        let services: Program.Services =
            { Stories = stories
              Characters = Fixture.noCharacters
              Backend = unused
              Pictures = Pictures.none ()
              Voice = Voice.silent () }

        let! _ = Program.fork services id finish context
        context.Response.Body.Position <- 0L
        return context.Response.StatusCode, (new StreamReader(context.Response.Body)).ReadToEnd()
    }

[<Tests>]
let tests =
    testList
        "fork"
        [ test "a fork copies the portraits of the looks up to its page, not later ones (#44)" {
              let root = Path.Combine(Path.GetTempPath(), $"rpggen-fork-looks-{Guid.NewGuid():N}")
              let stories = Store.StoriesRoot root

              let header =
                  { Fixture.story.Header with
                      Id = "looks-parent" }

              let last = List.last Fixture.story.Pages

              let scarPage =
                  { last with
                      Number = last.Number + 1
                      Events =
                          [ DescriptionUpdated(EntityRef.Character(CharacterId "mira"), "a fresh scar across her cheek") ] }

              let pages = Fixture.story.Pages @ [ scarPage ]
              let scarred = Portraits.paths pages |> Map.find (CharacterId "mira") |> List.item 1

              let file (id: string) (relative: string) =
                  Path.Combine(Store.folder stories id, relative.Replace('/', Path.DirectorySeparatorChar))

              try
                  Expect.isOk (Store.create stories header) "created"

                  for page in pages do
                      Expect.isOk (Store.append stories header.Id page) $"page {page.Number}"

                  for relative in [ "portraits/mira.png"; scarred ] do
                      Directory.CreateDirectory(Path.GetDirectoryName(file header.Id relative) |> string) |> ignore
                      File.WriteAllBytes(file header.Id relative, [| 1uy |])

                  let before =
                      Expect.wantOk
                          (Store.fork stories header.Id last.Number 2UL DateTimeOffset.UnixEpoch)
                          "forked before"

                  Expect.isTrue (File.Exists(file before.Id "portraits/mira.png")) "the first look"
                  Expect.isFalse (File.Exists(file before.Id scarred)) "not the later look"

                  let after =
                      Expect.wantOk
                          (Store.fork stories header.Id scarPage.Number 3UL DateTimeOffset.UnixEpoch)
                          "forked after"

                  Expect.isTrue (File.Exists(file after.Id scarred)) "the later look too"
                  Expect.isTrue (File.Exists(file after.Id "portraits/mira.png")) "and the first"
              finally
                  if Directory.Exists root then
                      Directory.Delete(root, true)
          }

          test "a fork keeps its parent's art style preset and difficulty, and an old story's none (#10, #154)" {
              let root = Path.Combine(Path.GetTempPath(), $"rpggen-fork-{Guid.NewGuid():N}")
              let stories = Store.StoriesRoot root

              try
                  for id, style, difficulty in
                      [ "styled-parent", Some "ink-and-wash", Some StoryDifficulty.Gentle; "plain-parent", None, None ] do
                      let header =
                          { Fixture.story.Header with
                              Id = id
                              Style = style
                              Difficulty = difficulty }

                      Expect.isOk (Store.create stories header) "created"

                      for page in Fixture.story.Pages do
                          Expect.isOk (Store.append stories id page) $"page {page.Number}"

                      let forked = Expect.wantOk (Store.fork stories id 0 2UL DateTimeOffset.UnixEpoch) "forked"
                      Expect.equal forked.Style style $"{id}: the parent's style"
                      Expect.equal (Expect.wantOk (Store.load stories forked.Id) "loaded").Header.Style style "stored"
                      Expect.equal forked.Difficulty difficulty $"{id}: the parent's difficulty"
              finally
                  if Directory.Exists root then
                      Directory.Delete(root, true)
          }

          testTask "POST fork copies the pages up to the chosen one with their pictures and portraits" {
              let root = Path.Combine(Path.GetTempPath(), $"rpggen-fork-{Guid.NewGuid():N}")
              let stories = Store.StoriesRoot root

              let header =
                  { Fixture.story.Header with
                      Id = "fork-parent" }

              try
                  Expect.isOk (Store.create stories header) "created"

                  for page in Fixture.story.Pages do
                      Expect.isOk (Store.append stories header.Id page) $"page {page.Number}"

                  let file (id: string) (relative: string) =
                      Path.Combine(Store.folder stories id, relative.Replace('/', Path.DirectorySeparatorChar))

                  for relative in
                      [ Illustrate.pagePath 0
                        Illustrate.pagePath 1
                        Illustrate.pagePath 3
                        "portraits/mira.png"
                        "portraits/nobody.png"
                        Illustrate.coverPath ] do
                      Directory.CreateDirectory(Path.GetDirectoryName(file header.Id relative) |> string) |> ignore
                      // A whole PNG's first and last bytes: only a whole cover counts as drawn (#240).
                      File.WriteAllBytes(
                          file header.Id relative,
                          [| 0x89uy
                             0x50uy
                             0x4Euy
                             0x47uy
                             0x0Duy
                             0x0Auy
                             0x1Auy
                             0x0Auy
                             0uy
                             0uy
                             0uy
                             0uy
                             0x49uy
                             0x45uy
                             0x4Euy
                             0x44uy
                             0xAEuy
                             0x42uy
                             0x60uy
                             0x82uy |]
                      )

                  let pictures =
                      [ Illustrate.pagePath 0; Illustrate.pagePath 1; Illustrate.pagePath 3 ]
                      |> List.mapi (fun index image ->
                          { Store.Number = [ 0; 1; 3 ][index]
                            Store.Image = image
                            Store.ImagePrompt = "p"
                            Store.Timings = Map.empty })

                  for picture in pictures do
                      Expect.isOk (Store.appendPicture stories header.Id picture) "recorded"

                  let! status, reply = post stories header.Id """{"Page":1}"""
                  Expect.equal status 201 $"created: {reply}"
                  Expect.stringContains reply "another telling" "the new header"

                  let forked = Store.list stories |> List.find (fun other -> other.Id <> header.Id)
                  Expect.equal forked.Parent (Some { Story = header.Id; Page = 1 }) "linked"
                  let child = Expect.wantOk (Store.load stories forked.Id) "loads"
                  Expect.equal (child.Pages |> List.map _.Number) [ 0; 1 ] "pages 0..1"
                  Expect.isTrue (File.Exists(file forked.Id (Illustrate.pagePath 1))) "page 1's picture"

                  Expect.isFalse
                      (File.Exists(file forked.Id (Illustrate.pagePath 3)))
                      "a later page's picture stays behind"

                  Expect.isTrue (File.Exists(file forked.Id "portraits/mira.png")) "Mira's portrait"
                  Expect.isFalse (File.Exists(file forked.Id "portraits/nobody.png")) "nobody's portrait stays behind"

                  Expect.isTrue
                      (File.Exists(file forked.Id Illustrate.coverPath))
                      "the cover, which shows the opening (#38)"

                  Expect.stringContains reply "\"Cover\":\"cover.png\"" "and the new header says so"

                  let! missing, _ = post stories header.Id "{}"
                  Expect.equal missing 400 "no page named"
                  let! beyond, _ = post stories header.Id """{"Page":99}"""
                  Expect.equal beyond 400 "no such page"
                  let! absent, _ = post stories "no-such-story" """{"Page":0}"""
                  Expect.equal absent 404 "no such story"
              finally
                  if Directory.Exists root then
                      Directory.Delete(root, true)
          } ]
