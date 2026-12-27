// #288: over whole saved stories, how many second pointers the rule would add: a way to a place that was pointed at
// before. A way carried forward counts as told until the party stands at its place. No model. After a build, from the
// repository root: dotnet fsi spikes/act-end-288/seconds.fsx <run folder> ...
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

for run in fsi.CommandLineArgs[1..] do
    let _, _, saved =
        Images.readSet (Path.Combine(run, "pages.jsonl"))
        |> Result.defaultWith (fun error -> failwithf "%A" error)
        |> Seq.head

    let pages = List.ofSeq saved
    let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty |> List.tail
    let arc = (List.last worlds).Arc.Value
    let placeOfKey key = StoryArc.tryBeat key arc |> Option.bind (StoryArc.placeOf arc)

    // Ways carried forward, places pointed at so far, and the pointers added.
    let added =
        worlds
        |> List.indexed
        |> List.fold
            (fun (carried: Set<BeatKey>, pointed: Set<LocationId>, added: (int * LocationId * bool) list) (i, world) ->
                let carried = carried |> Set.filter (fun key -> placeOfKey key <> Some world.PartyLocation)

                let inSaved =
                    Evolve.pageEvents pages[i]
                    |> List.choose (function
                        | WayFound(key, _, _) -> placeOfKey key
                        | _ -> None)

                if not inSaved.IsEmpty then
                    carried, Set.union pointed (Set.ofList inSaved), added
                elif i > 0 && WayClue.won world pages[i].Rolls then
                    let asked = { world with WaysFound = Set.union world.WaysFound carried }

                    match
                        WayClue.tell asked (List.truncate i pages) pages[i].Rolls None
                        |> Option.bind (fun (events, _) ->
                            events |> List.tryPick (function
                                | WayFound(key, _, _) -> Some key
                                | _ -> None))
                    with
                    | Some key ->
                        match placeOfKey key with
                        | Some place -> carried.Add key, pointed.Add place, (i, place, pointed.Contains place) :: added
                        | None -> carried, pointed, added
                    | None -> carried, pointed, added
                else
                    carried, pointed, added)
            (Set.empty, Set.empty, [])
        |> fun (_, _, added) -> List.rev added

    let name (place: LocationId) = (List.last worlds).Locations.TryFind place |> Option.map _.Name |> Option.defaultValue (Id.location place)

    let show (chosen: bool) =
        added
        |> List.filter (fun (_, _, again) -> again = chosen)
        |> List.map (fun (i, place, _) -> $"{i} {name place}")
        |> String.concat ", "

    printfn $"{(Path.GetFileName run).Substring 16}: second pointers: {show true} | first pointers that the saved story lacks: {show false}"
