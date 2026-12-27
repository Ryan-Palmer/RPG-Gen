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
    stories |> List.map snd |> List.map _.Pages |> List.filter (fun pages -> pages.Length >= 60)

let median (values: float list) = List.sort values |> List.item (values.Length / 2)

/// Milliseconds for one call, the median of 100 rounds over these stories, warm; and the fastest round.
let time (label: string) (stories: Page list list) =
    let worlds = stories |> List.map (fun pages -> pages, Evolve.ofPages pages)

    let round () =
        let clock = Stopwatch.StartNew()
        for pages, world in worlds do PlayersView.unrevealed pages "" world |> ignore
        clock.Elapsed.TotalMilliseconds / float worlds.Length

    for _ in 1..20 do round () |> ignore
    let times = List.init 100 (fun _ -> round ())
    eprintfn $"{label}: {stories.Length} stories, median {median times:F3}, fastest {List.min times:F3} ms a call"

time "saved" long

// The dear case: The Ferryman is somewhere else, and every page speaks of "the ferryman".
let away =
    long
    |> List.truncate 20
    |> List.map (fun pages ->
        let world = Evolve.ofPages pages
        let someone = world.Characters.Values |> Seq.head

        let ferryman =
            { someone with
                Kind = NonPlayer
                Id = CharacterId "the-ferryman-542"
                Name = "The Ferryman"
                Location = LocationId "nowhere-542" }

        pages
        |> List.map (fun page ->
            { page with
                Narration = page.Narration + " They speak of the ferryman."
                Arced =
                    if page.Number = 0 then
                        Some(CharacterCreated ferryman :: Option.defaultValue [] page.Arced)
                    else
                        page.Arced }))

time "away" away
