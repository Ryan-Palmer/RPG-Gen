// #555: answers in which a member hands a quest's own thing to one whom its goal names, and the coin runs from the heroes to them. No model.
//   dotnet fsi spikes/counts-510-555/turned.fsx [from] [to]
#load "count.fsx"
open Count
open RPGGen.Core

printfn "=== turned"
let all = stories @ sheets

for turn in all do
    let world, page = turn.Before, turn.Page
    let party = world.Party

    for name, ops in [ "first", page.FirstOps |> Option.defaultValue page.Requested; "last", page.Requested ] do
        match QuestTerms.asked world ops with
        | None -> ()
        | Some held ->
            let coin = ops |> List.choose (function ChangeGold(who, gold) -> Some(who, gold) | _ -> None)
            let away = coin |> List.sumBy (fun (who, gold) -> if List.contains who party && gold < 0 then -gold else 0)
            let home = coin |> List.sumBy (fun (who, gold) -> if List.contains who party && gold > 0 then gold else 0)
            let theirs = coin |> List.sumBy (fun (who, gold) -> if who = held.Giver.Id then gold else 0)

            if away > 0 || theirs > 0 then
                let gold = Evolve.pageEvents page |> List.choose (function GoldChanged(who, gold) -> Some $"{Id.character who} {gold}" | _ -> None) |> String.concat ", "
                printfn "%s | %s | away %d home %d giver %d | goal %A | log: %s | owes %b | %s" name turn.Where away home theirs (Set.toList (Text.sums held.Quest.Goal)) gold (held.Promise.IsSome) (one page.Input)

let handed =
    all |> List.filter (fun turn -> (QuestTerms.asked turn.Before (turn.Page.FirstOps |> Option.defaultValue turn.Page.Requested)).IsSome) |> List.length

printfn "%d answers hand a quest's thing to its giver" handed
