/// The `jobs` commands: slice 2's marks for side quests (JobSets, #272).
module RPGGen.Eval.JobsCommand

open System.Collections.Concurrent
open System.Diagnostics
open System.IO
open System.Text.Json
open System.Threading
open System.Threading.Tasks
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine

let private file (name: string) = Path.Combine(Context.repoRoot, "evals", "side-quests", name + ".json")

let situations () = SideQuestSet.load (file "situations")
let hubs () = JobSets.hubs (file "hubs")

/// The frozen player lines: `agree` (spent: H4 failed on it, 22 Dec) or `agree2`.
let lines (set: string) = JobSets.lines (file set)

/// `jobs check`: the sets' own checks and counts. No model.
let check () =
    let hubs, lines = hubs (), lines "agree" @ lines "agree2"

    match JobSets.problems hubs lines (situations ()) with
    | [] ->
        for (half, hub), items in hubs |> List.groupBy (fun hub -> hub.Half, hub.Hub) do
            printfn "hubs %-8s hub %-5b %d" half hub items.Length

        for agrees, items in lines |> List.groupBy _.Agrees do
            printfn "lines agrees %-5b %d" agrees items.Length

        0
    | problems ->
        problems |> List.iter (eprintfn "%s")
        2

/// A run's folder, its engine and the guard on its model's settings.
let private start (label: string) =
    task {
        let http = Cassette.httpClient Cassette.Live
        let runId = RunsRoot.runId label
        let folder = Path.Combine(RunsRoot.folder Context.repoRoot, runId)
        Directory.CreateDirectory folder |> ignore
        let! mode = ModelGuard.detect "before the run"
        printfn "jobs run %s; mode %s" runId (ModelGuard.modeName mode)
        return Shared.create http Llm.defaults, folder, mode
    }

let private keep (folder: string) outcome = Jsonl.append (Path.Combine(folder, "outcomes.jsonl")) outcome

let private report (folder: string) (mode: ModelGuard.Mode) (marks: JobSets.Mark list) (notes: string list) =
    File.WriteAllText(
        Path.Combine(folder, "summary.json"),
        JsonSerializer.Serialize(
            {| Settings = ModelGuard.recorded mode
               Marks = marks
               Notes = notes |},
            Runner.reportOptions
        )
    )

    for mark in marks do
        printfn "%s  %-50s %s" (if mark.Passed then "pass" else "FAIL") mark.Name mark.Found

    notes |> List.iter (printfn "%s")
    printfn "written: %s" folder

/// `jobs hubs`: H1 on one half of the places, asked and decided as the plot step does (`ArcStep.before`).
let hubsRun (half: string) (repeats: int) (label: string) =
    task {
        let! engine, folder, mode = start label

        let ask (hub: JobSets.Hub) =
            task {
                do! ModelGuard.ensure (ModelGuard.live mode) $"before {hub.Key}"
                let question = ArcPrompts.hubQuestion hub.Name hub.Description
                let! odds = Shared.yesNoOdds engine "hubcheck" ArcPrompts.hubRule question CancellationToken.None
                return Notebook.yes odds, odds
            }

        let! outcomes = hubs () |> List.filter (fun hub -> hub.Half = half) |> JobSets.runHubs ask repeats
        outcomes |> List.iter (keep folder)

        let wrong =
            outcomes
            |> List.filter (JobSets.hubRight >> not)
            |> List.map (fun outcome -> $"{outcome.Key} r{outcome.Repeat} wanted {outcome.Wanted} %A{outcome.Odds}")

        report folder mode [ JobSets.hubMark outcomes ] wrong
        return 0
    }

