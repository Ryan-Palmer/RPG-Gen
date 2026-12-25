// #527: arrivals.mjs again with the app's own fold (Evolve): who the log brings to the party, off fights, and who had left before. No model.
#load "../refs.fsx"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine

let key (root: JsonElement) =
    [ "Scenario"; "Key"; "Seed"; "Repeat" ]
    |> List.map (fun name ->
        match root.TryGetProperty name with
        | true, value -> string value
        | _ -> "")
    |> String.concat "/"

let saved (line: string) =
    try
        let root = (JsonDocument.Parse line).RootElement
        Json.deserialize<Page>((root.GetProperty "Page").GetRawText()) |> Result.toOption |> Option.map (fun page -> key root, page)
    with _ ->
        None

/// The story's pages in order, up to the first that this build cannot read.
let whole pages =
    pages |> List.sortBy (fun (page: Page) -> page.Number) |> List.indexed |> List.takeWhile (fun (index, page) -> page.Number = index) |> List.map snd

let moves run =
    File.ReadLines $"I:/Repos/RPGGen/evals/runs/{run}/pages.jsonl"
    |> Seq.filter _.Contains("\"Page\":{")
    |> Seq.choose saved
    |> Seq.toList
    |> List.groupBy fst
    |> List.collect (fun (story, rows) ->
        let pages = rows |> List.map snd |> whole
        let worlds = pages |> List.scan (fun world page -> Evolve.pageEvents page |> Evolve.fold world) Evolve.empty

        List.zip pages (List.pairwise worlds)
        |> List.filter (fun (page, _) -> page.Number > 0 && page.Round.IsNone)
        |> List.map (fun (page, (before, after)) ->
            let moved =
                page.Events
                |> List.choose (function
                    | CharacterMoved(who, toward) when before.Characters.ContainsKey who && after.Characters[who].Kind = NonPlayer ->
                        let from = before.Characters[who].Location
                        if toward = after.PartyLocation && from <> before.PartyLocation then Some("arrives", who)
                        elif from = before.PartyLocation && toward <> after.PartyLocation then Some("leaves", who)
                        else None
                    | _ -> None)

            story, page, moved))

let runs =
    Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"
    |> Array.map Path.GetFileName
    |> Array.filter (fun run -> run.CompareTo "20261222" > 0 && run.CompareTo "20261226" < 0 && File.Exists $"I:/Repos/RPGGen/evals/runs/{run}/pages.jsonl")
    |> Array.toList

let all = runs |> List.collect (fun run -> moves run |> List.map (fun (story, page, moved) -> run, story, page, moved)) |> List.distinctBy (fun (_, _, page, _) -> page.Input, page.Beat)
let count kind = all |> List.sumBy (fun (_, _, _, moved) -> moved |> List.filter (fst >> (=) kind) |> List.length)
printfn "%d pages; leaves %d; arrives %d" all.Length (count "leaves") (count "arrives")

for run, story, page, moved in all do
    for kind, who in moved do
        if kind = "arrives" then
            let left =
                all |> List.exists (fun (otherRun, otherStory, other, gone) -> otherRun = run && otherStory = story && other.Number < page.Number && List.contains ("leaves", who) gone)

            printfn "%s %s p%d %s%s" run story page.Number (Id.character who) (if left then " BACK" else "")
