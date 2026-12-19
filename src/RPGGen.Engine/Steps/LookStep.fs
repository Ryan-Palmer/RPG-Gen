/// The revealed look (#243, docs/design/revealed-look.md): what the DM's arc made gets a look in place of its plain
/// public one (#238). Core picks what still wears the plain look (PlayersView.plain), gives the writer only what the
/// players may know (PlayersView.lookAsk) and keeps a look only if it uses no word of the secret role
/// (PlayersView.lookWritten). The model writes the look text alone.
module RPGGen.Engine.LookStep

open System
open System.Threading
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine.Shared

/// The look writer's call: its request, from LookPrompts.user.
type Writer = string -> CancellationToken -> Task<Result<Schema.LookDraft, string>>

/// The look writer against the model. A transport error or a cancelled call is the call's failure: the plain look
/// stays and is asked for again at the next plot step.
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

/// The looks to write after the last of `pages` (their arc events included): one call for each entity Core picks, in
/// its order. The events Core kept, and the problems of the ones it did not (for the log).
let write (call: Writer) (pages: Page list) (ct: CancellationToken) : Task<Event list * string list> =
    task {
        let world = Evolve.ofPages pages

        let! written =
            PlayersView.plain pages world
            |> inOrder (fun entity ->
                task {
                    match PlayersView.lookAsk pages world entity with
                    | None -> return Error $"{entity}: not in the world"
                    | Some ask ->
                        let! drafted = call (LookPrompts.user world.Bible ask) ct

                        return
                            drafted
                            |> Result.bind (fun draft -> PlayersView.lookWritten pages world entity draft.Look)
                            |> Result.mapError (fun problem -> $"the look of {ask.Name}: {problem}")
                })

        return
            written |> List.choose Result.toOption,
            written
            |> List.choose (fun result ->
                match result with
                | Error problem -> Some problem
                | Ok _ -> None)
    }
