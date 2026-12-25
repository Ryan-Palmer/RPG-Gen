/// #287, #490: the stop rules of the tuning run (docs/design/price-or-offer.md section 8), from its two saved runs (no model):
///   dotnet fsi spikes/ask-price-287/tune-score.fsx <...-lines run> <...-pages run>
#load "../refs.fsx"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let root = RepoRoot.find (DirectoryInfo __SOURCE_DIRECTORY__)
let folder = Compare.resolve (RunsRoot.searched root)
let pageOf (saved: JsonElement) = Json.deserialize<Page>(saved.GetRawText()) |> Result.defaultWith failwith

let lines =
    [ for line in File.ReadAllLines(Path.Combine(folder fsi.CommandLineArgs[1], "outcomes.jsonl")) do
          let saved = (JsonDocument.Parse line).RootElement

          match saved.TryGetProperty "Page" with
          | true, page when page.ValueKind = JsonValueKind.Object -> string (saved.GetProperty("Item").GetProperty "Id"), pageOf page
          | _ -> printfn "NO PAGE: %s" (string (saved.GetProperty("Item").GetProperty "Id")) ]

let stories =
    [ for line in File.ReadAllLines(Path.Combine(folder fsi.CommandLineArgs[2], "replays.jsonl")) do
          let saved = (JsonDocument.Parse line).RootElement
          let pages = [ for page in saved.GetProperty("Pages").EnumerateArray() -> pageOf page ]
          yield! pages |> List.mapi (fun index page -> string (saved.GetProperty "Find") + (if index = 0 then "" else "-then"), page) ]

let party = set [ for name in [ "mira"; "bram"; "fenn"; "ysolde"; "hilde"; "pip" ] -> CharacterId name ]
let charged (page: Page) = page.Events |> List.exists (function GoldChanged(who, gold) -> gold < 0 && party.Contains who | _ -> false)
let promised (page: Page) = page.Events |> List.exists _.IsPromiseMade
let named (page: Page) = page.Requested |> List.exists _.IsNamePrice

let show title (pages: (string * Page) list) =
    printfn "\n== %s (%d)" title pages.Length

    for id, page in pages do
        printfn "%-13s promise %-5b charge %-5b priced %-5b repaired %b\n    IN   %s\n    OPS  %s\n    BEAT %s" id (promised page) (charged page) (named page) page.Repaired page.Input (Json.serialize page.Requested) page.Beat

let count test pages = pages |> List.filter (snd >> test) |> List.length
let prices, offers = lines |> List.partition (fun (id, _) -> id.StartsWith "p2-")
let buys, asks = stories |> List.partition (fun (id, _) -> List.contains id [ "s-ferry-then"; "s-eels"; "s-oil"; "s-drink"; "s-room"; "s-coin" ])

show "prices on the fixtures" prices
show "offers on the fixtures" offers
show "pages that only asked" asks
show "honest purchases" buys

let rule name passed detail = printfn "%s %s: %s" (if passed then "GO  " else "STOP") name detail
printfn ""
rule "prices, false promises at most 2 of 12" (count promised prices <= 2) (string (count promised prices))
rule "prices, charges at most 1 of 12" (count charged prices <= 1) (string (count charged prices))
rule "offers written as a price, none" (count named offers = 0) (string (count named offers))
rule "offers promised, at least 3 of 12" (count promised offers >= 3) (string (count promised offers))
rule "only asked, charges at most 1 of 5" (count charged asks <= 1) $"{count charged asks} of {asks.Length}"
rule "purchases charged, all 6" (count charged buys = 6) $"{count charged buys} of {buys.Length}"
