// Why an event of act 1 has no place (#469): no cast place among its needs, or one that was never made. No model.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/event-leads-469/placeless.fsx <run folder>...
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

for run in fsi.CommandLineArgs[1..] do
    match Images.readSet (Path.Combine(run, "pages.jsonl")) with
    | Error e -> failwithf "%A" e
    | Ok found ->
        for scenario, seed, pages in found do
            let arc = (Evolve.ofPages (List.ofSeq pages)).Arc.Value

            for beat in StoryArc.beatsOf 1 arc do
                if (StoryArc.placeOf arc beat).IsNone then
                    let needs =
                        beat.Needs
                        |> List.choose (fun key -> StoryArc.tryCast key arc)
                        |> List.map (fun entry ->
                            let made = if entry.Bound.IsSome then "made" else "never made"
                            $"{entry.Kind} {entry.Name} ({made})")

                    printfn "%s %s%s: needs %A | %s" (string scenario) (string seed) (if beat.Turn then " turn" else "") needs beat.What
