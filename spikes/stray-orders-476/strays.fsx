// Runs only on commit e30d468f, which holds the rule: docs/design/stray-orders.md, section 4.
// #476: what `CastChoice.dropRefusedTargets` drops from the saved fight orders. No model.
//   dotnet fsi spikes/stray-orders-476/strays.fsx <folder of runs>
// Each saved answer is taken as the model gave it. "At risk": a party member's order beside a cast aimed at them.
// The orders asked for: a labelled line's own labels must score the same; other lines are listed to be read.
#load "../refs.fsx"

open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let atRisk (world: World) (actions: PlannedAction list) =
    let targets = actions |> List.collect (fun action -> match action.Kind with Cast(_, targets) -> targets |> List.filter ((<>) action.Actor) | _ -> [])
    actions |> List.exists (fun action -> List.contains action.Actor world.Party && List.contains action.Actor targets)

/// The harsher check: every spell the words name, as if one member after another cast it at the whole party beside the
/// saved orders. What would be dropped, for a reader.
let supposed (world: World) input (actions: PlannedAction list) =
    [ for spell in Spellcasting.namedSpells input do
          for caster in world.Party do
              let cast =
                  { Actor = caster
                    Intent = "supposed"
                    Kind = Cast(SpellId spell, world.Party) }

              // Everybody else's order is supposed refused, so the words alone decide.
              let others =
                  world.Party
                  |> List.filter ((<>) caster)
                  |> List.map (fun id -> { Actor = id; Intent = "supposed"; Kind = Impossible "supposed" })

              for gone in List.except (CastChoice.dropRefusedTargets world input (cast :: others)) others do
                  input, $"{Id.character caster} casts {spell}; dropped {Id.character gone.Actor}" ]

let supposedDrops = System.Collections.Concurrent.ConcurrentBag<string * string>()
let supposedOn = System.Collections.Concurrent.ConcurrentBag<string>()

/// source, words, at risk, dropped actors, labels lost
let judge source (world: World) input (actions: PlannedAction list) (labels: string list) =
    if not (Spellcasting.namedSpells input).IsEmpty then
        supposedOn.Add input
        supposed world input actions |> List.iter supposedDrops.Add

    let kept = CastChoice.dropRefusedTargets world input actions
    let gone = actions |> List.except kept
    let score acts = labels |> List.map (fun text -> FightOrders.score (FightOrders.parse text |> Result.defaultWith failwith) (FightOrders.answered world acts))
    let lost = List.zip3 labels (score actions) (score kept) |> List.filter (fun (_, before, after) -> before && not after)
    source, input, atRisk world actions, gone |> List.map (fun act -> $"{Id.character act.Actor}: {act.Intent}"), lost.Length

let field (names: string list) (root: JsonElement) =
    names |> List.tryPick (fun name -> match root.TryGetProperty name with | true, value when value.ValueKind <> JsonValueKind.Null -> Some value | _ -> None)

let labelled (file: string) =
    [ for line in File.ReadLines file do
          use doc = JsonDocument.Parse line

          match field [ "Item"; "Case" ] doc.RootElement with
          | Some item when item.ValueKind = JsonValueKind.Object ->
              let text names = field names item |> Option.filter (fun value -> value.ValueKind = JsonValueKind.String) |> Option.map (_.GetString() >> string)

              match text [ "Fixture" ], text [ "Input" ] with
              | Some fixture, Some input when List.contains fixture Fixtures.fights ->
                  let labels =
                      match field [ "Labels" ] item with
                      | Some values when values.ValueKind = JsonValueKind.Array -> [ for value in values.EnumerateArray() -> value.GetString() |> string ]
                      | _ -> []

                  let answer =
                      field [ "Interpreted"; "Trace" ] doc.RootElement
                      |> Option.bind (fun trace -> if trace.ValueKind = JsonValueKind.Object then field [ "Answer" ] trace else None)
                      |> Option.orElse (field [ "Actions"; "Orders" ] doc.RootElement)

                  match answer |> Option.map (fun value -> Json.deserialize<PlannedAction list> (value.GetRawText())) with
                  | Some(Ok actions) -> judge "labelled" (Fixtures.world fixture) input actions labels
                  | _ -> ()
              | _ -> ()
          | _ -> () ]

let pages (file: string) =
    let read =
        [ for line in File.ReadLines file do
              if line.StartsWith "{" then
                  use doc = JsonDocument.Parse line
                  let inner = field [ "Page" ] doc.RootElement |> Option.defaultValue doc.RootElement
                  let key = [ "Scenario"; "Seed" ] |> List.map (fun name -> field [ name ] doc.RootElement |> Option.map string)

                  match Json.deserialize<Page> (inner.GetRawText()) with
                  | Ok page -> key, page
                  | Error _ -> () ]

    [ for _, story in read |> List.groupBy fst do
          let story = story |> List.map snd

          for index, page in List.indexed story do
              let orders = page.Interpreted |> Option.map _.Answer |> Option.defaultValue page.Actions

              if index > 0 && page.Round.IsSome && (orders |> List.exists _.Kind.IsCast || not (Spellcasting.namedSpells page.Input).IsEmpty) then
                  let world = Evolve.ofPages (List.truncate index story)
                  judge "played" world page.Input (orders |> List.filter (fun act -> List.contains act.Actor world.Party)) [] ]

let read pattern (reader: string -> _ list) =
    Directory.GetFiles(fsi.CommandLineArgs[1], pattern, SearchOption.AllDirectories)
    |> Array.Parallel.map (fun file ->
        try
            reader file
        with error ->
            eprintfn "%s: %s" file (error.Message.Split('\n')[0])
            [])
    |> List.concat

let answers = read "outcomes.jsonl" labelled @ read "pages.jsonl" pages

for source, group in answers |> List.groupBy (fun (source, _, _, _, _) -> source) do
    let count predicate = group |> List.filter predicate |> List.length
    printfn "%s: %d answers; at risk %d; orders dropped in %d; labels lost %d" source group.Length (count (fun (_, _, risk, _, _) -> risk)) (count (fun (_, _, _, gone, _) -> not gone.IsEmpty)) (group |> List.sumBy (fun (_, _, _, _, lost) -> lost))

for (input, gone), count in answers |> List.filter (fun (_, _, risk, _, _) -> risk) |> List.countBy (fun (_, input, _, gone, _) -> input, gone) do
    printfn "%4d  %s\n        dropped: %A" count input gone

printfn "supposed casts: %d answers that name a spell, %d different lines" supposedOn.Count (supposedOn |> Seq.distinct |> Seq.length)
for (input, gone), count in supposedDrops |> Seq.countBy id |> Seq.sort do
    printfn "%4d  %s\n        %s" count input gone
