// #227, offline (no model): a story with no side quest is played exactly as before. For every page of saved arc runs,
// what the arc and the notebook make of the story so far: drift, the revision trigger, the beat brought to the party,
// the arc's part of the plot step (`ArcStep.after`), the notebook moved on (`Notebook.advance`), the Resolver's note and
// the plotter's lines. Run it in a checkout of each build and compare the two outputs (no difference: unchanged).
//
// Usage, after `dotnet build src/RPGGen.Eval`: dotnet fsi spikes/side-quests-227/unchanged.fsx <run folder>...
#load "../refs.fsx"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine

let stories (run: string) =
    File.ReadLines(Path.Combine(run, "pages.jsonl"))
    |> Seq.map (fun line ->
        let saved = (JsonDocument.Parse line).RootElement
        let page = Json.deserialize<Page>(saved.GetProperty("Page").GetRawText())

        $"""{saved.GetProperty("Scenario").GetString()}/{saved.GetProperty("Seed")}""",
        (match page with
         | Ok page -> page
         | Error error -> failwith $"{run}: {error}"))
    |> Seq.toList
    |> List.groupBy fst
    |> List.map (fun (key, pages) -> key, pages |> List.map snd)

for run in fsi.CommandLineArgs |> Array.skip 1 do
    let lines =
        stories run
        |> List.toArray
        |> Array.Parallel.collect (fun (key, story) ->
            [| for count in 1 .. story.Length do
                   let pages = List.truncate count story
                   let world = Evolve.ofPages pages

                   let read =
                       StoryArc.drift pages,
                       StoryArc.trigger pages,
                       StoryArc.comesHome pages |> Option.map _.Key,
                       Json.serialize (ArcStep.after pages world.Notebook),
                       Json.serialize (Notebook.advance pages Notebook.noAnswers),
                       NotebookPrompts.notebookNote world pages,
                       ArcPrompts.plotLines world pages

                   let bytes = System.Text.Encoding.UTF8.GetBytes $"%A{read}"
                   let hash = System.Convert.ToHexString(System.Security.Cryptography.SHA256.HashData bytes)
                   $"{Path.GetFileName run} {key} p{count - 1} drift {StoryArc.drift pages} arc {world.Arc.IsSome} {hash}" |])

    lines |> Array.iter (printfn "%s")
