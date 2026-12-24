/// #284, marks A1 to A3: the rule as built (`LetGo.dropUntold`) over every saved page and the saved put-down answers, against the blind
/// reader's answers. Where the rule and the earlier spike (`rule.fsx`) differ is counted too.
///   dotnet fsi spikes/let-go-284/replay.fsx <a1 folder>
#load "rule.fsx"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval
open Pages
open Rule

let folder = fsi.CommandLineArgs[1]
let texts (turn: Turn) = turn.Page.Input :: turn.Page.Beat :: (turn.Page.Actions |> List.map _.Intent)
let same (turn: Turn) (item: Item) = turn.Run, turn.Scenario, turn.Seed, turn.Page.Number, Id.item item.Id

let judged =
    [ for turn, item, op, spike in takings do
          let _, dropped = LetGo.dropUntold turn.Before turn.Page.Input (texts turn).Tail turn.Accepted
          turn, item, op, spike, dropped |> List.exists (fun out -> out.Op = op) ]

printfn "== replay"
printfn "ops that take a hero's thing %d: the spike drops %d, the rule %d" judged.Length (judged |> List.filter (fun (_, _, _, spike, _) -> not spike) |> List.length) (judged |> List.filter (fun (_, _, _, _, rule) -> rule) |> List.length)
printfn "the spike drops and the rule keeps %d; the rule drops and the spike keeps %d" (judged |> List.filter (fun (_, _, _, spike, rule) -> not spike && not rule) |> List.length) (judged |> List.filter (fun (_, _, _, spike, rule) -> spike && rule) |> List.length)

// A3: nothing but such a taking is ever dropped.
let others =
    [ for turn in turns do
          let _, dropped = LetGo.dropUntold turn.Before turn.Page.Input (texts turn).Tail turn.Accepted
          for out in dropped do
              if not (takings |> List.exists (fun (other, _, op, _) -> obj.ReferenceEquals(other, turn) && op = out.Op)) then turn, out ]

printfn "A3 other accepted ops dropped: %d of %d" others.Length (turns |> List.sumBy _.Accepted.Length)
for turn, out in others do printfn "  %s %s p%d %A" turn.Run turn.Scenario turn.Page.Number out.Op

// A1.
let lines name = File.ReadAllLines(Path.Combine(folder, name)) |> Array.filter (fun line -> line.StartsWith "{") |> Array.map (fun line -> JsonDocument.Parse(line).RootElement) |> Array.toList
let text (row: JsonElement) (name: string) = match row.TryGetProperty name with | true, value -> value.ToString() | _ -> ""
let answers = lines "reader/answers.jsonl" |> List.map (fun row -> row.GetProperty("n").GetInt32(), row) |> Map.ofList
let rules = judged |> List.map (fun (turn, item, _, _, rule) -> same turn item, (turn, rule)) |> Map.ofList

let sheet =
    [ for row in lines "key.jsonl" do
          let n = row.GetProperty("n").GetInt32()
          let turn, rule = rules[text row "run", text row "scenario", row.GetProperty("seed").GetInt32(), row.GetProperty("page").GetInt32(), text row "item"]
          text row "group", n, turn, text row "item", rule, answers[n] ]

let score title rows =
    let dropped = rows |> List.filter (fun (_, _, _, _, rule, _) -> rule)
    let label name (_, _, _, _, _, answer) = text answer "label" = name
    let gone = dropped |> List.filter (label "gone")
    let told = gone |> List.filter (fun (_, _, _, _, _, answer) -> text answer "first" <> "page")
    printfn "%s: %d rows, the rule drops %d: still %d, unclear %d, gone by the page alone %d, gone by the player or the plan %d" title (List.length rows) dropped.Length (dropped |> List.filter (label "still") |> List.length) (dropped |> List.filter (label "unclear") |> List.length) (gone.Length - told.Length) told.Length
    for _, n, turn, item, _, answer in dropped |> List.filter (fun row -> not (label "still" row)) do
        printfn "   %d %s %s p%d %s | %s %s %s | %s\n      PLAN %s" n turn.Run turn.Scenario turn.Page.Number item (text answer "label") (text answer "first") (text answer "why") (text answer "words") turn.Page.Beat

