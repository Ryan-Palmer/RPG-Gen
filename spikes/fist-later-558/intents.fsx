// #558: how often does the order's own sentence name the weapon that it strikes with? No model.
#load "../story-bugs/saved.fsx"
open RPGGen.Core
let blows =
    [ for turn in Saved.stories "I:/Repos/RPGGen/evals/runs" |> Seq.filter (fun (run, _) -> run >= "20261222") |> Seq.collect Saved.turns do
        if turn.Page.Round.IsSome && turn.Before.Combat.IsSome && turn.Page.Interpreted.IsSome then
            for action in turn.Page.Actions do
                match AttackChoice.weaponTaken turn.Before action AttackChoice.Unarmed with
                | Some weapon when List.contains action.Actor turn.Before.Party -> turn.Page.Input, action.Actor, action.Intent, weapon
                | _ -> () ] |> List.distinctBy (fun (input, actor, _, _) -> input, actor)
let named = blows |> List.filter (fun (_, _, intent, weapon) -> Cues.namesThing intent weapon)
let both = blows |> List.filter (fun (input, _, intent, weapon) -> Cues.namesThing intent weapon || Cues.namesThing input weapon)
printfn $"{blows.Length}: the order's sentence names its weapon {named.Length}; that or the player's words {both.Length}"
