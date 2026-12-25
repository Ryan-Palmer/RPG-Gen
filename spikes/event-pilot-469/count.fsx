// What holds a party from act 1's places, counted on saved stories (#469, docs/design/event-stories.md). No model.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/event-pilot-469/count.fsx <run folder>...
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

/// The places that the map has a button for after these pages (web/src/map.ts: may set out, and not where they are).
let offered (pages: Page list) =
    (Chart.ofPages pages (Evolve.ofPages pages)).Places
    |> List.filter (fun place -> place.MaySetOut && not place.Here)

/// The place that a beat waits at: the first place among its needs that is bound (spelled out so that it builds on v2).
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
            let prefixes = [ for count in 1 .. pages.Length -> List.truncate count pages ]
            let worlds = prefixes |> List.map Evolve.ofPages
            let last = List.last worlds
            let arc = last.Arc.Value
            let start = worlds.Head.PartyLocation
            let buttons = prefixes |> List.map offered
            let stood = worlds |> List.map _.PartyLocation |> List.distinct
            let name id = last.Locations.TryFind id |> Option.map _.Name |> Option.defaultValue (string id)

            printfn
                $"{scenario}/{seed}: {pages.Length - 1} turns | places stood at {stood.Length} | pages with a button {buttons |> List.filter (List.isEmpty >> not) |> List.length}, places offered in all {buttons |> List.concat |> List.map _.Id |> List.distinct |> List.length}"

            // Due (an upper bound): an event of act 1 still waiting, the party at its place, no fight and no danger. Read
            // after each page; "away from the start" leaves out those whose place is where the story began.
            let due =
                [ for world in worlds do
                      if world.Combat.IsNone && world.Notebook.Danger.IsNone then
                          let arc = world.Arc |> Option.defaultValue arc

                          for beat in arc.Beats do
                              if
                                  beat.Act = 1
                                  && beat.Reached.IsNone
                                  && beat.Lost.IsNone
                                  && placeOf arc beat = Some world.PartyLocation
                              then
                                  yield beat.Key, world.PartyLocation ]
                |> List.distinct

            let pressed = pages |> List.pairwise |> List.filter (fun (_, page) -> page.Input.StartsWith "We go ")

            let moved =
                pressed
                |> List.filter (fun (_, page) ->
                    page.Events
                    |> List.exists (function
                        | PartyMoved _ -> true
                        | _ -> false))

            printfn
                $"    due {due.Length}, away from the start {due |> List.filter (fun (_, place) -> place <> start) |> List.length} | button pressed on {pressed.Length} pages, the party moved on {moved.Length}"

            for beat in arc.Beats |> List.filter (fun beat -> beat.Act = 1) do
                let turn = if beat.Turn then "turning point" else "event"

                match placeOf arc beat with
                | None -> printfn $"    {turn}: no place"
                | Some id ->
                    let exists = last.Locations.ContainsKey id
                    let shown = buttons |> List.filter (List.exists (fun button -> button.Id = id)) |> List.length
                    let at = worlds |> List.filter (fun world -> world.PartyLocation = id) |> List.length
                    let started = if id = start then " (the start)" else ""
                    let place = name id

                    printfn $"    {turn} at {place}{started}: exists {exists}, button on {shown} pages, party there on {at}, reached {beat.Reached}"
