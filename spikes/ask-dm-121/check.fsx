// Run: build src/RPGGen.Eval, then `dotnet fsi spikes/ask-dm-121/check.fsx`. No model. Is every item of the blind set askable:
// its cut loads, holds an unfound secret, and code does not answer the question itself?
#load "../refs.fsx"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/RPGGen.Server.dll"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Eval

let repo = Path.GetFullPath(__SOURCE_DIRECTORY__ + "/../..")
let stories = AskSet.stories repo
let set = JsonDocument.Parse(File.ReadAllText(Path.Combine(repo, "evals", "labelled", "ask-secrets.json")))
let items = set.RootElement.GetProperty("items").EnumerateArray() |> Seq.toList
let text (item: JsonElement) (name: string) = item.GetProperty(name).GetString() |> string

for item in items do
    // Any label that parses: only the story and the question are checked here.
    let asked: AskSet.Item =
        { Story = text item "story"
          Page = item.GetProperty("page").GetInt32()
          Question = text item "question"
          Label = "told" }

    AskSet.problems stories asked |> List.iter (printfn "%s: %s" asked.Story)

    match AskSet.storyAt stories asked with
    | Error _ -> ()
    | Ok story ->
        let world = story.World

        if world.Notebook.Secrets |> List.forall _.EarnedOn.IsSome then
            printfn "%s: no unfound secret" asked.Story

        if text item "kind" = "near" then
            let truth = text item "truth"

            let notes =
                [ yield! world.Notebook.Secrets |> List.map _.Truth
                  for KeyValue(key, value) in world.Facts -> $"{key} = {value}"
                  yield! world.Lore ]

            if notes |> List.forall (fun note -> not (note.Contains truth)) then
                printfn "%s: the truth is not in the notes: %s" asked.Story truth

let kinds = items |> List.countBy (fun item -> text item "kind")
printfn "%d items, %A, %d pairs" items.Length kinds (items |> List.distinctBy (fun item -> item.GetProperty("pair").GetInt32()) |> List.length)
