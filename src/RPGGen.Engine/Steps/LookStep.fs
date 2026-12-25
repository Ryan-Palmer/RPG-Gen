/// The revealed look (#243, docs/design/revealed-look.md): what the DM's arc made gets a look in place of its plain
/// public one (#238) once a page names it. Core picks what to ask for (PlayersView.lookJobs), gives the writer only
/// what the players have read (PlayersView.lookAsk: never the role, which is what keeps it out of the look) and keeps
/// the look (PlayersView.lookWritten); after PlayersView.lookAttempts refusals or failures the plain look stays. The
/// model writes the look alone: a sentence for a place or a thing, a person's fields for a person (#258, PersonLook).
module RPGGen.Engine.LookStep

open System
open System.Threading
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine.Shared

/// The look writer's call: what it is asked about and the request made of it, from LookPrompts.user. The answer is the look as it is stored.
type Writer = PlayersView.LookAsk -> string -> CancellationToken -> Task<Result<string, string>>

/// The look writer against the model. A transport error or a cancelled call is the call's failure (a refusal).
let writer (engine: Engine) : Writer =
    fun ask prompt ct ->
        task {
            use span = Telemetry.span "look"

            try
                match ask.Kind with
                | CastPerson ->
                    let! draft =
                        Llm.jsonAnswer<PersonLook.Draft> engine.PersonDescriber "personlook" Schema.personLook prompt ct

                    return draft |> Result.bind (PersonLook.text ask.Pronouns >> Result.mapError firstLine)
                | CastCreature
                | CastPlace
                | CastThing ->
                    let! draft = Llm.jsonAnswer<Schema.LookDraft> engine.Describer "look" Schema.look prompt ct
                    return draft |> Result.map _.Look
            with
            | :? OperationCanceledException -> return Error "the call was cancelled"
            | error -> return Error $"transport: {error.Message}"
        }

/// What a failed look shows all the same (#500), by `OutcomePrompts.plainAsk`. The page goes on without a call that fails.
let plain (engine: Engine) (request: string option) (ct: CancellationToken) =
    task {
        match request with
        | None -> return None, []
        | Some prompt ->
            use _span = Telemetry.span "plainlook"
            let! draft, call = tryJson<Schema.LookDraft> engine.Describer "look" Schema.look prompt ct

            return
                draft |> Result.toOption |> Option.map _.Look.Trim() |> Option.filter ((<>) ""),
                [ { call with Agent = "plainlook" } ]
    }

/// What the looks of one step did: their events (LookWritten, and LookRefused for each refusal or failure), and the
/// problems, one line each, for the log.
type Looks =
    { Events: Event list
      Problems: string list }

/// The looks after the last of `pages` (their arc events included): one call for each entity Core gives, in its order.
/// `ct` is the looks' own deadline: a call it stops is a refusal like any other.
let write (call: Writer) (pages: Page list) (ct: CancellationToken) : Task<Looks> =
    task {
        let world = Evolve.ofPages pages

        let! results =
            PlayersView.lookJobs pages world
            |> inOrder (fun (entity, ask) ->
                task {
                    let! drafted =
                        task {
                            try
                                return! (call ask (LookPrompts.user world.Bible ask) ct).WaitAsync ct
                            with :? OperationCanceledException ->
                                return Error "no look within the deadline"
                        }

                    match drafted |> Result.bind (PlayersView.lookWritten pages world entity) with
                    | Ok event -> return event, None
                    | Error problem -> return LookRefused(entity, problem), Some $"the look of {ask.Name}: {problem}"
                })

        return
            { Events = List.map fst results
              Problems = List.choose snd results }
    }
