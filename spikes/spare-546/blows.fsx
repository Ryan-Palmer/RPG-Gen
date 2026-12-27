// #546: every page of the saved stories: the player's line, whether a fight was on, the heroes' blows and who fell. No model.
//   dotnet fsi blows.fsx <runs folder> <out.jsonl>       (the output holds story text: never commit it)
#load "../story-bugs/saved.fsx"
open System.IO
open RPGGen.Core
open RPGGen.Engine
let rows =
    [ for run, story in Saved.stories fsi.CommandLineArgs[1] do
        for turn in Saved.turns (run, story) do
            let name (id: CharacterId) = turn.After.Characters.TryFind id |> Option.map _.Name |> Option.defaultValue (Id.character id)
            let isHero id = List.contains id turn.Before.Party
            let blows =
                turn.Page.Rolls |> List.choose (function
                    | Attacked(actor, target, weapon, _, _, hit, _, amount) when isHero actor -> Some $"{name actor} > {name target} with {weapon}: {(if hit then string amount else string 0)}"
                    | _ -> None)
            let dead =
                turn.Page.Events |> List.choose (function
                    | LifeChanged(who, Dead) when not (isHero who) ->
                        let blow = turn.Page.Events |> List.tryPick (function Damaged(target, _, _, reason, hp) when target = who && hp.Current = 0 -> Some reason | _ -> None)
                        Some $"{name who} by {defaultArg blow (string '-')}"
                    | _ -> None)
            {| run = run; story = turn.Story; page = turn.Page.Number; input = turn.Page.Input
               round = turn.Page.Round.IsSome; blows = blows; dead = dead
               acts = turn.Page.Actions |> List.map (fun action -> action.Intent)
               text = turn.Page.Narration |} ]
File.WriteAllLines(fsi.CommandLineArgs[2], rows |> List.map Json.serialize)
printfn $"{rows.Length} pages"
