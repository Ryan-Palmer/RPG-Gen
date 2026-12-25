/// What the Resolver was told about jobs on each page of a `jobs stories` run, with the page's beat and reply. No model.
/// dotnet fsi spikes/job-offers/note.fsx <run folder> <story key>
#r "../../.run/eval-stories/FSharp.SystemTextJson.dll"
#r "../../.run/eval-stories/RPGGen.Core.dll"
#r "../../.run/eval-stories/RPGGen.Engine.dll"
#r "../../.run/eval-stories/RPGGen.Eval.dll"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Line = { Key: string; Page: Page }

let run, key = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]

let pages =
    Jsonl.read<Line> (Path.Combine(run, "pages.jsonl"))
    |> Result.defaultWith failwith
    |> List.filter (fun line -> line.Key = key)
    |> List.map _.Page

for page in pages |> List.filter (fun page -> page.Number > 0) do
    let before = pages |> List.truncate page.Number
    let world = Evolve.ofPages before
    printfn "======== page %d: %s" page.Number page.Input
    printfn "%s" (NotebookPrompts.notebookNote world before false false)
    printfn "-------- beat: %s" page.Beat
    printfn "-------- events: %A" page.Events
