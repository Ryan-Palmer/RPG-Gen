// What the first turn after loading would offer as earned, in stories saved before #507: copies of the saved stories, and
// every run story of 25 pages or more. No model.   dotnet fsi spikes/earned-507/old-stories.fsx  (copies in .run/507o/stories)
#load "../refs.fsx"
open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
/// What the next turn after loading would offer: the note's part with the earned truths, as the Resolver gets it.
let offers (pages: Page list) =
    let world = Evolve.ofPages pages
    let note = NotebookPrompts.notebookNote world pages false false
    let lines = (string note).Split '\n' |> Array.toList
    let part = lines |> List.skipWhile (fun line -> not (line.StartsWith "THE PARTY HAS EARNED THIS")) |> function [] -> [] | _ :: rest -> rest |> List.takeWhile (fun line -> line.StartsWith "- ")
    world, part
let show (label: string) (pages: Page list) =
    let world, part = offers pages
    let earned = world.Notebook.Secrets |> List.filter Notebook.earned
    printfn $"\n## {label}: {pages.Length} pages, {earned.Length} earned, {earned |> List.filter _.ToldOn.IsSome |> List.length} marked told, lore {world.Lore.Length} lines; offered next: {part.Length}"
    for secret in earned do
        let offered = part |> List.contains $"- {secret.Truth}"
        let lead = World.storyOf world secret.Truth |> Option.isSome
        printfn $"""   p{secret.EarnedOn.Value} {(if lead then "lead" else "truth")} {(if offered then "OFFERED" else "-")} | {secret.Truth}"""
let root = Store.StoriesRoot(Path.GetFullPath ".run/507o/stories")
let mine = [ for folder in Directory.GetDirectories ".run/507o/stories" |> Array.sort do
               let id = Path.GetFileName folder
               match Store.load root id with
               | Ok story -> id, story.Pages
               | Error error -> printfn $"not loaded: {id}: {error.Split('\n')[0]}" ]
printfn $"saved stories loaded: {mine.Length}; offering anything: {mine |> List.filter (fun (_, pages) -> (offers pages |> snd) <> []) |> List.map fst}"
let runs =
    [ for folder in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" |> Array.sort do
          let name, file = Path.GetFileName folder, Path.Combine(folder, "pages.jsonl")
          if name.StartsWith "2026" && not (name.Contains "507") && File.Exists file then
              match Images.readSet file with
              | Ok stories -> for scenario, seed, pages in stories do if pages.Length >= 25 then $"{name} {scenario} {seed}", pages
              | Error _ -> () ]
printfn $"long run stories: {runs.Length}"
let results = runs |> List.choose (fun (name, pages) -> try let world, part = offers pages in Some(name, pages, world, part) with _ -> None)
printfn $"of {results.Length}: offer nothing {results |> List.filter (fun (_, _, _, part) -> part.IsEmpty) |> List.length}; offers in all {results |> List.sumBy (fun (_, _, _, part) -> part.Length)}"
let ages = [ for _, pages, world, part in results do for secret in world.Notebook.Secrets do if List.contains $"- {secret.Truth}" part then pages.Length - secret.EarnedOn.Value ]
printfn $"pages since earned, of what is offered: up to 3: {ages |> List.filter (fun age -> age <= 3) |> List.length}; older: {ages |> List.filter (fun age -> age > 3) |> List.length}"
for name, pages in runs |> List.sortByDescending (fun (name, pages) -> pages.Length, name) |> List.distinctBy (fun (name, _) -> name.Split(' ')[1]) |> List.truncate 3 do show name pages
printfn "\n==== OLDER"
for name, pages, world, part in results do
    for secret in world.Notebook.Secrets do
        if List.contains $"- {secret.Truth}" part && pages.Length - secret.EarnedOn.Value > 3 then
            let lead = World.storyOf world secret.Truth |> Option.isSome
            let words (text: string) = Pacing.words text |> Array.filter (fun word -> word.Length > 3 && not (Pacing.stopWords.Contains word)) |> Set.ofArray
            let mine = words secret.Truth
            let share (text: string) = float (Set.intersect mine (words text)).Count / float (max 1 mine.Count)
            let best = pages |> List.skip secret.EarnedOn.Value |> List.collect (fun page -> page.Narration.Split([| '.'; '!'; '?' |]) |> Array.toList |> List.map (fun text -> share text, page.Number, text.Trim())) |> List.maxBy (fun (share, _, _) -> share)
            let lore = if world.Lore.IsEmpty then 0.0, "" else world.Lore |> List.map (fun line -> share line, line) |> List.maxBy fst
            let s, n, t = best
            let kind = if lead then "LEAD" else "truth"
            printfn $"{name} ({pages.Length}p) earned p{secret.EarnedOn.Value} {kind}: {secret.Truth}\n    page {n} {s:F2}: {t}\n    lore {fst lore:F2}: {snd lore}"
