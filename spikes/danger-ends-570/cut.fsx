// Cuts stand-offs for play from saved stories (#570): each story's first page after which a danger has just been warned
// of, as a scenario that is played on from there. No model. Prints counts only, so that nobody reads an unseen case.
// Usage: dotnet fsi spikes/danger-ends-570/cut.fsx <folder> <how many> <first run stamp> [<regex the run's name must not match>]
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Eval

let private args = fsi.CommandLineArgs |> Array.skip 1
let private folder, wanted, since = args[0], int args[1], args[2]
let private barred = if args.Length > 3 then Some(Regex args[3]) else None
let private runs = "I:/Repos/RPGGen/evals/runs"

/// Stories whose endings somebody has read or counted from.
let private counted =
    File.ReadLines ".run/ends.jsonl"
    |> Seq.map (fun line ->
        let row = JsonDocument.Parse(line).RootElement
        row.GetProperty("Run").GetString(), row.GetProperty("Story").GetString())
    |> Set.ofSeq

let private openings = [ "bell"; "compass"; "greyhollow" ]

let private found =
    Directory.GetDirectories runs
    |> Array.sort
    |> Array.filter (fun run ->
        let name = Path.GetFileName run
        String.CompareOrdinal(name, since) >= 0
        && not (barred |> Option.exists _.IsMatch(name))
        && File.Exists(Path.Combine(run, "pages.jsonl")))
    |> Array.Parallel.collect (fun run ->
        let stories = try Images.readSet (Path.Combine(run, "pages.jsonl")) |> Result.defaultValue [] with _ -> []
        let name = Path.GetFileName run

        [| for scenario, seed, pages in stories do
               let opening = openings |> List.tryFind (fun one -> scenario.StartsWith one)

               match opening with
               | Some opening when not (counted.Contains(name, $"{scenario}/{seed}")) ->
                   let first =
                       [ 2 .. pages.Length ]
                       |> List.tryPick (fun count ->
                           let part = List.truncate count pages
                           let world = Evolve.ofPages part

                           match Dangers.live part world |> Option.map _.Stage with
                           | Some(DangerStage.Warned on) when (List.last part).Number = on ->
                               Some(on, (List.last part).Narration, world.Characters[world.Notebook.Danger.Value.Foe].StatBlock)
                           | _ -> None)

                   match first with
                   | Some(page, words, kind) -> name, scenario, seed, opening, page, words, kind
                   | None -> ()
               | _ -> () |])
    |> Array.distinctBy (fun (_, _, _, _, _, words, _) -> words)

let private rng = Random 570
let private picked = found |> Array.sortBy (fun _ -> rng.Next()) |> Array.truncate wanted
Directory.CreateDirectory folder |> ignore

picked
|> Array.iteri (fun index (run, scenario, seed, opening, page, _, _) ->
    File.WriteAllText(
        Path.Combine(folder, $"end-{index + 1:D2}.json"),
        $"{{\n  \"from\": {{\n    \"Page\": {page},\n    \"Run\": \"{run}\",\n    \"Scenario\": \"{scenario}\",\n    \"Seed\": {seed}\n  }},\n  \"opening\": \"{opening}\",\n  \"persona\": \"cooperative\",\n  \"turns\": 5\n}}\n"))

printfn "found %d, wrote %d; by kind of those: %A; by opening: %A" found.Length picked.Length (picked |> Array.countBy (fun (_, _, _, _, _, _, kind) -> kind)) (picked |> Array.countBy (fun (_, _, _, opening, _, _, _) -> opening))
