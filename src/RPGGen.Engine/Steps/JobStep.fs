/// Side jobs' one call (#272, docs/design/jobs.md section 3): the words of the jobs that code rolled for a town.
module RPGGen.Engine.JobStep

open System
open System.Threading
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine.Shared

/// The call: the kinds of place offered, how many jobs, the request.
type JobWriter = string list -> int -> string -> CancellationToken -> Task<Result<JobDraft.Jobs, string>>

let writer (engine: Engine) : JobWriter =
    let agent =
        Llm.agent (Llm.chatClient engine.Http engine.Settings) "jobwriter" JobPrompts.writer 0.8f

    fun kinds count prompt ct ->
        task {
            use span = Telemetry.span "jobs"

            let! result =
                task {
                    try
                        let! result, _, _ =
                            Llm.runJson<JobDraft.Jobs> agent "jobs" (Schema.jobWords kinds count) prompt ct

                        return result
                    with
                    | :? OperationCanceledException -> return Error "the call was cancelled"
                    | error -> return Error $"transport: {error.Message}"
                }

            match result with
            | Error error -> span.Fail error
            | Ok _ -> ()

            return result |> Result.mapError firstLine
        }

/// The words of `rolls`, checked by code, with one retry.
let word (write: JobWriter) (world: World) (pages: Page list) (rolls: JobRoll list) (ct: CancellationToken) =
    let taken =
        [ yield! world.Characters.Values |> Seq.map _.Name
          yield! world.Locations.Values |> Seq.map _.Name
          yield! world.Items.Values |> Seq.map _.Name
          yield! world.Arc |> Option.map _.Cast |> Option.defaultValue [] |> List.map _.Name ]

    let kinds = rolls |> List.collect _.Places |> List.map _.Kind |> List.distinct

    let check (draft: JobDraft.Jobs) =
        match Jobs.problems taken rolls draft with
        | [] -> Ok draft.Jobs
        | problems -> Error problems

    ArcStep.twice (write kinds rolls.Length) check (JobPrompts.user world pages rolls) ct
