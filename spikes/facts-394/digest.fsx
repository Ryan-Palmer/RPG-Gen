// #394: writes the eight stories out for the readers who say when each fact ended. No model.
//   dotnet fsi spikes/facts-394/digest.fsx <runs folder> <out folder>
// <out>/<story>/pages.md: the pages, and after each the lines told on it. <out>/<story>/lines.json: every line, its
// first page and, for a fact whose key was set to something else, the page that replaced it.
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs, out = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let chosen = if fsi.CommandLineArgs.Length > 3 then List.ofArray fsi.CommandLineArgs[3..] else [ "R01"; "R19"; "R24"; "R02"; "R03"; "R16"; "R20"; "R25" ]

type Line = { Id: int; Fact: string option; Text: string; Told: int; Replaced: int option }

let stories = File.ReadAllLines "spikes/long-read-368/stories.txt" |> Array.filter (fun line -> line.Trim() <> "")

for name in chosen do
    let parts = stories[int (name.Substring 1) - 1].Trim().Split ' '

    let pages =
        File.ReadAllLines(Path.Combine(runs, parts[0], "pages.jsonl"))
        |> Array.toList
        |> List.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption)
        |> List.filter (fun line -> line.Scenario = parts[1] && line.Seed = int parts[2])
        |> List.map _.Page
        |> List.sortBy _.Number

    let pages =
        match Metrics.endOf pages with
        | Some ending -> pages |> List.filter (fun page -> page.Number <= ending.Page)
        | None -> pages

    let add (lines: Line list) (number, event) =
        let next = lines.Length + 1

        match event with
        | FactSet(key, value) ->
            match lines |> List.tryFind (fun line -> line.Fact = Some key && line.Replaced.IsNone) with
            | Some line when line.Text = value -> lines
            | held ->
                (lines |> List.map (fun line -> if Some line = held then { line with Replaced = Some number } else line))
                @ [ { Id = next; Fact = Some key; Text = value; Told = number; Replaced = None } ]
        | LoreAdded text when lines |> List.exists (fun line -> line.Fact.IsNone && line.Text = text) -> lines
        | LoreAdded text -> lines @ [ { Id = next; Fact = None; Text = text; Told = number; Replaced = None } ]
        | _ -> lines

    let lines =
        [ for page in pages do
              for event in Evolve.pageEvents page do
                  page.Number, event ]
        |> List.fold add []

    let folder = Directory.CreateDirectory(Path.Combine(out, name)).FullName
    File.WriteAllText(Path.Combine(folder, "lines.json"), Json.serialize lines)

    let show (line: Line) =
        let key = line.Fact |> Option.map (fun key -> key + " = ") |> Option.defaultValue ""
        let gone = line.Replaced |> Option.map (fun page -> $" (replaced on page {page})") |> Option.defaultValue ""
        $"- [{line.Id}] {key}{line.Text}{gone}"

    File.WriteAllLines(
        Path.Combine(folder, "pages.md"),
        [ for page in pages do
              $"# Page {page.Number}"
              if page.Number > 0 then $"PLAYER: {page.Input}"
              page.Narration
              $"SUMMARY: {page.Summary}"
              if page.Beat <> "" then $"BEAT: {page.Beat}"

              match lines |> List.filter (fun line -> line.Told = page.Number) with
              | [] -> ()
              | told ->
                  "LINES PUT ON RECORD HERE:"
                  yield! told |> List.map show

              "" ]
    )

    printfn "%s pages %d lines %d replaced %d" name pages.Length lines.Length (lines |> List.filter _.Replaced.IsSome |> List.length)
