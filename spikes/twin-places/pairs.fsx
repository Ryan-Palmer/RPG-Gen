// Places of one name that no answer made twice: code, a file or the opening put them there, so each is truly another. No model.
//   dotnet fsi spikes/twin-places/pairs.fsx <runs>
#load "replay.fsx"
open RPGGen.Core
open Replay

/// Who made each place: the opening (page 0), an answer's own op, or code and the steps after a page.
let pairs =
    [ for (run, story), pages in turns |> List.groupBy (fun turn -> turn.Run, turn.Story) do
          let last = (List.last pages).After
          let asked =
              pages
              |> List.collect (fun turn -> turn.Page.Requested)
              |> List.choose (function CreateLocation spec -> Some(Slug.ofPlace spec.Name) | _ -> None)
              |> Set.ofList
          for name, some in last.Locations.Values |> List.ofSeq |> List.groupBy (fun place -> Slug.ofPlace place.Name) do
              if some.Length > 1 && not (asked.Contains name) then
                  let land place = World.regionOf place last |> Option.map _.Name
                  for one, other in List.pairwise some do
                      yield run, story, one.Name, land one.Id = land other.Id, steps last one.Id other.Id, last.Regions.Length ]

printfn $"{pairs.Length} pairs that no answer asked for"
for (same, ways), some in pairs |> List.groupBy (fun (_, _, _, same, ways, _) -> same, ways) |> List.sortBy fst do
    printfn "same land %b, ways between %A: %d pairs, %d names" same ways some.Length (some |> List.distinctBy (fun (_, _, name, _, _, _) -> name) |> List.length)
    for name, group in some |> List.groupBy (fun (_, _, name, _, _, _) -> name) |> List.sortByDescending (snd >> List.length) |> List.truncate 8 do
        let run, story, _, _, _, lands = group.Head
        printfn "    %3d %s (%s %s, %d lands)" group.Length name run story lands
let worlds = turns |> List.groupBy (fun turn -> turn.Run, turn.Story) |> List.map (fun (_, pages) -> (List.last pages).After)
printfn "stories: %d; without any land: %d; a place outside every land though there are lands: %d"
    worlds.Length (worlds |> List.filter _.Regions.IsEmpty |> List.length)
    (worlds |> List.filter (fun world -> not world.Regions.IsEmpty && world.Locations.Keys |> Seq.exists (fun place -> (World.regionOf place world).IsNone)) |> List.length)
