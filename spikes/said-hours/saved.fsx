/// The rule of docs/design/said-hours.md over saved stories, with no model. Prints numbers, and with `--lines` the lines (for .run only).
/// dotnet fsi spikes/said-hours/saved.fsx <file that lists pages.jsonl paths> [--lines]
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Engine.dll"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.SystemTextJson.dll"

open System.IO
open System.Text.Json.Nodes
open RPGGen.Core
open RPGGen.Engine

let withLines = fsi.CommandLineArgs |> Array.contains "--lines"

let minutesOf events =
    events
    |> List.sumBy (function
        | TimeAdvanced count -> count
        | _ -> 0)

let pagesOf (file: string) =
    File.ReadLines file
    |> Seq.choose (fun line ->
        let node = JsonNode.Parse line

        let page, key =
            match node["Page"] with
            | null -> node, file
            | page -> page, file + string node["Scenario"] + string node["Seed"]

        match Json.deserialize<Page>(page.ToJsonString()) with
        | Ok page -> Some(key, page)
        | Error _ -> None)
    |> Seq.toList
    |> List.groupBy fst
    |> List.map (snd >> List.map snd >> List.sortBy _.Number)

/// The page's line, what its time was, and what the rule makes of it; the answer's own time is what the page took.
let judged (world: World) (page: Page) =
    let took = minutesOf page.Events

    let rest =
        page.Actions
        |> List.choose (fun action ->
            match action.Kind with
            | TakeRest kind -> Some kind
            | _ -> None)
        |> List.sortBy _.IsShortRest
        |> List.tryHead

    // A party that is down rests with no act of its own.
    let healed =
        page.Events
        |> List.exists (function
            | HitDiceSet _ -> true
            | _ -> false)

    let rested = (rest = Some ShortRest || (rest.IsNone && healed)) && took >= 60
    let passed = if rested then 60 else 0
    let now = { world with Clock = GameTime(World.minutes world.Clock + passed) }
    // Without the ways: the march is not what is judged.
    let time ways = TimeTold.pageTime { now with Ways = ways } page.Input rested rest page.Requested (Minutes(max 1 (took - passed))) |> minutesOf
    let made = passed + time []
    if made > max took 1 then Some(page.Input, World.minutes world.Clock % 1440, took, made) else None

let changed =
    File.ReadAllLines fsi.CommandLineArgs[1]
    |> List.ofArray
    |> List.collect (fun file ->
        pagesOf file
        |> List.collect (fun pages ->
            pages
            |> List.mapFold
                (fun world page ->
                    let after = Evolve.fold world (page.Events @ Option.defaultValue [] page.Arced)
                    (if page.Number = 0 then None else judged world page |> Option.map (fun found -> page.Narration, found)), after)
                Evolve.empty
            |> fst
            |> List.choose id))
    |> List.distinctBy fst
    |> List.map snd

printfn "changed %d pages, %d different lines" changed.Length (changed |> List.distinctBy (fun (input, _, _, _) -> input) |> List.length)

for (input, now, took, made), count in changed |> List.countBy id |> List.sort do
    printfn "%d pages at %02d:%02d: %d -> %d minutes%s" count (now / 60) (now % 60) took made (if withLines then $" | {input}" else "")
