/// The revealed look (#243, docs/design/revealed-look.md): what the DM's arc made gets a look in place of its plain
/// public one (#238) once a page names it. Core picks the jobs (PlayersView.lookJobs), gives the writer only what the
/// players have read (PlayersView.lookAsk), and keeps a look only if it uses no word of the secret role
/// (PlayersView.lookWritten); after PlayersView.lookAttempts refusals Core builds the look itself. The model writes the
/// look text alone.
module RPGGen.Engine.LookStep

open System
open System.Threading
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine.Shared

/// The look writer's call: its request, from LookPrompts.user.
type Writer = string -> CancellationToken -> Task<Result<Schema.LookDraft, string>>

/// The look writer against the model. A transport error or a cancelled call is the call's failure (a refusal).
let writer (engine: Engine) : Writer =
    fun prompt ct ->
        task {
            use span = Telemetry.span "look"

            try
                let! result, _, _ = Llm.runJson<Schema.LookDraft> engine.Describer "look" Schema.look prompt ct
                return result |> Result.mapError firstLine
            with
            | :? OperationCanceledException -> return Error "the call was cancelled"
            | error -> return Error $"transport: {error.Message}"
        }

/// What the looks of one step did: their events (LookWritten, and LookRefused for each refusal or failure), and the
/// problems, one line each, for the log.
type Looks =
    { Events: Event list
      Problems: string list }

/// The looks after the last of `pages` (their arc events included): one call for each job Core gives, in its order.
/// `ct` is the looks' own deadline: a call it stops is a refusal like any other.
let write (call: Writer) (pages: Page list) (ct: CancellationToken) : Task<Looks> =
    task {
        let world = Evolve.ofPages pages

        let! results =
            PlayersView.lookJobs pages world
            |> inOrder (fun job ->
                task {
                    match job with
                    | PlayersView.Built event -> return event, None
                    | PlayersView.Ask(entity, ask) ->
                        let! drafted =
                            task {
                                try
                                    return! (call (LookPrompts.user world.Bible ask) ct).WaitAsync ct
                                with :? OperationCanceledException ->
                                    return Error "no look within the deadline"
                            }

                        match
                            drafted |> Result.bind (fun draft -> PlayersView.lookWritten pages world entity draft.Look)
                        with
                        | Ok event -> return event, None
                        | Error problem ->
                            return LookRefused(entity, problem), Some $"the look of {ask.Name}: {problem}"
                })

        return
            { Events = List.map fst results
              Problems = List.choose snd results }
    }
