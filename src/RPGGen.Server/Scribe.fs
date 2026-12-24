/// One scribe per story: a MailboxProcessor that knows whether a page is being written, so a story gets one
/// turn at a time and a tear-out never lands in the middle of a turn. The turn itself runs in the request
/// handler (it streams to the browser); the scribe only hands out and takes back the pen.
module RPGGen.Server.Scribe

open System
open System.Collections.Concurrent
open System.Threading.Tasks
open RPGGen.Engine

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

/// A tear-out waiting in the mailbox. `Start` decides, once, whether the work runs: the scribe sets it to true
/// as it starts the work, a caller that gave up waiting sets it to false, and whichever comes first wins. So a
/// tear-out whose caller was told NotAnswering never runs later. `Reply` carries the outcome.
type private TearOutRequest =
    { Work: unit -> Result<unit, string>
      Start: TaskCompletionSource<bool>
      Reply: TaskCompletionSource<Result<unit, Refusal>> }

type private Message =
    | Take of Claim * AsyncReplyChannel<Result<Claim, Refusal>>
    | Release of Claim
    | TearOut of TearOutRequest
    /// Is a page being written? Asked without taking the pen (#43: no suggestion call while a turn runs).
    | Writing of AsyncReplyChannel<Result<bool, Refusal>>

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
    | Writing reply, state ->
        reply.Reply(Ok state.IsBusy)
        state
    | TearOut request, State.Busy holder ->
        request.Reply.TrySetResult(Error Refusal.Busy) |> ignore
        State.Busy holder
    | TearOut request, Idle ->
        // False when the caller has already given up: then the work must not run.
        if request.Start.TrySetResult true then
            let outcome =
                try
                    request.Work() |> Result.mapError Failed
                with error ->
                    Error(Failed(Failures.ofException "a tear-out failed" error))

            request.Reply.TrySetResult outcome |> ignore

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
                            Log.write "Scribe" (Log.because $"story {id}: a message failed" error.Message)
                            state

                    return! serve next
                }

            serve Idle)

    agent.Error.Add(fun error -> Log.write "Scribe" (Log.because $"story {id}: stopped" error.Message))
    agent.Start()
    Scribe agent

let private scribes = ConcurrentDictionary<string, Lazy<Scribe>>()

/// The story's scribe, started on first use. Lazy, so two racing requests cannot start two.
let forStory (id: string) = scribes.GetOrAdd(id, fun id -> lazy (start id)).Value

/// True once the story's scribe has been started (scribes live as long as the server).
let isStarted (id: string) = scribes.ContainsKey id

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

/// Is a page being written now? Never takes the pen, so it cannot refuse a turn; a scribe that does not answer in time
/// counts as writing.
let isWriting scribe =
    task {
        let! outcome = ask scribe Writing
        return outcome |> Result.defaultValue true
    }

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

/// Run `work` (the tear-out) while no turn is being written, waiting at most `wait` for the scribe to start it.
/// NotAnswering means the work has not run and never will; once started, its outcome is awaited.
let tearOutWithin (wait: TimeSpan) (Scribe agent) (work: unit -> Result<unit, string>) =
    task {
        let request =
            { Work = work
              Start = TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously)
              Reply = TaskCompletionSource<Result<unit, Refusal>>(TaskCreationOptions.RunContinuationsAsynchronously) }

        agent.Post(TearOut request)
        let! first = Task.WhenAny(request.Reply.Task :> Task, Task.Delay wait)

        if obj.ReferenceEquals(first, request.Reply.Task) then
            return request.Reply.Task.Result
        elif request.Start.TrySetResult false then
            return Error NotAnswering
        else
            // The scribe started the work before we gave up: its outcome is on the way.
            return! request.Reply.Task
    }

/// Run `work` (the tear-out) while no turn is being written (`tearOutWithin` the scribe's usual 5 s).
let tearOut scribe (work: unit -> Result<unit, string>) = tearOutWithin timeout scribe work
