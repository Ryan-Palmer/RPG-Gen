/// Slash commands at the server (#89, part A): the completions endpoint, and command turns on the fake engine
/// (a refused command streams its reason and stores nothing; an accepted one stores a page with its actions).
module RPGGen.Server.Tests.CommandsTests

open System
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

let private requestServices =
    ServiceCollection()
        .AddGiraffe()
        .AddSingleton<Giraffe.Json.ISerializer>(Giraffe.Json.Serializer(Json.options))
        .BuildServiceProvider()

let private request (method: string) (body: string) =
    let context = DefaultHttpContext()
    context.RequestServices <- requestServices
    context.Request.Method <- method
    context.Request.ContentType <- "application/json"
    context.Request.Body <- new MemoryStream(Encoding.UTF8.GetBytes body)
    context.Response.Body <- new MemoryStream()
    context

let private responseText (context: HttpContext) =
    context.Response.Body.Position <- 0L
    (new StreamReader(context.Response.Body)).ReadToEnd()

let private finish: HttpFunc = fun ctx -> Task.FromResult(Some ctx)

/// Run `test` with a stories folder holding the canned story under `id` and the fake engine (no pauses).
let private withStory (id: string) (test: Program.Services -> Task<unit>) =
    task {
        let root = Path.Combine(Path.GetTempPath(), $"rpggen-commands-{Guid.NewGuid():N}")
        let stories = Store.StoriesRoot root

        try
            Expect.isOk (Store.create stories { Fixture.story.Header with Id = id }) "created"

            for page in Fixture.story.Pages do
                Expect.isOk (Store.append stories id page) $"page {page.Number}"

            do!
                test
                    { Stories = stories
                      Characters = Fixture.noCharacters
                      Backend = FakeEngine.create "canned" Fixture.story.Pages 0.0
                      Pictures = Pictures.none ()
                      Voice = Voice.silent () }
        finally
            if Directory.Exists root then
                Directory.Delete(root, true)
    }

[<Tests>]
let tests =
    testList
        "commands (server)"
        [ testTask "GET commands gives the completions of the story's world" {
              do!
                  withStory "completions" (fun services ->
                      task {
                          let context = request "GET" ""
                          let! _ = Quill.commands services.Stories "completions" finish context
                          Expect.equal context.Response.StatusCode 200 "ok"
                          let text = responseText context
                          let expected = Commands.completions Fixture.story.World
                          Expect.equal text (Json.serialize expected) "the completions as JSON"
                          Expect.isNonEmpty expected.Actors "the party"
                          Expect.stringContains text "\"Verb\":\"attack\"" "verbs listed"
                      })
          }

          testTask "GET commands for a missing story is a 404" {
              do!
                  withStory "present" (fun services ->
                      task {
                          let context = request "GET" ""
                          let! _ = Quill.commands services.Stories $"missing-{Guid.NewGuid():N}" finish context
                          Expect.equal context.Response.StatusCode 404 "missing"
                      })
          }

          testTask "a refused command streams its reason and stores no page" {
              do!
                  withStory "refused" (fun services ->
                      task {
                          let context = request "POST" """{"Input":"/go nowhere-at-all"}"""
                          let! _ = Program.takeTurn services "refused" finish context
                          let text = responseText context
                          Expect.stringContains text "event: Failed" "a failure event"
                          Expect.stringContains text "there is no way nowhere-at-all from here" "the reason"
                          Expect.isFalse (text.Contains "event: PageReady") "no page streamed"
                          let story = Expect.wantOk (Store.load services.Stories "refused") "loads"
                          Expect.equal story.Pages.Length Fixture.story.Pages.Length "no page added"
                      })
          }

          testTask "an accepted command stores a page with the command's actions and skips interpreting" {
              do!
                  withStory "accepted" (fun services ->
                      task {
                          let context = request "POST" """{"Input":"/rest short"}"""
                          let! _ = Program.takeTurn services "accepted" finish context
                          let text = responseText context
                          Expect.isFalse (text.Contains "\"interpreting\"") "no interpreting stage"
                          let story = Expect.wantOk (Store.load services.Stories "accepted") "loads"
                          Expect.equal story.Pages.Length (Fixture.story.Pages.Length + 1) "one page added"
                          let page = List.last story.Pages
                          Expect.equal page.Input "/rest short" "what was typed"
                          Expect.equal (page.Actions |> List.map _.Kind) [ TakeRest ShortRest ] "the command's action"
                      })
          }

          testTask
              "checking a command: a refused one gives its reason, a fitting one or free text is ok, nothing stored" {
              do!
                  withStory "checked" (fun services ->
                      task {
                          let checkOf (input: string) =
                              task {
                                  let context = request "POST" $$"""{"Input":{{Json.serialize input}}}"""
                                  let! _ = Quill.check services.Stories "checked" finish context
                                  return context.Response.StatusCode, responseText context
                              }

                          let! status, text = checkOf "/go nowhere-at-all"
                          Expect.equal status 400 "refused"
                          Expect.stringContains text "there is no way nowhere-at-all from here" "the reason"
                          let! status, _ = checkOf "/rest short"
                          Expect.equal status 200 "a fitting command"
                          let! status, _ = checkOf "We look around."
                          Expect.equal status 200 "free text is the Interpreter's"
                          let story = Expect.wantOk (Store.load services.Stories "checked") "loads"
                          Expect.equal story.Pages.Length Fixture.story.Pages.Length "nothing stored"
                      })
          } ]
