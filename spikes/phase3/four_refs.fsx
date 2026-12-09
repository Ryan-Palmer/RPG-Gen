// Peak VRAM with four page references (Illustrate.maxCast): the real page graph, four portraits from a story,
// with Gemma loaded. Watch nvidia-smi alongside (this script prints only before/after).
// Run: dotnet fsi spikes/phase3/four_refs.fsx <story folder with portraits>
#load "../refs.fsx"

open System
open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Engine

let folder = fsi.CommandLineArgs[1]
let portraits = Directory.GetFiles(Path.Combine(folder, "portraits"), "*.png") |> Array.sort |> List.ofArray
// Four references: the story's portraits, repeated if it has fewer than four people.
let chosen = List.init Illustrate.maxCast (fun index -> portraits[index % portraits.Length])

let client = Comfy.client (new HttpClient()) Comfy.defaults

let run =
    task {
        let! before = Gpu.used CancellationToken.None

        let! references =
            chosen
            |> List.mapi (fun index path ->
                task {
                    let bytes = File.ReadAllBytes path
                    let width, height = Illustrate.pngSize bytes |> Result.defaultWith failwith
                    let! image = Comfy.upload client "rpggen" $"four-refs-{index}.png" bytes CancellationToken.None
                    return ({ Image = image |> Result.defaultWith failwith; Width = width; Height = height }: Illustrate.Reference)
                })
            |> System.Threading.Tasks.Task.WhenAll

        let width, height = Illustrate.pageSize

        let picture: Illustrate.Picture =
            { Prompt =
                "A wide shot: <ref_image_0>, <ref_image_1>, <ref_image_2> and <ref_image_3> stand together on a rain-swept ledge. "
                + Illustrate.staging + " " + Illustrate.noText
              Seed = 42UL
              Width = width
              Height = height
              References = List.ofArray references }

        let! made = Comfy.run client (Illustrate.graph picture) CancellationToken.None
        let made = made |> Result.defaultWith failwith
        let out = Path.Combine(folder, "four-refs.png")
        File.WriteAllBytes(out, made.Bytes)
        let! during = Gpu.used CancellationToken.None
        let! _ = Comfy.free client CancellationToken.None
        printfn $"before {before}, right after the image {during}, image {made.Seconds:F1} s -> {out}"
    }

run.Wait()
