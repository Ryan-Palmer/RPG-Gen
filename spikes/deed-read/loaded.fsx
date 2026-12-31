/// Every saved story as play loads it, with the notebook's and the arc's events. No model.
#load "../refs.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Engine
type Turn = { Run: string; Story: string; Page: Page; Earlier: Page list; Before: World; After: World }
let roots =
    [ "I:/Repos/RPGGen/evals/runs"
      "I:/Repos/RPGGen/stories"
      yield! Directory.GetDirectories "I:/Repos/RPGGen/.claude/worktrees" |> Array.map (fun folder -> Path.Combine(folder, ".run")) |> Array.filter Directory.Exists ]
let mutable refused = 0
let stories () =
    seq {
        for root in roots do
            for file in Directory.EnumerateFiles(root, "pages.jsonl", SearchOption.AllDirectories) do
                let folder = DirectoryInfo(Path.GetDirectoryName file)
                match (try Store.load (Store.StoriesRoot folder.Parent.FullName) folder.Name |> Result.toOption with _ -> None) with
                | Some story when story.Pages.Length > 1 -> yield folder.FullName.Replace('\\', '/').Replace("I:/Repos/RPGGen/", ""), story.Pages
                | Some _ -> ()
                | None ->
                    refused <- refused + 1

                    match (try RPGGen.Eval.StoryJudge.readStories folder.FullName with _ -> Error "") with
                    | Ok found ->
                        for story in found do
                            // A gap in the numbers ends the story there.
                            let pages = story.Pages |> List.indexed |> List.takeWhile (fun (index, page) -> index = page.Number) |> List.map snd
                            if pages.Length > 1 then
                                yield $"{folder.Name}/{story.Scenario}/{story.Seed}", pages
                    | Error _ -> () }
let turns (name: string, pages: Page list) =
    let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) Evolve.empty |> Array.ofList
    let pages' = Array.ofList pages
    [ for index in 1 .. pages'.Length - 1 -> { Run = name; Story = ""; Page = pages'[index]; Earlier = List.truncate index pages; Before = worlds[index]; After = worlds[index + 1] } ]
