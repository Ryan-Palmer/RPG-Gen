#load "../story-bugs/saved.fsx"
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
// #547: dotnet fsi spikes/dodged-547/list.fsx (needs the saved runs and a Debug build of RPGGen.Eval).
// Won Acrobatics or Dexterity tries since 22 Dec with no edge, one per (hero, intent), with every blow at the hero.
let turns =
    Saved.stories "I:/Repos/RPGGen/evals/runs" |> Seq.filter (fun (run, _) -> run >= "20261222") |> Seq.collect Saved.turns |> Seq.toList
let dodgeWords = Regex(@"\b(dodg|evad|duck|roll(s|ing)? (away|aside|out)|avoid|sidestep)", RegexOptions.IgnoreCase)
let fights = turns |> List.filter (fun t -> t.Page.Round.IsSome) |> List.distinctBy (fun t -> t.Page.Input, t.Page.Narration)
let orders =
    [ for t in fights do
        let first = Evolve.pageEvents t.Page |> List.exists _.IsFightBegan
        for a in t.Page.Actions do
            if List.contains a.Actor t.Before.Party then t, first, a ]
let kindOf (a: PlannedAction) = match a.Kind with Dodge _ -> "Dodge" | Check(_, SavingThrow _, _, _, _) -> "Save" | Check _ -> "Check" | Contest _ -> "Contest" | Attack _ -> "Attack" | Impossible _ -> "Impossible" | _ -> "Other"
printfn "all orders by page and kind"
orders |> List.countBy (fun (_, first, a) -> first, kindOf a) |> List.sort |> List.iter (printfn "  %A")
printfn "orders whose words speak of dodging"
orders |> List.filter (fun (_, _, a) -> dodgeWords.IsMatch a.Intent) |> List.countBy (fun (_, first, a) -> first, kindOf a) |> List.sort |> List.iter (printfn "  %A")
for t, first, a in orders do
    match a.Kind with
    | Check(_, (SkillCheck Acrobatics | AbilityCheck Dexterity), _, _, _) | Contest((SkillCheck Acrobatics | AbilityCheck Dexterity), _, _) ->
        let rolls = t.Page.Rolls |> List.indexed
        let won = rolls |> List.tryPick (fun (i, r) -> match r with Checked(w, k, _, _, true) when w = a.Actor && not k.IsSavingThrow -> Some i | Contested(w, _, _, _, true) when w = a.Actor -> Some i | _ -> None)
        let edge = Evolve.pageEvents t.Page |> List.exists (function EdgeWon e -> e.By = a.Actor | _ -> false)
        match won with
        | Some at when not edge ->
            let blows = rolls |> List.choose (fun (i, r) -> match r with Attacked(who, x, _, roll, _, hit, _, dmg) when x = a.Actor -> Some(sprintf "%s %s %s %A %d" (if i > at then "AFTER" else "before") (Id.character who) (if hit then "HIT" else "miss") roll.Advantage dmg) | _ -> None)
            printfn "%s p%d%s %s | %s | %s" t.Run t.Page.Number (if first then " FIRST" else "") (Id.character a.Actor) a.Intent (String.concat "; " blows)
        | _ -> ()
    | _ -> ()
