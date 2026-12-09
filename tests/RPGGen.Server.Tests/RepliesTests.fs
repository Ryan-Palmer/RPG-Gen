/// Story ids from URLs: anything not shaped like one is a 404 before the handler (and its scribe) runs.
module RPGGen.Server.Tests.RepliesTests

open System.IO
open System.Threading.Tasks
open Expecto
open Microsoft.AspNetCore.Http
open Giraffe
open RPGGen.Server

/// Run the guarded handler on `id`: the status, the body, and whether the inner handler ran.
let private guarded (id: string) =
    task {
        let context = DefaultHttpContext()
        let body = new MemoryStream()
        context.Response.Body <- body
        let reached = TaskCompletionSource<string>()

        let inner (story: string) : HttpHandler =
            fun next ctx ->
                reached.TrySetResult story |> ignore
                next ctx

        let finish: HttpFunc = fun ctx -> Task.FromResult(Some ctx)
        let! _ = Replies.storyId inner id finish context
        let text = System.Text.Encoding.UTF8.GetString(body.ToArray())
        return context.Response.StatusCode, text, reached.Task.IsCompleted
    }

[<Tests>]
let tests =
    testList
        "replies"
        [ testTask "a bad story id is a 404 and the handler never runs" {
              for bad in [ ".."; "../stories"; @"..\.."; "C:"; "Upper-Case"; "a b" ] do
                  let! status, body, reached = guarded bad
                  Expect.equal status 404 bad
                  Expect.isFalse reached $"the handler did not run for {bad}"
                  Expect.stringContains body "no such story" "a plain message"
          }

          testTask "a well-formed id reaches the handler" {
              let! status, _, reached = guarded "20261209-101500-the-silver-compass"
              Expect.equal status 200 "untouched"
              Expect.isTrue reached "the handler ran"
          } ]
