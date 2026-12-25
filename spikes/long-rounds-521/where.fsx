// #521: where the words of a round page's beat go, by what each fighter did. No model.
// dotnet fsi where.fsx <run>[,<run>...] [<scenario prefix>] [show]
#load "../refs.fsx"
open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
let args = fsi.CommandLineArgs[1..]
let prefix = if args.Length > 1 then args[1] else "a-four"
let words (text: string) = (Pacing.words text).Length
let pages =
    [ for run in args[0].Split ',' do
        for line in File.ReadLines $"I:/Repos/RPGGen/evals/runs/{run}/pages.jsonl" do
            let saved = Json.deserialize<Scorecard.SavedPage> line |> Result.defaultWith failwith
            if saved.Page.Round.IsSome && saved.Scenario.StartsWith prefix then saved.Scenario, saved.Seed, saved.Page ]
/// What a fighter's turn was, from their order and its dice.
let kindOf (page: Page) (action: PlannedAction) =
    let hits = page.Rolls |> List.choose (function Attacked(who, _, _, _, _, hit, _, _) when who = action.Actor -> Some hit | _ -> None)
    match action.Kind with
    | _ when not hits.IsEmpty -> if List.exists id hits then "blow that hits" else "blow that misses"
    | Check _ | Contest _ -> "try"
    | Dodge _ | NoRoll _ -> "no dice at all"
    | _ -> "other"
/// The beat's sentences, each given to the fighter it names first, as long as the turns run on in order.
let shares (page: Page) =
    let sentences = Regex.Split(page.Beat, @"(?<=[.!?][""”]?)\s+") |> Array.toList
    let turns = page.Actions |> List.distinctBy _.Actor |> List.map (fun action -> (Id.character action.Actor).Split('-')[0], kindOf page action)
    let isLoss (s: string) = Regex.IsMatch(s, @"(is dead|has fallen, and lies unconscious|has given up and fights no more|has run from the fight and is gone)\.$")
    sentences
    |> List.mapFold (fun (current, left) sentence ->
        if isLoss sentence then ("a loss (code)", words sentence), (current, left)
        else
            let first = turns |> List.choose (fun (name, kind) -> let at = sentence.ToLowerInvariant().IndexOf name in if at >= 0 then Some(at, name, kind) else None) |> List.sort |> List.tryHead
            match first with
            | Some(_, name, kind) when List.contains name left -> (kind, words sentence), (kind, List.except [ name ] left)
            | _ -> (current, words sentence), (current, left)) ("other", turns |> List.map fst)
    |> fst
let average (items: float list) = if items.IsEmpty then 0.0 else List.average items
let n = float pages.Length
let turns = pages |> List.collect (fun (_, _, page) -> page.Actions |> List.distinctBy _.Actor |> List.map (kindOf page))
let shared = pages |> List.collect (fun (_, _, page) -> shares page)
printfn $"{pages.Length} pages; fighters a page {float turns.Length / n:F1}; beat {pages |> List.averageBy (fun (_, _, p) -> float (words p.Beat)):F0} words, page {pages |> List.averageBy (fun (_, _, p) -> float (words p.Narration)):F0}"
for kind in turns @ (shared |> List.map fst) |> List.distinct do
    let own = shared |> List.filter (fst >> (=) kind)
    printfn $"  {kind}: {float (turns |> List.filter ((=) kind) |> List.length) / n:F1} turns a page, {float (own |> List.sumBy snd) / n:F1} beat words a page"
/// The straight line through page words, by one count of each page.
let slope name (count: Page -> float) =
    let points = pages |> List.map (fun (_, _, page) -> count page, float (words page.Narration))
    let mx, my = average (List.map fst points), average (List.map snd points)
    let up, down = points |> List.sumBy (fun (x, y) -> (x - mx) * (y - my)), points |> List.sumBy (fun (x, _) -> (x - mx) ** 2.0)
    let across = points |> List.sumBy (fun (_, y) -> (y - my) ** 2.0)
    if down > 0.0 then printfn $"  page words by {name}: {up / down:F2} for each, r {up / sqrt (down * across):F2}"
slope "beat words" (fun p -> float (words p.Beat))
slope "fighters" (fun p -> p.Actions |> List.distinctBy _.Actor |> List.length |> float)
slope "turns without dice" (fun p -> p.Actions |> List.distinctBy _.Actor |> List.filter (kindOf p >> (=) "no dice at all") |> List.length |> float)
if args.Length > 2 then
    for scenario, seed, page in List.truncate 3 pages do
        printfn $"\n{scenario}/{seed} p{page.Number}"
        for action in page.Actions do printfn $"   {Id.character action.Actor}: {kindOf page action}"
        printfn "%A" (shares page)
