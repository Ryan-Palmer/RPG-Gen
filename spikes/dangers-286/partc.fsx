// #286 part C: the pages of the five dev stories where a danger was set, for reading.
// Usage (from the repo root): dotnet fsi spikes/dangers-286/partc.fsx <run folder>
#load "../refs.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
match Images.readSet (Path.Combine(fsi.CommandLineArgs[1], "pages.jsonl")) with
| Error e -> failwith e
| Ok stories ->
  for name, seed, first in [ "compass-shore",3,8; "compass-woods",2,5; "greyhollow-descent",2,6; "greyhollow-descent",1,9; "greyhollow-trouble",3,8 ] do
    for n, s, pages in stories do
      if n = name && $"{s}" = $"{seed}" then
        for p in pages do
          if p.Number >= first then
            printfn "=== %s s%d p%d [danger %A] ops %A\nIN: %s\n%s" name seed p.Number (p.Plotted |> Option.bind _.Danger) (p.Requested |> List.filter (fun o -> not o.IsDamage) |> List.map (fun o -> (sprintf "%A" o).Replace("\n"," "))) p.Input p.Narration
