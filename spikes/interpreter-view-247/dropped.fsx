// #247, offline: which slice lines the players' view drops on saved turn pages, grouped by the section they stood in
// (HERE, people here, things here, OTHER KNOWN PLACES, QUESTS, FACTS, LORE, ...). A line whose text changed (an
// arc-made person's Concept removed) counts as dropped in its old form. No model.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/interpreter-view-247/dropped.fsx <run folder> [...]
#load "../refs.fsx"

open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs = fsi.CommandLineArgs |> Array.skip 1 |> Array.toList

let sectionOf (lines: string list) (index: int) =
    lines
    |> List.take (index + 1)
    |> List.rev
    |> List.tryFind (fun line -> line.EndsWith ":" && line = line.ToUpperInvariant() || line.StartsWith "  People" || line.StartsWith "  Things")
    |> Option.defaultValue "TOP"

let dropped =
    [ for folder in runs do
          match Images.readSet (System.IO.Path.Combine(folder, "pages.jsonl")) with
          | Error error -> failwith error
          | Ok stories ->
              for _, _, pages in stories do
                  for index, page in List.indexed pages do
                      if index > 0 && page.Round.IsNone then
                          let before = pages |> List.take index
                          let world = Evolve.ofPages before
                          let full = (Slice.stateSlice world before).Split('\n') |> Array.map _.TrimEnd() |> Array.toList
                          let shown = (Interpret.view world before).Slice.Split('\n') |> Array.map _.TrimEnd() |> Set.ofArray

                          for lineIndex, line in List.indexed full do
                              if not (shown.Contains line) then
                                  yield sectionOf full lineIndex ]

for section, count in dropped |> List.countBy id |> List.sortByDescending snd do
    printfn "%6d  %s" count section
