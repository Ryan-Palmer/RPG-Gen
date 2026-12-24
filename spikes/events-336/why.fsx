// #336 offline (no model): why the drafts were refused. Replays each logged "happenings" answer (LM Studio's server log,
// one JSON string a line) through StoryArc.ofHappenings, on the story of the run it fits best.
// Usage: as play.fsx (dotnet fsi --lib:<build> -r:<its dlls>), with <run.jsonl> <answers.txt>.

#load "../refs.fsx"
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine

type Row = { Start: int; Turn: int option; Page: Page option }

let stories =
    File.ReadAllLines fsi.CommandLineArgs[1]
    |> Array.choose (fun line ->
        let row = JsonSerializer.Deserialize<Row>(line, Json.options)

        match row.Turn, row.Page with
        | Some 0, Some page ->
            let arced =
                defaultArg page.Arced []
                |> List.filter (fun event -> not event.IsHappeningsDrafted)

            let world = Evolve.fold Evolve.empty (page.Events @ arced)
            Some(row.Start, world)
        | _ -> None)

// The answers come in story order, two for a story whose first was refused (the run's log says which were drafted: 0,
// 1 and 9; story 0's second answer and the first of 1 and 9 passed). Later answers are act 2's and are left out.
let order = [ 0; 0; 1; 2; 2; 3; 3; 4; 4; 5; 5; 6; 6; 7; 7; 8; 8; 9 ]
let worlds = Map.ofArray stories

for index, line in File.ReadAllLines fsi.CommandLineArgs[2] |> Array.truncate order.Length |> Array.indexed do
    let text = JsonSerializer.Deserialize<string>(line.Trim().TrimEnd(','))
    let draft = JsonSerializer.Deserialize<ArcDraft.Happenings>(text, Json.options)
    let start = order[index]
    let world = worlds[start]

    // Each event on its own, as the drafting now takes them: its place must be one the schema offers.
    let kept =
        draft.Happenings
        |> List.fold
            (fun (made: Happening list) one ->
                match
                    StoryArc.ofHappening world 0 1 world.Arc.Value made { draft with Happenings = [ one ] }
                with
                | Ok(happening, _) -> made @ [ happening ]
                | Error problems ->
                    printfn "      %A" problems
                    made)
            []

    printfn
        "answer %d, story %d: keeps %d; places offered %A"
        index
        start
        kept.Length
        (StoryArc.eventPlaces world world.Arc.Value 1 [])
