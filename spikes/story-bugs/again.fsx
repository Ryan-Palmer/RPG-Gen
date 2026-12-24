// The beats and summaries behind named openings (#386): dotnet fsi again.fsx <runs> <run/scenario/seed> ...
#load "saved.fsx"
open System.IO
open RPGGen.Engine
open RPGGen.Eval
for name in Array.skip 2 fsi.CommandLineArgs do
    let parts = name.Split '/'
    match StoryJudge.readStories (Path.Combine(fsi.CommandLineArgs[1], parts[0])) with
    | Error problem -> printfn $"{problem}"
    | Ok found ->
        for story in found |> List.filter (fun story -> story.Scenario = parts[1] && string story.Seed = parts[2]) do
            printfn $"\n##### {name}"
            for page in List.truncate 3 story.Pages do
                printfn $"--- {page.Number} INPUT {page.Input}\nBEAT {page.Beat}\nSUMMARY {page.Summary}\nPAGE {page.Narration}"
