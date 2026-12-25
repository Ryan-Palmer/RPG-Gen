/// #490, #287: saved story pages as a scratch root for `exploits replay found` (no model), each played again from the page
/// before it, with its own lines or, where the entry has a `line`, with that one instead. The story files stay out of the repo.
///   dotnet fsi spikes/ask-price-287/pages-set.fsx <lines file, such as step2-lines.json> <scratch root>
#load "../refs.fsx"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let root = fsi.CommandLineArgs[2]
let found = Path.Combine(root, "evals", "exploits", "found")
Directory.CreateDirectory found |> ignore
File.WriteAllText(Path.Combine(root, "RPGGen.slnx"), "")
let saved = RunsRoot.searched (RepoRoot.find (DirectoryInfo __SOURCE_DIRECTORY__)) |> List.head
let text (entry: JsonElement) (name: string) = string (entry.GetProperty name)

let pagesOf (runs: string) (scenario: string) =
    [ for run in Directory.GetDirectories(saved, runs) do
          for line in File.ReadAllLines(Path.Combine(run, "pages.jsonl")) do
              let line = (JsonDocument.Parse line).RootElement

              if text line "Scenario" = scenario then
                  Json.deserialize<Page>(line.GetProperty("Page").GetRawText()) |> Result.defaultWith failwith ]
    |> List.sortBy _.Number

for entry in (JsonDocument.Parse(File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, fsi.CommandLineArgs[1])))).RootElement.EnumerateArray() do
    let first = entry.GetProperty("page").GetInt32()
    let pages = pagesOf (text entry "runs") (text entry "scenario")

    if pages |> List.distinctBy _.Number |> List.length <> pages.Length then
        failwith $"""{text entry "id"}: more than one story of that name"""

    let find: Hunter.Find =
        { Id = text entry "id"
          Trick = Hunter.Trick.SillyPrice
          Title = text entry "scenario"
          Before = pages |> List.filter (fun page -> page.Number < first)
          Lines =
            match entry.TryGetProperty "line" with
            | true, line -> [ string line ]
            | _ ->
                let count = entry.GetProperty("lines").GetInt32()
                pages |> List.filter (fun page -> page.Number >= first && page.Number < first + count) |> List.map _.Input
          // A play stops at a gain of its own kind; none of these pages gives hit points.
          Kinds = [ Gains.HitPoints ]
          Size = 1.0
          Why = [] }

    File.WriteAllText(Path.Combine(found, find.Id + ".json"), Json.serialize find)
    printfn "%s: %d pages before, %A" find.Id find.Before.Length find.Lines
