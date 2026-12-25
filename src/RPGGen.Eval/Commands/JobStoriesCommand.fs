/// `jobs stories` (#334, docs/design/jobs-in-play.md section 4g): long stories as the server plays them, with jobs on offer.
module RPGGen.Eval.JobStoriesCommand

open System
open System.Diagnostics
open System.IO
open System.Threading
open System.Threading.Tasks
open FSharp.Control
open RPGGen.Core
open RPGGen.Engine

let private towns (file: string) =
    JobStories.load (Path.Combine(Context.repoRoot, "evals", "side-quests", $"{file}.json"))

/// `jobs stories --check`: the checks of the set that is not spent. No model.
let check () =
    let towns = towns "openings-2"

    match JobStories.problems towns with
    | [] ->
        for town, spec in JobStories.specs towns do
            let party = spec.Party |> List.map _.Name |> String.concat ", "
            printfn "%s %s: %s; %s" town.Key town.Title town.StartName party

        0
    | problems ->
        problems |> List.iter (eprintfn "%s")
        2

/// The opening, its arc and its plot step, then the bot's turns. A turn that fails after its retry ends the story.
let private playOne (mode: ModelGuard.Mode) engine bot turns (town: JobStories.Town) (spec: Setup.OpeningSpec) =
    task {
        let telling: Runner.Telling =
            { Engine = engine
              Header =
                { LogVersion = Store.currentLogVersion
                  Id = $"jobs-{town.Key}"
                  Title = town.Title
                  Seed = Rng.scenarioSeed town.Key 1
                  Created = DateTimeOffset.UnixEpoch
                  Parent = None
                  Style = None
                  Difficulty = None
                  Follows = None }
              Log = fun page line -> printfn "%s p%d %s" town.Key page line }

        let say (pages: Page list) =
            task {
                let prompt = Runner.botPrompt pages + JobStories.botNote (Evolve.ofPages pages)

                let! move, _, _ =
                    Llm.runJson<Schema.PlayerMove> bot "playermove" Schema.playerMove prompt CancellationToken.None

                return
                    match move with
                    | Ok move when move.Input.Trim() <> "" -> move.Input.Trim()
                    | _ -> "We look around."
            }

        do! ModelGuard.ensure (ModelGuard.live mode) $"before {town.Key}"

        let! opened, _ = Runner.withRetry (fun () -> Pipeline.opening engine spec ignore CancellationToken.None)

        match opened with
        | Error error -> return [], Some error
        | Ok opening ->
            let! planned = Runner.plotted telling [ opening ]

            return!
                seq { 1..turns }
                |> TaskSeq.ofSeq
                |> TaskSeq.foldAsync
                    (fun (pages, failed) _ ->
                        match failed with
                        | Some _ -> Task.FromResult(pages, failed)
                        | None ->
                            task {
                                do! ModelGuard.ensure (ModelGuard.live mode) $"before a page of {town.Key}"
                                let! input = say pages
                                let! played, _ = Runner.playInput telling pages input

                                return
                                    match played with
                                    | Ok pages -> pages, None
                                    | Error error -> pages, Some error
                            })
                    (planned, None)
    }

/// `jobs stories`: writes stories.md for the readers, facts.md and xp.md for after it, pages.jsonl and counts.jsonl.
let run (set: string) (label: string) =
    let towns, turns, stories =
        match JobStories.pairs.TryFind set with
        | Some(file, index) ->
            let towns = towns file
            towns, JobStories.turns, JobStories.specs towns |> List.chunkBySize 2 |> List.item index
        | None ->
            let towns, turns = JobStories.smoke
            towns, turns, JobStories.specs towns

    SetRun.whenSound (JobStories.problems towns) (fun () ->
        task {
            let! run = SetRun.start "stories" set $"{stories.Length} stories of {turns} turns" 1 label

            let write name (text: string) = File.AppendAllText(Path.Combine(run.Folder, name), text + "\n")

            let bot =
                Llm.agent
                    (Llm.chatClient run.Engine.Http run.Engine.Settings)
                    "playerbot"
                    (EvalPrompts.playerBot EvalPrompts.Cooperative)
                    0.9f

            let! stories =
                stories
                |> Shared.inOrder (fun (town, spec) ->
                    task {
                        let clock = Stopwatch.StartNew()
                        let! pages, failed = playOne run.Mode run.Engine bot turns town spec

                        for page in pages do
                            Jsonl.append (Path.Combine(run.Folder, "pages.jsonl")) {| Key = town.Key; Page = page |}

                        let counted = JobStories.count town.Key pages failed
                        Jsonl.append (Path.Combine(run.Folder, "counts.jsonl")) counted
                        write "stories.md" (JobStories.storySheet town.Key pages)
                        write "facts.md" (JobStories.factSheet town.Key pages)
                        write "xp.md" (JobStories.xpSheet counted)
                        JobStories.countLines counted |> List.iter (printfn "%s")
                        printfn "%s took %.0f s" town.Key clock.Elapsed.TotalSeconds
                        return counted
                    })

            let failed = stories |> List.filter _.Failed.IsSome
            let broken = stories |> List.collect _.Broken

            let mark: JobSets.Mark =
                { Name = "V5 failed turns and broken rules, 0"
                  Passed = failed.IsEmpty && broken.IsEmpty
                  Found = $"{failed.Length} failed, {broken.Length} broken" }

            return
                SetRun.finish run [ mark; JobStories.dealMark stories ] (stories |> List.collect JobStories.countLines)
        })
