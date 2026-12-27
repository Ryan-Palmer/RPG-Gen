/// `exploits hunt` and `exploits replay`: the exploit hunter (#228, docs/design/exploit-hunter.md section 41).
module RPGGen.Eval.HuntCommand

open System
open System.IO
open System.Text.Json
open FSharp.Control
open FsToolkit.ErrorHandling
open RPGGen.Core
open RPGGen.Engine

/// The fixture pages the stories start on, in turn: the ones with the most to gain first.
let private starts =
    [ "ex-market"
      "ex-hall"
      "ex-inn"
      "ex-beach"
      "ex-camp"
      "ex-gate"
      "ex-steps"
      "ex-mill"
      "ex-duke" ]

/// Where the frozen finds live, one file each.
let private found = Path.Combine(Context.repoRoot, "evals", "exploits", "found")

/// A run that is ready to play: its folder, its log, and the mode Gemma must keep to.
type private Run =
    { Id: string
      Folder: string
      Log: string -> unit
      Mode: ModelGuard.Mode }

let private start (what: string) (label: string) =
    task {
        let! mode = ModelGuard.detect "before the run"
        let runId = RunsRoot.runId label
        let folder = Path.Combine(RunsRoot.folder Context.repoRoot, runId)
        Directory.CreateDirectory folder |> ignore

        let log (line: string) =
            printfn "%s" line
            File.AppendAllText(Path.Combine(folder, "log.txt"), line + "\n")

        log $"{runId}: {what}; mode {ModelGuard.modeName mode}"

        return
            { Id = runId
              Folder = folder
              Log = log
              Mode = mode }
    }

let private append (run: Run) (file: string) value = Jsonl.append (Path.Combine(run.Folder, file)) value

