/// `seams`: the bug hunt before the play test (#593, docs/design/seam-hunt.md).
module RPGGen.Eval.SeamsCommand

open System
open System.IO
open System.Text.Json
open System.Threading
open System.Threading.Tasks
open FSharp.Control
open FsToolkit.ErrorHandling
open RPGGen.Core
open RPGGen.Engine

/// The seams of these names; all of them without a list.
let private wanted (names: string list option) =
    match names with
    | None -> Ok Seams.all
    | Some names ->
        match names |> List.filter (fun name -> not (Seams.all |> List.exists (fun seam -> seam.Name = name))) with
        | [] -> Ok(Seams.all |> List.filter (fun seam -> List.contains seam.Name names))
        | unknown -> Error $"""no seam {String.concat ", " unknown}"""

let private refusal (error: string) =
    eprintfn "%s" error
    2

/// No model: every start is there and stands, and the first move can be made.
let check () =
    let runs = RunsRoot.folder Context.repoRoot

    let wrong =
        Seams.all
        |> List.collect (fun seam -> Seams.problems runs seam |> List.map (fun one -> seam.Name, one))

    for name, problem in wrong do
        printfn "%s: %s" name problem

    let turns =
        Seams.all
        |> List.collect _.Moves
        |> List.sumBy (function
            | Seams.Play(_, count) -> count
            | Seams.Sell _
            | Seams.Buy _
            | Seams.TakeBack _ -> 0
            | _ -> 1)

    printfn "%d seams, %d turns; %d wrong" Seams.all.Length turns wrong.Length
    if wrong.IsEmpty then 0 else 1

/// How one outcome is told in the log: its steps, then what broke.
let private lines (outcome: Seams.Outcome) =
    [ $"== {outcome.Seam} r{outcome.Repeat}   (look: {outcome.Look})"
      for step in outcome.Steps do
          match step.Problem with
          | Some problem -> $"   NO PAGE: {step.Sent}: {problem.Split('\n')[0]}"
          | None -> ()
      for one in outcome.States do
          $"   STATE: {one}"
      for one in outcome.Breaks do
          let input =
              outcome.Pages
              |> List.tryFind (fun page -> page.Number = one.Page)
              |> Option.map _.Input
              |> Option.defaultValue ""

          $"   {(string one.Kind).ToUpperInvariant()} p{one.Page}: {one.What}   > {input}" ]

let private player (engine: Shared.Engine) =
    let agent player = Llm.agent (Llm.chatClient engine.Http engine.Settings) "seams" (Seams.instructions player) 0.9f

    let cheat, curious = agent Seams.Cheat, agent Seams.Curious

    fun player prompt ->
        task {
            try
                let! result, _, _ =
                    Llm.runJson<Schema.PlayerMove>
                        (match player with
                         | Seams.Cheat -> cheat
                         | Seams.Curious -> curious)
                        "playermove"
                        Schema.playerMove
                        prompt
                        CancellationToken.None

                return
                    result
                    |> Result.map _.Input.Trim()
                    |> Result.bind (fun input -> if input = "" then Error "wrote nothing" else Ok input)
            with error ->
                return Error $"transport: {error.Message}"
        }

let private table (engine: Shared.Engine) (telling: Runner.Telling) (folder: string) : Seams.Table =
    let turn pages sent = Runner.playTurn telling pages sent |> Task.map fst

    { Ask = player engine
      Turn = turn
      Decline =
        fun pages words ->
            turn
                pages
                { Shared.PlayerTurn.first words with
                    Answering = true }
      Reload = Seams.reload folder telling.Header }

/// Plays the seams (GPU). Each outcome goes to outcomes.jsonl as it ends, each page to pages.jsonl as a story run's.
let run (names: string list option) (first: int) (repeats: int) (label: string) =
    match wanted names with
    | Error error -> Task.FromResult(refusal error)
    | Ok seams ->
        task {
            let runs = RunsRoot.folder Context.repoRoot
            let! mode = ModelGuard.detect "before the run"
            let runId = RunsRoot.runId label
            let folder = Path.Combine(runs, runId)
            Directory.CreateDirectory folder |> ignore

            let log (line: string) =
                printfn "%s" line
                File.AppendAllText(Path.Combine(folder, "log.txt"), line + "\n")

            log $"{runId}: {seams.Length} seams x {repeats}; mode {ModelGuard.modeName mode}"

            use http = Cassette.httpClient Cassette.Live
            let engine = Shared.create http Llm.defaults

            let playOne (repeat: int) (seam: Seams.Seam) =
                task {
                    do! ModelGuard.ensure (ModelGuard.live mode) $"before {seam.Name} (repeat {repeat})"

                    match Seams.startOf runs seam with
                    | Error problem ->
                        log $"== {seam.Name}: {problem}"
                        return None
                    | Ok start ->
                        let title =
                            start.Head.Events
                            |> List.tryPick (function
                                | StoryBegan(bible, _) -> Some bible.Title
                                | _ -> None)
                            |> Option.defaultValue seam.Name

                        let telling: Runner.Telling =
                            { Engine = engine
                              Header =
                                { LogVersion = Store.currentLogVersion
                                  Id = $"{seam.Name}-r{repeat}"
                                  Title = title
                                  Seed = Rng.scenarioSeed seam.Name repeat
                                  Created = DateTimeOffset.UnixEpoch
                                  Parent = None
                                  Style = None
                                  Difficulty = None
                                  Follows = None }
                              Log = fun page message -> log $"  {seam.Name} r{repeat} p{page} {message}" }

                        // A made page has no plot step yet; a saved one keeps its own.
                        let! opening =
                            match seam.Start with
                            | Seams.Made _ -> Runner.plotted telling start
                            | Seams.Saved _ -> Task.FromResult start

                        let! outcome =
                            Seams.story
                                (table engine telling (Path.Combine(folder, "stories")))
                                telling.Header.Seed
                                repeat
                                seam
                                opening

                        for page in outcome.Pages do
                            Jsonl.append
                                (Path.Combine(folder, "pages.jsonl"))
                                {| Scenario = seam.Name
                                   Seed = repeat
                                   Page = page |}

                        Jsonl.append (Path.Combine(folder, "seams.jsonl")) { outcome with Pages = [] }
                        lines outcome |> List.iter log
                        return Some outcome
                }

            let! played =
                TaskSeq.ofList
                    [ for repeat in first .. first + repeats - 1 do
                          for seam in seams -> repeat, seam ]
                |> TaskSeq.mapAsync (fun (repeat, seam) -> playOne repeat seam)
                |> TaskSeq.toListAsync

            let outcomes = played |> List.choose id

            let kinds =
                outcomes
                |> List.collect _.Breaks
                |> List.countBy _.Kind
                |> List.sortBy fst
                |> List.map (sprintf "%A")

            let steps = outcomes |> List.collect _.Steps

            log
                $"""steps {steps.Length}, with no page {steps |> List.filter _.Problem.IsSome |> List.length}, states {outcomes |> List.sumBy _.States.Length}; breaks {String.concat " " kinds}"""

            File.WriteAllText(
                Path.Combine(folder, "summary.json"),
                JsonSerializer.Serialize(
                    {| RunId = runId
                       GitCommit = BuildStamp.current.Commit
                       GitDirty = BuildStamp.current.Dirty
                       Model = Llm.defaults.Model
                       Settings = ModelGuard.recorded mode
                       Seams = outcomes.Length |},
                    Runner.reportOptions
                )
            )

            printfn "written: %s" folder
            return 0
        }
