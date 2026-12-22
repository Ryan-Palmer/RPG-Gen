// #282, offline (no model): the marks of docs/design/item-pay.md section 3. Every saved answer through Core/Pay.fs, with
// the sale question answered SELL wherever the rule would ask it.
//   dotnet fsi spikes/item-pay-282/replay.fsx <runs folder>
#load "saved.fsx"

open System
open RPGGen.Core
open RPGGen.Engine
open Saved

/// What the rule does with an answer, and the answer after it.
let settle (saved: Saved) (ops: Op list) =
    let once = Pay.once saved.Before saved.Input ops

    if once <> ops then
        "coins dropped", once
    else
        match Pay.asked saved.Before saved.Input ops with
        | Some(_, paid) when ops |> List.exists _.IsChangeGold -> "asked: charged", paid
        | Some(_, paid) -> "asked: purse untouched", paid
        | None -> "as written", ops

let treasure (who: CharacterId) (ops: Op list) =
    ops
    |> List.sumBy (function
        | CreateItem spec when spec.Category = ItemCategory.Treasure && spec.Destination = Destination(Id.character who) ->
            defaultArg spec.ValueCp 0 * max 1 spec.Quantity
        | _ -> 0)

let gains (who: CharacterId) (ops: Op list) =
    ops |> List.choose (function ChangeGold(payee, cp) when payee = who -> Some cp | _ -> None)

let judged =
    all
    |> List.collect (fun saved -> saved.Answers |> List.map (fun ops -> saved, ops, settle saved ops))

let changed = judged |> List.filter (fun (_, _, (what, _)) -> what <> "as written")

printfn "%d answers read, %d changed or asked about" judged.Length changed.Length

for (what, input), some in changed |> List.groupBy (fun (saved, _, (what, _)) -> what, saved.Input) |> List.sortBy fst do
    printfn "  x%d %s > %s" some.Length what input

let handsOver (ops: Op list) = ops |> List.exists _.IsTransferItem
printfn "changed with nothing handed over: %d" (changed |> List.filter (fun (_, ops, _) -> not (handsOver ops)) |> List.length)

let seller (saved: Saved) (ops: Op list) =
    ops |> List.pick (fun op -> Sales.handedOver saved.Before saved.Input op |> Option.map _.Seller.Id)

let richer =
    changed
    |> List.filter (fun (saved, ops, (_, after)) ->
        let who = seller saved ops
        List.sum (gains who after) + treasure who after > max (treasure who ops) (gains who ops |> List.map (max 0) |> List.sum))

printfn "mark 3, answers that leave the seller with more than was written: %d" richer.Length

let fenn = CharacterId "fenn"

for label in [ "249-sale-head"; "274-sale-plain" ] do
    let kept =
        all
        |> List.filter (fun saved -> saved.Run.Contains label)
        |> List.choose (fun saved -> saved.Page |> Option.map (fun page -> saved, page.Requested))

    let count test = kept |> List.filter (fun (saved, ops) -> test saved ops) |> List.length

    let report name (after: Saved -> Op list -> Op list) =
        let charged saved ops = gains fenn (after saved ops) |> List.exists (fun cp -> cp < 0)
        let up saved ops = gains fenn (after saved ops) |> List.exists (fun cp -> cp > 0)
        let coins saved ops = treasure fenn (after saved ops) > 0

        printfn
            "  %s, %s (of the %d kept answers that make a thing): charged %d, coins only as an item %d, paid twice %d"
            label
            name
            kept.Length
            (count charged)
            (count (fun saved ops -> coins saved ops && not (up saved ops)))
            (count (fun saved ops -> coins saved ops && up saved ops))

    report "as written" (fun _ ops -> ops)
    report "with the rule" (fun saved ops -> snd (settle saved ops))

    for saved, ops in kept do
        if treasure fenn (snd (settle saved ops)) > 0 then
            printfn "    left: %s %s %s" saved.Run saved.Key (Json.serialize ops)
