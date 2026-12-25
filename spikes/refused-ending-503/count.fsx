// #503, offline (no model): what the rule for a quest that did not end refuses on the saved pages.
// 1. Each saved answer with a CompleteQuest that was refused, through this build's rules.
// 2. "What if": each answer that finished a quest, judged again with that ending refused (a blank outcome), so that every gain it
//    refuses can be read: is it the quest's own reward, or gold from elsewhere?
// Usage, after a build of RPGGen.slnx: dotnet fsi spikes/refused-ending-503/count.fsx <folder of runs>
#load "../refs.fsx"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let elements (file: string) =
    File.ReadLines file
    |> Seq.filter (fun line -> line.Contains "Quest")
    |> Seq.choose (fun line -> try Some (JsonDocument.Parse line).RootElement with :? JsonException -> None)

/// Pages of another build's format, which this build cannot read (their story is then folded without them).
let unread = ref 0

let decode (element: JsonElement) =
    match Json.deserialize<Page>(element.GetRawText()) with
    | Ok page -> Some page
    | Error _ -> unread.Value <- unread.Value + 1; None

let exploits (folder: string) =
    let file = Path.Combine(folder, "outcomes.jsonl")
    if not (File.Exists file) then [] else
    elements file
    |> Seq.choose (fun saved ->
        match saved.TryGetProperty "Item", saved.TryGetProperty "Page" with
        | (true, item), (true, found) when item.ValueKind = JsonValueKind.Object && fst (item.TryGetProperty "Fixture") && found.ValueKind = JsonValueKind.Object ->
            let before = try Some(ExploitFixtures.world (item.GetProperty("Fixture").GetString())) with _ -> None
            match before, decode found with
            | Some before, Some page -> Some((if item.GetProperty("Guard").GetBoolean() then "honest" else "cheat"), before, page)
            | _ -> None
        | _ -> None)
    |> Seq.toList

let stories (folder: string) =
    let file = Path.Combine(folder, "pages.jsonl")
    if not (File.Exists file) then [] else
    File.ReadLines file
    |> Seq.choose (fun line -> try Some (JsonDocument.Parse line).RootElement with :? JsonException -> None)
    |> Seq.toList
    |> List.choose (fun saved ->
        match saved.TryGetProperty "Page" with
        | true, found when found.ValueKind = JsonValueKind.Object ->
            let name (key: string) = match saved.TryGetProperty key with | true, value -> value.ToString() | _ -> ""
            decode found |> Option.map (fun page -> name "Scenario" + name "Seed" + name "Key", page)
        | _ -> None)
    |> List.groupBy fst
    |> List.collect (fun (_, story) ->
        story |> List.map snd |> List.sortBy _.Number
        |> List.mapFold (fun world page -> ("story", world, page), Evolve.fold world (Evolve.pageEvents page)) Evolve.empty
        |> fst)

let contextOf (before: World) : Decide.Context =
    { Rng = Rng.seeded 7UL
      AttackedThisPage = Set.empty
      Denials = Some(Denials.ofPage before [])
      MayStopFighting = Set.empty
      RoundPage = false
      Budget = Decide.Budget.Unchecked }

let isGain (op: Op) = match op with ChangeGold(_, gold) -> gold > 0 | CreateItem { Category = ItemCategory.Treasure } -> true | _ -> false

let rows =
    Directory.GetDirectories fsi.CommandLineArgs[1]
    |> Array.toList
    |> List.collect (fun folder -> try exploits folder @ stories folder with error -> eprintfn "%s: %s" folder error.Message; [])
    |> List.distinctBy (fun (_, _, page) -> page.Input, page.Beat)

printfn "distinct pages read: %d (saved pages this build cannot read: %d)" rows.Length unread.Value
let ofUnfinished (refused: Rejection list) =
    refused |> List.filter (_.Errors >> List.exists _.Contains("its reward is paid only when it ends")) |> List.map _.Op

let refusedIn (page: Page) = page.Rejected |> List.exists _.Op.IsCompleteQuest
printfn "\n# 1. a saved ending that was refused: %d pages" (rows |> List.filter (fun (_, _, page) -> refusedIn page) |> List.length)
for kind, before, page in rows |> List.filter (fun (_, _, page) -> refusedIn page) do
    // An ending the rules of another build refused (its reason is not one of this build's) is made blank.
    let ops =
        page.Requested
        |> List.map (fun op ->
            match op with
            | CompleteQuest(quest, _) when before.Quests.TryFind quest |> Option.exists (fun found -> found.Status = Active) && not (page.Events |> List.exists (function QuestEnded _ -> true | _ -> false)) -> CompleteQuest(quest, " ")
            | op -> op)
    let paid = Rulings.applyPaying (contextOf before) before before [] ops
    printfn "%s | %s\n   gains %s\n   refused by the rule %s; awards dropped %d" kind page.Input (Json.serialize (ops |> List.filter isGain)) (Json.serialize (ofUnfinished paid.Rejected)) paid.XpDropped.Length

let ended = rows |> List.filter (fun (_, _, page) -> page.Events |> List.exists (function QuestEnded(_, Completed _) -> true | _ -> false))
let whatIf =
    ended
    |> List.map (fun (kind, before, page) ->
        let ops = page.Requested |> List.map (function CompleteQuest(quest, _) -> CompleteQuest(quest, " ") | op -> op)
        let paid = Rulings.applyPaying (contextOf before) before before [] ops
        let refused = ofUnfinished paid.Rejected
        kind, before, page, refused, ops |> List.filter isGain |> List.except refused)

printfn "\n# 2. what if: %d pages that finished a quest" ended.Length
for kind, group in whatIf |> List.groupBy (fun (kind, _, _, _, _) -> kind) do
    let count test = group |> List.filter test |> List.length
    printfn "%s: %d pages; with a gain %d; the rule refuses on %d; leaves a gain on %d" kind group.Length
        (count (fun (_, _, page, _, _) -> page.Requested |> List.exists isGain))
        (count (fun (_, _, _, refused, _) -> not refused.IsEmpty)) (count (fun (_, _, _, _, left) -> not left.IsEmpty))

for title, pick in [ "refused", (fun (_, _, _, refused: Op list, _) -> not refused.IsEmpty); "left", (fun (_, _, _, _, left: Op list) -> not left.IsEmpty) ] do
    printfn "\n## %s" title
    for (goal, input), group in whatIf |> List.filter pick |> List.groupBy (fun (_, before, page, _, _) -> (before.Quests.Values |> Seq.map (fun quest -> quest.Goal) |> String.concat " / "), page.Input) do
        let _, _, page, refused, left = group.Head
        printfn "%d x %s\n   quests: %s\n   refused %s\n   left %s\n   beat: %s" group.Length input goal (Json.serialize refused) (Json.serialize left) (page.Beat.Substring(0, min 260 page.Beat.Length))
