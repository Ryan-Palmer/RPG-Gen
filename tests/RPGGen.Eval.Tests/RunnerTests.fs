/// The story runner, without a model: a client whose every request fails stands in for LM Studio going away.
module RPGGen.Eval.Tests.RunnerTests

open System.Net.Http
open System.Threading
open System.Threading.Tasks
open Expecto
open RPGGen.Engine
open RPGGen.Eval

/// An HTTP handler that fails every request, counting them (a test's own sink).
type private Unreachable() =
    inherit HttpMessageHandler()
    let mutable requests = 0
    member _.Requests = requests

    override _.SendAsync(_, _) =
        Interlocked.Increment(&requests) |> ignore
        Task.FromException<HttpResponseMessage>(HttpRequestException "connection refused")

let private scenario: Runner.Scenario =
    { Name = "unreachable"
      Opening = "compass"
      Script = [ "Mira looks around."; "Bram waits." ] }

[<Tests>]
let tests =
    testList
        "runner"
        [ testTask "an opening that fails twice is a failed story, not a crashed run" {
              let handler = new Unreachable()

              let! pages, failures, retries =
                  task {
                      use http = new HttpClient(handler)
                      return! Runner.playOne (Pipeline.create http Llm.defaults) scenario 1 ignore
                  }

              Expect.isEmpty pages "no pages"
              Expect.equal failures 3 "the opening and both scripted turns count as failed turns"
              Expect.equal retries 1 "the opening was retried once"
              Expect.isGreaterThanOrEqual handler.Requests 2 "two attempts reached the model"
              let metrics = Metrics.ofStory pages failures retries
              Expect.equal metrics.TurnFailures 3 "in the story's metrics"
          }

          testTask "a transport error is retried once; a model error is not" {
              // The attempts, recorded (a test's own sink).
              let attempts = System.Collections.Concurrent.ConcurrentQueue<string>()

              let failing message () =
                  attempts.Enqueue message
                  failwith message

              let! thrown, retried = Runner.withRetry (failing "predict request failed")
              Expect.isTrue retried "retried"
              Expect.equal attempts.Count 2 "two attempts"
              Expect.isTrue (thrown |> Result.isError) "still failed"

              let! refused, retriedRefusal = Runner.withRetry (fun () -> Task.FromResult(Error "bad JSON"))
              Expect.isFalse retriedRefusal "a model error is not retried"
              Expect.equal refused (Error "bad JSON") "returned as is"
          } ]
