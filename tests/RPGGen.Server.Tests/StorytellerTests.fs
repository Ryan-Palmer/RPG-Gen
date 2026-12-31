/// Nothing is asked of a model that is not loaded: LM Studio would load it with settings of its own (cold start).
module RPGGen.Server.Tests.StorytellerTests

open System.Threading.Tasks
open Expecto
open Microsoft.AspNetCore.Builder
open Microsoft.AspNetCore.Http
open Microsoft.Extensions.DependencyInjection
open RPGGen.Engine
open RPGGen.Server

/// The status and reply of a request behind the guard; a route that is reached answers 200 "asked".
let private through (readiness: Llm.Readiness) (method: string) (path: string) =
    task {
        let app = ApplicationBuilder(ServiceCollection().BuildServiceProvider())
        Storyteller.guard (fun _ -> Task.FromResult readiness) app |> ignore
        app.Run(RequestDelegate(fun ctx -> ctx.Response.WriteAsync "asked"))
        let context = Http.request method "{}"
        context.Request.Path <- PathString path
        do! app.Build().Invoke context
        return context.Response.StatusCode, Http.answer context
    }

[<Tests>]
let tests =
    testList
        "the storyteller's model"
        [ testTask "what would ask a model that is not loaded is refused with the reason; the rest goes on" {
              for method, path in
                  [ "POST", "/api/stories"
                    "POST", "/api/stories/one/turns"
                    "POST", "/api/stories/one/ask"
                    "POST", "/api/stories/one/sequel"
                    "POST", "/api/stories/one/missed"
                    "POST", "/api/creation/roll"
                    "POST", "/api/creation/brief"
                    "POST", "/api/creation/brief/answer"
                    "GET", "/api/stories/one/suggestions" ] do
                  let! status, said = through (Llm.Unloaded "Wait for it.") method path
                  Expect.equal status 503 path
                  Expect.stringContains said "the storyteller is not there yet. Wait for it." path

              for method, path in
                  [ "GET", "/api/stories"
                    "POST", "/api/dictation"
                    "POST", "/api/stories/one/undo"
                    "POST", "/api/stories/one/fork"
                    "POST", "/api/stories/one/characters/two/keep"
                    "POST", "/api/stories/check"
                    "POST", "/api/stories/one/counter/portrait"
                    "POST", "/api/stories/one/counter/offer" ] do
                  let! answered = through (Llm.Unloaded "Wait for it.") method path
                  Expect.equal answered (200, "asked") path

              for readiness in [ Llm.Ready; Llm.Lacking "off" ] do
                  let! answered = through readiness "POST" "/api/stories/one/turns"
                  Expect.equal answered (200, "asked") "the request finds out by itself"
          } ]
