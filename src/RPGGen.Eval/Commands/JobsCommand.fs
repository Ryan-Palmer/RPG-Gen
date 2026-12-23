/// The `jobs` commands: slice 2's marks for side quests (JobSets, #272).
module RPGGen.Eval.JobsCommand

open System.Collections.Concurrent
open System.Diagnostics
open System.IO
open System.Text.Json
open System.Threading
open FsToolkit.ErrorHandling
open RPGGen.Core
open RPGGen.Engine

let private file (name: string) = Path.Combine(Context.repoRoot, "evals", "side-quests", name + ".json")

let situations () = SideQuestSet.load (file "situations")

/// Ten more, for the last run of D1 to D3: the first ten have shaped the draft twice.
let draftSituations () = SideQuestSet.load (file "situations2")
let hubs () = JobSets.hubs (file "hubs")

/// The frozen player lines: `agree` (spent: H4 failed on it, 22 Dec) or `agree2`.
let lines (set: string) = JobSets.lines (file set)

let choices () = JobChoices.load (file "choose")

/// `jobs check`: the sets' own checks and counts. No model.
let check () =
    let hubs, lines = hubs (), lines "agree" @ lines "agree2"

    match JobSets.problems hubs lines (situations ()) @ JobChoices.problems (situations ()) (choices ()) with
    | [] ->
        for (half, hub), items in hubs |> List.groupBy (fun hub -> hub.Half, hub.Hub) do
            printfn "hubs %-8s hub %-5b %d" half hub items.Length

        for agrees, items in lines |> List.groupBy _.Agrees do
            printfn "lines agrees %-5b %d" agrees items.Length

        for takes, items in choices () |> List.groupBy _.Takes.Length do
            printfn "choices that take %d  %d" takes items.Length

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

        let template = (ExploitFixtures.fixture ExploitFixtures.names.Head).Page

        // The page tells the story so far and the place: what the players know, and no job.
        let seed (situation: SideQuestSet.Situation) =
            task {
                do! ModelGuard.ensure (ModelGuard.live mode) "before a hook call"

                let opening =
                    { JobSets.openingPage template situation [] with
                        Narration = JobSets.arrived situation }

                return!
                    ArcStep.seed (ArcStep.jobWriter engine) (JobSets.world situation) [ opening ] CancellationToken.None
                    |> Task.map (Result.mapError _.Problem)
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
                            // One job is on offer, so the question about several is never asked.
                            let several _ _ = failwith $"{line.Key}: several jobs"
                            let! taken = ArcStep.taking ask several (Evolve.ofPages [ opening; page ]) [ opening; page ]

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

/// `jobs choose`: J1 and J2, every line played as one full turn on the page where its jobs were offered, then the part of
/// the step after the page that takes a job. Every job is asked about, so a wrong one shows what the right one got.
/// Prints keys only.
let chooseRun (smoke: bool) (repeats: int) (label: string) =
    task {
        let! engine, folder, mode = start label
        let fixture = ExploitFixtures.fixture ExploitFixtures.names.Head
        let situations = situations ()

        let play (choice: JobChoices.Choice) (repeat: int) =
            task {
                do! ModelGuard.ensure (ModelGuard.live mode) $"before {choice.Key} (repeat {repeat})"
                let situation = situations |> List.find (fun situation -> situation.Key = choice.Situation)
                let world = JobSets.world situation
                let hooks = SideQuestSet.hooks world situation choice.Jobs

                let opening =
                    { JobSets.openingPage fixture.Page situation [ HooksSeeded(world.PartyLocation, 0, hooks) ] with
                        Narration = JobChoices.offered situation (JobChoices.told choice) }

                let header = ExploitFixtures.header fixture choice.Key repeat

                let! played, _ =
                    Runner.withRetry (fun () ->
                        Pipeline.turn engine header [ opening ] choice.Input ignore CancellationToken.None)

                match played with
                | Error error -> return Error error
                | Ok page ->
                    let pages = [ opening; page ]
                    let live = ArcStep.jobWriter engine

                    let choose agent rule words question =
                        task {
                            let! odds = live.Which agent rule words question CancellationToken.None

                            Jsonl.append
                                (Path.Combine(folder, "asked.jsonl"))
                                {| Key = choice.Key
                                   Repeat = repeat
                                   Question = question words
                                   Odds = odds |}

                            return odds
                        }

                    // Every line has two or three jobs on offer, so the question about one alone is never asked.
                    let alone _ _ _ = failwith $"{choice.Key}: one job only"
                    let! events = ArcStep.taking alone choose (Evolve.ofPages pages) pages

                    let taken =
                        events
                        |> List.tryPick (fun event ->
                            match event with
                            | HookTaken(key, _, _) ->
                                hooks |> List.tryFind (fun hook -> hook.Key = key) |> Option.map _.Title
                            | _ -> None)

                    Jsonl.append
                        (Path.Combine(folder, "pages.jsonl"))
                        {| Key = choice.Key
                           Repeat = repeat
                           Page = { page with Arced = Some events } |}

                    return Ok(page, taken, hooks |> List.map (fun hook -> hook.Title, taken = Some hook.Title))
            }

        let record (outcome: JobChoices.Outcome) =
            keep folder outcome

            printfn
                "%s r%d agrees to %d  taken %-5b wrong %-5b yes to %d  %.1f s %s"
                outcome.Key
                outcome.Repeat
                outcome.Wanted.Length
                outcome.Taken.IsSome
                (JobChoices.wrong outcome)
                (outcome.Answers |> List.filter snd |> List.length)
                outcome.Seconds
                (outcome.Error |> Option.defaultValue "")

        let! outcomes =
            JobChoices.run play repeats record (if smoke then JobChoices.smoke situations else choices ())

        // Every quest a page started itself: beside a job taken, under a job's title, or a real other errand.
        let beside =
            outcomes
            |> List.filter (fun outcome -> not outcome.Started.IsEmpty)
            |> List.map (fun outcome ->
                $"the page started a quest: {outcome.Key} r{outcome.Repeat} job taken {outcome.Taken.IsSome} wrong {JobChoices.wrong outcome}")

        report folder mode (JobChoices.marks outcomes) beside
        return 0
    }

/// `jobs side`: D1 and D3, the small story of each situation's job, drafted as the plot step does, and the sheet for D2's
/// reader. `smoke`: the first two situations only, to try the wiring.
let sideRun (smoke: bool) (repeats: int) (label: string) =
    task {
        let! engine, folder, mode = start label
        let template = (ExploitFixtures.fixture ExploitFixtures.names.Head).Page
        let calls = System.Collections.Concurrent.ConcurrentQueue<Result<SideDraft.Quest, string>>()
        let live = ArcStep.jobWriter engine

        let jobs =
            { live with
                Quest =
                    fun shapes handIns prompt ct ->
                        task {
                            let! drafted = live.Quest shapes handIns prompt ct
                            calls.Enqueue drafted
                            return drafted
                        } }

        let draft (situation: SideQuestSet.Situation) =
            task {
                do! ModelGuard.ensure (ModelGuard.live mode) $"before {situation.Key}"
                let pages = JobDrafts.taken template situation
                let hook = (Evolve.ofPages pages).Hooks.Head
                calls.Clear()
                let noted = System.Collections.Concurrent.ConcurrentQueue<string>()

                let writer =
                    { ArcStep.writer engine with
                        Noted = noted.Enqueue }

                let! drafted = ArcStep.quest writer jobs pages hook CancellationToken.None

                if not noted.IsEmpty then
                    printfn "%s checks: %s" situation.Key (String.concat ", " noted)

                for draft in calls do
                    Jsonl.append
                        (Path.Combine(folder, "drafts.jsonl"))
                        {| Situation = situation.Key
                           Draft = draft |}

                return calls.Count, drafted
            }

        let record (outcome: JobDrafts.Outcome) =
            keep folder outcome
            let error = outcome.Error |> Option.defaultValue ""

            printfn
                "%s r%d passed %b  calls %d  %.1f s %s"
                outcome.Situation
                outcome.Repeat
                outcome.Side.IsSome
                outcome.Calls
                outcome.Seconds
                error

        let situations = if smoke then List.truncate 2 (situations ()) else draftSituations ()

        let! outcomes = JobDrafts.run draft repeats record situations
        File.WriteAllText(Path.Combine(folder, "reader.md"), JobDrafts.sheet situations outcomes)
        report folder mode (JobDrafts.marks outcomes) []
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
    let read (run: string) =
        Path.Combine(RunsRoot.resolve Context.repoRoot run, "outcomes.jsonl")
        |> Jsonl.read<JobSets.DraftOutcome>
        |> Result.defaultWith failwith

    let mark = JobSets.draftMark (read head) (read now)
    printfn "%s  %-50s %s" (if mark.Passed then "pass" else "FAIL") mark.Name mark.Found
    0
