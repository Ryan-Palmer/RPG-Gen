// #365: what a second act would put on a map of its own, in saved stories. No model.
//   dotnet fsi spikes/act-maps-365/acts.fsx
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

/// The days on a measured way, by marches of eight hours.
let days (world: World) one other =
    world.Ways
    |> List.tryFind (fun way -> way.Joins one other)
    |> Option.map (fun way -> max 1 ((way.Miles * Srd.minutesPerMile Pace.Normal way.Terrain + 479) / 480))

let median (numbers: int list) = if numbers.IsEmpty then 0 else (List.sort numbers)[numbers.Length / 2]

let stories =
    [ for dir in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" |> Array.sort do
          if File.Exists $"{dir}/pages.jsonl" then
              for story in (try StoryJudge.readStories dir |> Result.defaultValue [] with _ -> []) do
                  if story.Pages.Length > 3 then
                      Path.GetFileName dir, story ]

printfn $"{stories.Length} stories"

let rows =
    [ for run, story in stories do
          let events = story.Pages |> List.collect (fun page -> Evolve.pageEvents page |> List.map (fun event -> page.Number, event))
          let began = events |> List.tryPick (function _, ActBegan(2, page) -> Some page | _ -> None)

          match began with
          | None -> ()
          | Some page ->
              let before = story.Pages |> List.filter (fun one -> one.Number <= page)
              let world = Evolve.ofPages before
              let last = Evolve.ofPages story.Pages
              let chart = Chart.ofPages before world
              let detailed =
                  events
                  |> List.tryPick (function _, ActDetailed(2, beats, added) -> Some(beats, added) | _ -> None)

              let sites =
                  match detailed, last.Arc with
                  | Some(beats, added), Some arc ->
                      let turn = StoryArc.turnOf 2 arc |> Option.toList
                      let own = beats @ turn |> List.distinctBy _.Key |> List.choose (StoryArc.placeNeed arc.Cast) |> List.distinctBy _.Key
                      Some(beats.Length, own, added |> List.filter _.Kind.IsCastPlace)
                  | _ -> None

              let made = last.Locations.Keys |> Seq.filter (fun id -> not (world.Locations.ContainsKey id) && not (World.isRoadside last id)) |> List.ofSeq
              let far = made |> List.filter (fun id -> last.Locations.Values |> Seq.exists (fun place -> (days last place.Id id).IsSome))
              {| At = $"{run}/{story.Scenario}/{story.Seed}"; Page = page; Pages = story.Pages.Length; World = world; Chart = chart; Sites = sites; Made = made; Far = far; Last = last |} ]

printfn $"{rows.Length} stories began act 2, at page {rows |> List.map _.Page |> median} (median); {rows |> List.map (fun row -> row.Pages - row.Page - 1) |> median} pages after it (median)"
printfn $"places on the map then: median {rows |> List.map _.Chart.Places.Length |> median}, most {rows |> List.map _.Chart.Places.Length |> List.max}"
let planned = rows |> List.choose (fun row -> row.Sites |> Option.map (fun sites -> row, sites))
printfn $"{planned.Length} have act 2 in detail"
let isMade (row: World) (entry: CastEntry) = row.Locations.Values |> Seq.exists (fun place -> place.Name = entry.Name)
let sites = planned |> List.collect (fun (row, (_, own, _)) -> own |> List.map (fun entry -> row, entry))
let fresh = sites |> List.filter (fun (row, entry) -> not (isMade row.World entry))
printfn $"places that act 2's events need: {sites.Length}; not yet made when it began: {fresh.Length}"
printfn "new event places for each story: %A" (planned |> List.countBy (fun (row, (_, own, _)) -> own |> List.filter (isMade row.World >> not) |> List.length) |> List.sort)
printfn $"places made after act 2 began: {rows |> List.sumBy _.Made.Length} in {rows.Length} stories; by a measured road {rows |> List.sumBy _.Far.Length}"
printfn "\nthe new event places:"
for row, entry in fresh do printfn $"  {row.At} | {entry.Name} | party at {row.World.Locations[row.World.PartyLocation].Name}"
printfn "\nmade after act 2 began:"
for row in rows do
    if not row.Made.IsEmpty then
        let names = row.Made |> List.map (fun id -> row.Last.Locations[id].Name) |> String.concat ", "
        printfn $"  {row.At} (page {row.Page} of {row.Pages}): {names}"

let plans = planned |> List.distinctBy (fun (row, (_, own, _)) -> row.World.Bible.Title, own |> List.map _.Name)
printfn $"\n{plans.Length} different second acts among the {planned.Length}:"
for row, (_, own, _) in plans do
    let names = own |> List.map (fun entry -> entry.Name + (if isMade row.World entry then "" else " (new)")) |> String.concat ", "
    printfn $"  {row.At}: {names}"

// ---------- The limit that #469 named ----------
// The hunt's story in act 2, given a second map with a long road to it; then a clue at the far end of the first map tells of a
// place that is made on the second one already.
let row = rows |> List.maxBy _.Page
let world = row.World
let first = world.PartyLocation
let elsewhere = world.Locations.Keys |> Seq.filter ((<>) first) |> Seq.head

let place id name exits =
    LocationCreated
        { world.Locations[first] with
            Id = LocationId id
            Name = name
            Exits = exits |> List.map (fun other -> { To = other; Label = "the way"; Tags = Set.empty }) }

let split =
    Evolve.fold
        world
        [ RegionOpened { Name = "the first"; Places = world.Locations.Keys |> Set.ofSeq }
          place "gate" "Harrowmoor" [ first; LocationId "tor" ]
          place "tor" "Bell Tor" [ LocationId "gate" ]
          ExitAdded(first, { To = LocationId "gate"; Label = "the long road"; Tags = Set.empty })
          WayMeasured { One = first; Other = LocationId "gate"; Miles = 60; Terrain = Terrain.Open }
          RegionOpened { Name = "the second"; Places = Set.ofList [ LocationId "gate"; LocationId "tor" ] } ]

let beat, entry =
    split.Arc.Value.Beats
    |> List.pick (fun beat -> StoryArc.placeNeed split.Arc.Value.Cast beat |> Option.map (fun entry -> beat, entry))

let bound =
    { split with
        Arc =
            split.Arc
            |> Option.map (fun arc ->
                { arc with
                    Cast = arc.Cast |> List.map (fun one -> if one.Key = entry.Key then { one with Bound = Some(EntityRef.Location(LocationId "tor"), 1) } else one) }) }

let laid = CastMade.wayTo bound false elsewhere 9 beat
printfn $"\na clue at {world.Locations[elsewhere].Name} tells of Bell Tor, on the second map, beyond Harrowmoor:"
for event in laid do printfn $"  {event}"
let after = Evolve.fold bound laid
let gate, tor = LocationId "gate", LocationId "tor"
printfn $"  the long road takes %A{days after first gate} days; the new way %A{days after elsewhere tor} (none: ten minutes)"
