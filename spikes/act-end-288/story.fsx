/// #288: one saved story that ends no act 1: the events still waiting and why, the stays, and the map around where the
/// party was at the end. From the saved pages. No model.
/// dotnet fsi spikes/act-end-288/story.fsx <run folder> <scenario>
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Eval

let private folder = fsi.CommandLineArgs[1]
let private scenario = fsi.CommandLineArgs[2]

let private pages =
    match StoryJudge.readStories folder with
    | Ok stories -> (stories |> List.find (fun story -> story.Scenario = scenario)).Pages |> Array.ofList
    | Error error -> failwith error

let private worlds =
    pages
    |> Array.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
    |> Array.tail

let private last = pages.Length - 1
let private final = worlds[last]
let private arc = final.Arc.Value
let private name (place: LocationId) = World.placeName final place
let private act = arc.Acts |> List.find (fun act -> act.Number = 1)

printfn $"pages {pages.Length}; act 1 ended %A{act.Ended}"

let stays =
    [ 0..last ]
    |> List.fold
        (fun (found: (LocationId * int * int) list) page ->
            match found with
            | (at, first, _) :: rest when at = worlds[page].PartyLocation -> (at, first, page) :: rest
            | _ -> (worlds[page].PartyLocation, page, page) :: found)
        []
    |> List.rev

let shownStays =
    stays |> List.map (fun (at, first, final) -> $"{name at} {first}-{final}") |> String.concat ", "

printfn $"stays: {shownStays}"

for character in final.Party |> List.choose (fun id -> World.tryCharacter id final) do
    let died =
        [ 0..last ]
        |> List.tryFind (fun page ->
            World.tryCharacter character.Id worlds[page] |> Option.exists (fun now -> now.Life = Dead))

    printfn $"hero {character.Name}: {character.Life}, died %A{died}"

printfn "events of act 1"

for beat in arc.Beats |> List.filter (fun beat -> beat.Act = 1) do
    let place = StoryArc.placeOf arc beat
    let kind = if beat.Turn then "TURN" else "smaller"
    let shownPlace = place |> Option.map name |> Option.defaultValue "no made place"

    let there = [ 0..last ] |> List.filter (fun page -> Some worlds[page].PartyLocation = place)

    let named =
        match place with
        | Some place ->
            [ 0..last ]
            |> List.filter (fun page -> pages[page].Narration.Contains(name place, StringComparison.OrdinalIgnoreCase))
        | None -> []

    let ways =
        [ for page in 0..last do
              for event in Evolve.pageEvents pages[page] do
                  match event with
                  | WayFound(key, words, _) when key = beat.Key -> yield page
                  | _ -> () ]

    let needs =
        beat.Needs
        |> List.choose (fun key -> StoryArc.tryCast key arc)
        |> List.map (fun entry ->
            let where =
                match StoryArc.entityOf entry with
                | Some(Character id) ->
                    World.tryCharacter id final
                    |> Option.map (fun person -> $"at {name person.Location}, {person.Life}")
                    |> Option.defaultValue "no character"
                | Some(EntityRef.Location at) -> "place made"
                | Some _ -> "made"
                | None -> "not made"

            $"{entry.Name} ({where})")

    let shownThere =
        match there with
        | [] -> "never"
        | _ -> $"{there.Length} pages, first p{there.Head}, last p{List.last there}"

    printfn
        $"  {StoryArc.beatKey beat.Key} {kind} reached %A{beat.Reached} lost %A{beat.Lost} at {shownPlace}: there {shownThere}; way told %A{ways}; named on %A{List.truncate 8 named}; needs %A{needs}\n      {beat.What}"

    match place with
    | Some place ->
        match final.Locations.TryFind place with
        | Some location ->
            let exits = location.Exits |> List.map (fun exit -> name exit.To)
            printfn $"      exits of its place: %A{exits}"
        | None -> ()
    | None -> ()

// Places whose name holds every word of another place's name: "Finger Farms Movement" beside The Finger Farms.
let private placeWords (text: string) =
    (Slug.ofPlace text).Split('-', StringSplitOptions.RemoveEmptyEntries) |> Set.ofArray

printfn "look-alike places (made after the first page)"

