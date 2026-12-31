// #618, offline (no model): off a round, a thing that leaves somebody who is no hero, though the player's words name neither them nor the thing.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/others-things-618/count.fsx <folder of runs> <rows.txt, ignored>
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
              for op in page.Requested do
                  match op with
                  | TransferItem(id, Destination target) when not (page.Rejected |> List.exists (fun one -> one.Op = op)) ->
                      match before.Items.TryFind id with
                      | Some({ Holder = HeldBy holder } as item) when not (List.contains holder before.Party) && Id.character holder <> target ->
                          match before.Characters.TryFind holder with
                          | Some person ->
                              let isNamed = Cues.namesSomeone person.Name (Id.character holder) page.Input
                              let toward =
                                  if List.contains (CharacterId target) before.Party then "hero"
                                  elif before.Characters.ContainsKey(CharacterId target) then "other"
                                  else "place"
                              toward, isNamed, Cues.namesThing page.Input item, person, item, target, run, story, page
                          | None -> ()
                      | _ -> ()
                  | _ -> () ]

for key, count in rows |> List.countBy (fun (toward, person, thing, _, _, _, _, _, _) -> toward, person, thing) |> List.sort do
    printfn $"to, person named, thing named {key}: {count}"

File.WriteAllLines(fsi.CommandLineArgs[2],
    [ for toward, isPerson, isThing, person, item, target, run, story, page in rows do
          if toward = "other" || (toward = "hero" && not isPerson && not isThing) then
              $"{toward} | {person.Name} ({person.Attitude}, {person.Life}) loses {item.Name} to {target} | {run} {story} p{page.Number}\n  IN {page.Input}\n  BEAT {page.Beat}" ])