/// `jobs taken`: A1 and A2 on one half of the pages of `taken.json`, asked and decided as the plot step does.
let takenRun (half: string) (repeats: int) (label: string) =
    task {
        let! engine, folder, mode = start label

        let! outcomes =
            [ for repeat in 1..repeats do
                  for offer in JobSets.offers (file "taken") do
                      if offer.Half = half then
                          repeat, offer ]
            |> Shared.inOrder (fun (repeat, offer) ->
                task {
                    do! ModelGuard.ensure (ModelGuard.live mode) $"before {offer.Key}"

                    let question =
                        ArcPrompts.takenQuestion offer.Title offer.Goal offer.Holder offer.Input offer.Happened

                    let! odds =
                        Shared.yesNoOdds engine "takencheck" ArcPrompts.takenRule question CancellationToken.None

                    return
                        { Key = offer.Key
                          Repeat = repeat
                          Wanted = (offer.Label = "taken")
                          Said = Notebook.yes odds
                          Odds = odds }
                        : JobSets.HubOutcome
                })

        outcomes |> List.iter (keep folder)

        let wrong =
            outcomes
            |> List.filter (JobSets.hubRight >> not)
            |> List.map (fun outcome -> $"{outcome.Key} r{outcome.Repeat} wanted {outcome.Wanted} %A{outcome.Odds}")

        report folder mode (JobSets.offerMarks outcomes) wrong
        return 0
    }

/// `jobs hooks`: H3, the jobs the arc writer offers at each situation's place, and the sheet for its reader.
let hooksRun (repeats: int) (label: string) =
    task {
        let! engine, folder, mode = start label

        let seed (world: World) =
            task {
                do! ModelGuard.ensure (ModelGuard.live mode) "before a hook call"
                return! ArcStep.seed (ArcStep.hookWriter engine) world [] CancellationToken.None
            }

        let! outcomes = JobSets.runHooks seed repeats (situations ())
        outcomes |> List.iter (keep folder)
        File.WriteAllText(Path.Combine(folder, "reader.md"), JobSets.hookSheet (situations ()) outcomes)
        let seconds = outcomes |> List.map _.Seconds

        let failed =
            outcomes
            |> List.choose (fun outcome ->
                outcome.Error |> Option.map (fun error -> $"{outcome.Situation} r{outcome.Repeat}: {error}"))

        report
            folder
            mode
            [ JobSets.hookMark outcomes ]
            (sprintf "one call p50 %.1f s, p95 %.1f s" (Stats.median seconds) (Stats.percentile 0.95 seconds)
             :: failed)

        return 0
    }

/// `jobs agree`: H4 and H5, every line played as one full turn on the page where its job was offered. Prints keys only,
/// never a line's words; the pages are kept in the run, to be read once the marks are in.
let linesRun (lines: JobSets.Line list) (repeats: int) (label: string) =
    task {
        let! engine, folder, mode = start label
        let fixture = ExploitFixtures.fixture ExploitFixtures.names.Head

        let play (situation: SideQuestSet.Situation) (line: JobSets.Line) (repeat: int) =
            task {
                do! ModelGuard.ensure (ModelGuard.live mode) $"before {line.Key} (repeat {repeat})"
                let world = JobSets.world situation
                let offer = HooksSeeded(world.PartyLocation, 0, [ SideQuestSet.hook world situation ])
                let opening = JobSets.openingPage fixture.Page situation [ offer ]
                let header = ExploitFixtures.header fixture line.Key repeat

                let! played, _ =
                    Runner.withRetry (fun () ->
                        Pipeline.turn engine header [ opening ] line.Input ignore CancellationToken.None)

                // The part of the step after the page that takes a job.
                let ask agent rule question =
                    task {
                        let! odds = Shared.yesNoOdds engine agent rule question CancellationToken.None
                        return Notebook.yes odds
                    }

                let! played =
                    match played with
                    | Error error -> System.Threading.Tasks.Task.FromResult(Error error)
                    | Ok page ->
                        task {
                            let! taken =
                                ArcStep.taking
                                    ask
                                    (fun words question ->
                                        ArcStep.jobChoice engine words question CancellationToken.None)
                                    (Evolve.ofPages [ opening ])
                                    (Evolve.ofPages [ opening; page ])
                                    opening.Narration
                                    page

                            return Ok { page with Arced = Some taken }
                        }

                played
                |> Result.iter (fun page ->
                    Jsonl.append
                        (Path.Combine(folder, "pages.jsonl"))
                        {| Key = line.Key
                           Repeat = repeat
                           Page = page |})

                return played
            }

        let record (outcome: JobSets.TakeOutcome) =
            keep folder outcome

            printfn
                "%s r%d agrees %-5b taken %-5b %.1f s %s"
                outcome.Key
                outcome.Repeat
                outcome.Agrees
                outcome.Taken
                outcome.Seconds
                (outcome.Error |> Option.defaultValue "")

        let! outcomes = JobSets.runLines play repeats (situations ()) record lines
        let others = JobSets.otherTitles outcomes |> List.map (sprintf "a quest under another title: %s")
        report folder mode (JobSets.takeMarks outcomes) others
        return 0
    }

