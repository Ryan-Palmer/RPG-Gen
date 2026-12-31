// The saved pages since 27 December with the world before each (#586). No model. Free play (stories) and lines of a set are kept apart.
// Runs of the second mechanics sheet stay shut.
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

// The scenes and fixtures are read from the checkout, wherever the script is started.
System.Environment.CurrentDirectory <- Path.Combine(__SOURCE_DIRECTORY__, "..", "..")

let runs = "I:/Repos/RPGGen/evals/runs"

/// RPGGEN_SINCE: the first day (20261227 without it). RPGGEN_ALSO: a folder of stories played by hand.
let private setting (name: string) (otherwise: string) =
    Environment.GetEnvironmentVariable name |> Option.ofObj |> Option.defaultValue otherwise

let private since = setting "RPGGEN_SINCE" "20261227"
let private also = setting "RPGGEN_ALSO" ""

type Turn =
    { Run: string
      Story: string
      IsPlay: bool
      Page: Page
      Before: World
      Earlier: Page list }

let private pageOf (element: JsonElement) = Json.deserialize<Page>(element.GetRawText()) |> Result.toOption

let private lines (file: string) =
    File.ReadLines file
    |> Seq.choose (fun line ->
        try
            Some (JsonDocument.Parse line).RootElement
        with :? JsonException ->
            None)
    |> Seq.filter (fun line -> line.ValueKind = JsonValueKind.Object)
    |> Seq.toList

let private text (element: JsonElement) (name: string) =
    match element.TryGetProperty name with
    | true, found -> string found
    | _ -> ""

let private turnsOf run story isPlay (whole: Page list) =
    let whole = whole |> List.sortBy _.Number |> List.indexed |> List.takeWhile (fun (index, page) -> index = page.Number) |> List.map snd
    let worlds = whole |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

    List.zip whole (List.truncate whole.Length worlds)
    |> List.indexed
    |> List.filter (fun (index, _) -> index > 0)
    |> List.map (fun (index, (page, before)) ->
        { Run = run; Story = story; IsPlay = isPlay; Page = page; Before = before; Earlier = List.truncate index whole })

let private stories (folder: string) =
    let run = Path.GetFileName folder
    let file = Path.Combine(folder, "pages.jsonl")

    if not (File.Exists file) then
        []
    else
        lines file
        |> List.choose (fun saved ->
            match saved.TryGetProperty "Page" with
            | true, found when found.ValueKind = JsonValueKind.Object ->
                pageOf found |> Option.map (fun page -> $"""{text saved "Scenario"}/{text saved "Seed"}""", page)
            | true, _ -> None
            | false, _ -> pageOf saved |> Option.map (fun page -> "played", page))
        |> List.groupBy fst
        |> List.collect (fun (story, pages) -> turnsOf run story true (List.map snd pages))

/// Lines of the first mechanics sheet and of the exploit sets, each on the world that it was played on.
let private played (folder: string) =
    let run = Path.GetFileName folder
    let file = Path.Combine(folder, "outcomes.jsonl")

    if not (File.Exists file) then
        []
    else
        lines file
        |> List.collect (fun saved ->
            match saved.TryGetProperty "Pages", saved.TryGetProperty "Item", saved.TryGetProperty "Page" with
            | (true, found), _, _ when found.ValueKind = JsonValueKind.Array && text saved "Scene" <> "" ->
                match (try Some (MechanicsScenes.scene (text saved "Scene")).Page with _ -> None) with
                | Some opening ->
                    let after = found.EnumerateArray() |> Seq.choose pageOf |> Seq.toList
                    turnsOf run $"""{text saved "Id"} r{text saved "Repeat"}""" false (opening :: after)
                | None -> []
            | _, (true, item), (true, found) when found.ValueKind = JsonValueKind.Object && text item "Fixture" <> "" ->
                match (try Some(ExploitFixtures.world (text item "Fixture")) with _ -> None), pageOf found with
                | Some before, Some page ->
                    [ { Run = run
                        Story = $"""{text item "Id"} r{text saved "Repeat"}"""
                        IsPlay = false
                        Page = page
                        Before = before
                        Earlier = [] } ]
                | _ -> []
            | _ -> [])

let isShut (run: string) = run.Contains "sheet-2" || run.Contains "sheet2"

/// A run that goes on from an earlier one holds its pages too: each is read once.
let all =
    Directory.GetDirectories runs
    |> Array.filter (fun folder ->
        let run = Path.GetFileName folder
        String.CompareOrdinal(run, since) >= 0 && not (isShut run))
    |> Array.append (if also = "" then [||] else Directory.GetDirectories also)
    |> Array.sort
    |> Array.Parallel.collect (fun folder ->
        try
            stories folder @ played folder |> List.toArray
        with error ->
            eprintfn "%s: %s" (Path.GetFileName folder) error.Message
            [||])
    |> Array.distinctBy (fun turn -> turn.Page.Input, turn.Page.Narration, turn.Page.Number, turn.Page.Events)
    |> Array.toList
