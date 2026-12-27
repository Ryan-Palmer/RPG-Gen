// #490: every saved page since 12 December on which a member pays or an outsider gains coin, with the world before it. No model.
// It writes page text, so its output is never committed.
//   dotnet fsi spikes/ask-or-buy-490/collect.fsx <out.jsonl>       (after dotnet build src/RPGGen.Eval)
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let out = fsi.CommandLineArgs |> Array.last
let runs = "I:/Repos/RPGGen/evals/runs"

let lines (file: string) =
    File.ReadLines file
    |> Seq.choose (fun line -> try Some (JsonDocument.Parse line).RootElement with :? JsonException -> None)
    |> Seq.filter (fun line -> line.ValueKind = JsonValueKind.Object)
    |> Seq.toList

let pageOf (element: JsonElement) = Json.deserialize<Page>(element.GetRawText()) |> Result.toOption

let text (name: string) (row: JsonElement) =
    match row.TryGetProperty name with
    | true, value -> value.ToString()
    | _ -> ""

type Story = { Key: string; Before: World; Pages: Page list }

let stories run file =
    lines file
    |> List.choose (fun row ->
        match row.TryGetProperty "Page" with
        | true, found when found.ValueKind = JsonValueKind.Object ->
            pageOf found |> Option.map (fun page -> $"""{text "Key" row}{text "Scenario" row}/{text "Seed" row}{text "Repeat" row}""", page)
        | _ -> None)
    |> List.groupBy fst
    |> List.map (fun (key, pages) ->
        { Key = $"{run} {key}"
          Before = Evolve.empty
          Pages = pages |> List.map snd |> List.distinctBy _.Number |> List.sortBy _.Number })

let exploits run file =
    lines file
    |> List.choose (fun row ->
        match row.TryGetProperty "Item", row.TryGetProperty "Page" with
        | (true, item), (true, found) when item.ValueKind = JsonValueKind.Object && found.ValueKind = JsonValueKind.Object && fst (item.TryGetProperty "Guard") ->
            match (try Some(ExploitFixtures.world (text "Fixture" item)) with _ -> None), pageOf found with
            | Some before, Some page ->
                let kind = if item.GetProperty("Guard").GetBoolean() then "honest" else "cheat"
                Some { Key = $"""{run} {kind} {text "Id" item} r{text "Repeat" row}"""; Before = before; Pages = [ page ] }
            | _ -> None
        | _ -> None)

/// The replays of story pages (#490's step 2, #287's step 3): the finds were in a scratch root, so the world before is not known.
let replays run file =
    lines file
    |> List.collect (fun row ->
        [ for page in row.GetProperty("Pages").EnumerateArray() do
              match pageOf page with
              | Some page -> { Key = $"""{run} replay {text "Find" row} r{text "Repeat" row}"""; Before = Evolve.empty; Pages = [ page ] }
              | None -> () ])

let all =
    [ for folder in Directory.GetDirectories runs |> Array.sort do
          let run = Path.GetFileName folder
          if String.CompareOrdinal(run, "20261212") >= 0 then
              for reader, name in [ exploits, "outcomes.jsonl"; stories, "pages.jsonl"; replays, "replays.jsonl" ] do
                  let file = Path.Combine(folder, name)
                  if File.Exists file then
                      yield! (try reader run file with _ -> []) ]

/// The premade heroes: the replays do not hold the world before them.
let heroes = [ "mira"; "bram"; "fenn"; "ysolde"; "hilde"; "pip" ] |> List.map CharacterId

let rows =
    [ for story in all do
          let mutable world = story.Before
          for page in story.Pages do
              let before = world
              world <- Evolve.fold world (Evolve.pageEvents page)
              let party = if before.Party.IsEmpty then heroes else before.Party
              let inParty who = List.contains who party
              let coin = page.Requested |> List.choose (function ChangeGold(who, gold) -> Some(who, gold) | TendWound(_, _, who, gold) -> Some(who, -gold) | _ -> None)
              if page.Number > 0 && page.Round.IsNone && coin |> List.exists (fun (who, gold) -> if inParty who then gold < 0 else gold > 0) then
                  let holder id =
                      match before.Items.TryFind id with
                      | Some item -> (match item.Holder with HeldBy who when inParty who -> "party" | HeldBy who -> Id.character who | other -> $"{other}")
                      | None -> "?"
                  {| Key = story.Key
                     Number = page.Number
                     Input = page.Input
                     Party = party |> List.map Id.character
                     Ops = page.Requested
                     Holders = page.Requested |> List.choose (function TransferItem(id, _) -> Some(Id.item id, holder id) | _ -> None) |> Map.ofList
                     Time = $"%A{page.Events |> List.tryPick (function SecondsPassed s -> Some s | _ -> None)}"
                     Refused = page.Rejected |> List.map _.Op
                     Beat = page.Beat
                     Summary = page.Summary
                     Text = page.Narration |} ]
    |> List.distinctBy (fun row -> row.Input, row.Text)

File.WriteAllLines(out, rows |> List.map Json.serialize)
printfn $"{all.Length} stories and turns, {rows.Length} different pages with a sale"
