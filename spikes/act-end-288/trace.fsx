// #288: why did act 1 not end? Reads saved stories, no model. For each: act 1's events (place, told a way, given), and
// every stay of the party at a place where an event could come. From the repository root, after a build:
//   dotnet fsi spikes/act-end-288/trace.fsx <run folder> ...
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Eval

let private show (pages: int list) =
    match pages with
    | [] -> "-"
    | _ -> pages |> List.map string |> String.concat ","

for run in fsi.CommandLineArgs[1..] do
    let _, _, saved =
        Images.readSet (Path.Combine(run, "pages.jsonl"))
        |> Result.defaultWith (fun error -> failwithf "%A" error)
        |> Seq.head

    let pages = List.ofSeq saved
    let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty |> List.tail
    let final = List.last worlds
    let arc = final.Arc.Value
    let beats = StoryArc.beatsOf 1 arc |> List.sortBy (fun beat -> beat.Turn, beat.Key)
    let ended = arc.Acts |> List.tryPick (fun act -> if act.Number = 1 then act.Ended else None)

    let pagesWith (pick: Event -> bool) =
        pages |> List.indexed |> List.filter (fun (_, page) -> Evolve.pageEvents page |> List.exists pick) |> List.map fst

    let moves =
        worlds |> List.pairwise |> List.filter (fun (before, after) -> before.PartyLocation <> after.PartyLocation) |> List.length

    printfn
        $"\n== {(Path.GetFileName run).Substring 16}: {pages.Length - 1} turns, act 1 ended {ended}, smaller needed {StoryArc.nodesForTurn final}, moves {moves}"

    for beat in beats do
        let key = beat.Key
        let place = StoryArc.placeOf arc beat
        let name = place |> Option.map (fun id -> final.Locations[id].Name) |> Option.defaultValue "no place"
        let given = pagesWith (function BeatGiven(k, _) -> k = key | _ -> false)
        let way = pagesWith (function WayFound(k, _, _) -> k = key | _ -> false)
        let stood = worlds |> List.indexed |> List.filter (fun (_, world) -> Some world.PartyLocation = place) |> List.map fst
        let kind = if beat.Turn then "TURN" else "event"
        printfn $"  {kind} {StoryArc.beatKey key} at {name}: reached {beat.Reached}, given {show given}, way told {show way}, party there {stood.Length} pages"

    // Stays: runs of pages at one place, while act 1 is open.
    let stays =
        worlds
        |> List.indexed
        |> List.fold
            (fun (stays: (LocationId * int list) list) (i, world) ->
                match stays with
                | (place, at) :: rest when place = world.PartyLocation -> (place, i :: at) :: rest
                | _ -> (world.PartyLocation, [ i ]) :: stays)
            []
        |> List.rev
        |> List.map (fun (place, at) -> place, List.rev at)

    let need = StoryArc.nodesForTurn final

    for place, at in stays do
        let first = at.Head
        // The events of act 1 that could come here when the party came.
        let before = if first = 0 then worlds[0] else worlds[first - 1]
        let over = beats |> List.filter (fun beat -> not beat.Turn) |> List.filter (fun beat -> before.Arc.Value |> StoryArc.tryBeat beat.Key |> Option.exists (StoryArc.waiting >> not)) |> List.length
        let smallerLeft = beats |> List.exists (fun beat -> not beat.Turn && (before.Arc.Value |> StoryArc.tryBeat beat.Key |> Option.exists StoryArc.waiting))
        let here =
            beats
            |> List.filter (fun beat ->
                StoryArc.placeOf arc beat = Some place
                && before.Arc.Value |> StoryArc.tryBeat beat.Key |> Option.exists StoryArc.waiting
                && (not beat.Turn || over >= need || not smallerLeft))

        let actOpen = before.Arc.Value.Acts |> List.exists (fun act -> act.Number = 1 && act.Ended.IsNone)

        if actOpen && not here.IsEmpty then
            let happened =
                at
                |> List.choose (fun i ->
                    Evolve.pageEvents pages[i]
                    |> List.tryPick (function
                        | BeatGiven(k, _) -> Some $"given {StoryArc.beatKey k} on {i}"
                        | BeatDue(k, _) -> Some $"due {StoryArc.beatKey k} after {i}"
                        | BeatReached(k, _) -> Some $"reached {StoryArc.beatKey k} on {i}"
                        | _ -> None))

            let fights = at |> List.filter (fun i -> worlds[i].Combat.IsSome) |> List.length
            let waited = here |> List.map (fun beat -> StoryArc.beatKey beat.Key) |> String.concat "+"
            let what = if happened.IsEmpty then "nothing" else String.concat "; " happened
            printfn $"    stay {waited} pages {first}-{List.last at} ({at.Length}), fight pages {fights}: {what}"
