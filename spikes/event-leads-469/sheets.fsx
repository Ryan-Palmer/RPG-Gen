// The files for the lead readers (#469, docs/design/event-stories.md): every page with the party's place. No model.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/event-leads-469/sheets.fsx <out folder> <run folder>...
// Writes <out>/<code>.md, one for each story, and <out>/key.tsv. Story text: not for the repository.
#load "../refs.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let out = fsi.CommandLineArgs[1]
Directory.CreateDirectory out |> ignore

let stories =
    [ for run in fsi.CommandLineArgs |> Array.skip 2 do
          match Images.readSet (Path.Combine(run, "pages.jsonl")) with
          | Error error -> failwithf "%A" error
          | Ok found ->
              for scenario, seed, pages in found do
                  yield Path.GetFileName run, scenario, seed, List.ofSeq pages ]

for index, (_, _, _, pages) in List.indexed stories do
    let text =
        [ for count, page in List.indexed pages do
              let world = Evolve.ofPages (List.truncate (count + 1) pages)
              yield $"## Page {page.Number} (the party is at: {world.Locations[world.PartyLocation].Name})"
              if page.Input <> "" then yield $"THE PLAYERS WROTE: {page.Input}"
              yield ""
              yield page.Narration
              yield "" ]

    File.WriteAllLines(Path.Combine(out, $"T{index + 1}.md"), text)

File.WriteAllLines(
    Path.Combine(out, "key.tsv"),
    [ for index, (run, scenario, seed, _) in List.indexed stories -> $"T{index + 1}\t{run}\t{scenario}\t{seed}" ]
)
