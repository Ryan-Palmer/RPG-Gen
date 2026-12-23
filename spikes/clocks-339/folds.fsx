// #339 offline (no model): every saved story loads, and folds to the same world, in two builds. One line a story: its
// pages and a hash of the world after each page. Run it in a checkout of each build and compare the two outputs.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/clocks-339/folds.fsx > <file>
#load "../refs.fsx"

open System.IO
open System.Security.Cryptography
open System.Text
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let hash (text: string) =
    (SHA256.HashData(Encoding.UTF8.GetBytes text) |> System.Convert.ToHexString).Substring(0, 16)

let firstLine (text: string) = text.Split('\n') |> Array.head |> _.Trim()

let line (name: string) (pages: Page list) =
    let worlds = Pacing.worldsOf pages |> List.map Json.serialize |> String.concat "\n"
    $"{name} pages {pages.Length} worlds {hash worlds}"

let runs =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.sort
    |> Array.filter (fun run -> File.Exists(Path.Combine(run, "pages.jsonl")))
    |> Array.Parallel.collect (fun run ->
        let name = Path.GetFileName run

        try
            match Images.readSet (Path.Combine(run, "pages.jsonl")) with
            | Ok stories ->
                stories
                |> List.map (fun (scenario, seed, pages) -> line $"{name} {scenario}/{seed}" pages)
                |> List.toArray
            | Error problem -> [| $"UNREADABLE {name}: {firstLine (string problem)}" |]
        with error ->
            [| $"UNREADABLE {name}: {firstLine error.Message}" |])

let played =
    Directory.GetDirectories "I:/Repos/RPGGen/stories"
    |> Array.sort
    |> Array.map (fun folder ->
        let name = "stories/" + Path.GetFileName folder

        try
            match Store.load (Store.StoriesRoot "I:/Repos/RPGGen/stories") (Path.GetFileName folder) with
            | Ok story -> line name story.Pages
            | Error problem -> $"UNREADABLE {name}: {firstLine problem}"
        with error ->
            $"UNREADABLE {name}: {firstLine error.Message}")

Array.append runs played |> Array.iter (printfn "%s")
