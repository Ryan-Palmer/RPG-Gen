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

/// What the stream carries: the pipeline's events, and the DM screen's (#212) when the request asks for them.
type private Streamed =
    | Turn of Pipeline.TurnEvent
    | Screen of DmScreen.Screen

/// One SSE block. A DM screen event is `event: Screen` with the `DmScreen.Screen` (`{"Called": ...}` or
/// `{"PageShown": ...}`) as its data.
let private block (streamed: Streamed) =
    match streamed with
    | Turn event -> $"event: {eventName event}\ndata: {Json.serialize event}\n\n"
    | Screen screen -> $"event: Screen\ndata: {Json.serialize screen}\n\n"

/// One `event: <Case>` + `data: <json>` per pipeline event, and one `event: Screen` per DM screen event. `run` gets the
/// two emitters and returns the outcome. Returns only when `run` has finished, even if the client goes away
/// mid-stream: the caller's cleanup (the scribe's release) must not run while the pipeline may still append a page.
let streamWith
    (ctx: HttpContext)
    (run: (Pipeline.TurnEvent -> unit) -> (DmScreen.Screen -> unit) -> Task<Result<Page, string>>)
    =
    task {
        ctx.Response.ContentType <- "text/event-stream"
        ctx.Response.Headers.CacheControl <- "no-cache"
        let channel = Channel.CreateUnbounded<Streamed>()
        let send = channel.Writer.TryWrite >> ignore

        // Catches its own errors, so awaiting it never throws.
        let work =
            task {
                try
                    let! outcome = run (Turn >> send) (Screen >> send)

                    match outcome with
                    | Error error -> send (Turn(Pipeline.Failed(Failures.ofError "a page was not written" error)))
                    | Ok _ -> ()
                with error ->
                    send (Turn(Pipeline.Failed(Failures.ofException "a page was not written" error)))

                channel.Writer.Complete()
            }

        let! streamFailure =
            task {
                try
                    do!
                        channel.Reader.ReadAllAsync(ctx.RequestAborted)
                        |> TaskSeq.iterAsync (fun streamed ->
                            task {
                                do! ctx.Response.WriteAsync(block streamed)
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

/// `streamWith` for a run with no DM screen events.
let stream (ctx: HttpContext) (run: (Pipeline.TurnEvent -> unit) -> Task<Result<Page, string>>) =
    streamWith ctx (fun emit _ -> run emit)
