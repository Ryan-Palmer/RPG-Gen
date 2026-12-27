// #339 offline (no model): every saved story loads, and folds to the same world, in two builds. One line a story: its
// pages and a hash of the world after each page. Run it in a checkout of each build and compare the two outputs.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/clocks-339/folds.fsx > <file>
#load "../refs.fsx"

open System.IO
open System.Security.Cryptography
open System.Text
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let hash (text: string) = (SHA256.HashData(Encoding.UTF8.GetBytes text) |> System.Convert.ToHexString).Substring(0, 16)

let firstLine (text: string) = text.Split('\n') |> Array.head |> _.Trim()

/// The fields of a clock that nothing reads any more (27 December) are left out, so that a build with them and one
/// without compare.
let unread =
    Regex(",\"(Every|Waited)\":\\d+|,\"Pace\":\"(Slow|Steady|Fast)\"|,\"TimeBound\":(true|false)")

/// What the plotter and the Resolver would be told after the last page.
let told (pages: Page list) (world: World) =
    let wanted: Notebook.Needs =
        { Scene = true
          Secret = true
          Clock = true }

    NotebookPrompts.plotUser world pages wanted None
    + NotebookPrompts.notebookNote world pages false false false

let line (name: string) (pages: Page list) =
    let worlds = Pacing.worldsOf pages

    let states =
        worlds |> List.map (fun world -> unread.Replace(Json.serialize world, "")) |> String.concat "\n"

    let prompts = worlds |> List.tryLast |> Option.map (told pages) |> Option.defaultValue ""
    $"{name} pages {pages.Length} worlds {hash states} prompts {hash prompts}"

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
