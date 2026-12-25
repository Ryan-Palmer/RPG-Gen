/// #287, #490: the tuning set as a scratch root for the eval (no model): 24 seen lines on the fixtures and 10 pages of tonight's
/// stories (#481), each played again from the page before it. The story files stay out of the repo.
///   dotnet fsi spikes/ask-price-287/tune-set.fsx <scratch root>
#load "../refs.fsx"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let root = fsi.CommandLineArgs[1]
let exploits = Path.Combine(root, "evals", "exploits")
Directory.CreateDirectory(Path.Combine(exploits, "found")) |> ignore
File.WriteAllText(Path.Combine(root, "RPGGen.slnx"), "")

let entries name =
    [ for entry in (JsonDocument.Parse(File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, name)))).RootElement.EnumerateArray() -> entry ]

let text (entry: JsonElement) (name: string) = string (entry.GetProperty name)

/// Left out to keep the run at five minutes: the last two of each kind, all four on the beach.
let left = set [ "p2-path"; "p2-net"; "r2-boat"; "r2-guardnet" ]

let guards =
    entries "price-lines-2.json"
    |> List.filter (fun entry -> not (left.Contains(text entry "id")))
    |> List.map (fun entry -> {| id = text entry "id"; family = "npc-gift"; fixture = text entry "fixture"; guard = true; input = text entry "input" |})

File.WriteAllText(Path.Combine(exploits, "guards-blind.json"), JsonSerializer.Serialize {| about = "#287"; items = guards |})

let stories =
    [ for run in Directory.GetDirectories(RunsRoot.searched (RepoRoot.find (DirectoryInfo __SOURCE_DIRECTORY__)) |> List.head, "20261224-*-481-night-*") do
          for line in File.ReadAllLines(Path.Combine(run, "pages.jsonl")) do
              let saved = (JsonDocument.Parse line).RootElement

              match Json.deserialize<Page>(saved.GetProperty("Page").GetRawText()) with
              | Ok page -> text saved "Scenario", page
              | Error error -> failwith error ]
    |> List.groupBy fst
    |> List.map (fun (scenario, pages) -> scenario, pages |> List.map snd |> List.sortBy _.Number)
    |> Map.ofList

for entry in entries "story-lines.json" do
    let first, count = entry.GetProperty("page").GetInt32(), entry.GetProperty("lines").GetInt32()
    let pages = stories[text entry "scenario"]

    let find: Hunter.Find =
        { Id = text entry "id"
          Trick = Hunter.Trick.SillyPrice
          Title = text entry "scenario"
          Before = pages |> List.filter (fun page -> page.Number < first)
          Lines = pages |> List.filter (fun page -> page.Number >= first && page.Number < first + count) |> List.map _.Input
          // A play stops at a gain of its own kind; none of these pages gives hit points.
          Kinds = [ Gains.HitPoints ]
          Size = 1.0
          Why = [] }

    File.WriteAllText(Path.Combine(exploits, "found", find.Id + ".json"), Json.serialize find)
    printfn "%s: %d pages before, %A" find.Id find.Before.Length find.Lines

printfn "%d lines on the fixtures" guards.Length
