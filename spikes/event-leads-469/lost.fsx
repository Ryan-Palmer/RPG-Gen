// Where a further place's lead was lost (#469, docs/design/way-on.md), by code from saved stories. No model.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/event-leads-469/lost.fsx <run folder>...
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let placeOf (arc: Arc) (beat: Beat) : LocationId option =
    beat.Needs
    |> List.tryPick (fun key ->
        match StoryArc.tryCast key arc |> Option.bind _.Bound with
        | Some(EntityRef.Location place, _) -> Some place
        | _ -> None)

for run in fsi.CommandLineArgs |> Array.skip 1 do
    match Images.readSet (Path.Combine(run, "pages.jsonl")) with
    | Error error -> failwithf "%A" error
    | Ok found ->
        for scenario, seed, pages in found do
            let pages = List.ofSeq pages
            let worlds = [ for count in 1 .. pages.Length -> Evolve.ofPages (List.truncate count pages) ]
            let last = List.last worlds
            let arc = last.Arc.Value
            let start = worlds.Head.PartyLocation
            let name id = last.Locations.TryFind id |> Option.map _.Name |> Option.defaultValue (string id)

            let elsewhere =
                arc.Beats
                |> List.filter (fun beat -> beat.Act = 1 && (placeOf arc beat |> Option.exists ((<>) start)))

            if not elsewhere.IsEmpty then
                printfn $"== {scenario}/{seed} {Path.GetFileName run}, start {name start}"

            for beat in elsewhere do
                let turn = if beat.Turn then " (turning point)" else ""
                let pagesWhere test = worlds |> List.indexed |> List.filter (snd >> test) |> List.map fst
                let span list = match list with [] -> "never" | _ -> $"{List.length list} pages, first {List.head list}"
                printfn $"  {name (placeOf arc beat).Value}{turn}: \"{beat.Lead}\""
                printfn $"    was the aim: {span (pagesWhere (fun world -> StoryArc.aim world |> Option.exists (fun aim -> aim.Key = beat.Key)))}"
                printfn $"    in the notebook: {span (pagesWhere (fun world -> StoryArc.secretOf world.Notebook beat |> Option.isSome))}"

                for route in beat.Routes do
                    let via =
                        match route.Via |> Option.bind (fun key -> StoryArc.tryCast key arc) with
                        | None -> "anywhere"
                        | Some entry ->
                            let bound =
                                match entry.Bound with
                                | Some(EntityRef.Location place, page) -> $"the place {name place}, from page {page}"
                                | Some(_, page) -> $"bound on page {page}"
                                | None -> "never made"

                            $"{entry.Name} ({bound})"

                    // The pages whose note offered this clue: the world before page n, asked for page n.
                    let offered =
                        worlds
                        |> List.indexed
                        |> List.filter (fun (index, world) ->
                            Notebook.cluesOnOffer world (index + 1) |> List.exists (fun (_, clue) -> clue.Text = route.Text))
                        |> List.map (fun (index, _) -> index + 1)

                    let got =
                        worlds
                        |> List.tryPick (fun world ->
                            world.Notebook.Secrets
                            |> List.collect _.Clues
                            |> List.tryPick (fun clue -> if clue.Text = route.Text then clue.FoundOn else None))

                    printfn $"      clue via {via}: offered for pages {offered}, found {got}: {route.Text}"
