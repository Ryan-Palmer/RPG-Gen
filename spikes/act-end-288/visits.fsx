/// #288: each stay at a place where an event of act 1 waits, read with the plan as it was on that page; the plan's
/// rewrites and pushes; and the two candidates A (a smaller event before the turning point) and B (a made place off the
/// event's place). From the saved pages. No model.
/// dotnet fsi spikes/act-end-288/visits.fsx <full|sum> <run folder> ...
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

let private full = fsi.CommandLineArgs[1] = "full"

type Summary =
    { Run: string
      Ended: bool
      A: int list
      B: int }

let private actOne (arc: Arc) = arc.Beats |> List.filter (fun beat -> beat.Act = 1)

let private waiting (beat: Beat) = beat.Reached.IsNone && beat.Lost.IsNone

/// The places reachable from `from` with `barred` taken out of the map.
let private reach (world: World) (barred: LocationId) (from: LocationId) =
    let rec walk (seen: Set<LocationId>) (todo: LocationId list) =
        match todo with
        | [] -> seen
        | next :: rest ->
            let more =
                world.Locations.TryFind next
                |> Option.map (fun location -> location.Exits |> List.map _.To)
                |> Option.defaultValue []
                |> List.filter (fun exit -> exit <> barred && not (seen.Contains exit))

            walk (Set.union seen (Set.ofList more)) (more @ rest)

    walk (Set.singleton from) [ from ]

