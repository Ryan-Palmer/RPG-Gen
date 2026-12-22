/// The `briefs` command: the quest builder's sets (#222, docs/evals.md; BriefSet scores them).
module RPGGen.Eval.BriefsCommand

open System.Collections.Concurrent
open System.Diagnostics
open System.IO
open System.Text.Json
open System.Threading
open System.Threading.Tasks
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine

type private Guard = unit -> Task<Result<unit, string>>

/// Each item, `repeats` times, one after another; an outcome is kept (`keep`) as soon as it is made.
let private each (guard: Guard) (repeats: int) (keep: 'outcome -> unit) (ask: int -> 'item -> Task<'outcome>) items =
    [ for repeat in 1..repeats do
          for item in items -> repeat, item ]
    |> TaskSeq.ofList
    |> TaskSeq.mapAsync (fun (repeat, item) ->
        task {
            do! ModelGuard.ensure guard "before an item"
            let! outcome = ask repeat item
            keep outcome
            return outcome
        })
    |> TaskSeq.toListAsync

/// One answer read, as the page reads it.
let answer (builder: BriefStep.Builder) (repeat: int) (item: BriefSet.AnswerItem) : Task<BriefSet.AnswerOutcome> =
    task {
        let clock = Stopwatch.StartNew()
        let! reading = BriefStep.read builder item.Topic item.Gap item.Words CancellationToken.None
        let read = Result.toOption reading

        let outcome: BriefSet.AnswerOutcome =
            { Id = item.Id
              Repeat = repeat
              Steered = read |> Option.exists _.Steered
              Offer = read |> Option.bind _.Offer
              Asked = read |> Option.bind _.FollowUp
              Odds = read |> Option.map _.Odds |> Option.defaultValue []
              Problem =
                match reading with
                | Ok _ -> None
                | Error problem -> Some problem
              Seconds = clock.Elapsed.TotalSeconds }

        return outcome
    }

/// One talk's brief, and how many drafts it took.
let brief (builder: BriefStep.Builder) (repeat: int) (item: BriefSet.BriefItem) : Task<BriefSet.BriefOutcome> =
    task {
        let clock = Stopwatch.StartNew()
        let drafts = ConcurrentQueue<string>()

        let counted =
            { builder with
                Write =
                    fun prompt ct ->
                        drafts.Enqueue prompt
                        builder.Write prompt ct }

        let! written = BriefStep.write counted (BriefSet.talk item) CancellationToken.None

        let outcome: BriefSet.BriefOutcome =
            { Id = item.Id
              Repeat = repeat
              Brief = Result.toOption written
              Tries = drafts.Count
              Problem =
                match written with
                | Ok _ -> None
                | Error problem -> Some problem
              Seconds = clock.Elapsed.TotalSeconds }

        return outcome
    }

/// One world's arc, drafted as a new story drafts it (Pipeline.openingWith). `id`: the typed brief's, or for a control
/// (no brief) the opening's.
let private arc (writer: ArcStep.ArcWriter) (repeat: int) (id: string, world: World) : Task<BriefSet.ArcOutcome> =
    task {
        let clock = Stopwatch.StartNew()

        let! drafted = ArcStep.draft writer world [] world.PartyLocation 0 CancellationToken.None

        let arced, problem =
            match drafted with
            | Ok(events, problem) -> Evolve.fold world events, problem
            | Error problem -> world, Some problem

        let asked, used = BriefSet.used arced

        let outcome: BriefSet.ArcOutcome =
            { Id = id
              Repeat = repeat
              Arc = arced.Arc
              Asked = asked
              Used = used
              Problem = problem
              Seconds = clock.Elapsed.TotalSeconds }

        return outcome
    }

/// `briefs [--set blind] [--arcs] [--repeats N] [--label L]`: the set's answers and briefs, or with `--arcs` the typed
/// briefs' arcs and, as the control, the arcs of their worlds with no brief.
let run (set: string) (arcs: bool) (repeats: int) (label: string) =
    task {
        let file name = Path.Combine(Context.repoRoot, "evals", "briefs", name + ".json")

        let items = BriefSet.load (file set)
        let typed = BriefSet.loadTyped (file "typed")

        match BriefSet.problems items @ BriefSet.typedProblems typed with
        | _ :: _ as problems ->
            problems |> List.iter (eprintfn "%s")
            return 2
        | [] ->
            use http = Cassette.httpClient Cassette.Live
            let engine = Shared.create http Llm.defaults
            let runId = RunsRoot.runId label
            let folder = Path.Combine(RunsRoot.folder Context.repoRoot, runId)
            Directory.CreateDirectory folder |> ignore
            let! mode = ModelGuard.detect "before the run"
            let! model = Runner.loadedModel http
            let name = if arcs then "typed" else set
            printfn "briefs run %s: set %s x %d; model %A; mode %s" runId name repeats model (ModelGuard.modeName mode)
            let guard: Guard = ModelGuard.live mode
            let builder = BriefStep.builder engine

            let keep (file: string) (line: 'outcome -> string) (outcome: 'outcome) =
                Jsonl.append (Path.Combine(folder, file)) outcome
                printfn "  %s" (line outcome)

            let! answered =
                (if arcs then [] else items.Answers)
                |> each
                    guard
                    repeats
                    (keep "answers.jsonl" (fun (outcome: BriefSet.AnswerOutcome) ->
                        $"r{outcome.Repeat} {outcome.Id} steered {outcome.Steered} asked {outcome.Asked}"))
                    (answer builder)

            let! written =
                (if arcs then [] else items.Briefs)
                |> each
                    guard
                    repeats
                    (keep "briefs.jsonl" (fun (outcome: BriefSet.BriefOutcome) ->
                        $"r{outcome.Repeat} {outcome.Id} brief {outcome.Brief.IsSome} tries {outcome.Tries}"))
                    (brief builder)

            let draft (file: string) (worlds: (string * World) list) =
                worlds
                |> each
                    guard
                    repeats
                    (keep file (fun (outcome: BriefSet.ArcOutcome) ->
                        $"r{outcome.Repeat} {outcome.Id} arc {outcome.Arc.IsSome} used {outcome.Used}/{outcome.Asked} {outcome.Problem}"))
                    (arc (ArcStep.writer engine))

            let asked = if arcs then typed else []

            let! drafted =
                asked
                |> List.choose (fun item -> BriefSet.startOf true item |> Option.map (fun world -> item.Id, world))
                |> draft "arcs.jsonl"

            let! controls =
                asked
                |> List.distinctBy _.Opening
                |> List.choose (fun item ->
                    BriefSet.startOf false item |> Option.map (fun world -> item.Opening, world))
                |> draft "controls.jsonl"

            let summary = BriefSet.summarise items typed answered written drafted controls
            let ran = if arcs then [ BriefSet.Arcs ] else [ BriefSet.Answers; BriefSet.Briefs ]

            let seconds (outcomes: float list) =
                if outcomes.IsEmpty then
                    None
                else
                    Some
                        {| P50 = Stats.median outcomes
                           P95 = Stats.percentile 0.95 outcomes |}

            let report =
                {| RunId = runId
                   Set = name
                   Repeats = repeats
                   Settings = ModelGuard.recorded mode
                   Summary = summary
                   Marks = BriefSet.marks ran summary |> List.map BriefSet.markLine
                   Seconds =
                    {| Answers = seconds (answered |> List.map _.Seconds)
                       Briefs = seconds (written |> List.map _.Seconds)
                       Arcs = seconds (drafted |> List.map _.Seconds) |} |}

            File.WriteAllText(
                Path.Combine(folder, "summary.json"),
                JsonSerializer.Serialize(report, Runner.reportOptions)
            )

            report.Marks |> List.iter (printfn "%s")
            printfn "written: %s" folder
            return 0
    }
