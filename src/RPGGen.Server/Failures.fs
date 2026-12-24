/// What the reader is told when a turn, an opening or a tear-out fails, and what the server keeps (#78). A model's
/// raw reply and an exception's message (which can name absolute paths) never reach the browser: the whole text
/// goes to the server log (stderr) and a failed "failure" span; the reader gets a short sentence. The log record sent beside
/// the trace says only what failed (#463).
module RPGGen.Server.Failures

open System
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

/// An exception: kept whole (message and stack), and a fixed sentence for the reader.
let ofException (what: string) (error: exn) =
    keep what $": {error.GetType().Name}" (string error)

    match chain error with
    | errors when errors |> List.exists (fun inner -> inner :? HttpRequestException) ->
        "the model server did not answer"
    | errors when errors |> List.exists (fun inner -> inner :? OperationCanceledException) -> "it was cancelled"
    | _ -> "the server hit an unexpected error (the details are in its log)"