for place in final.Locations.Values do
    for other in final.Locations.Values do
        if place.Id <> other.Id && Set.isProperSubset (placeWords other.Name) (placeWords place.Name) then
            let visited = [ 0..last ] |> List.filter (fun page -> worlds[page].PartyLocation = place.Id)
            printfn $"  {place.Name} holds the name of {other.Name}; party there {visited.Length} pages"

if fsi.CommandLineArgs.Length < 4 then
    exit 0

printfn "places the party was at from page 25, and their exits"

for place in
    stays
    |> List.filter (fun (_, first, _) -> first >= 25)
    |> List.map (fun (at, _, _) -> at)
    |> List.distinct do
    match final.Locations.TryFind place with
    | Some location ->
        let exits = location.Exits |> List.map (fun exit -> name exit.To)
        printfn $"  {name place}: %A{exits}"
    | None -> ()

printfn "\nthe turning point over the story"

let private turnText (page: int) =
    worlds[page].Arc
    |> Option.bind (StoryArc.turnOf 1)
    |> Option.map (fun turn ->
        let place = StoryArc.placeOf worlds[page].Arc.Value turn |> Option.map name
        place, turn.What, turn.Needs)

for page in 1..last do
    if turnText page <> turnText (page - 1) then
        let shown = $"  p{page}: %A{turnText page}".Replace("\n", " ")
        printfn $"{shown}"

printfn "\npages from 21: place, typed words, refused orders"

for page in 21..last do
    let refused =
        pages[page].Rejected
        |> List.map (fun rejection -> $"%A{rejection}".Replace("\n", " "))
        |> List.filter (fun text -> text.Contains "Move" || text.Contains "Way" || text.Contains "Travel")
        |> List.map (fun text -> text.Substring(0, min 160 text.Length))

    let words = pages[page].Input.Substring(0, min 110 pages[page].Input.Length)
    let round = if pages[page].Round.IsSome then " [fight]" else ""
    printfn $"p{page} {name worlds[page].PartyLocation}{round}: {words}"

    for text in refused do
        printfn $"      refused: {text}"

printfn "\nthe turning point in reach, and what was due, pages 1 to 20"

for page in 1..20 do
    let arc = worlds[page].Arc.Value

    let due =
        StoryArc.dueOn worlds[page - 1] pages[page - 1].Number
        |> Option.map (fun beat -> StoryArc.beatKey beat.Key)

    let given =
        Evolve.pageEvents pages[page]
        |> List.choose (function
            | BeatGiven(key, _) -> Some $"given {StoryArc.beatKey key}"
            | BeatReached(key, _) -> Some $"reached {StoryArc.beatKey key}"
            | _ -> None)

    let reach = StoryArc.turnInReach worlds[page] 1 arc
    printfn $"p{page} {name worlds[page].PartyLocation}: turn in reach {reach}, due %A{due}, %A{given}"

printfn "\ntries to go up after p31: page, roll won, moved"

for page in 32..last do
    let words = pages[page].Input.ToLowerInvariant()

    if
        [ "climb"; "ascend"; "way out"; "escape"; "upward" ]
        |> List.exists (fun word -> words.Contains word)
    then
        let rolls = $"%A{pages[page].Rolls}".Replace("\n", " ")
        let moved = worlds[page].PartyLocation <> worlds[page - 1].PartyLocation

        printfn
            $"p{page} won {WayClue.won worlds[page - 1] pages[page].Rolls} moved {moved} rolls {pages[page].Rolls.Length}"

printfn "\npages 1 to 20: what was typed, and the events that made places or moved"

for page in 1..20 do
    let made =
        Evolve.pageEvents pages[page]
        |> List.map (fun event -> $"%A{event}".Replace("\n", " "))
        |> List.filter (fun text ->
            [ "Location"; "PartyMoved"; "WayFound"; "CharacterMoved" ]
            |> List.exists (fun key -> text.StartsWith key))
        |> List.map (fun text -> text.Substring(0, min 120 text.Length))

    let words = pages[page].Input.Substring(0, min 90 pages[page].Input.Length)
    printfn $"p{page}: {words}"

    for text in made do
        printfn $"      {text}"
