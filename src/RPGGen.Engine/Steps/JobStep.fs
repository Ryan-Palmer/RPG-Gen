/// Side jobs' call (#272, docs/design/jobs.md section 3): the words of a job that code rolled, one call for each.
module RPGGen.Engine.JobStep

open System
open System.Threading
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine.Shared

/// The call: the job, the request.
type JobWriter = JobRoll -> string -> CancellationToken -> Task<Result<JobDraft.Job, string>>

let writer (engine: Engine) : JobWriter =
    let agent = Llm.agent (Llm.chatClient engine.Http engine.Settings) "jobwriter" JobPrompts.writer 0.8f

    fun roll prompt ct ->
        task {
            use span = Telemetry.span "jobs"

            let! result =
                task {
                    try
                        let! result, _, _ = Llm.runJson<JobDraft.Job> agent "job" (Schema.jobWords roll) prompt ct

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

/// The names in the world that a new person, place or thing may not have.
let taken (world: World) =
    [ yield! world.Characters.Values |> Seq.map _.Name
      yield! world.Locations.Values |> Seq.map _.Name
      yield! world.Items.Values |> Seq.map _.Name
      yield! world.Arc |> Option.map _.Cast |> Option.defaultValue [] |> List.map _.Name ]

/// The words of `rolls` in order, each checked by code with one retry. One that fails costs only itself.
let word (write: JobWriter) (world: World) (pages: Page list) (rolls: JobRoll list) (ct: CancellationToken) =
    let names (job: JobDraft.Job) =
        job.PlaceName :: job.PersonName :: (job.Object |> Option.map _.Name |> Option.toList)

    let rec go (used: string list) (left: JobRoll list) =
        task {
            match left with
            | [] -> return []
            | roll :: rest ->
                let check job =
                    match Jobs.problems used roll job with
                    | [] -> Ok job
                    | problems -> Error problems

                let! made = ArcStep.twice (write roll) check (JobPrompts.user world pages roll) ct
                let! others = go (used @ (made |> Result.map names |> Result.defaultValue [])) rest
                return (roll, made) :: others
        }

    go (taken world) rolls
