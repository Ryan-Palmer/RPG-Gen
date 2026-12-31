// The 20 stories of docs/design/log-behind-2.md, each with its pages in order. No model.
#load "../gold-books/pages.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open Pages

/// Runs and scenarios drawn by their names alone, before a page was read: the newest whole stories that begin at an opening.
let drawn =
    [ "20261231-124831-deed-head", 8
      "20261231-122153-danger-long-head", 4
      "20261229-111026-play-29-unseen-bell-5", 1
      "20261229-112732-play-29-unseen-compass-5", 1
      "20261229-113640-play-29-greyhollow-1", 1 ]

let byRuns =
    [ for run, count in drawn do
          let stories =
              File.ReadLines $"{runs}/{run}/pages.jsonl"
              |> Seq.map (fun line ->
                  let root = (System.Text.Json.JsonDocument.Parse line).RootElement
                  let page = Json.deserialize<Page>((root.GetProperty "Page").GetRawText()) |> Result.defaultWith failwith
                  $"""{root.GetProperty "Scenario"}/{root.GetProperty "Seed"}""", page)
              |> Seq.toList
              |> List.groupBy fst

          // One of each opening before a second of any.
          let turns = stories |> List.groupBy (fun (name, _) -> name.Split('/')[0]) |> List.collect (snd >> List.indexed) |> List.sortBy fst

          for _, (name, pages) in List.truncate count turns do
              $"{run} {name}", pages |> List.map snd |> List.sortBy _.Number ]

let byHand =
    [ for root in [ "evening2"; "evening5"; "evening6/stories" ] do
          let root = $"I:/Repos/RPGGen/.run/night/evening-stories/{root}"

          for folder in Directory.GetDirectories root do
              if File.Exists(Path.Combine(folder, "pages.jsonl")) then
                  match Store.load (Store.StoriesRoot root) (Path.GetFileName folder) with
                  | Ok told -> $"hand {Path.GetFileName folder}", told.Pages |> List.sortBy (fun (page: Page) -> page.Number)
                  | Error why -> failwith why ]

let whole = byRuns @ byHand
