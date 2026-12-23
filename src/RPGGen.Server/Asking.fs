/// A call to the model that a reader waits for outside a turn (#43, #120, #42, #222): moves, an answer, a world, a brief.
module RPGGen.Server.Asking

open System
open System.Threading.Tasks
open Giraffe
open RPGGen.Server.Replies // after Giraffe: its json is ours

/// Run `work` once `waited` is done. What it throws is a 502, told to the reader as `what`; a reader who leaves cancels
/// it, and with it the model call.
let private after (waited: Pictures.Engraver -> Task) pictures (what: string) (work: HttpHandler) : HttpHandler =
    fun next ctx ->
        task {
            try
                do! (waited pictures).WaitAsync(ctx.RequestAborted)
                return! work next ctx
            with
            | :? OperationCanceledException when ctx.RequestAborted.IsCancellationRequested -> return Some ctx
            | error -> return! problem 502 (Failures.ofException what error) next ctx
        }

/// Work a player asked for, once any picture being drawn is done, as a turn would wait.
let afterPictures pictures = after Pictures.settled pictures

/// Work the page asks for on its own (suggested moves): the same wait, but nothing is hurried for it (Pictures.idle).
let whenIdle pictures = after Pictures.idle pictures

/// The model's reply as JSON, or a 502 told to the reader as `what`.
let answered (what: string) (reply: Result<'Reply, string>) : HttpHandler =
    match reply with
    | Ok reply -> json reply
    | Error error -> problem 502 (Failures.ofError what error)
