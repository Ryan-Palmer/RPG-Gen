/// The metrics sent to the OpenTelemetry viewer (#463), read off the wire (Collector.fs).
module RPGGen.Server.Tests.MetricsTests

open System
open System.Collections.Concurrent
open System.Diagnostics
open System.Diagnostics.Metrics
open System.Net
open System.Net.Http
open System.Text
open System.Threading.Tasks
open Expecto
open Microsoft.Extensions.AI
open RPGGen.Engine
open RPGGen.Server.Tests.Collector

/// The metrics sent while `work` runs.
let private sentBy (work: unit -> Task) =
    task {
        let sent = TaskCompletionSource<string>()

        do!
            collecting (fun address received ->
                task {
                    let exporting = Telemetry.export "rpggen-tests" address
                    do! work ()
                    exporting.Dispose()
                    sent.SetResult(received.Of "Metrics")
                })

        return! sent.Task
    }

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
              let! sent =
                  sentBy (fun () ->
                      task {
                          use http = new HttpClient(model)
                          let! _ = (Llm.chatClient http Llm.defaults).GetResponseAsync "Is it raining?"
                          ()
                      })

              Expect.stringContains sent "gen_ai.client.token.usage" "tokens"
              Expect.stringContains sent "gen_ai.client.operation.duration" "duration"
              Expect.isFalse (sent.Contains "raining") "and no words of the call"
          }

          testTask "a page sends its steps' times and the waits for its picture and its first sound, and no story" {
              let! sent = sentBy (fun () -> VoiceTests.pageOf "a-secret-story")

              for name in [ "rpggen.step.duration"; "rpggen.page.time_to_picture"; "rpggen.page.time_to_first_sound" ] do
                  Expect.stringContains sent name "sent"

              Expect.stringContains sent "rpggen.step" "the step's tag"
              Expect.isFalse (sent.Contains "a-secret-story") "no story"
          }

          test "the last page's picture, drawn before the next turn, is no wait of a reader's" {
              use run = new Activity("page")
              run.Start() |> ignore
              use listener = new MeterListener()
              let heard = ConcurrentQueue<float>()

              listener.InstrumentPublished <-
                  Action<Instrument, MeterListener>(fun instrument listener ->
                      if instrument.Name = "rpggen.page.time_to_picture" then
                          listener.EnableMeasurementEvents instrument)

              listener.SetMeasurementEventCallback<float>(fun _ value _ _ ->
                  if Activity.Current = run then
                      heard.Enqueue value)

              listener.Start()
              Telemetry.sinceReady Telemetry.timeToPicture
              Expect.isEmpty heard "no page was ready"
              Telemetry.pageReady ()
              Telemetry.sinceReady Telemetry.timeToPicture
              Expect.equal heard.Count 1 "one wait"
          }

          testTask "the card's memory is sent in bytes, and nothing when it cannot be read" {
              let read (answer: Result<int, string>) : Task<string> =
                  task {
                      use _gauge = Gpu.gauge (fun _ -> Task.FromResult answer)
                      return! sentBy (fun () -> Task.CompletedTask)
                  }

              let! (away: string) = read (Error "no card")
              Expect.isFalse (away.Contains "hw.gpu.memory.usage") "silent"
              let! sent = read (Ok 30500)
              Expect.stringContains sent "hw.gpu.memory.usage" "sent"
              Expect.stringContains sent (latin (BitConverter.GetBytes(30500L * 1024L * 1024L))) "in bytes"
          }

          testTask "of .NET's own metrics, only the app's memory is sent" {
              let! sent = sentBy (fun () -> Task.CompletedTask)
              Expect.stringContains sent "dotnet.process.memory.working_set" "memory"
              Expect.isFalse (sent.Contains "dotnet.thread_pool") "no more"
          } ]
