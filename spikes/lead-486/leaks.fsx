// #486 offline (no model): how early a page names a place that the arc made behind the opening page, and which of the
// DM's lines carried the name on the page that first did. Every line that could have is counted.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/lead-486/leaks.fsx
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let stories =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.filter (fun run -> Path.GetFileName run >= "20261222" && File.Exists(Path.Combine(run, "pages.jsonl")))
    |> Array.Parallel.collect (fun run ->
        let read =
            try
                Images.readSet (Path.Combine(run, "pages.jsonl")) |> Result.mapError string
            with error ->
                Error error.Message

        match read with
        | Error _ -> [||]
        | Ok stories -> [| for _, _, story in stories -> List.ofSeq story |])
    |> Array.filter (fun story -> story.Length > 3 && story.Head.Number = 0)
    |> Array.distinctBy (fun story -> story |> List.truncate 4 |> List.map _.Narration)

let firsts =
    stories
    |> Array.Parallel.collect (fun story ->
        let made =
            story.Head.Arced
            |> Option.defaultValue []
            |> List.choose (fun event ->
                match event with
                | LocationCreated place -> Some place
                | _ -> None)

        [| for place in made do
               if not (PlayersView.told [ story.Head ] place.Name) then
                   let first = story |> List.truncate 4 |> List.tryFindIndex (fun page -> PlayersView.told [ page ] place.Name)

                   let lines =
                       match first with
                       | None -> []
                       | Some index ->
                           let pages = List.truncate index story
                           let world = Evolve.ofPages pages
                           let names (text: string) = PlayersView.named place.Name text

                           [ if names story[index].Input then "the player's own line"
                             if (NotebookPrompts.notebookNote world pages false false).Split '\n' |> Array.exists names then "the note"
                             if names story[index].Beat then "the beat"
                             if (Slice.stateSlice world pages).Split '\n' |> Array.exists names then "the state slice" ]

                   first, lines |])

printfn "%d stories, %d places the arc made behind page 0 that page 0 does not name" stories.Length firsts.Length
printfn "first named on page: %A" (firsts |> Array.countBy fst |> Array.sort)
let named = firsts |> Array.filter (fst >> Option.isSome)
printfn "carried by (of %d):" named.Length
named |> Array.countBy (snd >> String.concat " + ") |> Array.sortByDescending snd |> Array.iter (printfn "  %A")
printfn "named on page 1, carried by:"
named |> Array.filter (fst >> (=) (Some 1)) |> Array.countBy (snd >> String.concat " + ") |> Array.iter (printfn "  %A")
