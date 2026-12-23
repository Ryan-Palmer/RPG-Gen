// #315 offline: for the clocks #286's two readers agreed on, was the party still where it was when the clock was
// written once it filled?  Usage: dotnet fsi spikes/clock-foes-315/moved.fsx
#load "../refs.fsx"
open System
open System.IO
open RPGGen.Core
open RPGGen.Eval
let runs = "I:/Repos/RPGGen/evals/runs"
let rows =
    File.ReadAllLines "spikes/dangers-286/labels.tsv" |> Array.skip 1 |> Array.map _.Split('\t')
    |> Array.filter (fun r -> r[3] = r[4])
for r in rows |> Array.sortBy (fun r -> r[3]) do
    let run, name = let i = r[0].LastIndexOf '/' in r[0].Substring(0, i), r[0].Substring(i + 1)
    match Images.readSet (Path.Combine(runs, run, "pages.jsonl")) with
    | Error e -> printfn "! %s" e
    | Ok set ->
        for n, seed, pages in set do
            if $"{n}-s{seed}" = name then
                let worlds = pages |> List.scan (fun w p -> Evolve.fold w (Evolve.pageEvents p)) Evolve.empty |> List.tail
                let has (w: World) = w.Notebook.Clocks |> List.tryFind (fun c -> c.Name = r[2])
                let first = worlds |> List.findIndex (has >> Option.isSome)
                let filledAt = int r[1]
                let clock = (has worlds[filledAt]).Value
                let front = worlds[filledAt].Arc |> Option.exists (fun a -> a.Acts |> List.exists (fun act -> act.Front.Name = clock.Name))
                let nm (w: World) = w.Locations[w.PartyLocation].Name
                printfn "%s\tfront=%b\tp%d-%d\tsame=%b\t%s -> %s\t%s: %s" r[3] front first filledAt (worlds[first].PartyLocation = worlds[filledAt].PartyLocation) (nm worlds[first]) (nm worlds[filledAt]) clock.Name (List.last clock.Steps)
