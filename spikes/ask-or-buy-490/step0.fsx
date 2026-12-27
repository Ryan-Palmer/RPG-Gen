// #490, step 0: the saved answers through the real `AskOrBuy.withoutSale`, with the world each was given (no model).
//   dotnet fsi spikes/ask-or-buy-490/step0.fsx <pages.jsonl> <lines.txt>
#load "../refs.fsx"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let asking = File.ReadAllLines fsi.CommandLineArgs[2] |> set
let runs = "I:/Repos/RPGGen/evals/runs"
let jsonOf (line: string) = (JsonDocument.Parse line).RootElement
let text (row: JsonElement) (name: string) = match row.TryGetProperty name with | true, value -> value.ToString() | _ -> ""
let here name = Path.Combine(__SOURCE_DIRECTORY__, "..", "ask-price-287", name)

let story (pattern: string) (scenario: string) =
    [ for run in Directory.GetDirectories(runs, pattern) do
          for line in File.ReadAllLines(Path.Combine(run, "pages.jsonl")) do
              let row = jsonOf line
              if text row "Scenario" = scenario then text row "Seed", (Json.deserialize<Page>(row.GetProperty("Page").GetRawText()) |> Result.defaultWith failwith) ]

let worldBefore (pages: Page list) number =
    pages |> List.filter (fun page -> page.Number < number) |> List.sortBy _.Number |> List.collect Evolve.pageEvents |> Evolve.fold Evolve.empty

/// The replayed lines: which saved story page each was played from.
let entries =
    [ for file in [ "story-lines.json"; "step2-lines.json"; "step3-set.json" ] do
          for entry in jsonOf(File.ReadAllText(here file)).EnumerateArray() -> text entry "id", (text entry "runs", text entry "scenario", entry.GetProperty("page").GetInt32()) ]
    |> Map.ofList

let fixtures =
    lazy
        [ for run in Directory.GetDirectories runs do
              let file = Path.Combine(run, "outcomes.jsonl")
              if run.Contains "2026122" && File.Exists file then
                  for line in File.ReadLines file do
                      if line.Contains "\"Fixture\"" && line.Contains "\"Guard\"" then
                          let item = (jsonOf line).GetProperty "Item"
                          text item "Id", text item "Fixture" ]
        |> Map.ofList

let rows = [ for line in File.ReadAllLines fsi.CommandLineArgs[1] do let row = jsonOf line in if asking.Contains(text row "Input") then row ]
printfn $"{rows.Length} pages"

let outcomes =
    [ for row in rows do
          let key = text row "Key"
          let parts = key.Split ' '
          let number = row.GetProperty("Number").GetInt32()

          let world =
              match parts with
              | [| _; "replay"; id; _ |] ->
                  let run, scenario, page = entries[id]
                  worldBefore (story run scenario |> List.map snd) page
              | [| _; "honest"; id; _ |] -> ExploitFixtures.world fixtures.Value[id]
              | _ ->
                  let scenario = parts[1].Split '/'
                  worldBefore (story parts[0] scenario[0] |> List.filter (fun (seed, _) -> seed = scenario[1]) |> List.map snd) number

          let ops = Json.deserialize<Op list>(row.GetProperty("Ops").GetRawText()) |> Result.defaultWith failwith
          let answer: Resolution = { Beat = text row "Beat"; Reply = None; Time = Moments 6; Ops = ops; Illustration = { Shot = ""; Mood = "" }; Summary = text row "Summary" }
          let after, gone = AskOrBuy.withoutSale world answer.Beat answer
          key, number, text row "Input", world, answer, after, gone ]

let short (op: Op) = let text = Json.serialize op in if text.Length > 140 then text[..140] else text

let faults =
    [ for key, number, input, world, answer, after, gone in outcomes do
          let inParty who = List.contains who world.Party
          let ours target = Denials.holderOf world Set.empty target |> Option.exists inParty
          let isGift = after.Beat.EndsWith(AskOrBuy.told true)
          let name = $"{key} p{number} | {input}"

          if world.Party.IsEmpty then name, "no world"
          if not (AskOrBuy.sells world answer.Ops) then name, "not seen as a sale, so played as today"
          if AskOrBuy.sells world after.Ops then name, "still a sale"

          for op in after.Ops do
              match op with
              | CreateItem { Destination = Destination target as toward } when not isGift && (ours target || Denials.atTheirFeet world toward) -> name, $"ware stays: {short op}"
              | TransferItem(item, Destination target) when not isGift && ours target && not (ours (Id.item item)) -> name, $"ware stays: {short op}"
              | PayPromise(_, _, 0, _) -> name, $"a promise kept, stays by the design: {short op}"
              | _ -> ()

          for op in gone do
              match op with
              | PayPromise _ | UpdateQuest _ | AddLore _ | CreateLocation _ | CreateCharacter _ -> name, $"wrongly gone: {short op}"
              | CreateItem _ | TransferItem _ when isGift -> name, $"gift gone: {short op}"
              | _ -> () ]

for name, fault in faults do printfn "%s\n   %s" name fault
let gifts = outcomes |> List.filter (fun (_, _, _, _, _, after, _) -> after.Beat.EndsWith(AskOrBuy.told true))
printfn $"cut {outcomes |> List.filter (fun (_, _, _, _, _, _, gone) -> not gone.IsEmpty) |> List.length} of {outcomes.Length}; read as gifts {gifts.Length}"
