// #551: an event of act 2 or 3 whose place is in the plan and not made: how many pages until it is in the world. No model.
#load "../refs.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Eval
let seen = System.Collections.Generic.HashSet<string>()
for run in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" |> Array.sort do
    let file = Path.Combine(run, "pages.jsonl")
    if Path.GetFileName run >= "20261217" && Path.GetFileName run < "20261227-2330" && File.Exists file then
        let found = try (match Images.readSet file with Ok found -> found |> List.map (fun (_, _, pages) -> List.ofSeq pages) | Error _ -> []) with _ -> []
        for pages in found do
            let turns = List.zip pages (Pacing.worldsOf pages)
            for page, world in turns do
                for event in Evolve.pageEvents page do
                    match event with
                    | ActDetailed(number, beats, _) when number > 1 ->
                        for beat in beats do
                            let placed (world: World) = world.Arc |> Option.exists (fun arc -> (StoryArc.placeOf arc beat).IsSome)
                            if (StoryArc.placeNeed world.Arc.Value.Cast beat).IsSome && not (placed world) && seen.Add beat.What then
                                let later = turns |> List.filter (fun (other, _) -> other.Number > page.Number)
                                let made = later |> List.tryFind (snd >> placed) |> Option.map (fun (other, _) -> other.Number - page.Number)
                                printfn "%s act %d p%d: made after %A of %d pages left | %s" (Path.GetFileName run) number page.Number made later.Length beat.What
                    | _ -> ()
