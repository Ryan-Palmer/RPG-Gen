// #618, offline (no model): a thing made from nothing that the player's words give away, lay down or put somewhere, though no hero has one.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/others-things-618/made.fsx <folder of runs>
#load "../refs.fsx"
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
let root = fsi.CommandLineArgs[1]
let page (e: JsonElement) = Json.deserialize<Page>(e.GetRawText()) |> Result.toOption
let stories run =
    let file = Path.Combine(run, "outcomes.jsonl")
    let file = if File.Exists file then file else Path.Combine(run, "pages.jsonl")
    if not (File.Exists file) then [] else
    File.ReadLines file |> Seq.choose (fun l -> try Some (JsonDocument.Parse l).RootElement with _ -> None) |> Seq.toList
    |> List.choose (fun s ->
        if s.ValueKind <> JsonValueKind.Object then None else
        match s.TryGetProperty "Page", s.TryGetProperty "Scenario", s.TryGetProperty "Seed" with
        | (true, f), (true, sc), (true, seed) when f.ValueKind = JsonValueKind.Object -> page f |> Option.map (fun p -> $"{sc}/{seed}", p)
        | _ -> None)
    |> List.groupBy fst
    |> List.collect (fun (k, ps) ->
        ps |> List.map snd |> List.sortBy _.Number
        |> List.mapFold (fun w p -> (Path.GetFileName run, k, w, p), Evolve.fold w (Evolve.pageEvents p)) Evolve.empty |> fst)
let all =
    Directory.GetDirectories root |> Array.filter (fun r -> Path.GetFileName r >= "20261220" && not ((Path.GetFileName r).Contains "sheet")) |> Array.toList
    |> List.collect (fun r -> try stories r with e -> [])
    |> List.distinctBy (fun (_, k, _, p) -> k, p.Number, p.Input, p.Beat)
printfn $"pages {all.Length}"



let gives = System.Text.RegularExpressions.Regex(@"\b(gives?|hands?|offers?|passes|lays?|leaves?|puts?|sets?|places?|tosses|throws?|drops?|lends?)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase)

for run, story, before, page in all do
    for op in page.Requested do
        match op with
        | CreateItem made when gives.IsMatch page.Input && not (page.Rejected |> List.exists (fun one -> one.Op = op)) ->
            let (Destination target) = made.Destination
            let toHero = before.Party |> List.contains (CharacterId target)
            let words = made.Name.Split(' ') |> Array.last
            let named = page.Input.Contains(words, System.StringComparison.OrdinalIgnoreCase)
            let isHeld =
                before.Items.Values
                |> Seq.exists (fun item ->
                    item.Name.Contains(words, System.StringComparison.OrdinalIgnoreCase)
                    && (match item.Holder with HeldBy who -> List.contains who before.Party | _ -> false))
            if named && not toHero && not isHeld then printfn "%s %s p%d | %s -> %s | %s" run story page.Number made.Name target page.Input
        | _ -> ()
