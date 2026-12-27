// Page by page: where the party was, the event code would tell of next and the map's buttons. No model. Usage as acts.fsx.
#load "../refs.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
for run in fsi.CommandLineArgs[1..] do
    match Images.readSet (Path.Combine(run, "pages.jsonl")) with
    | Error e -> failwithf "%A" e
    | Ok found ->
        for _, _, pages in found do
            let pages = List.ofSeq pages
            let worlds = pages |> List.scan (fun w p -> Evolve.fold w (Evolve.pageEvents p)) Evolve.empty |> List.tail
            let last = List.last worlds
            let name (id: LocationId) = last.Locations.TryFind id |> Option.map _.Name |> Option.defaultValue "?"
            for index, (page, world) in List.indexed (List.zip pages worlds) do
                let prefix = List.truncate (index + 1) pages
                let buttons = (Chart.ofPages prefix world).Places |> List.filter (fun p -> p.MaySetOut && not p.Here) |> List.map (fun p -> name p.Id)
                let offered = StoryArc.wayToTell (fun _ -> true) world |> Option.map (fun (b, _) -> StoryArc.beatKey b.Key)
                let input = if page.Input.StartsWith "We go " then page.Input else ""
                printfn "p%d at %s | clue %A | buttons %s | %s" page.Number (name world.PartyLocation) offered (String.concat "; " buttons) input
            for location in last.Locations.Values do
                printfn "  %s -> %s" location.Name (location.Exits |> List.map (fun e -> name e.To) |> String.concat "; ")
