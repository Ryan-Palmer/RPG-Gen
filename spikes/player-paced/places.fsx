// #288 offline (no model). Saved stories with an arc: first arrivals at new places, and how often the party reached
// the places the act 1 writer named (a place event tied there would have fired).
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/player-paced/places.fsx <fewest turn pages>
#load "../refs.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Eval

let fewest = int fsi.CommandLineArgs[1]
let turnPage (page: Page) = page.Number > 0 && page.Round.IsNone

type Story =
    { Turns: int
      Arrivals: int // places first entered after the opening
      First: int list // the turn page of each
      Named: int // places the act 1 writer's cast holds
      Bound: int // of them in the world at the end
      Reached: int // of them the party stood in at any time
      AtStart: int // of them the party's start place
      TurnPlace: bool option // the turning point needs a place: did the party stand there?
      OnMap: int // of them in the world, with a way from the party, when act 1 was detailed
      }

let read (pages: Page list) =
    let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty |> List.tail
    let final = List.last worlds
    let arc = final.Arc.Value
    let start = worlds.Head.PartyLocation
    let visited = worlds |> List.map _.PartyLocation |> Set.ofList
    let live = List.zip pages worlds |> List.filter (fst >> turnPage)

    let first =
        live
        |> List.indexed
        |> List.mapFold
            (fun seen (index, (_, world)) ->
                (if seen |> Set.contains world.PartyLocation then None else Some(index + 1)), Set.add world.PartyLocation seen)
            (Set.singleton start)
        |> fst
        |> List.choose id

    let needed =
        arc.Beats |> List.filter (fun beat -> beat.Act = 1) |> List.collect _.Needs |> Set.ofList

    let places =
        arc.Cast |> List.filter (fun entry -> needed.Contains entry.Key && entry.Kind = CastPlace)

    let locationOf (world: World) (entry: CastEntry) =
        match entry.Bound with
        | Some(Location place, _) -> Some place
        | _ ->
            world.Locations.Values
            |> Seq.tryFind (fun location -> location.Name.ToLowerInvariant() = entry.Name.ToLowerInvariant())
            |> Option.map _.Id

    let connected (world: World) =
        let rec walk (seen: Set<LocationId>) (todo: LocationId list) =
            match todo with
            | [] -> seen
            | place :: rest ->
                let next =
                    world.Locations.TryFind place
                    |> Option.map (fun location -> location.Exits |> List.map _.To)
                    |> Option.defaultValue []
                    |> List.filter (seen.Contains >> not)

                walk (Set.union seen (Set.ofList next)) (next @ rest)

        walk (Set.singleton world.PartyLocation) [ world.PartyLocation ]

    let detailed =
        List.zip pages worlds
        |> List.tryFind (fun (page, _) ->
            StoryArc.eventsOf page |> List.exists (function ActDetailed(1, _, _) -> true | _ -> false))
        |> Option.map snd

    let turn = StoryArc.turnOf 1 arc

    { Turns = live.Length
      Arrivals = first.Length
      First = first
      Named = places.Length
      Bound = places |> List.filter (locationOf final >> Option.isSome) |> List.length
      Reached = places |> List.filter (locationOf final >> Option.exists visited.Contains) |> List.length
      AtStart = places |> List.filter (locationOf final >> Option.contains start) |> List.length
      TurnPlace =
        turn
        |> Option.bind (fun beat -> places |> List.tryFind (fun entry -> List.contains entry.Key beat.Needs))
        |> Option.map (locationOf final >> Option.exists visited.Contains)
      OnMap =
        match detailed with
        | None -> 0
        | Some world ->
            let ways = connected world
            places |> List.filter (locationOf world >> Option.exists ways.Contains) |> List.length }

let stories =
    [ for folder in Directory.GetDirectories "I:/Repos/RPGGen/evals/runs" do
          let file = Path.Combine(folder, "pages.jsonl")

          if File.Exists file && not (folder.Contains "-223-") then
              match Images.readSet file with
              | Error _ -> ()
              | Ok found ->
                  for name, _, pages in found do
                      if not (name.StartsWith "foe-") && (Evolve.ofPages pages).Arc.IsSome then
                          let story = read pages
                          if story.Turns >= fewest then story ]

let sum test = stories |> List.sumBy test
let count test = stories |> List.filter test |> List.length
let median (values: int list) = if values.IsEmpty then -1 else (List.sort values)[values.Length / 2]
printfn "%d stories of %d+ turn pages, %d turn pages" stories.Length fewest (sum _.Turns)
printfn "first arrivals at a new place: %d, one every %.1f pages; stories with none: %d; median page of the first: %d" (sum _.Arrivals) (float (sum _.Turns) / float (max 1 (sum _.Arrivals))) (count (fun s -> s.Arrivals = 0)) (stories |> List.choose (fun s -> List.tryHead s.First) |> median)
printfn "act 1 named places: %d; in the world at the end %d; the party stood in %d (%d of them the start)" (sum _.Named) (sum _.Bound) (sum _.Reached) (sum _.AtStart)
printfn "stories that stood in a named place that was not the start: %d" (count (fun s -> s.Reached > s.AtStart))
printfn "named places with a way to them when act 1 was detailed: %d of %d" (sum _.OnMap) (sum _.Named)
let turns = stories |> List.choose _.TurnPlace
printfn "turning point needs a place in %d stories; the party stood there in %d" turns.Length (turns |> List.filter id |> List.length)
