// The links from a planned lead to a party that goes (#469, docs/design/event-stories.md), by code from saved stories.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/event-leads-469/links.fsx <run folder>...
#load "../refs.fsx"

open System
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

let has (name: string) (text: string) =
    let name = if name.StartsWith "The " then name.Substring 4 else name
    text.Contains(name, StringComparison.OrdinalIgnoreCase)

for run in fsi.CommandLineArgs |> Array.skip 1 do
    match Images.readSet (Path.Combine(run, "pages.jsonl")) with
    | Error error -> failwithf "%A" error
    | Ok found ->
        for scenario, seed, pages in found do
            let pages = List.ofSeq pages
            let prefixes = [ for count in 1 .. pages.Length -> List.truncate count pages ]
            let worlds = prefixes |> List.map Evolve.ofPages
            let charts = List.map2 (fun prefix world -> Chart.ofPages prefix world) prefixes worlds
            let last = List.last worlds
            let arc = last.Arc.Value
            let name id = last.Locations[id].Name
            printfn $"== {scenario}/{seed} {Path.GetFileName run}"

            for beat in arc.Beats |> List.filter (fun beat -> beat.Act = 1) do
                let turn = if beat.Turn then " (turning point)" else ""

                match placeOf arc beat with
                | None -> printfn $"  no place{turn}: lead \"{beat.Lead}\""
                | Some id ->
                    let named = if has (name id) beat.Lead then "names it" else "does not name it"

                    // The notebook's secret that carries this lead, as it stood on any page.
                    let secrets =
                        worlds |> List.choose (fun world -> world.Notebook.Secrets |> List.tryFind (fun secret -> secret.Truth = beat.Lead))

                    let clues = secrets |> List.collect _.Clues |> List.distinctBy _.Text
                    let foundOn = secrets |> List.collect _.Clues |> List.choose _.FoundOn |> List.distinct
                    let earned = secrets |> List.tryPick _.EarnedOn
                    let told = secrets |> List.tryPick _.ToldOn

                    let chartPlaces = charts |> List.map (fun chart -> chart.Places |> List.tryFind (fun place -> place.Id = id))
                    let first test = chartPlaces |> List.tryFindIndex (Option.exists test)

                    let ways =
                        last.Locations.Values
                        |> Seq.filter (fun location -> location.Exits |> List.exists (fun exit -> exit.To = id))
                        |> Seq.map _.Name
                        |> String.concat ", "

                    printfn $"  {name id}{turn}: lead \"{beat.Lead}\" ({named})"
                    printfn $"    in the notebook {not secrets.IsEmpty}, clues {clues.Length} (name it: {clues |> List.filter (fun clue -> has (name id) clue.Text) |> List.length}), found on {foundOn}, earned {earned}, told {told}"
                    printfn $"    map: heard {first (fun _ -> true)}, in sight {first (fun place -> place.State <> Chart.HeardOf)}, button {first (fun place -> place.MaySetOut && not place.Here)}; ways in from: {ways}; party there first {worlds |> List.tryFindIndex (fun world -> world.PartyLocation = id)}"
