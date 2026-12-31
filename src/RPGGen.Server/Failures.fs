/// What the reader is told when a turn, an opening or a tear-out fails, and what the server keeps (#78). A model's
/// raw reply and an exception's message (which can name absolute paths) never reach the browser: the whole text
/// goes to the server log (stderr) and a failed "failure" span; the reader gets a short sentence. The log record sent beside
/// the trace says only what failed (#463).
module RPGGen.Server.Failures

open System
open System.ClientModel
open System.Net.Http
open Microsoft.Extensions.Logging
open RPGGen.Engine

/// The longest message a reader is shown.
let longest = 200

/// Keep the whole text in the server log and in telemetry's span; the log record has `what` and `kind` alone.
let private keep (what: string) (kind: string) (detail: string) =
    eprintfn $"{what}: {detail}"
    use span = Telemetry.span "failure"
    span.Tag("rpggen.failure", detail)
    span.Fail what
    Log.send LogLevel.Error $"{what}{kind} (the reason is in the server's console log)"

/// The reader's part of an error from the engine or the store: its first line, which is written for the reader
/// (later lines carry detail, such as the model's raw reply), at most `longest` characters.
let readerPart (error: string) =
    let first = error.Split('\n') |> Array.head |> _.Trim()

    if first.Length <= longest then first else first.Substring(0, longest - 1).TrimEnd() + "…"

/// An error from the engine or the store: kept whole, and its first line for the reader.
let ofError (what: string) (error: string) =
    keep what "" error
    readerPart error

/// The inner exceptions of `error`, itself first.
let private chain (error: exn) =
    Some error
    |> List.unfold (Option.map (fun (current: exn) -> current, Option.ofObj current.InnerException))

/// What helps when the model is at fault. The player has it on their own machine.
let private seeModel = "see that LM Studio is running with its model loaded"

/// An exception: kept whole (message and stack), and a fixed sentence for the reader.
let ofException (what: string) (error: exn) =
    keep what $": {error.GetType().Name}" (string error)

    match chain error with
    // Also a stream that broke off in the middle of a page (#594). Not every IOException: a full disk is one too.
    | errors when
        errors
        |> List.exists (function
            | :? HttpRequestException
            | :? HttpIOException
            | :? Net.Sockets.SocketException -> true
            | :? ClientResultException as failed -> failed.Status = 0
            | _ -> false)
        ->
        $"the storyteller's model did not answer: {seeModel}"
    | errors when
        errors
        |> List.exists (function
            | :? ClientResultException as failed -> failed.Status >= 400
            | _ -> false)
        ->
        $"the storyteller's model answered with an error: {seeModel}"
    // Nobody reads this of a page that its reader left; the rest are calls that ran out of time.
    | errors when errors |> List.exists (fun inner -> inner :? OperationCanceledException) ->
        $"the storyteller's model took too long to answer: {seeModel}"
    | _ -> "something went wrong in the storybook (its log has the details)"
