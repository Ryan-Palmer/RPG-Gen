// #546: foes who are Unconscious after a page, how they got so, and what became of them. No model.   dotnet fsi out-cold.fsx <runs folder>
#load "../story-bugs/saved.fsx"
open RPGGen.Core
let turns = [ for run, story in Saved.stories fsi.CommandLineArgs[1] do yield! Saved.turns (run, story) ]
let pages kind = turns |> List.filter kind |> List.length
let npc (turn: Saved.Turn) who = turn.After.Characters.TryFind who |> Option.exists (fun found -> found.Kind = NonPlayer && not (List.contains who turn.Before.Party))
let cold =
    [ for turn in turns do
        for event in turn.Page.Events do
            match event with
            | ConditionAdded(who, Unconscious, timer) when npc turn who -> turn, turn.After.Characters[who], timer
            | _ -> () ]
let yielded =
    turns |> List.sumBy (fun turn -> turn.Page.Events |> List.filter (function AttitudeChanged(who, Indifferent) when turn.Page.Round.IsSome && npc turn who -> true | _ -> false) |> List.length)
let dead =
    turns |> List.sumBy (fun turn -> turn.Page.Events |> List.filter (function LifeChanged(who, Dead) when npc turn who -> true | _ -> false) |> List.length)
printfn $"{turns.Length} pages; people outside the party who died {dead}, gave up in a round {yielded}, made Unconscious {cold.Length}"
for turn, who, timer in cold |> List.distinctBy (fun (turn, who, _) -> turn.Page.Input, who.Name) |> List.truncate 25 do
    printfn $"{turn.Run[..7]} {turn.Story} {turn.Page.Number} round {turn.Page.Round.IsSome} {who.Name} hp {who.Hp.Current} {who.Attitude} {who.Life} {timer} | {turn.Page.Input}"
