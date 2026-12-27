// The page on which each secret of each saved story opens (marks C and time, #542). Run it with head's build and with the new one, and compare the two lists. No model.
//   dotnet fsi spikes/self-roll-542/opened.fsx > list.txt
#load "../story-bugs/saved.fsx"

open System.Diagnostics
open System.IO
open RPGGen.Core

let stories =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Seq.filter (fun folder -> Path.GetFileName folder >= "20261217")
    |> Seq.sort
    |> Seq.collect (fun folder ->
        match RPGGen.Eval.StoryJudge.readStories folder with
        | Ok found -> found |> List.map (fun story -> Path.GetFileName folder, story)
        | Error _ -> [])
    |> List.ofSeq

for run, story in stories do
    let whole =
        story.Pages |> List.indexed |> List.takeWhile (fun (index, page) -> index = page.Number) |> List.map snd

    let folder (world, before: Set<EntityRef>) (page: Page) =
        let after = Evolve.fold world (Evolve.pageEvents page)
        let secret = PlayersView.unrevealed (List.take (page.Number + 1) whole) "" after

        for entity in before - secret do
            printfn $"{run} {story.Scenario}/{story.Seed} {entity} opens p{page.Number}"

        for entity in secret - before do
            printfn $"{run} {story.Scenario}/{story.Seed} {entity} secret p{page.Number}"

        after, secret

    whole |> List.fold folder (Evolve.empty, Set.empty) |> ignore

let long =
    stories |> List.map (fun (_, story) -> story.Pages) |> List.filter (fun pages -> pages.Length >= 60)

let worlds = long |> List.map (fun pages -> pages, Evolve.ofPages pages)

let round () =
    let clock = Stopwatch.StartNew()
    for pages, world in worlds do PlayersView.unrevealed pages "" world |> ignore
    clock.Elapsed.TotalMilliseconds / float worlds.Length

for _ in 1..5 do round () |> ignore
let times = List.init 21 (fun _ -> round ()) |> List.sort
eprintfn $"{long.Length} stories of 60 pages or more: median {times[10]:F3} ms a call"
