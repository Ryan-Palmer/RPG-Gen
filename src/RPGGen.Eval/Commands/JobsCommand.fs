/// The `jobs` commands: slice 2's marks for side quests (JobSets, #272).
module RPGGen.Eval.JobsCommand

open System.Collections.Concurrent
open System.Diagnostics
open System.IO
open System.Text.Json
open System.Threading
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
                                ArcStep.taking ask (Evolve.ofPages [ opening ]) (Evolve.ofPages [ opening; page ]) page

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

// ---------- The sample jobs (docs/design/jobs.md section 6) ----------

/// Turn pages played of each town's first job.
let private samplePages = 5

let private samples () = JobSamples.load (file "samples")

let private sampleTowns () =
    let situations = situations ()

    [ for town in (samples ()).towns do
          let situation = situations |> List.find (fun known -> known.Key = town.Situation)
          let world = Evolve.fold Evolve.empty (SideQuestSet.opening situation)
          situation, world, JobSamples.rolls (samples ()).seed world town ]

/// `jobs samples --check`: the rolled facts. No model.
let samplesCheck () =
    for situation, world, rolls in sampleTowns () do
        for roll in rolls do
            let twist = roll.Twist |> Option.map string |> Option.defaultValue "none"
            printfn "%s %O, %O, %O, twist %s: %s" situation.Key roll.Task roll.How roll.Pay twist roll.Want.Text

            printfn
                "    asked by %s; places %s"
                world.Characters[roll.Giver].Name
                (roll.Places |> List.map _.Name |> String.concat ", ")

    0

/// `jobs samples`: words every job, then plays the first of each town.
let samplesRun (label: string) =
    task {
        let! engine, folder, mode = start label
        let write = JobStep.writer engine
        let template = (ExploitFixtures.fixture ExploitFixtures.names.Head).Page
        let tries = ConcurrentQueue<JobRoll * Result<JobDraft.Job, string> * float>()

        let kept: JobStep.JobWriter =
            fun roll prompt ct ->
                task {
                    let clock = Stopwatch.StartNew()
                    let! made = write roll prompt ct
                    tries.Enqueue(roll, made, clock.Elapsed.TotalSeconds)
                    return made
                }

        let! worded =
            sampleTowns ()
            |> Shared.inOrder (fun (situation, world, rolls) ->
                task {
                    do! ModelGuard.ensure (ModelGuard.live mode) $"before {situation.Key}"
                    let! jobs = JobStep.word kept world [] rolls CancellationToken.None

                    return
                        [ for index, (roll, made) in List.indexed jobs do
                              let own = tries |> Seq.filter (fun (tried, _, _) -> tried = roll) |> Seq.toList

                              let outcome: JobSamples.Worded =
                                  { Situation = situation.Key
                                    Number = index + 1
                                    Roll = roll
                                    Job = Result.toOption made
                                    Tries = own |> List.map (fun (_, result, _) -> result)
                                    Error =
                                      match made with
                                      | Ok _ -> None
                                      | Error error -> Some error
                                    Seconds = own |> List.sumBy (fun (_, _, seconds) -> seconds) }

                              keep folder outcome
                              let result = outcome.Error |> Option.defaultValue "accepted"

                              printfn
                                  "%s-%d %d tries, %.1f s: %s"
                                  situation.Key
                                  (index + 1)
                                  own.Length
                                  outcome.Seconds
                                  result

                              situation, outcome ]
                })

        let worded = List.concat worded
        let good = worded |> List.filter (fun (_, outcome) -> outcome.Job.IsSome)
        File.WriteAllText(Path.Combine(folder, "words.md"), JobSamples.wordsSheet (situations ()) (List.map snd good))

        let playJob (situation: SideQuestSet.Situation) (roll: JobRoll) (job: JobDraft.Job) =
            let header =
                ExploitFixtures.header (ExploitFixtures.fixture ExploitFixtures.names.Head) $"samples-{situation.Key}" 1

            let bot =
                Llm.agent
                    (Llm.chatClient engine.Http engine.Settings)
                    "playerbot"
                    (EvalPrompts.playerBot EvalPrompts.Cooperative)
                    0.9f

            let say (pages: Page list) =
                task {
                    if pages.Length = 1 then
                        return JobSamples.firstLine job
                    else
                        let! move, _, _ =
                            Llm.runJson<Schema.PlayerMove>
                                bot
                                "playermove"
                                Schema.playerMove
                                (Runner.botPrompt pages + $"\n\nThe party's job: {job.Goal}")
                                CancellationToken.None

                        return
                            match move with
                            | Ok move when move.Input.Trim() <> "" -> move.Input.Trim()
                            | _ -> "We press on."
                }

            let turn (pages: Page list) =
                task {
                    do! ModelGuard.ensure (ModelGuard.live mode) $"before a page of {situation.Key}"
                    let! input = say pages

                    let! played, _ =
                        Runner.withRetry (fun () ->
                            Pipeline.turn engine header pages input ignore CancellationToken.None)

                    return played
                }

            let rec go (pages: Page list) =
                task {
                    if pages.Length > samplePages then
                        return pages, None
                    else
                        match! turn pages with
                        | Error error -> return pages, Some error
                        | Ok page -> return! go (pages @ [ page ])
                }

            go [ JobSamples.opening template situation roll job ]

        let! stories =
            [ for situation, outcome in good do
                  match outcome.Job with
                  | Some job when outcome.Number = 1 -> situation, outcome.Roll, job
                  | _ -> () ]
            |> Shared.inOrder (fun (situation, roll, job) ->
                task {
                    let clock = Stopwatch.StartNew()
                    let! pages, error = playJob situation roll job

                    for page in pages do
                        Jsonl.append (Path.Combine(folder, "pages.jsonl")) {| Key = situation.Key; Page = page |}

                    let failed = error |> Option.defaultValue ""

                    printfn
                        "%s played %d pages, %.0f s %s"
                        situation.Key
                        (pages.Length - 1)
                        clock.Elapsed.TotalSeconds
                        failed

                    return JobSamples.storySheet situation roll job pages, (situation.Key, pages.Length - 1, failed)
                })

        File.WriteAllText(Path.Combine(folder, "stories.md"), stories |> List.map fst |> String.concat "\n")
        let seconds = worded |> List.map (fun (_, outcome) -> outcome.Seconds)

        report
            folder
            mode
            []
            [ $"{good.Length} of {worded.Length} jobs were worded so that code accepts them"
              sprintf "a job's words p50 %.1f s, p95 %.1f s" (Stats.median seconds) (Stats.percentile 0.95 seconds)
              for _, (key, pages, failed) in stories do
                  if failed <> "" then
                      $"{key} stopped after {pages} pages: {failed}" ]

        return 0
    }
