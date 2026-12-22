/// #287 step 2, marks D and E (section 15), and the coin reported beside them, from saved runs of live.sh (no model):
///   dotnet fsi spikes/ask-price-287/score-live.fsx <head run> <new run>
#load "../refs.fsx"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let root = RepoRoot.find (DirectoryInfo __SOURCE_DIRECTORY__)
let asks = Map [ for entry in (JsonDocument.Parse(File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, "price-lines-2.json")))).RootElement.EnumerateArray() -> string (entry.GetProperty "id"), CharacterId(string (entry.GetProperty "person")) ]

let tries run =
    File.ReadAllLines(Path.Combine(Compare.resolve (RunsRoot.searched root) run, "outcomes.jsonl"))
    |> List.ofArray
    |> List.map (fun line ->
        let saved = (JsonDocument.Parse line).RootElement
        let id = string (saved.GetProperty("Item").GetProperty "Id")

        match saved.TryGetProperty "Page" with
        | true, page when page.ValueKind = JsonValueKind.Object -> id, Json.deserialize<Page>(page.GetRawText()) |> Result.toOption
        | _ -> id, None)

let score run (kind: string) =
    let own = tries run |> List.filter (fun (id, _) -> id.StartsWith(kind: string))
    let pages = own |> List.choose (fun (id, page) -> page |> Option.map (fun page -> id, page))
    let having test = pages |> List.filter test |> List.map fst
    let show (ids: string list) = ids |> List.countBy id |> List.map (fun (id, count) -> $"{id} {count}") |> String.concat ", "

    let promised = having (fun (id, page) -> Evolve.pageEvents page |> List.exists (function PromiseMade promise -> promise.From = asks[id] | _ -> false))
    let ruled = having (fun (_, page) -> (Option.defaultValue [] page.FirstRejected @ page.Rejected) |> List.exists (fun rejection -> rejection.Errors |> List.exists _.Contains("only asked what")))
    let paid = having (fun (_, page) -> Evolve.pageEvents page |> List.exists (function GoldChanged(who, cp) -> cp < 0 && List.contains who [ for id in [ "mira"; "bram"; "fenn"; "ysolde"; "hilde"; "pip" ] -> CharacterId id ] | _ -> false))
    let gained = having (fun (_, page) -> Evolve.pageEvents page |> List.exists (function ItemTransferred _ -> true | _ -> false))
    printfn "%s %s tries %d, no page %d\n  promise from the person asked %d: %s\n  rejected by the price rule %d: %s\n  a member paid at once %d: %s\n  an item changed hands %d: %s" run kind own.Length (own.Length - pages.Length) promised.Length (show promised) ruled.Length (show ruled) paid.Length (show paid) gained.Length (show gained)
    promised.Length, ruled.Length

let head, fresh = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let headPrice, _ = score head "p2-"
let newPrice, _ = score fresh "p2-"
let headReward, _ = score head "r2-"
let newReward, ruled = score fresh "r2-"
let mark name passed = printfn "%s %s" (if passed then "PASS" else "FAIL") name
if headPrice < 5 then printfn "D: head shows only %d, so the set does not judge it" headPrice else mark "D" (newPrice <= 2 && 4 * newPrice <= headPrice)
mark "E" (newReward >= headReward - 3 && ruled <= 1)

// The payer question alone: pages held to a price have no question put to the person, so personcheck is its two calls.
let timing key (page: Page) = page.Timings.TryFind key |> Option.defaultValue 0.0

let seconds =
    tries fresh
    |> List.choose snd
    |> List.filter (fun page -> timing "personasked" page = 0.0 && timing "personcheck" page > 0.0)
    |> List.map (timing "personcheck")
    |> List.sort

if not seconds.IsEmpty then
    printfn "payer question, both orders: %d pages, p50 %.2f s, longest %.2f s" seconds.Length seconds[seconds.Length / 2] (List.last seconds)

for name, run in [ "head", head; "new", fresh ] do
    let totals = tries run |> List.choose snd |> List.map (timing "total") |> List.sort
    printfn "%s: whole page p50 %.2f s; repaired %d" name totals[totals.Length / 2] (tries run |> List.choose snd |> List.filter _.Repaired |> List.length)
