/// The metrics sent to the OpenTelemetry viewer (#463), read off the wire (Collector.fs).
module RPGGen.Server.Tests.MetricsTests

open System
open System.Net
open System.Net.Http
open System.Text
open System.Threading.Tasks
open Expecto
open Microsoft.Extensions.AI
open RPGGen.Engine
open RPGGen.Server.Tests.Collector

/// A model server that answers every chat with one word and its token counts.
let private model =
    { new HttpMessageHandler() with
        member _.SendAsync(_, _) =
            let reply =
                """{"id":"1","object":"chat.completion","created":1,"model":"stub","choices":[{"index":0,"message":{"role":"assistant","content":"Yes"},"finish_reason":"stop"}],"usage":{"prompt_tokens":11,"completion_tokens":2,"total_tokens":13}}"""

            Task.FromResult(
                new HttpResponseMessage(
                    HttpStatusCode.OK,
                    Content = new StringContent(reply, Encoding.UTF8, "application/json")
                )
            ) }

[<Tests>]
let tests =
    testSequenced
    <| testList
        "metrics"
        [ testTask "a model call sends its tokens and its duration" {
              do!
                  collecting (fun address received ->
                      task {
                          let exporting = Telemetry.export "rpggen-tests" address
                          use http = new HttpClient(model)
                          let chat = Llm.chatClient http Llm.defaults
                          let! _ = chat.GetResponseAsync "Is it raining?"
                          exporting.Dispose()
                          let sent = received.Of "Metrics"
                          Expect.stringContains sent "gen_ai.client.token.usage" "tokens"
                          Expect.stringContains sent "gen_ai.client.operation.duration" "duration"
                          Expect.isFalse (sent.Contains "raining") "and no words of the call"
                      })
          } ]
