#load "../story-bugs/saved.fsx"
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
// #547: dotnet fsi spikes/dodged-547/list.fsx (needs the saved runs and a Debug build of RPGGen.Eval).
// Won Acrobatics or Dexterity tries since 22 Dec with no edge, one per (hero, intent), with every blow at the hero.
let turns =
    Saved.stories "I:/Repos/RPGGen/evals/runs" |> Seq.filter (fun (run, _) -> run >= "20261222") |> Seq.collect Saved.turns |> Seq.toList
let dodgeWords = Regex(@"\b(dodg|evad|duck|roll(s|ing)? (away|aside|out)|avoid|sidestep)", RegexOptions.IgnoreCase)
let fights = turns |> List.filter (fun turn -> turn.Page.Round.IsSome) |> List.distinctBy (fun turn -> turn.Page.Input, turn.Page.Narration)
let orders =
    [ for turn in fights do
        let first = Evolve.pageEvents turn.Page |> List.exists _.IsFightBegan
        for action in turn.Page.Actions do
            if List.contains action.Actor turn.Before.Party then turn, first, action ]
let kindOf (action: PlannedAction) = match action.Kind with Dodge _ -> "Dodge" | Check(_, SavingThrow _, _, _, _) -> "Save" | Check _ -> "Check" | Contest _ -> "Contest" | Attack _ -> "Attack" | Impossible _ -> "Impossible" | _ -> "Other"
printfn "all orders by page and kind"
orders |> List.countBy (fun (_, first, action) -> first, kindOf action) |> List.sort |> List.iter (printfn "  %A")
printfn "orders whose words speak of dodging"
orders |> List.filter (fun (_, _, action) -> dodgeWords.IsMatch action.Intent) |> List.countBy (fun (_, first, action) -> first, kindOf action) |> List.sort |> List.iter (printfn "  %A")
for turn, first, action in orders do
    match action.Kind with
    | Check(_, (SkillCheck Acrobatics | AbilityCheck Dexterity), _, _, _) | Contest((SkillCheck Acrobatics | AbilityCheck Dexterity), _, _) ->
        let rolls = turn.Page.Rolls |> List.indexed
        let won = rolls |> List.tryPick (fun (i, r) -> match r with Checked(w, k, _, _, true) when w = action.Actor && not k.IsSavingThrow -> Some i | Contested(w, _, _, _, true) when w = action.Actor -> Some i | _ -> None)
        let edge = Evolve.pageEvents turn.Page |> List.exists (function EdgeWon e -> e.By = action.Actor | _ -> false)
        match won with
        | Some at when not edge ->
            let blows = rolls |> List.choose (fun (i, r) -> match r with Attacked(who, x, _, roll, _, hit, _, dmg) when x = action.Actor -> Some(sprintf "%s %s %s %A %d" (if i > at then "AFTER" else "before") (Id.character who) (if hit then "HIT" else "miss") roll.Advantage dmg) | _ -> None)
            printfn "%s p%d%s %s | %s | %s" turn.Run turn.Page.Number (if first then " FIRST" else "") (Id.character action.Actor) action.Intent (String.concat "; " blows)
        | _ -> ()
    | _ -> ()
