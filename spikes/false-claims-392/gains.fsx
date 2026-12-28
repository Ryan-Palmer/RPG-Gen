/// #392: what the pages with a claim cost: every thing a hero newly holds on a page whose line names "his/her/a X" that the object
/// check would refuse, and what share of 395b and 395c is older than those runs. No model.
/// dotnet fsi spikes/false-claims-392/gains.fsx <claims.tsv>
#load "written.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core

let claims = File.ReadAllLines fsi.CommandLineArgs[1] |> Array.map (fun line -> let cells = line.Split '\t' in (cells[0], cells[1], int cells[2]), (cells[4], cells[6], cells[11])) |> Array.toList |> List.groupBy fst |> Map.ofList
let pages = Written.pages "20261224"

for turn in pages do
    match claims.TryFind(turn.Run, turn.Story, turn.Page.Number) with
    | None -> ()
    | Some found ->
        for _, (hero, phrase, input) in found do
            let held (world: World) = world.Items.Values |> Seq.filter (fun item -> match item.Holder with HeldBy who -> world.Characters.TryFind who |> Option.exists (fun character -> character.Name = hero) | _ -> false) |> Seq.map (fun item -> item.Id, item.Name) |> Map.ofSeq
            let before = held turn.Before
            let gained = held turn.After |> Map.filter (fun id _ -> not (before.ContainsKey id)) |> Map.values |> String.concat ", "
            if gained <> "" then printfn "%s %s p%d | %s: %s | gains %s | %s" (turn.Run.Substring 4) turn.Story turn.Page.Number hero phrase gained (Regex.Replace(input, @"\s+", " "))

let all = Saved.stories "I:/Repos/RPGGen/evals/runs" |> List.ofSeq |> List.collect Saved.turns
let earliest = all |> List.groupBy _.Page.Narration |> List.map (fun (text, turns) -> text, (turns |> List.map _.Run |> List.min)) |> Map.ofList
for part in [ "-395b-"; "-395c-" ] do
    let mine = all |> List.filter _.Run.Contains(part)
    printfn "%s: %d pages; first seen in: %A" part mine.Length (mine |> List.countBy (fun turn -> earliest[turn.Page.Narration]) |> List.sortByDescending snd |> List.truncate 8)
