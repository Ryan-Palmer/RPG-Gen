// #541: "code before words": on the page that made a foe away from the party, does an op or a roll have it act on a hero? No model.
//   dotnet fsi spikes/next-door-541/acted.fsx <made.json>
#load "../story-bugs/saved.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Engine
type Made = { N: int; Run: string; Story: string; Page: int; Foe: string }
let orFail result = result |> Result.defaultWith (fun error -> failwith $"{error}")
let turnsOf =
    let read (run: string) = RPGGen.Eval.StoryJudge.readStories $"I:/Repos/RPGGen/evals/runs/{run}" |> orFail |> List.collect (fun story -> Saved.turns (run, story) |> List.ofSeq)
    let cache = System.Collections.Concurrent.ConcurrentDictionary<string, Saved.Turn list>()
    fun run -> cache.GetOrAdd(run, read)
for made in File.ReadAllText fsi.CommandLineArgs[1] |> Json.deserialize<Made list> |> orFail do
    let one = turnsOf made.Run |> List.find (fun one -> one.Story = made.Story && one.Page.Number = made.Page)
    let id = one.Page.Events |> List.pick (function CharacterCreated foe when foe.Name = made.Foe -> Some(Id.character foe.Id) | _ -> None)
    let hurts = one.Page.Requested |> List.choose (function Damage(who, _, reason, _) when List.contains who one.After.Party -> Some(string reason) | AddCondition(who, condition, _) when List.contains who one.After.Party -> Some(string condition) | _ -> None)
    let rolls = one.Page.Rolls |> List.filter (fun roll -> (string roll).Contains($"\"{id}\""))
    if not hurts.IsEmpty || not rolls.IsEmpty then printfn $"#{made.N} {made.Foe}: ops {hurts}; rolls {rolls.Length}"
