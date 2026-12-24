/// #284, offline: what else the answers hold whose taking the rule drops. Counts only.
#load "rule.fsx"
open RPGGen.Core
open Rule
let party (turn: Pages.Turn) who = List.contains who turn.Before.Party
let rows = takings |> List.filter (fun (_, _, _, named) -> not named)
let count title test = printfn "FLAG %s %d" title (rows |> List.filter test |> List.length)
count "round page" (fun (turn, _, _, _) -> turn.Page.Rolls |> List.exists _.IsAttacked)
count "a member gains coin" (fun (turn, _, _, _) -> turn.Accepted |> List.exists (function ChangeGold(who, cp) when cp > 0 -> party turn who | _ -> false))
count "a member pays coin" (fun (turn, _, _, _) -> turn.Accepted |> List.exists (function ChangeGold(who, cp) when cp < 0 -> party turn who | _ -> false))
count "a member gets a thing" (fun (turn, _, _, _) -> turn.Accepted |> List.exists (function
    | TransferItem(_, Destination toward) -> party turn (CharacterId toward)
    | CreateItem spec -> let (Destination toward) = spec.Destination in party turn (CharacterId toward)
    | _ -> false))
count "destroyed" (fun (_, _, op, _) -> op.IsDestroyItem)
count "to a person" (fun (turn, _, op, _) -> match op with TransferItem(_, Destination toward) -> turn.Before.Characters.ContainsKey(CharacterId toward) | _ -> false)
count "into a thing" (fun (turn, _, op, _) -> match op with TransferItem(_, Destination toward) -> turn.Before.Items.ContainsKey(ItemId toward) | _ -> false)