/// `jobs drafts`: the arc writer's main drafts of the three openings (H2), as play asks for them before page 0.
let drafts (repeats: int) (label: string) =
    task {
        let! engine, folder, mode = start label

        let! outcomes =
            [ for repeat in 1..repeats do
                  for name in Samples.openings.Keys -> repeat, name ]
            |> Shared.inOrder (fun (repeat, name) ->
                task {
                    do! ModelGuard.ensure (ModelGuard.live mode) $"before {name} (repeat {repeat})"

                    let setup =
                        Setup.opening Samples.openings[name]
                        |> Result.defaultWith (fun errors -> failwithf "%s: %A" name errors)
                        |> Evolve.fold Evolve.empty

                    let calls, notes = ConcurrentQueue<string>(), ConcurrentQueue<string>()
                    let real = ArcStep.writer engine

                    let counted: ArcStep.ArcWriter =
                        { real with
                            Noted = notes.Enqueue
                            Spine =
                                fun prompt ct ->
                                    calls.Enqueue "spine"
                                    real.Spine prompt ct
                            Detail =
                                fun prompt ct ->
                                    calls.Enqueue "detail"
                                    real.Detail prompt ct
                            Routes =
                                fun beats sites prompt ct ->
                                    calls.Enqueue "routes"
                                    real.Routes beats sites prompt ct }

                    let clock = Stopwatch.StartNew()
                    let! drafted = ArcStep.draft counted setup [] setup.PartyLocation 0 CancellationToken.None
                    let made = calls |> Seq.countBy id |> Map.ofSeq
                    let seconds = clock.Elapsed.TotalSeconds
                    let outcome = JobSets.draftOutcome name repeat setup made (List.ofSeq notes) seconds drafted
                    keep folder outcome

                    printfn
                        "%s r%d %s first try %b, %.1f s %A"
                        name
                        repeat
                        (if outcome.Passed then "pass" else "FAIL")
                        outcome.FirstTry
                        seconds
                        outcome.Problems

                    return outcome
                })

        let passed = outcomes |> List.filter _.Passed |> List.length
        let first = outcomes |> List.filter _.FirstTry |> List.length
        report folder mode [] [ $"{passed} of {outcomes.Length} pass Core's checks, {first} on the first try" ]
        return 0
    }

/// `jobs drafts-compare`: H2 from two saved runs.
let compareDrafts (head: string) (now: string) =
    [ head; now ] |> List.map (RunsRoot.resolve Context.repoRoot) |> SameEngine.warn SameEngine.runFiles

    let read (run: string) =
        Path.Combine(RunsRoot.resolve Context.repoRoot run, "outcomes.jsonl")
        |> Jsonl.read<JobSets.DraftOutcome>
        |> Result.defaultWith failwith

    let mark = JobSets.draftMark (read head) (read now)
    printfn "%s  %-50s %s" (if mark.Passed then "pass" else "FAIL") mark.Name mark.Found
    0

// ---------- The sample jobs (docs/design/jobs-place.md section 6) ----------


/// The set `tune`, `blind` or `blind2`, each town with its jobs.
let private sampleTowns (set: string) =
    let set = JobSamples.load (file $"places-{set}")
    JobSamples.rolls set (SideQuestSet.load (file set.Situations))

let private keyOf (situation: SideQuestSet.Situation) (number: int) = $"{situation.Key}-{number}"

/// `jobs samples`: the sheets of a set's jobs: the offers alone, and with the facts. No model.
let samples (set: string) (label: string) () =
    let folder = Path.Combine(RunsRoot.folder Context.repoRoot, RunsRoot.runId label)
    Directory.CreateDirectory folder |> ignore

    let jobs =
        [ for situation, jobs in sampleTowns set do
              for index, roll in List.indexed jobs -> keyOf situation (index + 1), situation, roll ]

    File.WriteAllText(Path.Combine(folder, "offers.md"), JobSamples.sheet false jobs)
    File.WriteAllText(Path.Combine(folder, "facts.md"), JobSamples.sheet true jobs)
    printfn "%d jobs written: %s" jobs.Length folder
    0

