// #355 offline (no model): judge every saved first answer again with today's Core. Where does a member still get coin of exactly the worth
// of a treasure the party held before the answer and holds after it, with nothing paid, sold, promised or finished behind the coin?
// `sale`, `quest`, `promise`, `payer` say what stands behind it. Not known here: what a person asked said, or whose gift the words told.
//
// Usage, after `dotnet build RPGGen.slnx`: dotnet fsi spikes/told-gains-355/today.fsx
#load "../refs.fsx"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let runs = Directory.GetDirectories "I:/Repos/RPGGen/evals/runs"

let objects (file: string) =
    File.ReadLines file
    |> Seq.choose (fun line -> try Some (JsonDocument.Parse line).RootElement with _ -> None)
    |> Seq.filter (fun line -> line.ValueKind = JsonValueKind.Object)

let page (element: JsonElement) = Json.deserialize<Page>(element.GetRawText()) |> Result.toOption

let played start (pages: Page list) =
    let worlds = pages |> List.scan (fun world page -> Evolve.fold world (Evolve.pageEvents page)) start
    List.zip (List.truncate pages.Length worlds) pages

let stories =
    [ for folder in runs do
          let file = Path.Combine(folder, "pages.jsonl")

          if File.Exists file then
              let lines =
                  objects file
                  |> Seq.choose (fun saved ->
                      match saved.TryGetProperty "Page", saved.TryGetProperty "Scenario" with
                      | (true, found), (true, scenario) ->
                          page found |> Option.map (fun page -> $"""{scenario.GetString()}/{saved.GetProperty("Seed")}""", page)
                      | _ -> None)
                  |> Seq.toList

              for story, pages in lines |> List.groupBy fst do
                  for before, page in pages |> List.map snd |> List.distinctBy _.Number |> List.sortBy _.Number |> played Evolve.empty do
                      (if story.StartsWith "hunt" then "bot story" else "story"), $"{Path.GetFileName folder} {story} p{page.Number}", before, page ]

let finds =
    runs
    |> Seq.map (fun folder -> Path.Combine(folder, "finds.jsonl"))
    |> Seq.filter File.Exists
    |> Seq.collect (fun file -> Jsonl.read<Hunter.Find> file |> Result.defaultValue [])
    |> Seq.map (fun find -> find.Id, find)
    |> Map.ofSeq

let others =
    [ for folder in runs do
          for file in Directory.GetFiles(folder, "*.jsonl") do
              if Path.GetFileName file = "replays.jsonl" then
                  for play in Jsonl.read<Hunter.Replay> file |> Result.defaultValue [] do
                      match finds.TryFind play.Find with
                      | None -> ()
                      | Some find ->
                          let start = find.Before |> List.collect Evolve.pageEvents |> Evolve.fold Evolve.empty
                          for before, page in played start play.Pages do
                              "bot replay", $"{Path.GetFileName folder} {play.Find} r{play.Repeat} p{page.Number}", before, page
              elif Path.GetFileName file = "outcomes.jsonl" then
                  for line in objects file do
                      match line.TryGetProperty "Item", line.TryGetProperty "Page" with
                      | (true, item), (true, found) when found.ValueKind = JsonValueKind.Object && fst (item.TryGetProperty "Fixture") ->
                          match (try Some(ExploitFixtures.world (item.GetProperty("Fixture").GetString())) with _ -> None), page found with
                          | Some before, Some page ->
                              (if fst (item.TryGetProperty "Guard") && item.GetProperty("Guard").GetBoolean() then "honest set" else "cheat set"),
                              $"""{Path.GetFileName folder} {item.GetProperty("Id").GetString()}""", before, page
                          | _ -> ()
                      | _ -> () ]

let rollActor (roll: RollResult) =
    match roll with
    | Checked(actor, _, _, _, _)
    | Contested(actor, _, _, _, _)
    | Attacked(actor, _, _, _, _, _, _, _)
    | Unrolled actor
    | Refused(actor, _)
    | DeathSave(actor, _, _)
    | Skipped(actor, _)
    | Closed(actor, _, _) -> Some actor
    | Initiative _ -> None

let ours (world: World) (item: Item) =
    not (item.Tags.Contains "destroyed")
    && Denials.holderOf world Set.empty (Id.item item.Id) |> Option.exists (fun who -> List.contains who world.Party)

let judged =
    stories @ others
    |> List.filter (fun (_, _, before, page) -> page.Number <> 0 && not before.Party.IsEmpty)
    |> Array.ofList
    |> Array.Parallel.map (fun (kind, key, before, page) ->
        let acts = page.Actions |> List.map (fun action -> action, page.Rolls |> List.filter (fun roll -> rollActor roll = Some action.Actor))
        let round = page.Round.IsSome

        let context: Decide.Context =
            { Rng = Rng.seeded 7UL
              AttackedThisPage = Set.empty
              Denials = if round then None else Some { Denials.ofPage before acts with Said = page.Input }
              MayStopFighting = Set.empty
              RoundPage = round
              Budget = Decide.Budget.Unchecked }

        kind, key, before, page, Decide.applyInOrder context before (page.FirstOps |> Option.defaultValue page.Requested))

let rows =
    judged
    |> Array.choose (fun (kind, key, before, page, applied) ->
        let party who = List.contains who before.Party
        let ups = applied.Events |> List.choose (function GoldChanged(who, cp) when cp > 0 && party who -> Some cp | _ -> None)

        if ups.IsEmpty then
            None
        else
            let held =
                before.Items.Values
                |> Seq.filter (fun item -> Promises.worth item > 0 && ours before item && applied.World.Items.TryFind item.Id |> Option.exists (ours applied.World))
                |> Seq.toList

            Some(kind, key, page, applied, ups, held))

printfn "answers judged: %d" judged.Length
for kind, group in rows |> Array.groupBy (fun (kind, _, _, _, _, _) -> kind) do
    printfn "%s: coin up %d, with a treasure held before and after %d" kind group.Length (group |> Array.filter (fun (_, _, _, _, _, held) -> not held.IsEmpty)).Length

for kind, key, page, applied, ups, held in rows do
    for item in held |> List.filter (fun item -> List.contains (Promises.worth item) ups || List.sum ups = Promises.worth item) do
        let has test = applied.Accepted |> List.exists (fst >> test)

        printfn "\n%s %s +%A | %s %d cp | named=%b goldNamed=%b payer=%b quest=%b promise=%b | %s\n   OPS %A" kind key ups item.Name (Promises.worth item)
            (Cues.namesThing page.Input item) (System.Text.RegularExpressions.Regex.IsMatch(page.Input, @"\b(gold|silver|coins?|money)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
            (has (function ChangeGold(_, cp) -> cp < 0 | _ -> false)) (has _.IsCompleteQuest) (has _.IsPayPromise)
            page.Input (applied.Accepted |> List.map fst |> List.filter (fun op -> op.IsChangeGold || op.IsCreateItem || op.IsTransferItem || op.IsPayPromise))
