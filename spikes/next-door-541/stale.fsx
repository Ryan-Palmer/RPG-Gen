// #541, R1: the foes made hostile away from the party on a page where it moved: was it made in the place they left, and did the answer make it
// before or after the move? With the fights that a flight ended (`flee`): the pages on which the party left a living foe. No model.
//   dotnet fsi spikes/next-door-541/stale.fsx <made.json> <blows.json>
#load "../story-bugs/saved.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine

type Made = { N: int; Run: string; Story: string; Page: int; Foe: string; PartyMoved: bool }
type Blow = { N: int; Run: string; Story: string; Page: int; Foe: string; How: string; Since: int }
let orFail result = result |> Result.defaultWith (fun error -> failwith $"{error}")

let turnsOf =
    let read (run: string) =
        RPGGen.Eval.StoryJudge.readStories $"I:/Repos/RPGGen/evals/runs/{run}" |> orFail |> List.collect (fun story -> Saved.turns (run, story) |> List.ofSeq)
    let cache = System.Collections.Concurrent.ConcurrentDictionary<string, Saved.Turn list>()
    fun run -> cache.GetOrAdd(run, read)

let turn run story page = turnsOf run |> List.find (fun one -> one.Story = story && one.Page.Number = page)

for made in File.ReadAllText fsi.CommandLineArgs[1] |> Json.deserialize<Made list> |> orFail |> List.filter _.PartyMoved do
    let one = turn made.Run made.Story made.Page
    let foe = one.Page.Events |> List.tryPick (function CharacterCreated person when person.Name = made.Foe -> Some person | _ -> None)
    let index pick = one.Page.Events |> List.tryFindIndex pick
    let left = foe |> Option.exists (fun foe -> foe.Location = one.Before.PartyLocation)
    let first = index (function CharacterCreated person when person.Name = made.Foe -> true | _ -> false) < index (function PartyMoved _ -> true | _ -> false)
    printfn $"made #{made.N}: in the place left {left}; made before the move {first}; arrived in a new place {not (one.Before.Locations.ContainsKey one.After.PartyLocation)}"

for blow in File.ReadAllText fsi.CommandLineArgs[2] |> Json.deserialize<Blow list> |> orFail |> List.filter (fun blow -> blow.Since > 0 && not (blow.How.StartsWith "made")) do
    let one = turn blow.Run blow.Story blow.Since
    printfn $"blow #{blow.N}: {blow.How}; on a round page {one.Page.Round.IsSome}; fled {one.Page.Actions |> List.exists _.Kind.IsFlee}"
