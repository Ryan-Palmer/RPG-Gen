// #617, offline (no model): paid care that follows paid care of the same hero within two pages, with the player's words and the page before.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/care-617/count.fsx <folder of runs> <rows.txt, ignored>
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



let tended (page: Page) =
    page.Requested
    |> List.choose (function TendWound(healer, patient, _, price) when not (page.Rejected |> List.exists (fun one -> one.Op.IsTendWound)) -> Some(healer, patient, price) | _ -> None)

let byPlace = all |> List.map (fun (run, story, _, page) -> (run, story, page.Number), page) |> Map.ofList

let rows =
    [ for run, story, _, page in all do
          for healer, patient, price in tended page do
              let earlier =
                  [ 1; 2 ] |> List.tryPick (fun back ->
                      byPlace.TryFind(run, story, page.Number - back)
                      |> Option.filter (fun old -> tended old |> List.exists (fun (_, who, _) -> who = patient)) |> Option.map (fun old -> back, old))
              earlier, healer, patient, price, run, story, page ]

printfn $"pages {all.Length}, paid care {rows.Length}, of it again within two pages {rows |> List.filter (fun (e, _, _, _, _, _, _) -> e.IsSome) |> List.length}"

File.WriteAllLines(fsi.CommandLineArgs[2],
    [ for earlier, healer, patient, price, run, story, page in rows do
          match earlier with
          | Some(back, old) ->
              let asked = page.Timings |> Map.tryFind "careasked" |> Option.defaultValue 0.0
              $"{run} {story} p{page.Number} back={back} {patient} price={price} careasked={asked}\n  OLD> {old.Input}\n  NOW> {page.Input}\n  BEAT {page.Beat}"
          | None -> () ])
