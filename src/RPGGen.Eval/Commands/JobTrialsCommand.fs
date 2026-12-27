/// `jobs trials` (#334, docs/design/jobs-in-play.md section 4n): the way back from a job, 4 to 6 turns each, as the server
/// plays them.
module RPGGen.Eval.JobTrialsCommand

open System
open System.Diagnostics
open System.IO
open System.Threading.Tasks
open RPGGen.Core
open RPGGen.Engine

let private file (name: string) = Path.Combine(Context.repoRoot, "evals", "side-quests", $"{name}.json")

let private template () = (ExploitFixtures.fixture ExploitFixtures.names.Head).Page

let private situations () =
    [ "situations-play"; "situations-play2"; "situations-blind"; "situations-blind2" ]
    |> List.collect (file >> SideQuestSet.load)

/// `trials` (section 4n, spent); `after` (section 4q) and `unpaid` (section 4t, jobs without pay), which play on after the end.
let sets = [ "trials"; "after"; "unpaid" ]

let private load (set: string) = JobTrials.load (file (if set = "trials" then set else $"trials-{set}"))

/// The trials with an author's words; a trial without them is an error.
let private cases (set: string) (trials: JobTrials.Set) : JobTrials.Case list =
    let words = JobTrials.words (file (if set = "trials" then "trials-words" else $"trials-{set}-words"))

    JobTrials.jobs (situations ()) trials
    |> List.map (fun (trial, job) ->
        match words |> List.filter (fun (words: JobTrials.Words) -> words.Key = trial.Key) with
        | [ words ] ->
            { Trial = trial
              Words = words
              Job = job }
        | found -> failwith $"{trial.Key}: written {found.Length} times")

/// `jobs trials --check`: every trial's pages built, no model.
let check (set: string) () =
    let cases = cases set (load set)

    match JobTrials.problems (template ()) cases with
    | [] ->
        for kind, some in cases |> List.groupBy _.Trial.Kind do
            printfn "%A: %d" kind some.Length

        0
    | problems ->
        problems |> List.iter (eprintfn "%s")
        2

let rec private turns take after kind played pages left : Task<Page list * string option> =
    task {
        match JobTrials.next after kind played pages left with
        | None -> return pages, None
        | Some(sent, left) ->
            let! turned = take pages sent

            match turned with
            | Ok pages -> return! turns take after kind (played + 1) pages left
            | Error error -> return pages, Some error
    }

/// One trial: `take` plays a turn. A turn that fails after its retry ends it.
let play
    take
    (after: int option)
    (template: Page)
    (case: JobTrials.Case)
    : Task<Page list * Page list * string option> =
    task {
        let before = JobTrials.story template case
        let! pages, failed = turns take after case.Trial.Kind 0 before (JobTrials.start case)
        return before, pages, failed
    }

/// No trial begins after this long: the GPU is lent for 20 minutes.
let private limit = TimeSpan.FromMinutes 18.5

/// `jobs trials`: writes stories.md for the readers, facts.md for after it, pages.jsonl and outcomes.jsonl.
let run (set: string) (label: string) =
    let trials = load set
    let template, cases = template (), cases set trials

    SetRun.whenSound (JobTrials.problems template cases) (fun () ->
        task {
            let! run = SetRun.start "trials" "trials" $"{cases.Length} trials" 1 label
            let fixture = ExploitFixtures.fixture ExploitFixtures.names.Head
            let all = Stopwatch.StartNew()
            let write name (text: string) = File.AppendAllText(Path.Combine(run.Folder, name), text + "\n")

            let! outcomes =
                cases
                |> Shared.inOrder (fun case ->
                    task {
                        let key = case.Trial.Key

                        if all.Elapsed > limit then
                            printfn "%s NOT PLAYED: out of time" key
                            return None
                        else
                            let clock = Stopwatch.StartNew()

                            let telling: Runner.Telling =
                                { Engine = run.Engine
                                  Header = ExploitFixtures.header fixture key 1
                                  Log = fun page line -> printfn "%s p%d %s" key page line }

                            let take pages sent =
                                task {
                                    do! SetRun.guard run
                                    let! turned, _ = Runner.playTurn telling pages sent
                                    return turned
                                }

                            let! before, pages, failed = play take trials.After template case

                            for page in pages do
                                Jsonl.append (Path.Combine(run.Folder, "pages.jsonl")) {| Key = key; Page = page |}

                            let outcome = JobTrials.outcome case before pages failed clock.Elapsed.TotalSeconds

                            Jsonl.append (Path.Combine(run.Folder, "outcomes.jsonl")) outcome
                            let first = $"**Page {before.Length}.**"

                            write
                                "stories.md"
                                ((JobStories.storySheet key pages)
                                    .Replace(first, $"**From here the game plays.**\n\n{first}"))

                            write "facts.md" (JobStories.factSheet key pages)
                            JobTrials.notes [ outcome ] |> List.iter (printfn "%s")
                            return Some outcome
                    })

            let outcomes = List.choose id outcomes

            let marks =
                match set with
                | "unpaid" -> JobTrials.marksUnpaid outcomes
                | "after" -> JobTrials.marksAfter outcomes
                | _ -> JobTrials.marks outcomes

            for mark in marks do
                printfn "%s %s: %s" (if mark.Passed then "PASS" else "MISS") mark.Name mark.Found

            return SetRun.finish run marks (JobTrials.notes outcomes)
        })