let private read (folder: string) (story: StoryJudge.Story) =
    let run = Path.GetFileName folder
    let pages = List.ofSeq story.Pages

    let worlds =
        pages
        |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
        |> List.tail
        |> Array.ofList

    let last = pages.Length - 1
    let name (location: LocationId) = World.placeName worlds[last] location
    let act = worlds[last].Arc.Value.Acts |> List.find (fun act -> act.Number = 1)
    let until = defaultArg act.Ended last

    if full then
        let ended = act.Ended |> Option.map string |> Option.defaultValue "NOT ENDED"
        printfn $"\n{run}/{story.Scenario}-s{story.Seed}: act 1 {ended}"

        for page in 1..until do
            let previous = actOne worlds[page - 1].Arc.Value |> List.map (fun beat -> beat.Key, beat) |> Map.ofList

            for beat in actOne worlds[page].Arc.Value do
                match previous.TryFind beat.Key with
                | Some old when old.What <> beat.What || old.Needs <> beat.Needs ->
                    let moved =
                        StoryArc.placeOf worlds[page - 1].Arc.Value old <> StoryArc.placeOf worlds[page].Arc.Value beat

                    printfn
                        $"  p{page}: rewrite of {StoryArc.beatKey beat.Key} (turn {beat.Turn}), place changed {moved}"
                | _ -> ()

            for event in Evolve.pageEvents pages[page] do
                match event with
                | BeatPushed(key, _) -> printfn $"  p{page}: pushed {StoryArc.beatKey key}"
                | _ -> ()

    // The turning point is in reach from the first page on which the plan of that page says so.
    let inReach =
        [ 0..until ]
        |> List.tryFind (fun page -> StoryArc.turnInReach worlds[page] 1 worlds[page].Arc.Value)

    let eventPlaces (page: int) =
        let arc = worlds[page].Arc.Value
        actOne arc |> List.filter waiting |> List.choose (StoryArc.placeOf arc) |> Set.ofList

    let turnPlace (page: int) =
        let arc = worlds[page].Arc.Value
        StoryArc.turnOf 1 arc |> Option.bind (StoryArc.placeOf arc)

    let offered (page: int) =
        let marked (key: string) = pages[page].Timings |> Map.tryFind key |> Option.exists (fun value -> value > 0.0)

        if not (marked "eventoffered") || page = 0 then
            None
        else
            let before = worlds[page - 1]

            let chosen =
                if marked "eventpress" then
                    let there = Evolve.fold before [ PartyMoved(worlds[page].PartyLocation, before.Party) ]

                    StoryArc.atParty there
                    |> List.filter (StoryArc.awaited there (List.truncate page pages) >> List.isEmpty)
                    |> List.sortBy _.Turn
                    |> List.tryHead
                else
                    StoryArc.dueOn before (page - 1)

            let given = Evolve.pageEvents pages[page] |> List.exists _.IsBeatGiven

            let kind =
                chosen
                |> Option.map (fun beat -> if beat.Turn then "TURN" else "smaller")
                |> Option.defaultValue "?"

            let path = if marked "eventpress" then "press" else "due"
            let outcome = if given then "told" else "not told"
            Some $"p{page} {kind} by {path} {outcome}"

    // Stays: runs of pages at one place.
    let stays =
        [ 0..until ]
        |> List.fold
            (fun (found: (LocationId * int * int) list) page ->
                match found with
                | (at, first, _) :: rest when at = worlds[page].PartyLocation -> (at, first, page) :: rest
                | _ -> (worlds[page].PartyLocation, page, page) :: found)
            []
        |> List.rev

    if full then
        for at, first, final in stays do
            let arc = worlds[first].Arc.Value

            let here = actOne arc |> List.filter (fun beat -> waiting beat && StoryArc.placeOf arc beat = Some at)

            let offers = [ first..final ] |> List.choose offered

            if not here.IsEmpty || not offers.IsEmpty then
                let kinds = here |> List.map (fun beat -> if beat.Turn then "TURN" else "smaller") |> String.concat "+"
                let ready = inReach |> Option.exists (fun from -> first >= from)
                let leaving = if final < last then pages[final + 1].Input else "(the end)"
                let short = leaving.Substring(0, min 70 leaving.Length)
                let shown = String.concat "; " offers

                printfn
                    $"  stay {name at} p{first}-{final}: waits {kinds}; turn in reach {ready}; offered [{shown}]; left: {short}"

    // A: in reach, at the turning point's place, and the page is offered or given a smaller event.
    let a =
        match inReach with
        | None -> []
        | Some from ->
            [ from + 1 .. until ]
            |> List.filter (fun page ->
                turnPlace page = Some worlds[page].PartyLocation
                && ((offered page |> Option.exists (fun text -> text.Contains "smaller"))
                    || (Evolve.pageEvents pages[page]
                        |> List.exists (function
                            | BeatGiven(key, _) ->
                                StoryArc.tryBeat key worlds[page].Arc.Value
                                |> Option.exists (fun beat -> beat.Act = 1 && not beat.Turn)
                            | _ -> false))))

    // B: pages in a place made after the opening that leads to the story's other event places only through one event
    // place that the party has been to.
    let opening = worlds[0].Locations |> Map.toList |> List.map fst |> Set.ofList

    let off (page: int) =
        let here = worlds[page].PartyLocation
        let places = eventPlaces page

        not (opening.Contains here)
        && not (places.Contains here)
        && places
           |> Set.exists (fun place ->
               let beyond = reach worlds[page] place here
               (Set.intersect beyond (Set.union places opening)).IsEmpty)

    let b = [ 0..until ] |> List.filter off |> List.length

    if full then
        let from = inReach |> Option.map string |> Option.defaultValue "never"
        printfn $"  turn in reach from {from}; A on pages %A{a}; B pages {b}"

    { Run = run
      Ended = act.Ended.IsSome
      A = a
      B = b }

let private summaries =
    [ for folder in Array.skip 2 fsi.CommandLineArgs do
          match StoryJudge.readStories folder with
          | Ok stories ->
              for story in stories do
                  if story.Pages.Length >= 37 then
                      let world =
                          story.Pages
                          |> Seq.fold (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

                      if world.Arc.IsSome then
                          yield read folder story
          | Error _ -> () ]

let private unended = summaries |> List.filter (fun summary -> not summary.Ended)
let private hasA = unended |> List.filter (fun summary -> not summary.A.IsEmpty) |> List.length
let private hasB = unended |> List.filter (fun summary -> summary.B >= 3) |> List.length

printfn $"\nstories {summaries.Length}; act 1 not ended {unended.Length}; of those A {hasA}, B {hasB}"

let private ended = summaries |> List.filter _.Ended
let private endedB = ended |> List.filter (fun summary -> summary.B >= 3) |> List.length
printfn $"act 1 ended {ended.Length}; of those B {endedB}"
