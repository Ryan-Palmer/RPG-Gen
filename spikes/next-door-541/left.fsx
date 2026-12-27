// #541, R1: of the foes made away from a party that moved on the page, those made in the place it left: sheet for `reader-moved.md`. No model.
//   dotnet fsi spikes/next-door-541/left.fsx <early-moved.json> <out folder>
#load "../story-bugs/saved.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine

type Made = { N: int; Run: string; Story: string; Page: int; Foe: string; Before: string; Input: string; Told: string; At: string; Party: string }
let orFail result = result |> Result.defaultWith (fun error -> failwith $"{error}")

let turnsOf =
    let read (run: string) =
        RPGGen.Eval.StoryJudge.readStories $"I:/Repos/RPGGen/evals/runs/{run}" |> orFail |> List.collect (fun story -> Saved.turns (run, story) |> List.ofSeq)
    let cache = System.Collections.Concurrent.ConcurrentDictionary<string, Saved.Turn list>()
    fun run -> cache.GetOrAdd(run, read)

let left =
    File.ReadAllText fsi.CommandLineArgs[1]
    |> Json.deserialize<Made list>
    |> orFail
    |> List.filter (fun made ->
        let one = turnsOf made.Run |> List.find (fun one -> one.Story = made.Story && one.Page.Number = made.Page)
        one.Page.Events |> List.exists (function CharacterCreated foe -> foe.Name = made.Foe && foe.Location = one.Before.PartyLocation | _ -> false))

printfn $"{left.Length} made in the place left, in {left |> List.distinctBy (fun one -> one.Run, one.Story) |> List.length} stories"
let folder = fsi.CommandLineArgs[2]
Directory.CreateDirectory folder |> ignore
File.Copy("spikes/next-door-541/reader-moved.md", Path.Combine(folder, "reader-moved.md"), true)

left
|> List.map (fun one -> $"## {one.N}\n**The foe:** {one.Foe}\n\n**Left:** {one.At}. **Came to:** {one.Party}\n\n**A page:** {one.Before}\n\n*The player:* {one.Input}\n\n**The last page:** {one.Told}\n")
|> String.concat "\n"
|> fun text -> File.WriteAllText(Path.Combine(folder, "pages.md"), text)
