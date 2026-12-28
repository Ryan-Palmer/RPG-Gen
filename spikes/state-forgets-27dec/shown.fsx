// What the request of a page said of the dark: the tags of the place and of the held lights before that page. No model.
#load "../refs.fsx"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine

let pagesOf run scenario seed =
    File.ReadLines $"I:/Repos/RPGGen/evals/runs/{run}/pages.jsonl"
    |> Seq.filter _.Contains("\"Page\":{")
    |> Seq.map (fun line -> (JsonDocument.Parse line).RootElement)
    |> Seq.filter (fun root -> string (root.GetProperty "Scenario") = scenario && string (root.GetProperty "Seed") = seed)
    |> Seq.choose (fun root -> Json.deserialize<Page>((root.GetProperty "Page").GetRawText()) |> Result.toOption)
    |> Seq.sortBy _.Number
    |> Seq.toList

for run, scenario, seed, number in
    [ "20261218-161907-arc-fix-smoke", "greyhollow-long", "1", 42
      "20261220-112424-247-dev-head", "greyhollow-trouble", "3", 2
      "20261220-112424-247-dev-head", "greyhollow-trouble", "3", 9
      "20261221-202904-253-dev-head-b", "greyhollow-descent", "2", 3
      "20261222-060536-263-time-new", "greyhollow-descent", "1", 3
      "20261222-060536-263-time-new", "greyhollow-descent", "1", 8
      "20261223-095107-286-c2-head", "greyhollow-descent", "2", 5
      "20261224-224535-481-night-4", "greyhollow-below", "481", 8
      "20261224-224535-481-night-4", "greyhollow-below", "481", 12
      "20261219-170151-239-head", "greyhollow-descent", "2", 9
      "20261220-122856-243-looks2", "greyhollow-descent", "1", 10
      "20261225-051558-380-c-s1", "greyhollow-trouble", "1", 10 ] do
    let pages = pagesOf run scenario seed
    let world = pages |> List.takeWhile (fun page -> page.Number < number) |> List.fold (fun world page -> Evolve.pageEvents page |> Evolve.fold world) Evolve.empty
    let here = world.Locations[world.PartyLocation]
    let page = pages |> List.find (fun page -> page.Number = number)
    let moves = page.Events |> List.choose (function PartyMoved _ as event -> Some(string event) | TagRemoved(EntityRef.Location _, tag) -> Some("-" + tag) | _ -> None)
    let items = world.Items.Values |> Seq.filter (fun item -> item.Name.Contains "Torch" || item.Name.Contains "antern") |> Seq.map (fun item -> $"{item.Name} {item.Holder} {Set.toList item.Tags}") |> String.concat "; "
    printfn "%s %s/%s p%d HERE %s %A | %A | %s" run scenario seed number here.Name (Set.toList here.Tags) moves items
