// Every saved turn with the world before and after it: the eval runs, or one folder of stories (each with a pages.jsonl).
#load "../story-bugs/saved.fsx"

open System
open System.IO
open RPGGen.Core
open RPGGen.Engine
open Saved

let private isSheet (run: string) = run.Contains("sheet", StringComparison.OrdinalIgnoreCase)

let private folderTurns (folder: string) : Saved.Turn list =
    // As the server loads it: what the plot steps and the answers beside the book made is in its pages' worlds.
    let story =
        Store.load (Store.StoriesRoot(string (Directory.GetParent folder))) (Path.GetFileName folder)
        |> Result.defaultWith (fun error -> failwith $"{folder}: {error}")

    let pages = story.Pages
    let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty

    [ for index, page in List.indexed pages do
          if index > 0 then
              { Run = Path.GetFileName folder
                Story = ""
                Page = page
                Earlier = List.take index pages
                Before = worlds[index]
                After = worlds[index + 1] } ]

let turns (folder: string option) =
    match folder with
    | Some folder -> Directory.GetDirectories folder |> Seq.collect folderTurns
    | None ->
        Saved.stories "I:/Repos/RPGGen/evals/runs" |> Seq.filter (fst >> isSheet >> not) |> Seq.collect Saved.turns
    |> Seq.distinctBy (fun turn -> turn.Page.Input, turn.Page.Narration)