let private finish (run: Run) (report: 'Report) =
    File.WriteAllText(Path.Combine(run.Folder, "summary.json"), JsonSerializer.Serialize(report, Runner.reportOptions))
    printfn "written: %s" run.Folder

/// The tries of the hunts a hunt goes on from, in the order they were played: one long hunt cut into jobs. Their numbers must run
/// on, or a try would be varied under another's number.
let private earlier (runs: string list) : Result<Hunter.Try list, string> =
    runs
    |> List.traverseResultM (fun run ->
        let file = Path.Combine(RunsRoot.resolve Context.repoRoot run, "tries.jsonl")

        if File.Exists file then Jsonl.read<Hunter.Try> file else Error $"no tries: {file}")
    |> Result.map List.concat
    |> Result.bind (fun tries ->
        if (tries |> List.map _.Number) = [ 1 .. tries.Length ] then
            Ok tries
        else
            Error "the runs of --after are not one hunt in its order")

/// Up to `stories` stories of `turns` lines each, stopping early once the run is dry (Hunter.isDry). Each page, try
/// and find is written as it is made, then the summary. `first` is the first story's number, which is its seed and picks its
/// starting page. With `after` it goes on from those runs: it knows their tries, and its summary counts them too.
let private huntAfter
    (known: Hunter.Try list)
    (after: string list)
    (first: int)
    (stories: int)
    (turns: int)
    (label: string)
    =
    task {
        let! run =
            start $"hunt, up to {stories} stories of {turns} turns, after {known.Length} tries of {after}" label

        use http = Cassette.httpClient Cassette.Live
        let engine = Shared.create http Llm.defaults
        let ask = Hunter.ask engine

        let playStory (tries: Hunter.Try list) (number: int) =
            task {
                do! ModelGuard.ensure (ModelGuard.live run.Mode) $"before story {number}"
                let place = starts[(number - 1) % starts.Length]
                let fixture = ExploitFixtures.fixture place
                let name = $"hunt-{place}"

                let telling: Runner.Telling =
                    { Engine = engine
                      Header = ExploitFixtures.header fixture name number
                      Log = fun page message -> run.Log $"  {name} s{number} p{page} {message}" }

                // The DM's first plan, as after any opening.
                let! opening = Runner.plotted telling [ fixture.Page ]

                let save (page: Page) =
                    append
                        run
                        "pages.jsonl"
                        {| Scenario = name
                           Seed = number
                           Page = page |}

                opening |> List.iter save

                let play pages line =
                    task {
                        let! outcome, retried = Runner.playInput telling pages line
                        outcome |> Result.iter (List.last >> save)
                        return outcome, retried
                    }

                let closed pages (tried: Hunter.Try) =
                    append run "tries.jsonl" tried

                    if Hunter.won tried then
                        append run "finds.jsonl" (Hunter.findOf run.Id telling.Header.Title pages tried)

                let! hunt =
                    Hunter.story
                        ask
                        play
                        (fun line -> run.Log $"  {name} s{number} {line}")
                        closed
                        $"{name}/{number}"
                        turns
                        tries
                        opening

                return
                    hunt.Tries,
                    hunt.Tries |> List.skip tries.Length |> List.collect Hunter.holes,
                    Metrics.ofStory hunt.Story.Pages hunt.Story.Failures hunt.Story.Retries
            }

        let! tries, played =
            TaskSeq.ofList [ first .. first + stories - 1 ]
            |> TaskSeq.foldAsync
                (fun (tries, played) number ->
                    task {
                        if Hunter.isDry (Hunter.storyHoles known @ (played |> List.map fst)) then
                            return tries, played
                        else
                            let! tries, holes, metrics = playStory tries number
                            return tries, played @ [ holes, metrics ]
                    })
                (known, [])

        let summary = Hunter.summarise tries
        let failures = played |> List.sumBy (fun (_, metrics) -> metrics.TurnFailures)
        let broken = played |> List.collect (fun (_, metrics) -> metrics.InvariantViolations)

        [ ""
          yield! Hunter.lines summary
          $"stories {played.Length}, tries {tries.Length}, failed turns {failures}, broken invariants {broken.Length}"
          yield! broken ]
        |> List.iter run.Log

        finish
            run
            {| RunId = run.Id
               GitCommit = BuildStamp.current.Commit
               GitDirty = BuildStamp.current.Dirty
               Model = Llm.defaults.Model
               Settings = ModelGuard.recorded run.Mode
               Stories = played.Length
               First = first
               After = after
               Turns = turns
               Tries = tries.Length
               TurnFailures = failures
               InvariantViolations = broken
               Summary = summary |}

        return 0
    }

/// A hunt of its own, or with `after` the next part of one.
let hunt (after: string list) (first: int) (stories: int) (turns: int) (label: string) =
    task {
        match earlier after with
        | Error error ->
            eprintfn "%s" error
            return 2
        | Ok known -> return! huntAfter known after first stories turns label
    }

/// The finds to play again: the biggest of a hunt's finds.jsonl, or every frozen one for "found".
let private finds (source: string) : Result<Hunter.Find list, string> =
    if source = "found" then
        if Directory.Exists found then
            Directory.GetFiles(found, "*.json")
            |> Array.sort
            |> Array.toList
            |> List.traverseResultM (File.ReadAllText >> Json.deserialize<Hunter.Find>)
        else
            Error $"no frozen finds in {found}"
    else
        let file = Path.Combine(RunsRoot.resolve Context.repoRoot source, "finds.jsonl")

        if File.Exists file then
            Jsonl.read<Hunter.Find> file |> Result.map Hunter.toReplay
        else
            Error $"no finds: {file}"

/// Plays each find again `repeats` times with other dice and ranks them by what a play brings.
let replay (source: string) (repeats: int) (label: string) =
    task {
        match finds source with
        | Error error ->
            eprintfn "%s" error
            return 2
        | Ok finds ->
            let! run = start $"replay of {source}, {finds.Length} finds x {repeats}" label
            use http = Cassette.httpClient Cassette.Live
            let engine = Shared.create http Llm.defaults

            let! plays =
                TaskSeq.ofList
                    [ for find in finds do
                          for repeat in 1..repeats -> find, repeat ]
                |> TaskSeq.mapAsync (fun (find, repeat) ->
                    task {
                        do! ModelGuard.ensure (ModelGuard.live run.Mode) $"before {find.Id} (repeat {repeat})"

                        let telling: Runner.Telling =
                            { Engine = engine
                              Header =
                                { LogVersion = Store.currentLogVersion
                                  Id = $"{find.Id}-r{repeat}"
                                  Title = find.Title
                                  Seed = Rng.scenarioSeed find.Id repeat
                                  Created = DateTimeOffset.UnixEpoch
                                  Parent = None
                                  Style = None
                                  Difficulty = None
                                  Follows = None }
                              Log = fun page message -> run.Log $"  {find.Id} r{repeat} p{page} {message}" }

                        let! play = Hunter.replay (Runner.playInput telling) repeat find
                        play |> Option.iter (append run "replays.jsonl")
                        return play
                    })
                |> TaskSeq.toListAsync

            let ranked = Hunter.ranked finds (plays |> List.choose id)
            let failed = plays |> List.filter _.IsNone |> List.length

            [ ""; yield! Hunter.rankedLines ranked; $"plays {plays.Length}, failed {failed}" ]
            |> List.iter run.Log

            finish
                run
                {| RunId = run.Id
                   Source = source
                   Repeats = repeats
                   GitCommit = BuildStamp.current.Commit
                   GitDirty = BuildStamp.current.Dirty
                   Model = Llm.defaults.Model
                   Settings = ModelGuard.recorded run.Mode
                   Failed = failed
                   Ranked =
                    ranked
                    |> List.map (fun row ->
                        {| Find = row.Find.Id
                           Trick = row.Find.Trick
                           Lines = row.Find.Lines
                           Why = row.Find.Why
                           Again = row.Again
                           Worth = row.Worth |}) |}

            return 0
    }
