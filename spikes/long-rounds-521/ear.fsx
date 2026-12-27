// #521: pages by length and by seconds aloud (0.41 s a word: five real recordings). No model.
// dotnet fsi ear.fsx <name>=<run>[,<run>...]:<round|turn>:<scenario prefix or -> ...
#load "../refs.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
let pace = 0.41
for arg in fsi.CommandLineArgs[1..] do
    let parts = arg.Split([| '='; ':' |])
    let lengths =
        [ for run in parts[1].Split ',' do
            for line in File.ReadLines $"I:/Repos/RPGGen/evals/runs/{run}/pages.jsonl" do
                let saved = Json.deserialize<Scorecard.SavedPage> line |> Result.defaultWith failwith
                let page = saved.Page
                if page.Number > 0 && page.Input <> "" && page.Round.IsSome = (parts[2] = "round") && (parts[3] = "-" || saved.Scenario.StartsWith parts[3]) then
                    (Pacing.words page.Narration).Length ]
        |> List.sort
    let at share = lengths[int (share * float (lengths.Length - 1))]
    let over n = lengths |> List.filter (fun words -> words > n) |> List.length
    let aloud words = pace * float words
    printfn $"{parts[0]}: {lengths.Length} pages; median {at 0.5} words = {aloud (at 0.5):F0} s; 9 in 10 under {at 0.9} = {aloud (at 0.9):F0} s; longest {at 1.0} = {aloud (at 1.0):F0} s; over 160: {over 160}, 170: {over 170}, 180: {over 180}, 190: {over 190}; under 90: {lengths |> List.filter (fun w -> w < 90) |> List.length}"
