/// #278, no model: for each fact the ticket's rule finds, the item's story: is it already destroyed in the state, what was
/// asked of it or refused on every page, and the pages whose words lose it. Written to .run/lost-278/trace.txt.
///   dotnet fsi spikes/lost-items-278/trace.fsx     (after facts.fsx)
#load "../refs.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let folder = Path.Combine(__SOURCE_DIRECTORY__, "..", "..", ".run", "lost-278")

let cases =
    File.ReadAllLines(Path.Combine(folder, "facts.tsv"))
    |> Array.map _.Split('\t')
    |> Array.filter (fun row -> row[0] = "True")
    |> Array.toList

let sentences (text: string) = Regex.Split(text, @"(?<=[.!?])\s+") |> Array.toList
let cut (text: string) = if text.Length > 260 then text[..259] + "..." else text

let lines =
    [ for row in cases do
          let run, story = row[1].Split('/')[0], row[1].Split('/')[1]
          let last = int (row[2].TrimStart 'p')
          let id = Regex.Match(row[4], @"\[(.+?)\]").Groups[1].Value
          let word = Regex.Match(row[4], @"([\w'-]+) \[").Groups[1].Value.ToLowerInvariant()

          let pages =
              File.ReadLines(Path.Combine(@"I:\Repos\RPGGen\evals\runs", run, "pages.jsonl"))
              |> Seq.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption)
              |> Seq.filter (fun line -> $"{line.Scenario}-s{line.Seed}" = story && line.Page.Number <= last)
              |> Seq.map _.Page
              |> Seq.toList

          let item = (Evolve.ofPages pages).Items[ItemId id]
          yield $"""### {run}/{story} p{last} {row[4]}: destroyed {item.Tags.Contains "destroyed"}, holder {item.Holder}"""
          yield $"  FACT {row[5]}"

          for page in pages do
              let about value = (Json.serialize value).Contains $"\"{id}\""
              for op in page.FirstOps |> Option.defaultValue [] |> List.filter about do
                  yield $"  p{page.Number} FIRST {Json.serialize op}"
              for rejection in page.FirstRejected |> Option.defaultValue [] |> List.filter about do
                  yield $"""  p{page.Number} FIRST REFUSED: {String.concat " | " rejection.Errors}"""
              for op in page.Requested |> List.filter about do
                  yield $"  p{page.Number} OP {Json.serialize op}"
              for rejection in page.Rejected |> List.filter about do
                  yield $"""  p{page.Number} REFUSED: {String.concat " | " rejection.Errors}"""
              for event in page.Events |> List.filter about do
                  if page.Number > 0 then yield $"  p{page.Number} EVENT {cut (Json.serialize event)}"
              if page.Number > 0 then
                  for name, text in [ "beat", page.Beat; "page", page.Narration ] do
                      for sentence in sentences text |> List.filter (fun text -> text.ToLowerInvariant().Contains word) do
                          yield $"  p{page.Number} {name}: {cut sentence}"
          yield "" ]

File.WriteAllLines(Path.Combine(folder, "trace.txt"), lines)
printfn $"{cases.Length} cases, {lines.Length} lines"
