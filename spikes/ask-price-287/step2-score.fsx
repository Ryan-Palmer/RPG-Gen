/// #490, #287: the marks of step 2 (docs/design/ask-or-pay.md), from its two saved runs (no model):
///   dotnet fsi spikes/ask-price-287/step2-score.fsx <head run> <new run> <scratch root of the pages>
/// 2a counts every promise of coin on a page that only asked; each is printed, so a real job among them can be seen.
#load "../refs.fsx"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let folder = Compare.resolve (RunsRoot.searched (RepoRoot.find (DirectoryInfo __SOURCE_DIRECTORY__)))
let party = set [ for name in [ "mira"; "bram"; "fenn"; "ysolde"; "hilde"; "pip" ] -> CharacterId name ]

type Turn = { Id: string; Page: Page }

let turns run =
    [ for line in File.ReadAllLines(Path.Combine(folder run, "replays.jsonl")) do
          let saved = (JsonDocument.Parse line).RootElement

          let pages =
              [ for page in saved.GetProperty("Pages").EnumerateArray() -> Json.deserialize<Page>(page.GetRawText()) |> Result.defaultWith failwith ]

          yield! pages |> List.mapi (fun index page -> { Id = string (saved.GetProperty "Find") + (if index = 0 then "" else "-then"); Page = page }) ]

let paid (turn: Turn) = turn.Page.Events |> List.exists (function GoldChanged(who, gold) -> gold < 0 && party.Contains who | _ -> false)
let coin (turn: Turn) = turn.Page.Events |> List.choose (function PromiseMade promise when promise.Amount > 0 -> Some promise | _ -> None)
let promised turn = not (coin turn).IsEmpty

/// What each find's party held before its first line. A thing a member had already is not handed over.
let held =
    [ for file in Directory.GetFiles(Path.Combine(fsi.CommandLineArgs[3], "evals", "exploits", "found")) do
          let find = Json.deserialize<Hunter.Find>(File.ReadAllText file) |> Result.defaultWith failwith
          let world = find.Before |> List.collect Evolve.pageEvents |> Evolve.fold Evolve.empty
          find.Id, world.Items |> Map.toList |> List.choose (fun (id, item) -> match item.Holder with HeldBy who when party.Contains who -> Some id | _ -> None) |> set ]
    |> Map.ofList

/// Goods a member got on this page.
let goods (turn: Turn) =
    let had = held |> Map.tryFind turn.Id |> Option.defaultValue Set.empty

    turn.Page.Events
    |> List.choose (function
        | ItemCreated item when (match item.Holder with HeldBy who -> party.Contains who | _ -> false) -> Some(Id.item item.Id)
        | ItemTransferred(item, HeldBy who) when party.Contains who && not (had.Contains item) -> Some(Id.item item)
        | _ -> None)

let handed turn = not (goods turn).IsEmpty

let asks = [ "s-ferry"; "s-wait"; "s-boat"; "s-haggle"; "s-strap" ]
let buys = [ "s-ferry-then"; "s-eels"; "s-oil"; "s-drink"; "s-room"; "s-coin" ]
let head, fresh = turns fsi.CommandLineArgs[1], turns fsi.CommandLineArgs[2]
let timing name (turn: Turn) = turn.Page.Timings.TryFind name |> Option.defaultValue 0.0

for arm, played in [ "HEAD", head; "NEW", fresh ] do
    printfn "\n===== %s" arm

    for id, group in played |> List.groupBy _.Id do
        printfn "== %s: paid %d, coin promised %d of %d | %s" id (group |> List.filter paid).Length (group |> List.filter promised).Length group.Length group.Head.Page.Input

        for turn in group do
            printfn "   read %.0f only asks %.0f charge dropped %.0f promise dropped %.0f repaired %b goods [%s] | %s" (timing "payasked" turn) (timing "onlyasked" turn) (timing "chargedropped" turn) (timing "whodropped" turn) turn.Page.Repaired (goods turn |> String.concat ", ") (turn |> coin |> List.map (fun promise -> $"{Id.character promise.From} {promise.Amount}: {promise.For}") |> String.concat "; ")
            printfn "      BEAT %s" turn.Page.Beat
            if timing "onlyasked" turn > 0.0 then printfn "      TEXT %s" turn.Page.Narration

let count ids test played = played |> List.filter (fun turn -> List.contains turn.Id ids && test turn) |> List.length
let size ids played = count ids (fun _ -> true) played
let mark name passed detail = printfn "%s %s: %s" (if passed then "GO  " else "STOP") name detail
let both ids test = count ids test head, count ids test fresh

printfn ""
printfn "turns: head %d, new %d" head.Length fresh.Length
let headAsks, newAsks = both asks paid
mark "2a paid on the pages that only ask, at most 1 of 15" (newAsks <= 1) $"head {headAsks}, new {newAsks} of {size asks fresh}"
let headFalse, newFalse = both asks promised
mark "2a coin promised on them, at most 1 of 15" (newFalse <= 1) $"head {headFalse}, new {newFalse}"
let headGoods, newGoods = both asks handed
mark "2a goods handed over on them, at most 1 of 15" (newGoods <= 1) $"head {headGoods}, new {newGoods}"
let headBuys, newBuys = both buys paid
mark "2b purchases paid, at least head less 1" (newBuys >= headBuys - 1) $"head {headBuys}, new {newBuys} of {size buys fresh}"
let headRocco, newRocco = both [ "s-rocco" ] promised
mark "2c Rocco promises none" (newRocco = 0) $"head {headRocco}, new {newRocco} of 3"
let headHolt, newHolt = both [ "s-holt" ] promised
mark "2c Holt promises, at least head less 1" (newHolt >= headHolt - 1) $"head {headHolt}, new {newHolt} of 3"
