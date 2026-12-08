/// One scribe per story: a MailboxProcessor that knows whether a page is being written, so a story gets one
/// turn at a time and a tear-out never lands in the middle of a turn. The turn itself runs in the request
/// handler (it streams to the browser); the scribe only hands out and takes back the pen.
module RPGGen.Server.Scribe

open System
open System.Collections.Concurrent

/// Why the scribe said no.
type Refusal =
    /// A turn is being written (HTTP 409).
    | Busy
    /// The scribe did not answer in time (HTTP 503).
    | NotAnswering
    /// The work itself failed (HTTP 400).
    | Failed of string

/// Whose turn holds the pen. A claim's own token, so a release can only end that claim.
type Claim = private Claim of Guid

type private State =
    | Idle
    | Busy of Claim

type private Message =
    | Take of Claim * AsyncReplyChannel<Result<Claim, Refusal>>
    | Release of Claim
    | TearOut of (unit -> Result<unit, string>) * AsyncReplyChannel<Result<unit, Refusal>>

type Scribe = private Scribe of MailboxProcessor<Message>

let private answer state message =
    match message, state with
    | Take(claim, reply), Idle ->
        reply.Reply(Ok claim)
        State.Busy claim
    | Take(_, reply), State.Busy holder ->
        reply.Reply(Error Refusal.Busy)
        State.Busy holder
    | Release claim, State.Busy holder when claim = holder -> Idle
    | Release _, state -> state
    | TearOut(_, reply), State.Busy holder ->
        reply.Reply(Error Refusal.Busy)
        State.Busy holder
    | TearOut(work, reply), Idle ->
        let outcome =
            try
                work () |> Result.mapError Failed
            with error ->
                Error(Failed error.Message)

        reply.Reply outcome
        Idle

/// A message that throws must not stop the scribe (a dead MailboxProcessor leaves every later caller
/// waiting), so each one is answered inside try/with and the state carries on.
let private start (id: string) =
    let agent =
        new MailboxProcessor<Message>(fun inbox ->
            // The usual MailboxProcessor loop: the async builder trampolines `return!`, so the stack does not grow.
            let rec serve state =
                async {
                    let! message = inbox.Receive()

                    let next =
                        try
                            answer state message
                        with error ->
                            eprintfn "scribe %s: %s" id error.Message
                            state

                    return! serve next
                }

            serve Idle)

    agent.Error.Add(fun error -> eprintfn "scribe %s stopped: %s" id error.Message)
    agent.Start()
    Scribe agent

let private scribes = ConcurrentDictionary<string, Lazy<Scribe>>()

/// The story's scribe, started on first use. Lazy, so two racing requests cannot start two.
let forStory (id: string) =
    scribes.GetOrAdd(id, fun id -> lazy (start id)).Value

let private timeout = TimeSpan.FromSeconds 5.0

let private ask (Scribe agent) build =
    task {
        let! reply = agent.PostAndTryAsyncReply(build, int timeout.TotalMilliseconds) |> Async.StartAsTask

        return
            match reply with
            | Some outcome -> outcome
            | None -> Error NotAnswering
    }

/// Give the pen back (only the claim that holds it can).
let release (Scribe agent) claim = agent.Post(Release claim)

/// Take the pen: Ok with the claim if no turn is being written. Every Ok must be followed by `release`.
/// If the scribe does not answer in time, the claim is released anyway: the mailbox is first in, first out,
/// so a late grant of this claim is undone straight after it, and a refusal is left alone.
let claim scribe =
    task {
        let claim = Claim(Guid.NewGuid())
        let! outcome = ask scribe (fun reply -> Take(claim, reply))

        match outcome with
        | Error NotAnswering -> release scribe claim
        | _ -> ()

        return outcome
    }

/// Run `work` (the tear-out) while no turn is being written.
let tearOut scribe (work: unit -> Result<unit, string>) =
    ask scribe (fun reply -> TearOut(work, reply))