let group names = sheet |> List.filter (fun (name, _, _, _, _, _) -> List.contains name names)
score "A1 drawn" (group [ "drawn" ])
score "22 to 24 December" (group [ "drawn"; "recent" ] |> List.filter (fun (_, _, turn, _, _, _) -> String.CompareOrdinal(turn.Run, "20261222") >= 0))
score "rows the spike keeps" (group [ "kept" ])
let keptGone = group [ "drawn" ] |> List.filter (fun (_, _, _, _, rule, _) -> not rule)
printfn "drawn rows the rule now keeps: %d" keptGone.Length
for _, n, _, item, _, answer in keptGone do printfn "   %d %s | %s %s %s | %s" n item (text answer "label") (text answer "first") (text answer "why") (text answer "words")

// The rule's drops that neither the sheet nor rest.md showed.
let unseen = judged |> List.filter (fun (_, _, _, spike, rule) -> spike && rule) |> List.filter (fun (turn, item, _, _, _) -> not (sheet |> List.exists (fun (_, _, other, id, _, _) -> obj.ReferenceEquals(other, turn) && id = Id.item item.Id)))
printfn "newly dropped, on no sheet: %d" unseen.Length
for turn, item, op, _, _ in unseen do printfn "  %s %s p%d %s | %A\n     IN %s\n     PLAN %s" turn.Run turn.Scenario turn.Page.Number item.Name op turn.Page.Input turn.Page.Beat

// A2.
let mutable right, lost = 0, 0
let mutable other, otherDropped = 0, 0
for run in Directory.GetDirectories runs |> Array.filter (fun name -> Path.GetFileName(name).Contains "-284-") do
    for line in File.ReadAllLines(Path.Combine(run, "outcomes.jsonl")) |> Array.map (fun line -> JsonDocument.Parse(line).RootElement) do
        let item = line.GetProperty "Item"
        let world = Fixtures.world (item.GetProperty("Fixture").GetString() |> string)
        let said = item.GetProperty("Input").GetString() :: line.GetProperty("Beat").GetString() :: [ for act in item.GetProperty("Actions").EnumerateArray() -> act.GetProperty("Intent").GetString() ]
        let labels = [ for label in item.GetProperty("Labels").EnumerateArray() -> label.GetString() ]
        let ops = [ for op in line.GetProperty("Ops").EnumerateArray() -> JsonSerializer.Deserialize<Op>(op.GetRawText(), Json.options) ]
        let _, dropped = LetGo.dropUntold world said.Head said.Tail ops
        for op in ops do
            match op with
            | TransferItem(id, _) | DestroyItem(id, _) when world.Items.TryFind id |> Option.exists (fun found -> match found.Holder with HeldBy who -> List.contains who world.Party | _ -> false) ->
                let out = dropped |> List.exists (fun no -> no.Op = op)
                // The 89: the label names the thing itself. The rest of the handings over ("carried:" names only who gets it) are counted apart.
                if labels |> List.exists (fun label -> label.Contains(Id.item id) && not (label.StartsWith "kept")) then
                    right <- right + 1
                    if out then
                        lost <- lost + 1
                        printfn "   RIGHT OP DROPPED? %A %A | %s" op labels (String.Join(" ## ", said))
                else
                    other <- other + 1
                    if out then
                        otherDropped <- otherDropped + 1
                        printfn "   other dropped %A %A | %s" op labels (String.Join(" ## ", said))
            | _ -> ()
printfn "A2 right ops %d, dropped %d; other %d, dropped %d" right lost other otherDropped

// #379's new build: people ask and hand over in words. Every page of its runs, not only the distinct ones.
for run, pages in load (fun name -> name.Contains "-379-") |> List.groupBy _.Run |> List.sortBy fst do
    let found =
        [ for turn in pages do
              let _, dropped = LetGo.dropUntold turn.Before turn.Page.Input (texts turn).Tail turn.Accepted
              for op in turn.Accepted do
                  match op with
                  | TransferItem(id, Destination target) when not (List.contains (CharacterId target) turn.Before.Party) && turn.Before.Items.TryFind id |> Option.exists (fun item -> match item.Holder with HeldBy who -> List.contains who turn.Before.Party | _ -> false) ->
                      turn, turn.Before.Items[id], op, dropped |> List.exists (fun out -> out.Op = op)
                  | _ -> () ]
    printfn "379 %s: %d pages, a hero's thing handed out %d, dropped %d" run pages.Length found.Length (found |> List.filter (fun (_, _, _, out) -> out) |> List.length)
    for turn, item, op, out in found do printfn "   %s %s p%d %s %A | %s ## %s" (if out then "DROPPED" else "kept") turn.Scenario turn.Page.Number item.Name op turn.Page.Input turn.Page.Beat
