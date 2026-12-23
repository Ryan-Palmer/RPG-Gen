// #400: Core's check (`Losses.isTold`) over the saved losses that count.fsx wrote (no model). Usage:
//   dotnet fsi spikes/round-pages-400/told.fsx <changes.tsv> [sample size] [sample file]
// The sample file holds stories' text, so it stays out of the repo.
#load "../refs.fsx"

open System.IO
open RPGGen.Core

let args = fsi.CommandLineArgs |> Array.toList |> List.tail

let rows =
    File.ReadAllLines args[0]
    |> Array.map _.Split('\t')
    |> Array.filter (fun cells -> cells[0] <> "PAGE")

let lossOf =
    function
    | "fell" -> Losses.Fell
    | "died" -> Losses.Died
    | "yielded" -> Losses.Yielded
    | _ -> Losses.Fled

/// The heroes of the saved stories, all of them: a page names no other.
let heroes = rows |> Array.filter (fun cells -> cells[5] = "hero") |> Array.map (Array.item 6) |> Array.distinct |> Array.toList

let told (cells: string array) =
    Losses.tells cells[7] (heroes |> List.filter ((<>) cells[6])) cells[6] (cells[5] = "foe") (lossOf cells[0])

rows
|> Array.groupBy (fun cells -> cells[0], cells[5])
|> Array.iter (fun (key, group) -> printfn "%A: told %d of %d" key (group |> Array.filter told |> Array.length) group.Length)

match args with
| [ _; size; out ] ->
    let random = System.Random 400
    let untold = rows |> Array.filter (told >> not)
    // Every change the check calls untold, then others at random up to the size: a missed fault and a false alarm both show.
    let others = rows |> Array.filter told |> Array.sortBy (fun _ -> random.Next()) |> Array.truncate (max 0 (int size - untold.Length))
    let chosen = Array.append untold others |> Array.sortBy (fun _ -> random.Next())

    File.WriteAllLines(
        out,
        chosen
        |> Array.mapi (fun index cells -> $"### {index + 1}\nWHAT HAPPENED: {cells[6]} ({cells[5]}) {cells[0]}\nPAGE: {cells[7]}\n")
    )

    File.WriteAllLines(out + ".key", chosen |> Array.mapi (fun index cells -> $"{index + 1}\t{cells[0]}\t{told cells}"))
| _ -> ()
