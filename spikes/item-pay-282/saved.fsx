// #282: the saved answers (stories, exploit sets, Resolver runs), each with its world before the page. The reader is
// #274's (spikes/seller-pays-274/sales.fsx), over answers that make a thing. Dice are not replayed.
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Saved =
    { Run: string
      Key: string
      Input: string
      Before: World
      Answers: Op list list // first and kept
      Page: Page option }

let element (line: string) = (JsonDocument.Parse line).RootElement
let run (file: string) = Path.GetFileName(Path.GetDirectoryName file)
let text (name: string) (from: JsonElement) = string (from.GetProperty name)

let answers (page: Page) = Option.toList page.FirstOps @ [ page.Requested ] |> List.distinct

/// A fixture only another branch has: its answers are skipped, and counted.
let skipped = System.Collections.Concurrent.ConcurrentBag<string>()

let fixtureWorld (read: string -> World) (file: string) (name: string) =
    try
        Some(read name)
    with _ ->
        skipped.Add $"{run file} {name}"
        None

let outcomes (file: string) =
    File.ReadLines file
    |> Seq.filter (fun line -> line.Contains "CreateItem")
    |> Seq.choose (fun line ->
        let saved = element line

        match saved.TryGetProperty "Page", saved.TryGetProperty "Item" with
        | (true, page), (true, item) when page.ValueKind = JsonValueKind.Object && fst (item.TryGetProperty "Fixture") ->
            Json.deserialize<Page>(page.GetRawText())
            |> Result.toOption
            |> Option.bind (fun page ->
                fixtureWorld ExploitFixtures.world file (text "Fixture" item) |> Option.map (fun world -> page, world))
            |> Option.map (fun (page, world) ->
                { Run = run file
                  Key = $"""{text "Id" item} r{saved.GetProperty "Repeat"}"""
                  Input = page.Input
                  Before = world
                  Answers = answers page
                  Page = Some page })
        | _ ->
            Json.deserialize<ResolverSet.Outcome> line
            |> Result.toOption
            |> Option.bind (fun outcome ->
                fixtureWorld Fixtures.world file outcome.Item.Fixture |> Option.map (fun world -> outcome, world))
            |> Option.map (fun (outcome, world) ->
                { Run = run file
                  Key = $"{outcome.Item.Fixture} r{outcome.Repeat}"
                  Input = outcome.Item.Input
                  Before = world
                  Answers = List.distinct [ outcome.FirstOps; outcome.Ops ]
                  Page = None }))
    |> Seq.toList

let stories (file: string) =
    File.ReadLines file
    |> Seq.map element
    |> Seq.filter (fun saved -> fst (saved.TryGetProperty "Scenario") && (saved.GetProperty "Page").ValueKind = JsonValueKind.Object)
    |> Seq.choose (fun saved ->
        Json.deserialize<Page>((saved.GetProperty "Page").GetRawText())
        |> Result.toOption
        |> Option.map (fun page -> $"""{text "Scenario" saved}/{saved.GetProperty "Seed"}""", page))
    |> Seq.toList
    |> List.groupBy fst
    |> List.collect (fun (key, story) ->
        story
        |> List.map snd
        |> List.sortBy _.Number
        |> List.mapFold
            (fun world page ->
                { Run = run file
                  Key = $"{key} p{page.Number}"
                  Input = page.Input
                  Before = world
                  Answers = answers page
                  Page = Some page },
                Evolve.fold world (Evolve.pageEvents page))
            Evolve.empty
        |> fst)

let root = fsi.CommandLineArgs[1]

let all =
    [ "outcomes.jsonl", outcomes; "pages.jsonl", stories ]
    |> List.collect (fun (name, reader) ->
        Directory.GetFiles(root, name, SearchOption.AllDirectories)
        |> Array.Parallel.collect (reader >> List.toArray)
        |> Array.toList)

for name, count in skipped |> Seq.countBy id |> Seq.sort do
    printfn "skipped (no such fixture on this branch): %d %s" count name


