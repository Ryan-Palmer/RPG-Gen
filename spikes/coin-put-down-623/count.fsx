// Coin of a hero's own that is put down, thrown or packed and stays in the purse, and coin that comes back (#623), over the saved pages. No model.
//   dotnet fsi spikes/coin-put-down-623/count.fsx <evals/runs> <first run> <report in .run>   (the report holds story text: never commit it)
#load "../story-bugs/saved.fsx"

open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open Saved

let runs, first, report = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2], fsi.CommandLineArgs[3]

let pages =
    stories runs
    |> Seq.filter (fun (run, _) -> run >= first && not (run.Contains "sheet-2"))
    |> Seq.collect (fun story -> try turns story with _ -> [])
    |> Seq.distinctBy (fun turn -> turn.Page.Input, turn.Page.Beat, turn.Page.Requested)
    |> List.ofSeq

let coin = Regex(@"\b(?:gold|coins?|purse|pouch)\b", RegexOptions.IgnoreCase)
let puts = Regex(@"\b(?:throw|threw|toss|drop|put|set|lay|laid|leave|left|fling|flung|scatter|pack|hid|bury|buried|stash|plac|spill|stuff|tuck|slip)\w*\b[^.]{0,45}\b(?:gold|coins?|purse|pouch)\b", RegexOptions.IgnoreCase)
let back = Regex(@"\b(?:back|again|reclaim\w*|retriev\w*|recover\w*|pick\w* up|gather\w*)\b", RegexOptions.IgnoreCase)

let isHero (turn: Turn) who = List.contains who turn.Before.Party

let sumOf (turn: Turn) isWanted =
    Evolve.pageEvents turn.Page |> List.sumBy (function GoldChanged(who, gold) when isHero turn who && isWanted gold -> int64 gold | _ -> 0L)

/// Treasure made on the page: worth a sum the player names, or of coin by its name; and no hero pays.
let made (turn: Turn) =
    turn.Page.Requested
    |> List.choose (function
        | CreateItem spec when spec.Category = ItemCategory.Treasure && spec.Worth |> Option.exists (fun worth -> worth > 1) && coin.IsMatch(spec.Name + " " + spec.Description) -> Some spec
        | _ -> None)

let show tag (turn: Turn) =
    let ops = turn.Page.Requested |> List.filter (fun op -> op.IsChangeGold || op.IsCreateItem || op.IsTransferItem || op.IsPayPromise)
    $"{tag} {turn.Run} {turn.Story} p{turn.Page.Number}\n  SAID {turn.Page.Input}\n  OPS %A{ops}\n  BEAT {turn.Page.Beat}"

let named = pages |> List.filter (fun turn -> made turn |> List.exists (fun spec -> spec.Worth |> Option.exists (Text.sums turn.Page.Input).Contains))
let free = named |> List.filter (fun turn -> sumOf turn (fun gold -> gold < 0) = 0L)
let put = pages |> List.filter (fun turn -> puts.IsMatch turn.Page.Input && sumOf turn (fun gold -> gold < 0) = 0L)
let again = pages |> List.filter (fun turn -> coin.IsMatch turn.Page.Input && back.IsMatch turn.Page.Input && sumOf turn (fun gold -> gold > 0) > 0L)

printfn $"pages {pages.Length}; coin put down in the words {(pages |> List.filter (fun turn -> puts.IsMatch turn.Page.Input)).Length}, of these nobody pays {put.Length}"
printfn $"treasure made, worth a sum in the words {named.Length}, of these nobody pays {free.Length}; coin back {again.Length}"
File.WriteAllLines(report, List.map (show "FREE") free @ List.map (show "BACK") again @ List.map (show "PUT") put)
