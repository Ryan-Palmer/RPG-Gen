/// Turn and tear-out requests at the edge (#80): a bad body is a 400, a missing story a 404 with no scribe started,
/// and /story-files serves only pictures and sound.
module RPGGen.Server.Tests.TurnTests

open System
open System.Collections.Concurrent
open System.IO
open System.Text
open System.Threading.Tasks
open Expecto
open Microsoft.AspNetCore.Http
open Microsoft.Extensions.DependencyInjection
open Giraffe
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server

/// A backend whose Turn writes the next page (the last canned page renumbered, with the player's words) and
/// records each input it was given.
let private recording (inputs: ConcurrentQueue<string>) : Backend.Backend =
    { Tales = []
      Opening = fun _ _ _ _ -> Task.FromResult(Error "not used")
      Turn =
        fun _ pages input _ _ ->
            inputs.Enqueue input
            let last = List.last pages

            Task.FromResult(
                Ok
                    { last with
                        Number = pages.Length
                        Input = input }
            )
      Suggest = fun _ _ -> Task.FromResult(Error "not used")
      RollWorld = fun _ _ -> Task.FromResult(Error "not used")
      Chronicle = fun _ _ -> Task.FromResult(Error "not used")
      Ask = fun _ _ _ -> Task.FromResult(Error "not used") }

/// The JSON serializer the server registers, so BindJsonAsync works as it does in the app.
let private requestServices =
    ServiceCollection()
        .AddGiraffe()
        .AddSingleton<Giraffe.Json.ISerializer>(Giraffe.Json.Serializer(Json.options))
        .BuildServiceProvider()

/// A POST with `body`, its response captured.
let private post (body: string) =
    let context = DefaultHttpContext()
    context.RequestServices <- requestServices
    context.Request.Method <- "POST"
    context.Request.ContentType <- "application/json"
    context.Request.Body <- new MemoryStream(Encoding.UTF8.GetBytes body)
    context.Response.Body <- new MemoryStream()
    context

let private finish: HttpFunc = fun ctx -> Task.FromResult(Some ctx)

/// Run `test` with a stories folder holding the canned story under `id`, removed afterwards.
let private withStory (id: string) (test: Program.Services -> ConcurrentQueue<string> -> Task<unit>) =
    task {
        let root = Path.Combine(Path.GetTempPath(), $"rpggen-turns-{Guid.NewGuid():N}")
        let stories = Store.StoriesRoot root
        let inputs = ConcurrentQueue<string>()

        try
            Expect.isOk (Store.create stories { Fixture.story.Header with Id = id }) "created"

            for page in Fixture.story.Pages do
                Expect.isOk (Store.append stories id page) $"page {page.Number}"

            do!
                test
                    { Stories = stories
                      Backend = recording inputs
                      Pictures = Pictures.none () }
                    inputs
        finally
            if Directory.Exists root then
                Directory.Delete(root, true)
    }

[<Tests>]
let tests =
    testList
        "turns"
        [ testTask "a turn body that is not JSON with words in Input is a 400, and no turn runs" {
              do!
                  withStory "bad-bodies" (fun services inputs ->
                      task {
                          for body in
                              [ "{}"
                                "not json"
                                """{"Input":null}"""
                                ""
                                "null"
                                """{"Input":"   "}"""
                                """{"Input":5}""" ] do
                              let context = post body
                              let! _ = Program.takeTurn services "bad-bodies" finish context
                              Expect.equal context.Response.StatusCode 400 $"body {body}"

                          Expect.isEmpty inputs "no turn was written"
                          let story = Expect.wantOk (Store.load services.Stories "bad-bodies") "loads"
                          Expect.equal story.Pages.Length Fixture.story.Pages.Length "no page added"
                      })
          }

          testTask "a turn with words runs and stores its page (the 400s are not every body)" {
              do!
                  withStory "good-body" (fun services inputs ->
                      task {
                          let context = post """{"Input":"  Mira looks around  "}"""
                          let! _ = Program.takeTurn services "good-body" finish context
                          Expect.equal context.Response.StatusCode 200 "streamed"
                          Expect.equal (List.ofSeq inputs) [ "Mira looks around" ] "the turn got the trimmed words"
                          let story = Expect.wantOk (Store.load services.Stories "good-body") "loads"
                          Expect.equal story.Pages.Length (Fixture.story.Pages.Length + 1) "one page added"
                      })
          }

          testTask "a turn or tear-out on a missing story is a 404 and starts no scribe" {
              do!
                  withStory "present" (fun services inputs ->
                      task {
                          let missing = $"missing-{Guid.NewGuid():N}"

                          let turn = post """{"Input":"Mira looks around"}"""
                          let! _ = Program.takeTurn services missing finish turn
                          Expect.equal turn.Response.StatusCode 404 "turn"

                          let tearOut = post ""
                          let! _ = Program.undo services missing finish tearOut
                          Expect.equal tearOut.Response.StatusCode 404 "tear-out"

                          Expect.isFalse (Scribe.isStarted missing) "no scribe for a missing story"
                          Expect.isEmpty inputs "no turn was written"
                      })
          }

          test "/story-files serves pictures and sound only" {
              for file in
                  [ "pages/0.png"
                    "portraits/mira.PNG"
                    "a.jpg"
                    "a.jpeg"
                    "a.webp"
                    "audio/0.wav"
                    "a.ogg"
                    "a.mp3" ] do
                  Expect.isTrue (fst (Program.storyFileTypes.TryGetContentType file)) file

              for file in
                  [ "story.json"
                    "pages.jsonl"
                    "pages.jsonl.tmp"
                    "notes.html"
                    "a.txt"
                    "a.svg"
                    "a.js"
                    "noextension" ] do
                  Expect.isFalse (fst (Program.storyFileTypes.TryGetContentType file)) file
          } ]
