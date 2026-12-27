// For each way told in a run (#469): the page, whether the party came to the place afterwards, and how many pages later.
// No model. Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/clue-ahead-469/went.fsx <run folder>...
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

for run in fsi.CommandLineArgs[1..] do
    match Images.readSet (Path.Combine(run, "pages.jsonl")) with
    | Error error -> failwithf "%A" error
    | Ok found ->
        for scenario, seed, pages in found do
            let pages = List.ofSeq pages
            let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty |> List.tail
            let arc = (List.last worlds).Arc.Value

            for number, page in List.indexed pages do
                for event in Evolve.pageEvents page do
                    match event with
                    | WayFound(key, words, _) ->
                        let beat = arc.Beats |> List.find (fun beat -> beat.Key = key)
                        let place = StoryArc.placeOf arc beat
                        let came =
                            worlds
                            |> List.indexed
                            |> List.tryFind (fun (later, world) -> later > number && Some world.PartyLocation = place)

                        let after = came |> Option.map (fun (later, _) -> later - number)
                        printfn $"{Path.GetFileName run}\t{number}\t{after}\t{words}"
                    | _ -> ()
