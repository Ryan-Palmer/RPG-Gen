// Run: build src/RPGGen.Eval, then `dotnet fsi spikes/ask-dm-121/leak.fsx`. No model. Is any hidden note of a cut in the prompt the
// answer step gets for the secrets set (word for word, or most of its words in one line)?
#load "../refs.fsx"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Server.dll"

open System
open System.IO
open RPGGen.Core
open RPGGen.Eval
open RPGGen.Server

let repo = Path.GetFullPath(__SOURCE_DIRECTORY__ + "/../..")
let items = AskSet.load (Path.Combine(repo, "evals", "labelled", "ask-secrets.json"))

for item in items |> List.distinctBy _.Story do
    let story = AskSet.storyAt (AskSet.stories repo) item |> Result.defaultWith failwith
    let prompt = Questions.prompt story "?"
    let world = story.World

    let notes =
        [ yield! world.Notebook.Secrets |> List.filter _.EarnedOn.IsNone |> List.map (fun secret -> "SECRET", secret.Truth)
          for KeyValue(_, value) in world.Facts -> "fact", value
          for lore in world.Lore -> "lore", lore ]

    let lines = prompt.Split '\n'

    for kind, note in notes do
        if prompt.Contains(note, StringComparison.OrdinalIgnoreCase) then
            printfn "%s WHOLE %s: %s" item.Story kind note
        elif lines |> Array.exists (fun line -> AskSet.toldIn line note) then
            printfn "%s most words %s: %s" item.Story kind note
