// Saved pages where a hero's planned weapon was lost and the blow was made with none (#543). No model.
// dotnet fsi spikes/fist-543/list.fsx [from run]   One line for each blow: which call wrote the order, and what the hero holds.
#load "../story-bugs/saved.fsx"

open System.IO
open RPGGen.Core

let from = fsi.CommandLineArgs |> Array.tryItem 1 |> Option.defaultValue "20261222"
let runs = "I:/Repos/RPGGen/evals/runs"

let turns =
    Saved.stories runs
    |> Seq.filter (fun (run, _) -> run >= from)
    |> Seq.collect Saved.turns
    |> Seq.distinctBy (fun turn -> turn.Page.Number, turn.Page.Input, turn.Page.Narration)
    |> List.ofSeq

let weaponIn (action: PlannedAction) =
    match action.Kind with
    | Attack(_, weapon) -> Some weapon
    | _ -> None

for turn in turns do
    match turn.Page.Interpreted with
    | None -> ()
    | Some trace ->
        let world = turn.Before
        // Only the orders of a round pass the check `dropForTheFallen`; the attack question is asked on the other path.
        let isOrders = trace.Guards |> List.exists (fun guard -> guard.Guard = "dropForTheFallen")
        let path = if isOrders then "orders" else "question"

        for action in turn.Page.Actions |> List.filter (fun action -> List.contains action.Actor world.Party) do
            let plans =
                trace.Answer |> List.filter (fun plan -> plan.Actor = action.Actor && plan.Kind.IsAttack)

            match weaponIn action, plans with
            | Some final, plan :: _ ->
                let planned = weaponIn plan |> Option.flatten
                let item = planned |> Option.bind world.Items.TryFind
                let isHeld = item |> Option.exists (fun item -> item.Holder = HeldBy action.Actor)
                let isWeapon = item |> Option.exists _.Kind.IsWeapon
                let isRound = turn.Page.Round.IsSome

                let change =
                    match planned, final with
                    | Some _, None -> "LOST"
                    | None, Some _ -> "GIVEN"
                    | one, other when one = other -> (if one.IsNone then "NONE" else "SAME")
                    | _ -> "OTHER"

                let held =
                    world.Items.Values
                    |> Seq.filter (fun item -> item.Holder = HeldBy action.Actor && item.Kind.IsWeapon)
                    |> Seq.map (fun item -> if world.Characters[action.Actor].Equipped.Contains item.Id then item.Name + "*" else item.Name)
                    |> String.concat ","

                let timing name = turn.Page.Timings.TryFind name |> Option.defaultValue 0.0
                let isStrikeAsked = timing "strikeasked" > 0.0
                let isChanged = timing "attackchanged" > 0.0

                let clean (text: string) = text.Replace('\t', ' ').Replace('\n', ' ')

                [ change; path; (if isRound then "round" else "plain"); (if isHeld then "held" else "nothers")
                  (if isWeapon then "weapon" else "thing"); turn.Run; turn.Story; string turn.Page.Number
                  Id.character action.Actor; (item |> Option.map _.Name |> Option.defaultValue "-"); held
                  clean turn.Page.Input; clean plan.Intent; clean action.Intent
                  (if isStrikeAsked then "strike-asked" else "-"); (if isChanged then "changed" else "-") ]
                |> String.concat "\t"
                |> printfn "%s"
            | _ -> ()
