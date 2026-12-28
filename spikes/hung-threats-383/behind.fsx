// #383: whom the plan has behind the clues of the hung dangers: each secret and its clues at the thread's first page, the
// event it is made of, and the cast that event needs; then the cast, made or not. No model. Build first.
#load "../story-bugs/saved.fsx"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core

let runs = "I:/Repos/RPGGen/evals/runs"

let threads =
    File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, "threads.tsv"))
    |> Array.filter (fun line -> line.StartsWith "new")
    |> Array.map (_.Split('\t'))

for thread in threads do
    let run, scenario, seed, first, last, pattern = thread[1], thread[2], int thread[3], int thread[4], int thread[5], thread[7]
    printfn "\n## %s (%s s%d p%d-%d)" thread[6] scenario seed first last

    let story =
        match RPGGen.Eval.StoryJudge.readStories (Path.Combine(runs, run)) with
        | Ok found -> found |> List.find (fun story -> story.Scenario = scenario && story.Seed = seed)
        | Error error -> failwith $"{error}"

    let turn = Saved.turns (run, story) |> List.find (fun turn -> turn.Page.Number = first)
    let world = turn.After
    let names (text: string) = Regex.IsMatch(text, pattern, RegexOptions.IgnoreCase)

    match world.Arc with
    | None -> printfn "no arc"
    | Some arc ->
        for secret in world.Notebook.Secrets do
            let beat = arc.Beats |> List.tryFind (fun beat -> beat.Lead = secret.Truth)

            if names secret.Truth || secret.Clues |> List.exists (fun clue -> names clue.Text) then
                let needs =
                    beat
                    |> Option.map (fun beat -> beat.Needs |> List.choose (fun key -> StoryArc.tryCast key arc) |> List.map (fun entry -> $"{entry.Name} ({entry.Kind}, made {entry.Bound.IsSome})"))
                printfn "SECRET %s\n   earned %A, event %A needs %A" secret.Truth secret.EarnedOn (beat |> Option.map _.What) needs
                for clue in secret.Clues do printfn "   clue found %A at %A: %s" clue.FoundOn clue.Site clue.Text
        for entry in arc.Cast do
            if not entry.Kind.IsCastPlace then printfn "CAST %s (%A, made %b): %s | wants %A" entry.Name entry.Kind entry.Bound.IsSome entry.Role entry.Wants
