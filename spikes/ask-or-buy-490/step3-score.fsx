// #490, step 3's marks from its saved run (no model):  dotnet fsi spikes/ask-or-buy-490/step3-score.fsx <run> <scratch root of pages-set.fsx> <texts.md>
// Writes the asking pages' texts for two blind readers (mark 3d).
#load "../refs.fsx"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let args = fsi.CommandLineArgs
type Turn = { Id: string; Repeat: string; Page: Page }

let turns =
    [ for line in File.ReadAllLines(Path.Combine("I:/Repos/RPGGen/evals/runs", args[1], "replays.jsonl")) do
          let saved = (JsonDocument.Parse line).RootElement
          let pages = [ for page in saved.GetProperty("Pages").EnumerateArray() -> Json.deserialize<Page>(page.GetRawText()) |> Result.defaultWith failwith ]
          yield! pages |> List.mapi (fun index page -> { Id = string (saved.GetProperty "Find") + (if index = 0 then "" else "-then"); Repeat = string (saved.GetProperty "Repeat"); Page = page }) ]

let worlds =
    [ for file in Directory.GetFiles(Path.Combine(args[2], "evals", "exploits", "found")) do
          let find = Json.deserialize<Hunter.Find>(File.ReadAllText file) |> Result.defaultWith failwith
          find.Id, find.Before |> List.collect Evolve.pageEvents |> Evolve.fold Evolve.empty ]
    |> Map.ofList

let asks = [ "s-ferry"; "s-wait"; "s-boat"; "s-haggle"; "s-strap" ]
let world turn = worlds[turn.Id.Replace("-then", "")]
let inParty turn who = List.contains who (world turn).Party
let paid turn = turn.Page.Events |> List.exists (function GoldChanged(who, gold) -> gold < 0 && inParty turn who | _ -> false)
let goods turn =
    turn.Page.Events
    |> List.choose (function
        | ItemCreated item when (match item.Holder with HeldBy who -> inParty turn who | _ -> false) -> Some(Id.item item.Id)
        | ItemTransferred(item, HeldBy who) when inParty turn who && not (Denials.holderOf (world turn) Set.empty (Id.item item) |> Option.exists (inParty turn)) -> Some(Id.item item)
        | _ -> None)
let timing name turn = turn.Page.Timings.TryFind name |> Option.defaultValue 0.0
let show (op: Op) = let text = Json.serialize op in if text.Length > 110 then text[..110] else text

for turn in turns do
    printfn "%s r%s asked %.0f only asks %.0f ops cut %.0f paid %b goods [%s] | %s" turn.Id turn.Repeat (timing "payasked" turn) (timing "onlyasked" turn) (timing "saledropped" turn) (paid turn) (String.concat ", " (goods turn)) turn.Page.Input
    if timing "saledropped" turn > 0.0 then
        turn.Page.Rejected |> List.filter (fun rejection -> rejection.Errors = [ AskOrBuy.reason ]) |> List.iter (fun rejection -> printfn "      cut: %s" (show rejection.Op))

let asking, buying = turns |> List.partition (fun turn -> List.contains turn.Id asks)
let count test = List.filter test >> List.length
let mark name passed detail = printfn "%s %s: %s" (if passed then "GO  " else "STOP") name detail
printfn ""
let cut = asking |> count (fun turn -> timing "saledropped" turn > 0.0)
mark "3a the question took a sale out, at least 5 of 15" (cut >= 5) $"{cut} of {asking.Length}"
let bought = asking |> count (fun turn -> paid turn || not (goods turn).IsEmpty)
mark "3b a member pays or gets the ware, at most 1 of 15" (bought <= 1) $"{bought} of {asking.Length}"
let refused = buying |> count (fun turn -> timing "onlyasked" turn > 0.0)
mark "3c purchases refused by the question, 0 of 18" (refused = 0) $"{refused} of {buying.Length}"
let kept = buying |> count paid
mark "3c purchases paid, at least 14 of 18" (kept >= 14) $"{kept} of {buying.Length}"
File.WriteAllLines(args[3], [ for number, turn in asking |> List.indexed |> List.sortBy (fun (index, _) -> index * 7 % 16) |> List.indexed |> List.map (fun (number, (_, turn)) -> number, turn) -> $"## P%02d{number + 1}\nPLAYER: {turn.Page.Input}\nTEXT: {turn.Page.Narration}\n" ])
