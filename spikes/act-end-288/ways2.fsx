/// #288: the narrow change to "a place is told once" (a telling stops counting once its own event is reached), with the
/// rule's real conditions; whether a told way was taken; and the state of the dying man of mend-compass-2. No model.
/// dotnet fsi spikes/act-end-288/ways2.fsx
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Eval

let private runs = "I:/Repos/RPGGen/evals/runs"

let private load (label: string) =
    let folder = Directory.GetDirectories(runs, "*-" + label) |> Array.sort |> Array.last
    (StoryJudge.readStories folder |> Result.defaultValue []).Head.Pages |> List.ofSeq

let private worldsOf (pages: Page list) =
    pages
    |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
    |> List.tail
    |> Array.ofList

printfn "WAY TAKEN"

for seed in 1..3 do
    for scenario in [ "bell"; "compass" ] do
        let label = $"mend-{scenario}-{seed}"
        let pages = load label
        let worlds = worldsOf pages

        for page in 0 .. pages.Length - 1 do
            for event in Evolve.pageEvents pages[page] do
                match event with
                | WayFound(key, _, _) ->
                    let arc = worlds[page].Arc.Value
                    let place = (StoryArc.tryBeat key arc) |> Option.bind (StoryArc.placeOf arc)
                    let after = [ page + 1 .. pages.Length - 1 ]
                    let there = after |> List.tryFind (fun next -> Some worlds[next].PartyLocation = place)
                    let name = place |> Option.map (World.placeName worlds[page]) |> Option.defaultValue "?"
                    printfn $"{label} p{page} -> {name}: first there %A{there}"
                | _ -> ()

printfn "\nNARROW CHANGE"

for label in [ "mend-bell-1"; "mend-compass-3" ] do
    let pages = load label
    let worlds = worldsOf pages

    for page in 1 .. pages.Length - 1 do
        let before = worlds[page - 1]
        let arc = before.Arc.Value

        let reached =
            arc.Beats
            |> List.filter (fun beat -> beat.Reached.IsSome || beat.Lost.IsSome)
            |> List.map _.Key
            |> Set.ofList

        let narrowed =
            { before with
                WaysFound = Set.difference before.WaysFound reached }

        let told = WayClue.tell narrowed (List.truncate page pages) pages[page].Rolls None
        let today = WayClue.tell before (List.truncate page pages) pages[page].Rolls None

        match told with
        | Some(_, words) when pages[page].Round.IsNone ->
            let stillWaits =
                arc.Beats
                |> List.filter (fun beat -> not beat.Turn && beat.Reached.IsNone && beat.Act = 1)
                |> List.map (fun beat ->
                    let toldAlready = before.WaysFound.Contains beat.Key
                    $"smaller waits, way told {toldAlready}")

            printfn $"{label} p{page}: today {today.IsSome}; narrow: {words} %A{stillWaits}"
        | _ -> ()

    let arc = worlds[pages.Length - 1].Arc.Value
    let turn = (StoryArc.turnOf 1 arc).Value

    for page in 0 .. pages.Length - 1 do
        let now = (StoryArc.turnOf 1 worlds[page].Arc.Value).Value

        let previous = if page = 0 then None else (StoryArc.turnOf 1 worlds[page - 1].Arc.Value).Value.Opened

        if now.Opened <> previous then
            printfn $"{label}: turning point Opened = %A{now.Opened} from p{page}"

printfn "\nTHE DYING MAN (mend-compass-2)"

let private pages = load "mend-compass-2"
let private worlds = worldsOf pages
let private arc = worlds[33].Arc.Value
let private entry = arc.Cast |> List.find (fun entry -> entry.Name = "Kaelen")

match StoryArc.entityOf entry with
| Some(Character id) ->
    for page in 0..34 do
        let world = worlds[page]
        let man = World.tryCharacter id world

        let at =
            man
            |> Option.map (fun man ->
                $"{man.Name} at {World.placeName world man.Location}, {man.Life}, party {List.contains id world.Party}")

        let others =
            world.Characters
            |> Map.toList
            |> List.map snd
            |> List.filter (fun other -> other.Location = world.PartyLocation && other.Id <> id)
            |> List.map _.Name

        let named =
            (Evolve.pageEvents pages[page] |> List.map (sprintf "%A"))
            @ (pages[page].Rolls |> List.map (sprintf "%A"))
            |> List.filter (fun text -> text.Contains(sprintf "%A" id))
            |> List.map (fun text -> text.Replace("\n", " "))

        printfn
            $"p{page}: party at {World.placeName world world.PartyLocation}; man %A{at}; here %A{others}; acts on him %A{named}"
| other -> printfn $"cast Kaelen has no character: %A{other}"
