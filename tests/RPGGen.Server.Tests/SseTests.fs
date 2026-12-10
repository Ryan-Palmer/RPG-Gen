/// Streaming a turn: the stream ends only when the turn has, even if the client goes away.
module RPGGen.Server.Tests.SseTests

open System
open System.IO
open System.Threading
open System.Threading.Tasks
open Expecto
open Microsoft.AspNetCore.Http
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Server

[<Tests>]
let tests =
    testList
        "sse"
        [ testTask "a client that goes away mid-turn does not end the stream before the turn" {
              let aborted = new CancellationTokenSource()
              let context = DefaultHttpContext()
              context.RequestAborted <- aborted.Token
              context.Response.Body <- new MemoryStream()
              let started = TaskCompletionSource<unit>(TaskCreationOptions.RunContinuationsAsynchronously)

              let finish =
                  TaskCompletionSource<Result<Page, string>>(TaskCreationOptions.RunContinuationsAsynchronously)

              // A turn that emits, then waits (ignoring cancellation, as a page append would) until told to finish.
              let streaming =
                  Sse.stream context (fun emit ->
                      emit (Pipeline.Stage "narrating")
                      started.TrySetResult() |> ignore
                      finish.Task)

              do! started.Task
              aborted.Cancel()
              let! first = Task.WhenAny(streaming, Task.Delay 300)
              Expect.isFalse (obj.ReferenceEquals(first, streaming)) "still waiting for the turn"
              finish.SetResult(Error "done")
              do! streaming
              Expect.isTrue streaming.IsCompletedSuccessfully "ends quietly once the turn has finished"
              aborted.Dispose()
          }

          testTask "every event is written as event + data" {
              let context = DefaultHttpContext()
              let body = new MemoryStream()
              context.Response.Body <- body

              do!
                  Sse.stream context (fun emit ->
                      emit (Pipeline.Stage "rolling")
                      Task.FromResult(Error "no model"))

              let text = Text.Encoding.UTF8.GetString(body.ToArray())
              Expect.stringContains text "event: Stage\ndata: " "the stage"
              Expect.stringContains text "event: Failed\ndata: " "the failure"
          } ]
