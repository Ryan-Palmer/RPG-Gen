// #315 offline: what changed between the page that wrote a clock of the plotter's own and the page that filled it, over
// the saved eval stories: how far the party went, and the limit on a foe's XP. And what became of Hostile foes that were
// alive when a clock was written. Usage: dotnet fsi spikes/clock-foes-315/fill.fsx <first run stamp>
#load "../refs.fsx"
open System
open System.IO
open RPGGen.Core
open RPGGen.Eval

let runs = "I:/Repos/RPGGen/evals/runs"

/// Exits to walk from one place to another, either way through each; None when there is no way.
let distance (world: World) (from: LocationId) (until: LocationId) =
    let ways =
        [ for place in world.Locations.Values do
              for exit in place.Exits do
                  place.Id, exit.To
                  exit.To, place.Id ]
        |> List.groupBy fst |> List.map (fun (place, pairs) -> place, pairs |> List.map snd) |> Map.ofList
    let rec go steps (seen: Set<LocationId>) (edge: Set<LocationId>) =
        if edge.Contains until then Some steps
        elif edge.IsEmpty then None
        else
            let next = edge |> Seq.collect (fun place -> ways.TryFind place |> Option.defaultValue []) |> Set.ofSeq
            go (steps + 1) (Set.union seen edge) (Set.difference next (Set.union seen edge))
    go 0 Set.empty (Set.singleton from)

type Fill = { Story: string; Distance: int option; LimitThen: int; LimitNow: int; Foes: string list; Last: string; Wrote: int; Filled: int }

let fills =
    Directory.GetDirectories runs
    |> Array.filter (fun folder -> String.CompareOrdinal(Path.GetFileName folder, fsi.CommandLineArgs[1]) >= 0 && File.Exists(Path.Combine(folder, "pages.jsonl")) && not (folder.Contains "-223-" || folder.Contains "crashed"))
    |> Array.Parallel.collect (fun folder ->
        match (try Images.readSet (Path.Combine(folder, "pages.jsonl")) with _ -> Error "x") with
        | Error _ -> [||]
        | Ok set ->
            [| for name, seed, pages in set do
                   let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty |> List.tail
                   if not worlds.IsEmpty then
                       let final = List.last worlds
                       let fronts = final.Arc |> Option.map (fun arc -> arc.Acts |> List.map _.Front.Name) |> Option.defaultValue []
                       for index, clock in List.indexed final.Notebook.Clocks do
                           if clock.Filled >= clock.Steps.Length && not (List.contains clock.Name fronts) then
                               let has test = worlds |> List.findIndex (fun world -> world.Notebook.Clocks |> List.tryItem index |> Option.exists test)
                               let wrote, filled = has (fun _ -> true), has (fun held -> held.Filled >= held.Steps.Length)
                               let before, now = worlds[wrote], worlds[filled]
                               let foes =
                                   [ for foe in before.Characters.Values do
                                         if foe.Kind = NonPlayer && foe.Attitude = Hostile && foe.Life = Alive then
                                             match now.Characters.TryFind foe.Id with
                                             | None -> "gone"
                                             | Some later when List.contains later.Id now.Party -> "joined"
                                             | Some later when later.Life <> Alive -> string later.Life
                                             | Some later when later.Attitude <> Hostile -> $"now {later.Attitude}"
                                             | Some later ->
                                                 let conditions = later.Conditions |> Map.keys |> Seq.map string |> String.concat "+"
                                                 let tags = String.concat "+" later.Tags
                                                 let away = distance now later.Location now.PartyLocation |> Option.map string |> Option.defaultValue "no way"
                                                 $"hostile, {away} away {conditions} {tags}" ]
                               yield { Story = $"{Path.GetFileName folder}/{name}-s{seed}"; Distance = distance now before.PartyLocation now.PartyLocation
                                       LimitThen = Dangers.limit before; LimitNow = Dangers.limit now; Foes = foes; Last = List.last clock.Steps; Wrote = wrote; Filled = filled } |])

printfn "%d filled clocks" fills.Length
for distance, group in fills |> Array.countBy _.Distance |> Array.sort do printfn "  party %A places from where it was written: %d" distance group
for change, group in fills |> Array.countBy (fun fill -> fill.LimitThen, fill.LimitNow) do printfn "  limit %A: %d" change group
for what, group in fills |> Array.collect (_.Foes >> List.toArray) |> Array.countBy id |> Array.sortByDescending snd do printfn "  foe: %s: %d" what group
for fill in fills |> Array.filter (fun fill -> fill.Distance <> Some 0) do printfn "%A p%d-%d %s  %s" fill.Distance fill.Wrote fill.Filled fill.Story fill.Last
