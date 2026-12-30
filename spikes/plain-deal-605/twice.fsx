// #606 and #607, offline (no model): a member whom one page heals twice; an armed hero who strikes with the fist in a round though no weapon was
// written for the blow; and a thing that a standing foe holds, handed to a hero in a fight. Mechanics sheets are left out.
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/plain-deal-605/twice.fsx <folder of runs> <rows.tsv, ignored>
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



let healed (page: Page) who =
    page.Events |> List.filter (function Healed(one, _, _) -> one = who | _ -> false) |> List.length

let rows =
    [ for run, story, before, page in all do
          let row kind what = kind, $"{kind}\t{what}\t{run} {story} p{page.Number}\t{page.Input}\t{page.Beat}"
          let refused op = page.Rejected |> List.exists (fun one -> one.Op = op)
          let ops = page.Requested |> List.filter (refused >> not)

          for op in ops do
              match op with
              | Heal(who, reason, size) when List.contains who before.Party && healed page who > 1 ->
                  let tended = ops |> List.exists (function TendWound(_, patient, _, _) -> patient = who | _ -> false)
                  let acts = page.Actions |> List.map (fun action -> string action.Kind) |> String.concat " / "
                  let act = acts.Replace("\n", " ")
                  let kind = if tended then "care" elif page.Actions |> List.exists _.Kind.IsUseFeature then "feature" elif page.Actions |> List.exists _.Kind.IsTakeRest then "rest" elif page.Actions |> List.exists _.Kind.IsCast then "cast" else "other"
                  row $"twice, {kind}" $"{Id.character who}: {reason} ({size})"
              | TransferItem(item, Destination toward) when page.Round.IsSome && List.contains (CharacterId toward) before.Party ->
                  match before.Items.TryFind item with
                  | Some { Holder = HeldBy foe; Name = name } when
                      not (List.contains foe before.Party)
                      && before.Characters.TryFind foe |> Option.exists (fun foe -> foe.Attitude = Hostile && foe.Life = Alive)
                      ->
                      let wonOne =
                          page.Rolls |> List.exists (function
                              | Contested(who, _, _, _, true)
                              | Checked(who, _, _, _, true) -> List.contains who before.Party
                              | _ -> false)
                      let fell = (Evolve.fold before page.Events).Characters[foe].Life <> Alive
                      row $"foe's thing, won roll {wonOne}, fell this round {fell}" $"{name} of {Id.character foe}"
                  | _ -> ()
              | _ -> ()

          if page.Round.IsSome then
              for action in page.Actions do
                  match action.Kind with
                  | Attack(target, None) when List.contains action.Actor before.Party ->
                      let hero = before.Characters[action.Actor]
                      let armed = before.Items.Values |> Seq.exists (fun item -> item.Holder = HeldBy hero.Id && item.Kind.IsWeapon)
                      if armed && hero.Class.IsSome then row "fist" $"{hero.Name}: {action.Intent}"
                  | _ -> () ]
    |> List.distinctBy (fun (kind, row) -> let parts = row.Split '\t' in kind, parts[1], parts[3])

for kind, count in rows |> List.countBy fst do
    printfn $"{kind}\t{count}"

File.WriteAllLines(fsi.CommandLineArgs[2], rows |> List.map snd)
