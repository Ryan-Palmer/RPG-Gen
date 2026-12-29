/// #288, the six stories that did not end act 1: the pages at the turning point's place once it is in reach and what
/// held each, where the party was otherwise, and whether today's rule would tell the way. No model.
/// dotnet fsi spikes/act-end-288/unended2.fsx <rows.tsv of held.fsx>
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Eval

let private runs = "I:/Repos/RPGGen/evals/runs"

let private rows =
    File.ReadAllLines fsi.CommandLineArgs[1]
    |> Array.map (fun line -> line.Split '\t')
    |> Array.map (fun cells -> (cells[0].Split('/')[0], int cells[1]), cells[3])
    |> Map.ofArray

for label in
    [ "play-28b-event-bell-1"
      "play-28b-event-compass-1"
      "play-28b-event-compass-2"
      "play-28b-event-compass-3"
      "play-28b-unseen-bell-5"
      "play-28b-unseen-bell-7" ] do
    let folder = Directory.GetDirectories(runs, "*-" + label) |> Array.sort |> Array.last
    let pages = (StoryJudge.readStories folder |> Result.defaultValue []).Head.Pages |> List.ofSeq

    let worlds =
        pages
        |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
        |> List.tail
        |> Array.ofList

    let last = pages.Length - 1
    let arc = worlds[last].Arc.Value
    let turn = (StoryArc.turnOf 1 arc).Value
    let place = StoryArc.placeOf arc turn
    let name (location: LocationId) = World.placeName worlds[last] location
    printfn $"\n{label}: turning point at {Option.map name place}: {turn.What}"

    let from =
        [ 0..last ] |> List.tryFind (fun page -> StoryArc.turnInReach worlds[page] 1 worlds[page].Arc.Value)

    // Where the party was, in runs of pages.
    let stays =
        [ 0..last ]
        |> List.fold
            (fun (found: (LocationId * int * int) list) page ->
                match found with
                | (at, first, _) :: rest when at = worlds[page].PartyLocation -> (at, first, page) :: rest
                | _ -> (worlds[page].PartyLocation, page, page) :: found)
            []
        |> List.rev
        |> List.map (fun (at, first, final) -> $"{name at} {first}-{final}")
        |> String.concat ", "

    printfn $"  stays: {stays}"

    match from with
    | None -> printfn "  never in reach"
    | Some from ->
        let atPlace = [ from..last ] |> List.filter (fun page -> Some worlds[page].PartyLocation = place)

        printfn $"  in reach from p{from}; at its place then on %A{atPlace}"

        for page in atPlace do
            let held = rows |> Map.tryFind (label, page + 1) |> Option.defaultValue "-"
            let line = pages[page].Input
            let short = line.Substring(0, min 90 line.Length)

            printfn
                $"    after p{page}: {held} | then: {(if page < last then pages[page + 1].Input else short)
                                                     |> fun text -> text.Substring(0, min 90 text.Length)}"

    // Today's rule on the saved rolls, the ways it told carried forward.
    let told =
        pages
        |> List.indexed
        |> List.fold
            (fun (world: World, told: Set<BeatKey>, found: (int * string) list) (number, page) ->
                let before = { world with WaysFound = told }

                let said =
                    if number = 0 || page.Round.IsSome || before.Arc.IsNone then
                        None
                    else
                        WayClue.tell before (List.truncate number pages) page.Rolls None

                let told, found =
                    match said with
                    | Some(events, words) ->
                        let key =
                            events
                            |> List.pick (function
                                | WayFound(key, _, _) -> Some key
                                | _ -> None)

                        let kind = if key = turn.Key then "TURN" else StoryArc.beatKey key
                        told.Add key, (number, $"{kind}: {words}") :: found
                    | None -> told, found

                Evolve.fold world (Evolve.pageEvents page), told, found)
            (Evolve.empty, Set.empty, [])
        |> fun (_, _, found) -> List.rev found

    for number, words in told do
        printfn $"  today's rule tells p{number} {words}"

    let dangers =
        [ 0..last ]
        |> List.choose (fun page ->
            worlds[page].Notebook.Danger |> Option.map (fun danger -> $"%A{danger}".Replace("\n", " ")))
        |> List.countBy (fun text -> text.Substring(0, min 120 text.Length))
        |> List.sortByDescending snd
        |> List.truncate 3

    for text, count in dangers do
        printfn $"  danger {count} pages: {text}"
