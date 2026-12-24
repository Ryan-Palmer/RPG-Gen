// #395: how long the chronicle is, and how long it would be if entries were added and never rewritten. No model; counts only.
//   dotnet fsi spikes/facts-394/chronicle.fsx <runs folder>
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let stories =
    [ for folder in Directory.GetDirectories fsi.CommandLineArgs[1] do
          let file = Path.Combine(folder, "pages.jsonl")

          if File.Exists file then
              let saved =
                  File.ReadAllLines file
                  |> Array.toList
                  |> List.choose (Json.deserialize<Scorecard.SavedPage> >> Result.toOption)

              for _, lines in saved |> List.groupBy (fun line -> line.Scenario, line.Seed) do
                  lines |> List.map _.Page |> List.sortBy _.Number |> List.choose (fun page -> page.Chronicle |> Option.map (fun entry -> page.Number, entry)) ]
    |> List.filter (List.isEmpty >> not)

let rows =
    [ for entries in stories do
          for index, (number, entry) in List.indexed entries do
              let added = entries |> List.take (index + 1) |> List.sumBy (fun (_, entry) -> entry.ThesePages.Length + 1)
              index + 1, number, entry.WholeStory.Length, entry.ThesePages.Length, added ]

printfn "%d stories, %d entries" stories.Length rows.Length

for nth, group in rows |> List.groupBy (fun (nth, _, _, _, _) -> nth) |> List.sortBy fst do
    let mean f = group |> List.averageBy (f >> float)
    printfn "entry %d (page %3.0f) n %3d: whole story %5.0f characters; these pages %4.0f; every account added up %5.0f" nth (mean (fun (_, page, _, _, _) -> page)) group.Length (mean (fun (_, _, whole, _, _) -> whole)) (mean (fun (_, _, _, these, _) -> these)) (mean (fun (_, _, _, _, added) -> added))
