/// What the server and the store say, once for the console and once for the local OpenTelemetry viewer (#463). The console
/// (and `.run/logs/app.log`) hears every message whole. A log record is sent only while `Telemetry.export` runs, and it
/// leaves out the reason (`Note.Why`): a reason can hold a model's reply, a prompt or the player's words. It carries the
/// trace id of the span it is made under, so the viewer shows it beside its turn.
module RPGGen.Engine.Log

open System
open System.Collections.Concurrent
open Microsoft.Extensions.Logging

/// One message. `What` is our own words, ids and numbers, and is sent; `Why` stays on the console.
type Note =
    { Level: LogLevel
      What: string
      Why: string option }

/// Something went wrong and the server carries on; the words are all our own.
let fault (what: string) =
    { Level = LogLevel.Warning
      What = what
      Why = None }

/// `fault` with its reason: the text of an error, which nothing vouches for.
let because (what: string) (why: string) = { fault what with Why = Some why }

/// Something that is no fault.
let news (what: string) =
    { fault what with
        Level = LogLevel.Information }

/// The whole message, as the console has it.
let text (note: Note) =
    match note.Why with
    | None -> note.What
    | Some why -> $"{note.What} ({why})"

/// Who sends records on: one for each running `Telemetry.export` (none in tests, nor in an eval that sends no traces).
let private senders = ConcurrentDictionary<Guid, ILogger>()

/// Send records to `logger` until the result is disposed.
let sendTo (logger: ILogger) : IDisposable =
    let id = Guid.NewGuid()
    senders[id] <- logger

    { new IDisposable with
        member _.Dispose() = senders.TryRemove id |> ignore }

/// Send one record, and write nothing on the console: for a caller that has written its own line there.
let send (level: LogLevel) (message: string) =
    for sender in senders.Values do
        sender.Log(level, "{Message}", message)

/// Write a message of `part` ("Voice", "Store") to stderr, and send it without its reason.
let write (part: string) (note: Note) =
    eprintfn "%s: %s" part (text note)

    let kept = if note.Why.IsSome then " (the reason is in the server's console log)" else ""

    send note.Level $"{part}: {note.What}{kept}"

/// A start-up line: to stdout, and sent as information.
let started (message: string) =
    printfn "%s" message
    send LogLevel.Information message
