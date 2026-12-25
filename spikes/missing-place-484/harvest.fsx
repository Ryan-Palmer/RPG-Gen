// #484, offline (no model): every saved page out of a fight, with the player's line, the places the story had (and those only
// the arc had) and what the page did about a place. Writes pages.json (git-ignored folder); prints counts, never text.
// dotnet fsi spikes/missing-place-484/harvest.fsx <out file> <runs folder> <stories folder>
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine

let out, runs, stories = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3]

let saved (line: string) =
    try
        let root = (JsonDocument.Parse line).RootElement
        let text (name: string) =
            match root.TryGetProperty name with
            | true, value -> string value
            | _ -> ""
        match root.TryGetProperty "Page" with
        | true, page when page.ValueKind = JsonValueKind.Object ->
            Json.deserialize<Page>(page.GetRawText())
            |> Result.toOption
            |> Option.map (fun page -> $"""{text "Scenario"}/{text "Seed"}""", page)
        | _ -> Json.deserialize<Page> line |> Result.toOption |> Option.map (fun page -> "played", page)
    with _ ->
        None

let rowOf source run story (world: World) (page: Page) =
    let after = Evolve.fold world (Evolve.pageEvents page)
    let place id = after.Locations.TryFind id |> Option.map _.Name |> Option.defaultValue (Id.location id)
    let here = world.Locations[world.PartyLocation]
    {| Source = source
       Run = run
       Story = story
       Page = page.Number
       Here = here.Name
       HereIs = here.Description
       Exits = here.Exits |> List.map (fun way -> $"{way.Label} -> {place way.To}")
       Places = world.Locations.Values |> Seq.filter (fun other -> other.Id <> here.Id) |> Seq.map _.Name |> Seq.toList
       ArcPlaces =
        world.Arc
        |> Option.map (fun arc ->
            arc.Cast
            |> List.filter (fun entry -> entry.Kind = CastPlace && entry.Bound.IsNone)
            |> List.map (fun entry -> {| Name = entry.Name; Safe = entry.Safe; Hub = defaultArg entry.Hub false |}))
        |> Option.defaultValue []
       Input = page.Input
       Actions = page.Actions |> List.map _.Intent
       Beat = page.Beat
       Narration = page.Narration
       AskedMove = page.Requested |> List.choose (function MoveParty id -> Some id | _ -> None)
       Made = page.Requested |> List.choose (function CreateLocation made -> Some {| Name = made.Name; Enter = made.PartyEntersNow |} | _ -> None)
       MovedTo =
        page.Events
        |> List.choose (function PartyMoved(toward, _) when toward <> here.Id -> Some(place toward) | _ -> None)
        |> List.tryLast
       Known =
        page.Events
        |> List.choose (function PartyMoved(toward, _) when toward <> here.Id -> Some(world.Locations.ContainsKey toward) | _ -> None)
        |> List.tryLast |}

let folders = [ for f in Directory.GetDirectories runs -> "run", f ] @ [ for f in Directory.GetDirectories stories -> "played", f ]

let rows =
    folders
    |> List.filter (fun (_, folder) -> File.Exists(Path.Combine(folder, "pages.jsonl")))
    |> Array.ofList
    |> Array.Parallel.collect (fun (source, folder) ->
        File.ReadAllLines(Path.Combine(folder, "pages.jsonl"))
        |> Array.toList
        |> List.choose saved
        |> List.groupBy fst
        |> List.map (fun (key, pages) -> key, pages |> List.map snd |> List.sortBy _.Number)
        |> List.filter (fun (_, pages) -> (pages |> List.distinctBy _.Number).Length = pages.Length && pages.Head.Number = 0)
        |> List.collect (fun (story, pages) ->
            try
                pages
                |> List.mapFold (fun world page -> (page, world), Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
                |> fst
                |> List.filter (fun (page, world) ->
                    page.Number > 0 && page.Input <> "" && page.Round.IsNone && world.Combat.IsNone && not (World.partyDead world))
                |> List.map (fun (page, world) -> rowOf source (Path.GetFileName folder) story world page)
            with _ -> [])
        |> List.toArray)
    |> Array.distinctBy (fun row -> row.Input, row.Beat, row.Narration)

File.WriteAllText(out, JsonSerializer.Serialize rows)
rows |> Array.countBy _.Source |> printfn "%A"
printfn "different lines %d" (rows |> Array.distinctBy _.Input |> Array.length)
