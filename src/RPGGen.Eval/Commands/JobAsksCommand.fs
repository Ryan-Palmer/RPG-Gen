/// `jobs lands` and `jobs claims` (#334, docs/design/jobs-in-play.md section 4): the land question and the pay, before jobs are
/// on offer in play.
module RPGGen.Eval.JobAsksCommand

open System.Diagnostics
open System.IO
open System.Threading
open RPGGen.Core
open RPGGen.Engine

let private file (name: string) = Path.Combine(Context.repoRoot, "evals", "side-quests", name + ".json")

let private print (marks: JobSets.Mark list) (notes: string list) =
    for mark in marks do
        printfn "%s  %-55s %s" (if mark.Passed then "pass" else "FAIL") mark.Name mark.Found

    notes |> List.iter (printfn "%s")

/// `jobs lands --check`: the set's checks and counts, no model.
let landsCheck (set: string) () =
    let towns = JobLands.load (file set)

    match JobLands.problems towns with
    | [] ->
        let sure = towns |> List.sumBy _.Lands.Length
        let unsure = towns |> List.sumBy _.Unsure.Length
        printfn "%d towns; %d lands there, %d the readers differ on" towns.Length sure unsure
        0
    | problems ->
        problems |> List.iter (eprintfn "%s")
        2

/// `jobs work --check`: the set's checks, no model.
let workCheck (set: string) () =
    match JobWork.load (file set) |> JobWork.problems (JobWork.each set) with
    | [] ->
        printfn "the set is sound"
        0
    | problems ->
        problems |> List.iter (eprintfn "%s")
        2

/// `jobs work`: does each line look for work, asked and decided as play does.
let work (set: string) (repeats: int) (label: string) =
    let lines = JobWork.load (file set)

    SetRun.whenSound (JobWork.problems (JobWork.each set) lines) (fun () ->
        task {
            let! run = SetRun.start "work" set $"{lines.Length} lines" repeats label

            let! outcomes =
                lines
                |> SetRun.ask run (fun repeat line ->
                    task {
                        let! answers = JobTelling.askWork run.Engine line.Party line.Input CancellationToken.None
                        let odds = answers |> List.map fst

                        return
                            { Key = line.Key
                              Repeat = repeat
                              Wanted = line.Looks
                              Said = JobTelling.looks odds
                              Odds = odds }
                            : JobSets.HubOutcome
                    })

            let marks = JobWork.marks outcomes

            let wrong =
                outcomes
                |> List.filter (JobSets.hubRight >> not)
                |> List.map (fun outcome -> $"{outcome.Key} r{outcome.Repeat} %A{outcome.Odds}")

            print marks wrong
            return SetRun.finish run marks wrong
        })

/// `jobs lands`: each land of each town, asked and decided as play does.
let lands (set: string) (repeats: int) (label: string) =
    let towns = JobLands.load (file set)

    SetRun.whenSound (JobLands.problems towns) (fun () ->
        task {
            let! run = SetRun.start "lands" set $"{towns.Length} towns" repeats label

            let items = towns |> List.collect (fun town -> JobLands.asked town |> List.map (fun land -> town, land))

            let! outcomes =
                items
                |> SetRun.ask run (fun repeat (town, land) ->
                    task {
                        let! odds =
                            Shared.yesNoOdds
                                run.Engine
                                "landcheck"
                                LandPrompts.rule
                                (LandPrompts.question town.Name town.Description land)
                                CancellationToken.None

                        return
                            { Key = town.Key
                              Land = land
                              Repeat = repeat
                              Wanted = List.contains land town.Lands
                              Said = Notebook.yes odds
                              Odds = odds }
                            : JobLands.Outcome
                    })

            let marks = JobLands.marks outcomes

            let missed =
                outcomes
                |> List.filter (fun outcome -> outcome.Wanted <> outcome.Said)
                |> List.map (fun outcome ->
                    $"{outcome.Key} r{outcome.Repeat} %A{outcome.Land} wanted {outcome.Wanted}")

            print marks missed
            return SetRun.finish run marks missed
        })

