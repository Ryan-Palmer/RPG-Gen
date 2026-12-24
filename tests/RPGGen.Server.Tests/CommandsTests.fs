/// Slash commands at the server (#89, part A): the completions endpoint, and command turns on the fake engine
/// (a refused command streams its reason and stores nothing; an accepted one stores a page with its actions).
module RPGGen.Server.Tests.CommandsTests

open System
open System.Threading.Tasks
open Expecto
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

/// Run `test` with a stories folder holding the canned story under `id` and the fake engine (no pauses).
let private withStory (id: string) (test: Program.Services -> Task<unit>) =
    task {
        use folder = new Fixture.Stories()
        let stories = folder.Root

        Fixture.store stories { Fixture.story.Header with Id = id } Fixture.story.Pages

        do! test (Fixture.services stories (FakeEngine.create "canned" Fixture.story.Pages 0.0))
    }

[<Tests>]
let tests =
    testList
        "commands (server)"
        [ testTask "GET commands gives the completions of the story's world" {
              do!
                  withStory "completions" (fun services ->
                      task {
                          let context = Http.request "GET" ""
                          let! _ = Quill.commands services.Stories "completions" Http.finish context
                          Expect.equal context.Response.StatusCode 200 "ok"
                          let text = Http.answer context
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
                          let context = Http.request "GET" ""
                          let! _ = Quill.commands services.Stories $"missing-{Guid.NewGuid():N}" Http.finish context
                          Expect.equal context.Response.StatusCode 404 "missing"
                      })
          }

          testTask "a refused command streams its reason and stores no page" {
              do!
                  withStory "refused" (fun services ->
                      task {
                          let context = Http.request "POST" """{"Input":"/go nowhere-at-all"}"""
                          let! _ = Program.takeTurn services "refused" Http.finish context
                          let text = Http.answer context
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
                          let context = Http.request "POST" """{"Input":"/rest short"}"""
                          let! _ = Program.takeTurn services "accepted" Http.finish context
                          let text = Http.answer context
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
                                  let context = Http.request "POST" $$"""{"Input":{{Json.serialize input}}}"""
                                  let! _ = Quill.check services.Stories "checked" Http.finish context
                                  return context.Response.StatusCode, Http.answer context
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
