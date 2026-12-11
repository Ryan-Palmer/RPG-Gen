// grog3d spike (#127), Ryan's question (11 Dec): can FLUX.3 klein draw a photoreal scene, and the same scene from
// two or three slightly different positions, well enough for grog3d's depth stage (VGGT)?
// Three ways to get views, all through the real Illustrate.graph and Comfy client:
//   photo-<seed>       one photograph of the place (no people), two seeds
//   edit-<side>        photo-1 as <ref_image_0>, asked for the same place from a few steps to the left / right
//   sheet              one wide image of three photographs side by side, to be cut into thirds afterwards
// Needs ComfyUI on 8188. Run: dotnet fsi spikes/grog3d/flux_views.fsx <output folder>
#load "../refs.fsx"

open System.IO
open System.Net.Http
open System.Threading
open RPGGen.Engine

let folder = fsi.CommandLineArgs[1]
Directory.CreateDirectory folder |> ignore
let client = Comfy.client (new HttpClient()) Comfy.defaults

let place =
    "a narrow cobbled lane in an old stone village at dusk: a low cottage with a thatched roof and a wooden door on the left, "
    + "a dry-stone wall on the right, an iron lantern on a post glowing warm, a wooden handcart by the wall, "
    + "rolling hills and a pale sky beyond"

let photo =
    "Photorealistic, an ordinary photograph taken with a 35 mm lens at eye height, sharp focus throughout, natural light. "
    + "No people. "
    + Illustrate.noText

let width, height = Illustrate.pageSize

let draw (name: string) (picture: Illustrate.Picture) =
    task {
        let! made = Comfy.run client (Illustrate.graph picture) CancellationToken.None
        let made = made |> Result.defaultWith failwith
        let path = Path.Combine(folder, $"{name}.png")
        File.WriteAllBytes(path, made.Bytes)
        printfn $"{name}: {made.Seconds:F1} s"
        return path
    }

let plain prompt seed w h : Illustrate.Picture =
    { Prompt = prompt; Seed = seed; Width = w; Height = h; References = [] }

let run =
    task {
        let! _ = draw "photo-1" (plain $"A photograph of {place}. {photo}" 1UL width height)
        let! _ = draw "photo-2" (plain $"A photograph of {place}. {photo}" 2UL width height)

        let bytes = File.ReadAllBytes(Path.Combine(folder, "photo-1.png"))
        let refWidth, refHeight = Illustrate.pngSize bytes |> Result.defaultWith failwith
        let! uploaded = Comfy.upload client "rpggen" "grog3d-photo-1.png" bytes CancellationToken.None
        // Illustrate.graph keeps only the top half (keptFromTop) of a reference, which suits portraits. Declaring twice
        // the real height makes that crop cover the whole picture (ImageCrop clamps to the image).
        let reference: Illustrate.Reference =
            { Image = uploaded |> Result.defaultWith failwith
              Width = refWidth
              Height = refHeight * 2 }

        let edit side turn =
            let prompt =
                $"The same place as <ref_image_0>, photographed again from a position three steps to the {side}, "
                + $"with the camera turned slightly {turn}. The same cottage, wall, lantern, handcart and sky, in the same light. {photo}"

            { (plain prompt 1UL width height) with References = [ reference ] }

        let! _ = draw "edit-left" (edit "left" "right")
        let! _ = draw "edit-right" (edit "right" "left")

        let! _ =
            draw
                "sheet"
                (plain
                    ($"Three photographs side by side, of equal size, of the same place: {place}. "
                     + "They were taken a few steps apart, moving from left to right, so the same cottage, wall, lantern and handcart "
                     + $"are seen from slightly different angles. Thin white gaps between the three photographs. {photo}")
                    3UL
                    1536
                    512)

        let! _ = Comfy.free client CancellationToken.None
        ()
    }

run.Wait()
