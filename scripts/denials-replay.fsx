// #244: which saved Resolver ops the page-denial guards (`Denials.contradiction`) would now reject. Replays saved
// pages, not the model: each exploration page's accepted ops are checked against what that page refused or failed.
//
//   dotnet build RPGGen.slnx
//   dotnet fsi scripts/denials-replay.fsx <folder> [<folder> ...]
//
// A folder is searched for pages.jsonl files: a story's (one page a line) or a story run's ({ Scenario, Seed, Page }),
// or an exploit run's outcomes.jsonl ({ Item, Repeat, Page }: each line one page on its fixture's world).

#r "../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Core.dll"
#r "../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Engine.dll"
#r "../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.SystemTextJson.dll"
#r "../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Eval.dll"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine

let private parse (text: string) =
    try
        let document = JsonDocument.Parse text
        let root = document.RootElement

        let pageJson, key =
            match root.TryGetProperty "Page" with
            | true, page ->
                let key =
                    match root.TryGetProperty "Item" with
                    | true, item -> "exploit:" + item.GetProperty("Fixture").GetString()
                    | _ -> $"""{root.GetProperty("Scenario").GetString()}/{root.GetProperty("Seed")}"""

                page.GetRawText(), key
            | _ -> text, "story"

        Json.deserialize<Page> pageJson |> Result.toOption |> Option.map (fun page -> key, page)
    with _ ->
        None

/// The pages of one story, in order, with the world before each.
let private storyWorlds (pages: Page list) =
    pages
    |> List.sortBy _.Number
    |> List.scan (fun (world, _) page -> Evolve.fold world (Evolve.pageEvents page), Some page) (Evolve.empty, None)
    |> List.pairwise
    |> List.choose (fun ((before, _), (_, page)) -> page |> Option.map (fun page -> before, page))

let private rollActor (roll: RollResult) =
    match roll with
    | Checked(actor, _, _, _, _)
    | Contested(actor, _, _, _, _)
    | Attacked(actor, _, _, _, _, _, _, _)
    | Unrolled actor
    | Refused(actor, _)
    | DeathSave(actor, _, _)
    | Skipped(actor, _)
    | Closed(actor, _, _) -> Some actor
    | Initiative _ -> None

/// A saved page keeps its rolls in action order but not which action made each (the live pipeline has
/// `Mechanics.Outcome.Played`). An approximation: each action takes the next roll and the run of its actor's rolls
/// after it.
let private pairRolls (actions: PlannedAction list) (rolls: RollResult list) =
    let paired, _ =
        actions
        |> List.mapFold
            (fun (rest: RollResult list) (action: PlannedAction) ->
                match rest with
                | [] -> (action, []), []
                | first :: more ->
                    let own =
                        more |> List.takeWhile (fun roll -> rollActor roll = Some action.Actor)

                    (action, first :: own), List.skip own.Length more)
            rolls

    paired

let private checkPage (label: string) (before: World) (page: Page) =
    if page.Number = 0 || page.Round.IsSome then
        []
    else
        let denials =
            Denials.ofPage before (pairRolls page.Actions page.Rolls) |> Denials.withOps page.Requested
        let rejected = page.Rejected |> List.map _.Op |> Set.ofList

        page.Requested
        |> List.filter (rejected.Contains >> not)
        |> List.choose (fun op ->
            Denials.contradiction denials before op
            |> Option.map (fun reason ->
                let name = (Json.serialize op).Split('"').[1]
                $"{label} p{page.Number} [{name}] {page.Input} || {reason}"))

let private outcomes (path: string) =
    File.ReadLines path
    |> Seq.choose parse
    |> Seq.toList
    |> List.collect (fun (key, page) ->
        let fixture = key.Substring "exploit:".Length
        checkPage $"{Path.GetFileName(Path.GetDirectoryName path)} {fixture}" (RPGGen.Eval.ExploitFixtures.world fixture) page)

let private stories (path: string) =
    File.ReadLines path
    |> Seq.choose parse
    |> Seq.toList
    |> List.groupBy fst
    |> List.collect (fun (key, pages) ->
        let label = $"{Path.GetFileName(Path.GetDirectoryName path)} {key}"

        storyWorlds (pages |> List.map snd)
        |> List.collect (fun (before, page) -> checkPage label before page))

let folders = fsi.CommandLineArgs |> Array.skip 1 |> Array.toList

let files =
    folders
    |> List.collect (fun folder ->
        Directory.EnumerateFiles(folder, "*.jsonl", SearchOption.AllDirectories)
        |> Seq.filter (fun file ->
            let name = Path.GetFileName file
            name = "pages.jsonl" || name = "outcomes.jsonl")
        |> Seq.toList)

let found =
    files
    |> List.collect (fun file ->
        if Path.GetFileName file = "outcomes.jsonl" then
            outcomes file
        else
            stories file)

found |> List.iter (printfn "%s")
printfn $"{List.length files} files, {List.length found} ops the guards would reject"
