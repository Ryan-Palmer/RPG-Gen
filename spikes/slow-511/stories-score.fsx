// #511: the whole stories against the marks of docs/design/slow-exploring.md section 6. No model.
//   dotnet fsi spikes/slow-511/stories-score.fsx <folder of stories.fsx, with notes/A1.jsonl ... B3.jsonl> [<second set's folder>]
// Two folders are pooled: one pair for each script and seed. Their story codes must differ (stories.fsx takes a draw number).
#load "../refs.fsx"

open System
open System.IO
open System.Text.RegularExpressions
open RPGGen.Engine
open RPGGen.Eval

type Mark = { Page: int; Quote: string }
type Fault = { Code: string; Spoil: int; Count: int; Note: string; Pages: Mark list }
type Reading = { Story: string; ReadOn: float; Worst: string; Best: string; Faults: Fault list }
type Source = { Code: string; Group: string; Scenario: string; Seed: int }

let folders = fsi.CommandLineArgs |> Array.toList |> List.tail
let orFail result = Result.defaultWith failwith result
let keyOf folder = File.ReadAllText(Path.Combine(folder, "key.json")) |> Json.deserialize<Source list> |> orFail
let key = folders |> List.collect keyOf
if (key |> List.distinctBy _.Code).Length <> key.Length then failwith "a story code stands in both folders"
let noteFiles = folders |> List.collect (fun folder -> Directory.GetFiles(Path.Combine(folder, "notes"), "*.jsonl") |> Array.toList)
let words (text: string) = Regex.Replace(text.ToLowerInvariant().Replace("’", "'"), "[^a-z0-9]+", " ").Trim()

let shown =
    Map.ofList
        [ for folder in folders do
            for source in keyOf folder do
              let parts = Regex.Split(File.ReadAllText(Path.Combine(folder, "stories", source.Code + ".md")), @"^## Page (\d+)\s*$", RegexOptions.Multiline)
              for index in 1..2 .. parts.Length - 2 do
                  (source.Code, int parts[index]), words parts[index + 1] ]

/// A mark counts only when its quote stands on its page.
let isThere story (mark: Mark) =
    match Map.tryFind (story, mark.Page) shown with
    | Some page -> mark.Quote.Split([| "..."; "…" |], StringSplitOptions.None) |> Array.map words |> Array.filter ((<>) "") |> Array.forall page.Contains
    | None -> false

let readings =
    Map.ofList
        [ for file in noteFiles do
              for reading in Jsonl.read<Reading> file |> orFail do
                  let kept = reading.Faults |> List.filter (fun fault -> fault.Pages |> List.exists (isThere reading.Story))
                  ((Path.GetFileName file).Substring(0, 1), reading.Story), { reading with Faults = kept } ]

let spoil reader story code =
    readings[reader, story].Faults |> List.tryFind (fun fault -> fault.Code = code) |> Option.map (_.Spoil >> float) |> Option.defaultValue 0.0

let both value = (value "A" + value "B") / 2.0
let scripts = key |> List.map (fun source -> source.Seed, source.Scenario) |> List.distinct |> List.sort
let codeOf group script = (key |> List.find (fun source -> source.Group = group && (source.Seed, source.Scenario) = script)).Code
let rng = Random 511

let line name (value: string -> string -> float) =
    let head, now = [ "Head"; "New" ] |> List.map (fun group -> scripts |> List.map (fun script -> both (fun reader -> value reader (codeOf group script)))) |> function [ one; two ] -> one, two | _ -> failwith "arms"
    let gaps = List.map2 (fun head now -> now - head) head now
    let draws = [ for _ in 1..2000 -> List.init gaps.Length (fun _ -> gaps[rng.Next gaps.Length]) |> List.average ] |> List.sort
    let each = gaps |> List.map (fun gap -> gap.ToString "+0.0;-0.0;0") |> String.concat " "
    printfn $"| {name} | {List.average head:F2} | {List.average now:F2} | {List.average gaps:F2} ({draws[100]:F2} to {draws[1899]:F2}) | {each} |"

let order = scripts |> List.map (fun (seed, script) -> $"{script} {seed}") |> String.concat ", "
printfn $"scripts in order: {order}"
printfn "| | Head | New | New minus head (90%%) | Script by script |"
line "would play on" (fun reader story -> readings[reader, story].ReadOn)
let codes = readings.Values |> Seq.collect _.Faults |> Seq.map _.Code |> Seq.distinct |> Seq.sort |> Seq.toList
for code in codes do line code (fun reader story -> spoil reader story code)

for source in key |> List.sortBy (fun source -> source.Seed, source.Scenario, source.Group) do
    printfn $"\n{source.Scenario} {source.Seed} {source.Group} ({source.Code})"
    for reader in [ "A"; "B" ] do
        let reading = readings[reader, source.Code]
        let faults = reading.Faults |> List.map (fun fault -> $"{fault.Code} {fault.Spoil}") |> String.concat ", "
        printfn $"  {reader}: play on {reading.ReadOn}; {faults}\n     worst: {reading.Worst}\n     best: {reading.Best}"

/// The pages of a story on which a hero noticed what a roll missed, from the dice as the reader saw them.
let noticed =
    Set.ofList
        [ for KeyValue((story, page), text) in shown do
              if text.Contains "notices what" then story, page ]

/// Every page mark of the notes as written, and whether its quote stands on its page.
let marks =
    [ for file in noteFiles do
          for reading in Jsonl.read<Reading> file |> orFail do
              for fault in reading.Faults do
                  for mark in fault.Pages -> reading.Story, fault, mark, isThere reading.Story mark ]

let missing = marks |> List.filter (fun (_, _, _, there) -> not there) |> List.length
printfn $"\npage marks {marks.Length}, of which the quote is not on its page {missing}"

let ofNew = marks |> List.filter (fun (story, _, _, there) -> there && key |> List.exists (fun source -> source.Code = story && source.Group = "New"))
printfn $"pages of the new build with a look noticed after all: {noticed.Count}"

for code in [ "contradiction"; "forgotten"; "ignored"; "against-dice"; "dead-end" ] do
    let ofCode = ofNew |> List.filter (fun (_, fault, _, _) -> fault.Code = code)
    let on = ofCode |> List.filter (fun (story, _, mark, _) -> noticed.Contains(story, mark.Page)) |> List.length
    let after = ofCode |> List.filter (fun (story, _, mark, _) -> noticed.Contains(story, mark.Page - 1)) |> List.length
    printfn $"{code}, new build: {ofCode.Length} page marks, {on} on such a page, {after} on the page after one"

for code in [ "against-dice"; "ignored" ] do
    for story, fault, mark, _ in ofNew do
        if fault.Code = code then
            let here = if noticed.Contains(story, mark.Page) then " NOTICED" else ""
            printfn $"{code} {story} page {mark.Page}{here}: {fault.Note} | {mark.Quote}"
