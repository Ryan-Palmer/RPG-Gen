// Every saved turn page (test stories, exploit sets, the app's own stories), fights too, with the world before it. No model.
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Saved = { Run: string; Key: string; Before: World; Page: Page }

let unread = Collections.Concurrent.ConcurrentBag<string>()
let private element (line: string) = (JsonDocument.Parse line).RootElement
let private runOf (file: string) = Path.GetFileName(Path.GetDirectoryName file)
let private text (name: string) (from: JsonElement) = string (from.GetProperty name)
let private world (name: string) = try Some(ExploitFixtures.world name) with _ -> None

let private pageOf (file: string) (json: JsonElement) =
    match Json.deserialize<Page>(json.GetRawText()) with
    | Ok page -> Some page
    | Error _ -> unread.Add(runOf file); None

let private lines (file: string) =
    File.ReadLines file |> Seq.filter (fun line -> line.StartsWith "{" && line.TrimEnd().EndsWith "}") |> Seq.map element

let private outcomes (file: string) =
    lines file
    |> Seq.choose (fun saved ->
        match saved.TryGetProperty "Page", saved.TryGetProperty "Item" with
        | (true, page), (true, item) when page.ValueKind = JsonValueKind.Object && fst (item.TryGetProperty "Fixture") ->
            Option.map2 (fun page before -> { Run = runOf file; Key = $"""{text "Id" item} r{saved.GetProperty "Repeat"}"""; Before = before; Page = page })
                (pageOf file page) (world (text "Fixture" item))
        | _ -> None)
    |> Seq.toList

/// A gap in the numbers ends the story there.
let private inOrder run key (pages: Page list) =
    pages |> List.sortBy _.Number |> List.indexed |> List.takeWhile (fun (index, page) -> index = page.Number) |> List.map snd
    |> List.mapFold (fun before page -> { Run = run; Key = $"{key} p{page.Number}"; Before = before; Page = page }, Evolve.fold before (Evolve.pageEvents page)) Evolve.empty
    |> fst

let private stories (file: string) =
    lines file
    |> Seq.filter (fun saved -> fst (saved.TryGetProperty "Scenario") && (saved.GetProperty "Page").ValueKind = JsonValueKind.Object)
    |> Seq.choose (fun saved -> pageOf file (saved.GetProperty "Page") |> Option.map (fun page -> $"""{text "Scenario" saved}/{saved.GetProperty "Seed"}""", page))
    |> Seq.toList
    |> List.groupBy fst
    |> List.collect (fun (key, story) -> inOrder (runOf file) key (List.map snd story))

let private turns (pages: Saved list) = pages |> List.filter (fun saved -> saved.Page.Number > 0)

/// The test runs. A page that a later run holds as a copy counts once, at its first run.
let runs (root: string) =
    [ "outcomes.jsonl", outcomes; "pages.jsonl", stories ]
    |> List.collect (fun (name, reader) ->
        Directory.GetFiles(root, name, SearchOption.AllDirectories) |> Array.sort |> Array.Parallel.collect (reader >> List.toArray) |> Array.toList)
    |> turns
    |> List.sortBy _.Run
    |> List.distinctBy (fun saved -> saved.Page.Input, saved.Page.Narration)

/// The app's own stories.
let app (root: string) =
    Directory.GetDirectories root
    |> Array.toList
    |> List.collect (fun folder ->
        match Store.load (Store.StoriesRoot root) (Path.GetFileName folder) with
        | Ok story -> inOrder (Path.GetFileName folder) "app" story.Pages
        | Error _ -> unread.Add(Path.GetFileName folder); [])
    |> turns

/// The accepted ops of the kept answer, one for one.
let accepted (page: Page) =
    (page.Requested, page.Rejected)
    ||> List.fold (fun left no -> match List.tryFindIndex ((=) no.Op) left with Some at -> List.removeAt at left | None -> left)
