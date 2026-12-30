// #605, offline (no model): the saved pages on which a lost roll would now be told what still stands (PlainDeal.kept). Mechanics sheets are left out.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/still-stands-605/count.fsx <folder of runs> <rows.tsv, ignored>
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



let rows =
    [ for run, story, before, page in all do
          if page.Round.IsNone then
              let played =
                  page.Actions
                  |> List.map (fun action ->
                      action,
                      page.Rolls |> List.filter (function
                          | Checked(who, _, _, _, _)
                          | Contested(who, _, _, _, _) -> who = action.Actor
                          | _ -> false))
              for stands in PlainDeal.kept before page.Input played do
                  let kind, what =
                      match stands with
                      | PlainDeal.ForSale(who, wares) -> "for sale", $"{who}: {wares}"
                      | PlainDeal.Due(who, owed) -> "due", $"{who}: {owed}"
                      | PlainDeal.Yielded foes -> "beaten", $"{foes |> List.map (fun (_, name, _) -> name)}"
                  kind, $"{kind}\t{what}\t{run} {story} p{page.Number}\t{page.Input}\t{page.Beat}" ]
    |> List.distinctBy (fun (_, row) -> let parts = row.Split (char 9) in parts[0], parts[3])

for kind, count in rows |> List.countBy fst do
    printfn $"{kind}: {count}"

File.WriteAllLines(fsi.CommandLineArgs[2], rows |> List.map (fun (_, row) -> row.Replace("\n", " ")))