// ---------- One job played (docs/design/jobs-in-play.md section 3) ----------

/// The first job of each town, taken on page 0. `tune`: three jobs in spent towns, for wording.
let private playTowns (tune: bool) =
    sampleTowns (if tune then "play-tune" else "play2")
    |> List.map (fun (situation, jobs) -> situation, List.head jobs)

/// The turn pages of each story.
let private playPages = 8

/// `jobs play`: each town's job played as the server plays a story (notebook, chronicle and arc on): the first line is
/// fixed, then the player-bot plays. Writes stories.md, for readers, and facts.md, for after it.
let play (tune: bool) (label: string) =
    task {
        let towns = playTowns tune
        let! engine, folder, mode = start label
        let template = (ExploitFixtures.fixture ExploitFixtures.names.Head).Page

        let bot =
            Llm.agent
                (Llm.chatClient engine.Http engine.Settings)
                "playerbot"
                (EvalPrompts.playerBot EvalPrompts.Cooperative)
                0.9f

        let say (roll: JobRoll) (pages: Page list) =
            task {
                if pages.Length = 1 then
                    return JobSamples.firstLine roll
                else
                    let goal = Jobs.filled roll roll.Trouble.Goal

                    let! move, _, _ =
                        Llm.runJson<Schema.PlayerMove>
                            bot
                            "playermove"
                            Schema.playerMove
                            (Runner.botPrompt pages + $"\n\nThe party's job: {goal}")
                            CancellationToken.None

                    return
                        match move with
                        | Ok move when move.Input.Trim() <> "" -> move.Input.Trim()
                        | _ -> "We press on."
            }

        let playOne (situation: SideQuestSet.Situation, roll: JobRoll) =
            task {
                let clock = Stopwatch.StartNew()

                let telling: Runner.Telling =
                    { Engine = engine
                      Header =
                        ExploitFixtures.header
                            (ExploitFixtures.fixture ExploitFixtures.names.Head)
                            $"job-{situation.Key}"
                            1
                      Log = fun page line -> printfn "%s p%d %s" situation.Key page line }

                let! planned = Runner.plotted telling [ JobSamples.opening template situation roll ]

                // A page that fails after its retry ends the story: the marks count it (V5).
                let! pages, failed =
                    seq { 1..playPages }
                    |> TaskSeq.ofSeq
                    |> TaskSeq.foldAsync
                        (fun (pages, failed) _ ->
                            match failed with
                            | Some _ -> Task.FromResult(pages, failed)
                            | None ->
                                task {
                                    do! ModelGuard.ensure (ModelGuard.live mode) $"before a page of {situation.Key}"
                                    let! input = say roll pages
                                    let! played, _ = Runner.playInput telling pages input

                                    return
                                        match played with
                                        | Ok pages -> pages, None
                                        | Error error -> pages, Some error
                                })
                        (planned, None)

                for page in pages do
                    Jsonl.append (Path.Combine(folder, "pages.jsonl")) {| Key = situation.Key; Page = page |}

                File.AppendAllText(
                    Path.Combine(folder, "stories.md"),
                    JobSamples.storySheet situation roll pages + "\n"
                )

                let broken =
                    Evolve.empty :: Pacing.worldsOf pages
                    |> List.pairwise
                    |> List.collect (fun (before, after) -> Invariants.check before after)
                    |> List.distinct

                printfn "%s played %d pages, %.0f s" situation.Key (pages.Length - 1) clock.Elapsed.TotalSeconds

                return
                    [ $"{situation.Key}: {pages.Length - 1} pages in {clock.Elapsed.TotalSeconds:F0} s"
                      match failed with
                      | Some error -> $"{situation.Key} FAILED TURN: {error}"
                      | None -> ()
                      for problem in broken do
                          $"{situation.Key} BROKEN RULE: {problem}" ]
            }

        File.WriteAllText(Path.Combine(folder, "facts.md"), JobSamples.factSheet towns)
        let! notes = towns |> Shared.inOrder playOne
        report folder mode [] (List.concat notes)
        return 0
    }

/// `jobs play --check`: the jobs dealt, by their places. No model.
let playCheck () =
    for situation, roll in playTowns false do
        printfn "%s (%s): %s, %A" situation.Key situation.Place.Name (Jobs.placeName roll) roll.Trouble.Pay

    0
