/// Server-sent events for a turn or an opening: the pipeline's events streamed to the browser as they happen.
module RPGGen.Server.Sse

open System
open System.Threading.Channels
open System.Threading.Tasks
open Microsoft.AspNetCore.Http
open Microsoft.FSharp.Reflection
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine

/// The event's case name ("NarrationDelta"), which is also its JSON tag.
let private eventName (event: Pipeline.TurnEvent) =
    (fst (FSharpValue.GetUnionFields(event, typeof<Pipeline.TurnEvent>))).Name

/// One `event: <Case>` + `data: <json>` per pipeline event. `run` gets the emitter and returns the outcome.
/// Returns only when `run` has finished, even if the client goes away mid-stream: the caller's cleanup (the
/// scribe's release) must not run while the pipeline may still append a page.
let stream (ctx: HttpContext) (run: (Pipeline.TurnEvent -> unit) -> Task<Result<Page, string>>) =
    task {
        ctx.Response.ContentType <- "text/event-stream"
        ctx.Response.Headers.CacheControl <- "no-cache"
        let channel = Channel.CreateUnbounded<Pipeline.TurnEvent>()

        // Catches its own errors, so awaiting it never throws.
        let work =
            task {
                try
                    let! outcome = run (channel.Writer.TryWrite >> ignore)

                    match outcome with
                    | Error error ->
                        channel.Writer.TryWrite(Pipeline.Failed(Failures.ofError "a page was not written" error))
                        |> ignore
                    | Ok _ -> ()
                with error ->
                    channel.Writer.TryWrite(Pipeline.Failed(Failures.ofException "a page was not written" error))
                    |> ignore

                channel.Writer.Complete()
            }

        let! streamFailure =
            task {
                try
                    do!
                        channel.Reader.ReadAllAsync(ctx.RequestAborted)
                        |> TaskSeq.iterAsync (fun event ->
                            task {
                                do!
                                    ctx.Response.WriteAsync(
                                        $"event: {eventName event}\ndata: {Json.serialize event}\n\n"
                                    )

                                do! ctx.Response.Body.FlushAsync()
                            })

                    return None
                with error ->
                    return Some error
            }

        do! work

        match streamFailure with
        // The client went away: nobody is left to tell.
        | Some(:? OperationCanceledException) when ctx.RequestAborted.IsCancellationRequested -> ()
        | Some error -> raise error
        | None -> ()
    }