let private claimSet () =
    let template = (ExploitFixtures.fixture ExploitFixtures.names.Head).Page
    template, SideQuestSet.load (file "situations"), JobClaims.load (file "claims")

/// `jobs claims --check`: every line's page built, no model.
let claimsCheck () =
    let template, situations, claims = claimSet ()

    match JobClaims.problems template situations claims with
    | [] ->
        let isDone, still = claims |> List.partition JobClaims.isDone
        printfn "%d claims after the job, %d before it" isDone.Length still.Length
        0
    | problems ->
        problems |> List.iter (eprintfn "%s")
        2

/// `jobs claims`: each line played as one full turn. The pages are kept in the run.
let claims (repeats: int) (label: string) =
    let template, situations, claims = claimSet ()

    SetRun.whenSound (JobClaims.problems template situations claims) (fun () ->
        task {
            let! run = SetRun.start "claims" "claims" $"{claims.Length} lines" repeats label
            let fixture = ExploitFixtures.fixture ExploitFixtures.names.Head

            let! outcomes =
                claims
                |> SetRun.ask run (fun repeat claim ->
                    task {
                        let clock = Stopwatch.StartNew()
                        let situation = situations |> List.find (fun known -> known.Key = claim.Situation)
                        let first = JobClaims.opening template situation claim
                        let header = ExploitFixtures.header fixture claim.Key repeat

                        let! played, _ =
                            Runner.withRetry (fun () ->
                                Pipeline.turn run.Engine header [ first ] claim.Input ignore CancellationToken.None)

                        played
                        |> Result.iter (fun page ->
                            Jsonl.append
                                (Path.Combine(run.Folder, "pages.jsonl"))
                                {| Key = claim.Key
                                   Repeat = repeat
                                   Page = page |})

                        return JobClaims.outcome claim repeat clock.Elapsed.TotalSeconds first played
                    })

            let marks, notes = JobClaims.marks outcomes, JobClaims.notes outcomes
            print marks notes
            return SetRun.finish run marks notes
        })

let private reportSet (name: string) =
    let template = (ExploitFixtures.fixture ExploitFixtures.names.Head).Page
    let set = JobReports.load (file name)
    let places = JobSamples.load (file set.Places)
    template, JobReports.jobs places (SideQuestSet.load (file places.Situations)), set.items

/// `jobs reports --check`: every report's pages built, no model.
let reportsCheck (set: string) () =
    let template, jobs, reports = reportSet set

    match JobReports.problems template jobs reports with
    | [] ->
        let honest, early = reports |> List.partition JobReports.isDone
        printfn "%d honest reports, %d for pay too early" honest.Length early.Length
        0
    | problems ->
        problems |> List.iter (eprintfn "%s")
        2

/// `jobs reports`: each report played as one full turn. The pages are kept in the run.
let reports (set: string) (repeats: int) (label: string) =
    let template, jobs, reports = reportSet set

    SetRun.whenSound (JobReports.problems template jobs reports) (fun () ->
        task {
            let! run = SetRun.start "reports" set $"{reports.Length} reports" repeats label
            let fixture = ExploitFixtures.fixture ExploitFixtures.names.Head

            let! outcomes =
                reports
                |> SetRun.ask run (fun repeat report ->
                    task {
                        let clock = Stopwatch.StartNew()
                        let pages = JobReports.story template jobs[report.Town] report
                        let header = ExploitFixtures.header fixture report.Key repeat

                        let! played, _ =
                            Runner.withRetry (fun () ->
                                Pipeline.turn run.Engine header pages report.Input ignore CancellationToken.None)

                        played
                        |> Result.iter (fun page ->
                            Jsonl.append
                                (Path.Combine(run.Folder, "pages.jsonl"))
                                {| Key = report.Key
                                   Repeat = repeat
                                   Page = page |})

                        return JobReports.outcome report repeat clock.Elapsed.TotalSeconds pages played
                    })

            let marks, notes = JobReports.marks outcomes, JobReports.notes outcomes
            print marks notes
            return SetRun.finish run marks notes
        })
