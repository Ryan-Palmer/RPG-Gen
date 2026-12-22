// Rebuilds the folder of image run 20261209-161932-img-base-a, or with the argument `b` its reseeded pair
// 20261209-173908-img-base-b (#112), from the PNGs ComfyUI kept in
// <repo>/.run/comfy-output (their embedded workflow holds the seed), using the app's own Images.export,
// Illustrate seeds and Portraits paths. No GPU. Run from spikes/: dotnet fsi phase3/recover_img_base_a.fsx [b]
#load "../refs.fsx"

open System
open System.IO
open System.Text
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let repo = @"I:\Repos\RPGGen" // the main checkout, where evals/runs lives (ignored by git)
let worktree = Path.GetFullPath(Path.Combine(__SOURCE_DIRECTORY__, "..", ".."))
let comfyOutput = Path.Combine(repo, ".run", "comfy-output")
let second = fsi.CommandLineArgs |> Array.contains "b"
let reseed = if second then Some "b" else None
let label = if second then "img-base-b" else "img-base-a"

// The window holds more than the run (a PNG is matched by its seed, so others in it do no harm).
let runId, started, ended =
    if second then
        "20261209-173908-img-base-b", DateTime(2026, 12, 9, 17, 39, 0), DateTime(2026, 12, 9, 20, 0, 0)
    else
        "20261209-161932-img-base-a", DateTime(2026, 12, 9, 16, 19, 30), DateTime(2026, 12, 9, 17, 38, 0)

/// The seed a ComfyUI PNG's embedded workflow (tEXt "prompt") was sampled with.
let seedOfPng (path: string) : uint64 option =
    let bytes = File.ReadAllBytes path

    let rec chunks (offset: int) =
        if offset + 12 > bytes.Length then
            None
        else
            let length = (int bytes[offset] <<< 24) ||| (int bytes[offset + 1] <<< 16) ||| (int bytes[offset + 2] <<< 8) ||| int bytes[offset + 3]
            let kind = Encoding.Latin1.GetString(bytes, offset + 4, 4)

            if kind = "tEXt" then
                let text = Encoding.Latin1.GetString(bytes, offset + 8, length)

                if text.StartsWith "prompt\000" then
                    Some(text.Substring 7)
                else
                    chunks (offset + 12 + length)
            else
                chunks (offset + 12 + length)

    chunks 8
    |> Option.bind (fun json ->
        use document = JsonDocument.Parse json

        document.RootElement.EnumerateObject()
        |> Seq.tryPick (fun node ->
            match node.Value.TryGetProperty "inputs" with
            | true, inputs ->
                match inputs.TryGetProperty "seed" with
                | true, seed when seed.ValueKind = JsonValueKind.Number -> Some(seed.GetUInt64())
                | _ ->
                    match inputs.TryGetProperty "noise_seed" with
                    | true, seed when seed.ValueKind = JsonValueKind.Number -> Some(seed.GetUInt64())
                    | _ -> None
            | _ -> None))

let candidates =
    Directory.GetFiles(comfyOutput, "rpggen_*.png")
    |> Array.filter (fun file ->
        let time = File.GetLastWriteTime file
        time >= started && time <= ended)
    |> Array.sort
    |> Array.choose (fun file -> seedOfPng file |> Option.map (fun seed -> seed, file))
    |> Array.toList
    |> List.groupBy fst
    |> Map.ofList
    |> Map.map (fun _ files -> files |> List.map snd)

printfn "%d seeds in the window" candidates.Count

let folder = Path.Combine(repo, "evals", "runs", runId)
if Directory.Exists folder then failwithf "%s exists" folder
let root = Store.StoriesRoot(Path.Combine(folder, "stories"))
Directory.CreateDirectory(Path.Combine(folder, "stories")) |> ignore

let stories =
    match Images.readSet (Path.Combine(worktree, "evals", "images", "dev.jsonl")) with
    | Ok stories -> stories
    | Error error -> failwith error

let mutable missing = []
let mutable ambiguous = []
let mutable pagesFound = 0
let mutable portraitsFound = 0

for scenario, seed, pages in stories do
    match Images.export root scenario seed reseed None pages with
    | Error error -> failwithf "%s: %s" scenario error
    | Ok story ->
        let storyFolder = Path.Combine(folder, "stories", story.Header.Id)

        let place (relative: string) (wanted: uint64) (isPage: bool) =
            match candidates.TryFind wanted with
            | None -> missing <- (scenario, relative) :: missing
            | Some files ->
                if files.Length > 1 then ambiguous <- (scenario, relative, files.Length) :: ambiguous
                let target = Path.Combine(storyFolder, relative)
                Directory.CreateDirectory(Path.GetDirectoryName target) |> ignore
                File.Copy(List.head files, target)
                if isPage then pagesFound <- pagesFound + 1 else portraitsFound <- portraitsFound + 1

        for page in story.Pages do
            place (Illustrate.pagePath page.Number) (Illustrate.pageSeed story.Header.Id page.Number) true

        for KeyValue(id, paths) in Portraits.paths story.Pages do
            // Every look of a character has the same seed; only the first (original) path is matched here.
            place (List.head paths) (Illustrate.portraitSeed story.Header.Id id) false

let manifest: Images.RunManifest =
    { Set = "dev"
      Label = label
      Reseed = reseed
      Style = None
      GitCommit = "recovered"
      Created = started.ToString("s")
      Stories =
        stories
        |> List.map (fun (scenario, _, _) ->
            {| Scenario = scenario
               Story = Images.storyId scenario reseed |}) }

File.WriteAllText(Path.Combine(folder, Images.manifestFile), JsonSerializer.Serialize(manifest, Runner.reportOptions))
printfn "pages found %d, portraits found %d" pagesFound portraitsFound
printfn "missing (no png with that seed) %d: %A" missing.Length (missing |> List.truncate 40)
printfn "ambiguous: %A" ambiguous
