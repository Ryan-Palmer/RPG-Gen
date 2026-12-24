// #457, before the honest set is opened: what each exemption would leave in, of the distinct unspoken handovers since 8 Dec. And #284's rule as it is.
//   dotnet fsi spikes/bread-sword-457/guards.fsx <runs folder> [<first day>]
#load "between.fsx"

open System.Text.RegularExpressions
open RPGGen.Core
open Between

let rows = untold |> List.distinctBy (fun found -> found.Page.Input, found.Page.Beat, found.Item.Id)
let since20 = rows |> List.filter (fun found -> found.Saved.Run >= "20261220")
let word pattern = Regex($@"\b(?:{pattern})\b", RegexOptions.IgnoreCase)

let show name (test: Handover -> bool) =
    let some = rows |> List.filter test
    printfn "GUARD %s: %d of %d (since 20 Dec %d of %d)" name some.Length rows.Length (since20 |> List.filter test |> List.length) since20.Length
    if some.Length <= 12 then for found in some do printfn "GUARD    %s %s | %s" found.Saved.Key found.Item.Name found.Page.Input

let kept (found: Handover) =
    let ops = found.Page.Requested
    ops, ops |> List.choose (function ChangeGold(who, cp) -> Some(who, cp) | _ -> None)

show "it/this/that/these/those/them/mine/yours/thing in the player's words" (fun found -> (word "it|this|that|these|those|them|mine|yours|things?|stuff").IsMatch found.Page.Input)
show "it/this/that/these/those/mine/yours/thing" (fun found -> (word "it|this|that|these|those|mine|yours|things?|stuff").IsMatch found.Page.Input)
show "mine/yours/thing/this/these/those" (fun found -> (word "this|these|those|mine|yours|things?|stuff").IsMatch found.Page.Input)
show "treasure" _.Item.Kind.IsTreasure
show "the giver is dead" _.Giver.Life.IsDead
show "a trade between the two" (fun found -> let _, coin = kept found in coin |> List.exists (fun (who, cp) -> who = found.Giver.Id && cp > 0) && coin |> List.exists (fun (who, cp) -> who = found.Taker.Id && cp < 0))
show "coin to any member" (fun found -> let _, coin = kept found in coin |> List.exists (fun (who, cp) -> cp > 0 && List.contains who found.Saved.Before.Party))
show "coin moves, or a promise is paid" (fun found -> let ops, coin = kept found in not coin.IsEmpty || ops |> List.exists _.IsPayPromise)
show "something is made for the taker" (fun found -> fst (kept found) |> List.exists (function CreateItem spec -> spec.Destination = Destination(Id.character found.Taker.Id) | _ -> false))
printfn "GUARD distinct player's lines %d (since 20 Dec %d)" (rows |> List.distinctBy _.Page.Input |> List.length) (since20 |> List.distinctBy _.Page.Input |> List.length)

let today = handovers |> List.sumBy (fun found -> LetGo.dropUntold found.Saved.Before found.Page.Input (texts found.Page).Tail found.Page.Requested |> snd |> List.filter (fun out -> match out.Op with TransferItem(id, _) -> id = found.Item.Id | _ -> false) |> List.length)
printfn "GUARD #284's rule as built drops %d of the %d handovers" today handovers.Length
printfn "GUARD story pages %d, single pages that move a thing %d" (pages |> List.filter (fun (saved, _) -> saved.Key.Contains " p") |> List.length) (pages |> List.filter (fun (saved, _) -> saved.Key.Contains " r") |> List.length)
