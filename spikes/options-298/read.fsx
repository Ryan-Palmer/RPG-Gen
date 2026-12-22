// Run: `dotnet fsi spikes/options-298/read.fsx`. No model. The tuning pages (never the blind ones) as the players know
// them, with the DM's unfound secrets: for writing the readers' controls.
#load "../refs.fsx"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Server.dll"

open System.IO
open RPGGen.Engine
open RPGGen.Eval

let repo = Path.GetFullPath(__SOURCE_DIRECTORY__ + "/../..")

for item in OptionSet.load (Path.Combine(repo, "evals", "labelled", "options.json")) do
    let story = OptionSet.storyAt (Store.StoriesRoot(Path.Combine(repo, "evals", "ask"))) item |> Result.defaultWith failwith
    printfn "\n## %s\n%s" (OptionSet.id item) (List.last story.Pages).Narration

    for secret in story.World.Notebook.Secrets |> List.filter _.EarnedOn.IsNone do
        printfn "SECRET: %s" secret.Truth
