// Spike #174: can FLUX.3 klein draw a 360° equirectangular panorama that a reader can look around in?
// Draws each (style, seed, size) through the real Illustrate.graph and writes <out>/<name>.png, then
// <out>/view.html: spikes/panorama/viewer.html listing every picture in the folder. Open it through
// serve.ps1 (the `panorama` launch entry): a file:// page cannot feed WebGL from an image file.
// Needs ComfyUI on 8188. Run: dotnet fsi spikes/panorama/panorama.fsx <out folder> [small|large|all|none]  (none: only rewrite view.html)
#load "../refs.fsx"

open System
open System.IO
open System.Net.Http
open System.Text.Json
open System.Threading
open RPGGen.Engine

let folder = fsi.CommandLineArgs[1]
let which = if fsi.CommandLineArgs.Length > 2 then fsi.CommandLineArgs[2] else "all"
Directory.CreateDirectory folder |> ignore
let client = Comfy.client (new HttpClient()) Comfy.defaults

let place =
    "standing in the middle of a narrow cobbled lane in an old stone village at dusk. In front: the lane runs on "
    + "towards rolling hills. To the left: a low cottage with a thatched roof and a wooden door. To the right: a "
    + "dry-stone wall and an iron lantern on a post, glowing warm. Behind: the lane runs back past more cottages "
    + "and a wooden handcart. Overhead: a pale evening sky. Underfoot: wet cobbles"

let panorama style =
    $"An equirectangular 360-degree panorama, the full circle around the viewer, {place}. "
    + "The left edge continues seamlessly into the right edge. The sky fills the top and the ground fills the "
    + $"bottom, stretched as in a spherical panorama. No people. Style: {style}. {Illustrate.noText}"

let photoreal =
    "photorealistic, an ordinary 360-degree camera photograph, natural light, sharp focus"

let engraving = (Illustrate.styles |> List.find (fun preset -> preset.Key = "engraving")).Prompt
let watercolour = (Illustrate.styles |> List.find (fun preset -> preset.Key = "watercolour")).Prompt

type Draw =
    { Name: string
      Style: string
      Seed: uint64
      Width: int
      Height: int }

let small =
    [ for (key, style) in [ "engraving", engraving; "photo", photoreal; "watercolour", watercolour ] do
          for seed in [ 1UL; 2UL ] ->
              { Name = $"{key}-{seed}-1536"
                Style = style
                Seed = seed
                Width = 1536
                Height = 768 } ]

let large =
    [ for (key, style) in [ "engraving", engraving; "photo", photoreal ] ->
          { Name = $"{key}-1-2048"
            Style = style
            Seed = 1UL
            Width = 2048
            Height = 1024 } ]

let draws =
    match which with
    | "small" -> small
    | "large" -> large
    | "none" -> []
    | _ -> small @ large

let draw (item: Draw) =
    task {
        let picture: Illustrate.Picture =
            { Prompt = panorama item.Style
              Seed = item.Seed
              Width = item.Width
              Height = item.Height
              References = [] }

        let! made = Comfy.run client (Illustrate.graph picture) CancellationToken.None
        let made = made |> Result.defaultWith failwith
        File.WriteAllBytes(Path.Combine(folder, $"{item.Name}.png"), made.Bytes)
        printfn $"{item.Name}: {made.Seconds:F1} s"
    }

let run =
    task {
        for item in draws do
            do! draw item

        let! _ = Comfy.free client CancellationToken.None

        // Every picture in the folder (this run's and earlier ones), by relative link.
        let pictures =
            Directory.GetFiles(folder, "*.png")
            |> Array.sort
            |> Array.map (fun path ->
                {| name = Path.GetFileNameWithoutExtension path
                   src = Path.GetFileName path |})

        let template = File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, "viewer.html"))
        let page = template.Replace("/*PICTURES*/[]", JsonSerializer.Serialize pictures)
        File.WriteAllText(Path.Combine(folder, "view.html"), page)
        printfn $"""{Path.Combine(folder, "view.html")}: {pictures.Length} pictures"""
    }

run.Wait()
