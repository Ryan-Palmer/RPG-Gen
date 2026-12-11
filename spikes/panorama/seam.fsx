// Spike #174: hide a panorama's left/right join. The graph shifts the picture by half its width (the join moves to
// the middle, and the new edges were neighbouring columns, so they meet cleanly), lets FLUX.3 klein repaint a
// feathered strip over the old join (SetLatentNoiseMask, partial denoise), and pastes only that strip back over the
// shifted picture. Writes <folder>/<name>-seam.png.
// Needs ComfyUI on 8188. Run: dotnet fsi spikes/panorama/seam.fsx <folder> <name> [<name> ...]
#load "../refs.fsx"

open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Engine
open RPGGen.Engine.Comfy

let folder = fsi.CommandLineArgs[1]
let names = fsi.CommandLineArgs[2..] |> List.ofArray
let client = Comfy.client (new HttpClient()) Comfy.defaults

/// Repainted width, and the feather on each side of it, in pixels (multiples of 16).
let strip = 256
let feather = 96
let denoise = 0.8

let styleOf (name: string) =
    let key = name.Split('-')[0]

    if key = "photo" then
        "photorealistic, an ordinary 360-degree camera photograph, natural light"
    else
        let found = Illustrate.styles |> List.tryFind (fun preset -> preset.Key = key)
        found |> Option.map _.Prompt |> Option.defaultValue Illustrate.engraving

let prompt name =
    "Part of an equirectangular 360-degree panorama of a narrow cobbled lane in an old stone village at dusk, "
    + "with thatched cottages, a dry-stone wall and a pale evening sky. Continue the surrounding picture seamlessly. "
    + $"Style: {styleOf name}. {Illustrate.noText}"

let graph (image: string) (width: int) (height: int) (name: string) : Graph =
    let half = width / 2
    let crop nodeName x =
        node nodeName "ImageCrop" [ "image", link "image"; "width", Whole(int64 half); "height", Whole(int64 height); "x", Whole(int64 x); "y", Whole 0L ]

    let paste nodeName destination source x extra =
        node
            nodeName
            "ImageCompositeMasked"
            ([ "destination", link destination
               "source", link source
               "x", Whole(int64 x)
               "y", Whole 0L
               "resize_source", Whole 0L ]
             @ extra)

    [ node "model" "UNETLoader" [ "unet_name", Text Illustrate.unetModel; "weight_dtype", Text "default" ]
      node "text-encoder" "CLIPLoader" [ "clip_name", Text Illustrate.textEncoderModel; "type", Text "flux3"; "device", Text "cpu" ]
      node "vae" "VAELoader" [ "vae_name", Text Illustrate.vaeModel ]
      node "prompt" "CLIPTextEncode" [ "clip", link "text-encoder"; "text", Text(prompt name) ]
      node "negative" "ConditioningZeroOut" [ "conditioning", link "prompt" ]
      node "image" "LoadImage" [ "image", Text image ]
      // Shift by half: the right half goes to the left, the left half to the right.
      crop "left-half" 0
      crop "right-half" half
      paste "shift-1" "image" "right-half" 0 []
      paste "shifted" "shift-1" "left-half" half []
      // A feathered strip over the old join, now in the middle.
      node "blank" "SolidMask" [ "value", Number 0.0; "width", Whole(int64 width); "height", Whole(int64 height) ]
      node "band" "SolidMask" [ "value", Number 1.0; "width", Whole(int64 strip); "height", Whole(int64 height) ]
      node "strip" "MaskComposite" [ "destination", link "blank"; "source", link "band"; "x", Whole(int64 (half - strip / 2)); "y", Whole 0L; "operation", Text "add" ]
      node "wide" "GrowMask" [ "mask", link "strip"; "expand", Whole(int64 feather); "tapered_corners", Whole 1L ]
      node "edge" "FeatherMask" [ "mask", link "wide"; "left", Whole(int64 feather); "top", Whole 0L; "right", Whole(int64 feather); "bottom", Whole 0L ]
      node "encode" "VAEEncode" [ "pixels", link "shifted"; "vae", link "vae" ]
      node "masked" "SetLatentNoiseMask" [ "samples", link "encode"; "mask", link "wide" ]
      node
          "sampler"
          "KSampler"
          [ "model", link "model"
            "positive", link "prompt"
            "negative", link "negative"
            "latent_image", link "masked"
            "seed", Seed 7UL
            "steps", Whole(int64 Illustrate.steps)
            "cfg", Number 1.0
            "sampler_name", Text "euler"
            "scheduler", Text "simple"
            "denoise", Number denoise ]
      node "decode" "VAEDecode" [ "samples", link "sampler"; "vae", link "vae" ]
      // Only the strip (with soft edges) replaces the shifted picture.
      paste "joined" "shifted" "decode" 0 [ ("mask", link "edge") ]
      node "save" "SaveImage" [ "images", link "joined"; "filename_prefix", Text "panorama-seam" ] ]

let run =
    task {
        for name in names do
            let bytes = File.ReadAllBytes(Path.Combine(folder, $"{name}.png"))
            let width, height = Illustrate.pngSize bytes |> Result.defaultWith failwith
            let! uploaded = Comfy.upload client "rpggen" $"panorama-{name}.png" bytes CancellationToken.None
            let! made = Comfy.run client (graph (uploaded |> Result.defaultWith failwith) width height name) CancellationToken.None
            let made = made |> Result.defaultWith failwith
            File.WriteAllBytes(Path.Combine(folder, $"{name}-seam.png"), made.Bytes)
            printfn $"{name}-seam: {made.Seconds:F1} s"

        let! _ = Comfy.free client CancellationToken.None
        ()
    }

run.Wait()
