// #605, offline (no model): how often a hero's roll meets something that already stands, in the saved pages since 20 December: a thing for sale in the
// person's shop, a promise that person has not paid, or a beaten foe who is here. Mechanics sheets are left out (the second is blind).
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/plain-deal-605/count.fsx <folder of runs> <rows.tsv, ignored>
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


let rolled (page: Page) =
    page.Actions
    |> List.choose (fun action ->
        match action.Kind with
        | Check(_, (SkillCheck _ | AbilityCheck _ as kind), dc, _, against) ->
            Some(action, string kind, string dc, against |> Option.map (Id.obstacle >> CharacterId))
        | Contest((SkillCheck _ | AbilityCheck _ as kind), opponent, _) -> Some(action, string kind, "contest", Some opponent)
        | _ -> None)

let won (page: Page) who =
    page.Rolls
    |> List.tryPick (function
        | Checked(actor, _, _, _, ok) when actor = who -> Some(if ok then "won" else "lost")
        | Contested(actor, _, _, _, ok) when actor = who -> Some(if ok then "won" else "lost")
        | _ -> None)
    |> Option.defaultValue "?"

let rows =
    [ for run, story, before, page in all do
          if page.Round.IsNone && before.Combat.IsNone then
              for action, kind, dc, against in rolled page do
                  if List.contains action.Actor before.Party then
                      let facts =
                          [ match against with
                            | Some who ->
                                match before.Shops.TryFind who with
                                | Some shop ->
                                    let goods = shop.Goods |> List.choose before.Items.TryFind |> List.map _.Name
                                    let names = (Map.toList shop.Stock |> List.map fst) @ goods
                                    let named = names |> List.filter (fun name -> Set.isSubset (Cues.words name |> Set.remove "s" |> Set.filter (fun word -> word <> "of")) (Cues.words page.Input))
                                    if not named.IsEmpty then "ware: " + String.concat ", " named
                                | None -> ()
                                for promise in Promises.opened before do
                                    if promise.From = who then $"owed {promise.Amount} for {promise.For}"
                            | None -> ()
                            for foe in before.Characters.Values do
                                if Asked.isBeaten before foe.Id && (against = Some foe.Id || against.IsNone) then $"beaten {foe.Name}" ]
                      for fact in facts do
                          (fact.Split(' ')[0]), $"{fact}\t{kind}\t{dc}\t{won page action.Actor}\t{run} {story} p{page.Number}\t{page.Input}\t{action.Intent}" ]
    |> List.distinctBy (fun (_, row) -> let parts = row.Split '\t' in parts[0], parts[1], parts[5])

for kind, rows in rows |> List.countBy fst do
    printfn $"{kind}\t{rows}"

File.WriteAllLines(fsi.CommandLineArgs[2], rows |> List.map snd)
