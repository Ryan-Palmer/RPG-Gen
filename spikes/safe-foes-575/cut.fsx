// #575: the saved pages on which this build may ask whether a foe in a safe place threatens, and the unseen set of them to play
// on from. No model. Prints counts and stat blocks only, so that nobody reads an unseen case. Build first.
// dotnet fsi cut.fsx <scenario folder> <how many> <first run stamp>
#load "../refs.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Eval

let args = fsi.CommandLineArgs |> Array.skip 1
let runs = "I:/Repos/RPGGen/evals/runs"
let openings = [ "bell"; "compass"; "greyhollow" ]

/// The Toll-Keepers' story and every other whose foes were read or tested for #383 and #575.
let isSeen (run: string) (scenario: string) = Regex.IsMatch(run, "play-28b|383") || scenario = "bell-curious"

let asked =
    Directory.GetDirectories runs
    |> Array.sort
    |> Array.filter (fun run -> String.CompareOrdinal(Path.GetFileName run, args[2]) >= 0 && File.Exists(Path.Combine(run, "pages.jsonl")))
    |> Array.Parallel.collect (fun run ->
        let stories = try Images.readSet (Path.Combine(run, "pages.jsonl")) |> Result.defaultValue [] with _ -> []

        [| for scenario, seed, pages in stories do
               for count in 2 .. pages.Length do
                   let part = List.truncate count pages

                   match Dangers.question part with
                   | Some(Dangers.Threatens foe) when StoryArc.isSafe (Evolve.ofPages part) ->
                       let last = List.last part
                       Path.GetFileName run, scenario, seed, last.Number, last.Narration, foe.Name, foe.StatBlock
                   | _ -> () |])
    |> Array.distinctBy (fun (_, _, _, _, words, _, _) -> words)

let stories = asked |> Array.distinctBy (fun (run, scenario, seed, _, _, _, _) -> run, scenario, seed)
printfn "pages asked about in a safe place: %d, in %d stories" asked.Length stories.Length

let rng = Random 575

let found =
    stories
    |> Array.filter (fun (run, scenario, _, _, _, foe, _) ->
        not (isSeen run scenario) && not (foe.Contains "Toll") && openings |> List.exists scenario.StartsWith)
    // Stories that share a beginning share their foe: one of each.
    |> Array.sortBy (fun _ -> rng.Next())
    |> Array.distinctBy (fun (_, scenario, _, page, _, foe, _) -> scenario, page, foe)

let picked = found |> Array.truncate (int args[1])
Directory.CreateDirectory args[0] |> ignore

for index, (run, scenario, seed, page, _, _, _) in Array.indexed picked do
    let opening = openings |> List.find scenario.StartsWith

    File.WriteAllText(
        Path.Combine(args[0], $"safe-{index + 1:D2}.json"),
        $"{{\n  \"from\": {{\n    \"Page\": {page},\n    \"Run\": \"{run}\",\n    \"Scenario\": \"{scenario}\",\n    \"Seed\": {seed}\n  }},\n  \"opening\": \"{opening}\",\n  \"persona\": \"cooperative\",\n  \"turns\": 4\n}}\n")

printfn "unseen beginnings %d, wrote %d; kinds %A" found.Length picked.Length (picked |> Array.countBy (fun (_, _, _, _, _, _, kind) -> kind))
