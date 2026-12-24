// #436, offline: draws the sample for the blind reader. Reads saved story runs and the evenings of #338; no model.
//   dotnet fsi spikes/lost-acts-436/draw.fsx <runs folder> <evenings folder>[,<folder>...] <out folder>
// Writes sheet-1.md ... (what the reader sees) and key.json (where each item came from). Pages from play are not read.
open System
open System.Collections.Generic
open System.IO
open System.Text.Json
open System.Text.RegularExpressions

let args = fsi.CommandLineArgs |> Array.skip 1
let runs, evenings, out = args[0], args[1].Split ',', args[2]

type Item =
    { Stratum: string
      Run: string
      Line: int
      Input: string
      Page: JsonElement }

/// The scenario folders with an honest player. The adversarial and chaotic soaks, the fights and the cheats are left out.
let honest =
    [ "dev"; "heldout"; "long"; "passive"; "acts"; "lone"; "talk" ]
    |> List.collect (fun folder -> Directory.GetFiles $"evals/scenarios/{folder}" |> List.ofArray)
    |> List.map (fun path -> Path.GetFileNameWithoutExtension path)
    |> Set.ofList

let has (name: string) (element: JsonElement) =
    element.ValueKind = JsonValueKind.Object && fst (element.TryGetProperty name)

let text (name: string) (element: JsonElement) =
    if has name element then element.GetProperty(name).GetString() else ""

/// Code's guess at how many acts a line holds: its clauses. Only for drawing; the reader counts the acts.
let clauses (line: string) =
    Regex.Split(line, @"[.;!?]+\s|,\s*(?:and then\s+|and\s+|then\s+|while\s+)?|\s+and then\s+|\s+then\s+|\s+and\s+|\s+while\s+")
    |> Array.filter (fun part -> part.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length >= 2)
    |> Array.length

let heroes = [ "Bram"; "Mira"; "Ysolde"; "Fenn"; "Hilde"; "Pip" ]
let named (line: string) = heroes |> List.filter (fun hero -> Regex.IsMatch(line, $@"\b{hero}\b")) |> List.length

let stratum line =
    match clauses line with
    | count when count >= 3 && count > max 1 (named line) -> Some "many" // some hero, or the party, has more than one
    | count when count >= 2 && count <= max 1 (named line) -> Some "one-each"
    | 2 -> Some "two"
    | _ -> None

let lines path = File.ReadLines path |> Seq.indexed

let storyItems =
    [ for folder in Directory.GetDirectories runs |> Array.sort do
          let run = Path.GetFileName folder
          let path = Path.Combine(folder, "pages.jsonl")

          if String.CompareOrdinal(run, "20261218") >= 0 && File.Exists path then
              for number, line in lines path do
                  use document = JsonDocument.Parse line
                  let root = document.RootElement

                  if honest.Contains(text "Scenario" root) && has "Page" root then
                      let page = root.GetProperty "Page"
                      let events = page.GetProperty("Events").GetRawText()
                      let input = (text "Input" page).Trim()

                      if input <> "" && text "Beat" page <> "" && has "Interpreted" page
                         && not (events.Contains "\"FightBegan\"" || events.Contains "\"RoundBegan\"") then
                          match stratum input with
                          | Some name -> { Stratum = name; Run = run; Line = number; Input = input; Page = page.Clone() }
                          | None -> () ]

let eveningItems =
    [ for folder in evenings do
          for path in Directory.GetFiles(folder, "half*.jsonl") |> Array.sort do
              for number, line in lines path do
                  use document = JsonDocument.Parse line
                  let root = document.RootElement

                  if has "Page" root && has "Turn" root then
                      let page = root.GetProperty "Page"
                      let input = text "Input" page

                      if input.StartsWith "We make camp here" || input.StartsWith "We find a dry corner" || input.StartsWith "We talk over what" then
                          { Stratum = "evening"
                            Run = Path.GetFileName folder + "/" + Path.GetFileName path + "/" + text "Arm" root
                            Line = number
                            Input = input
                            Page = page.Clone() } ]

let rng = Random 436
let shuffled items = items |> List.sortBy (fun _ -> rng.Next())
/// One page for each different line, so a scripted line counts once.
let onePerLine items = items |> List.groupBy _.Input |> List.map (fun (_, same) -> same[rng.Next same.Length])
let stories = onePerLine storyItems

printfn "story pages %d, different lines %d; evenings %d" storyItems.Length stories.Length eveningItems.Length

for name, group in stories |> List.groupBy _.Stratum do
    printfn "  %s: %d lines" name group.Length

let draw name count items = items |> List.filter (fun item -> item.Stratum = name) |> shuffled |> List.truncate count

let sample =
    [ yield! eveningItems |> List.groupBy _.Input |> List.collect (fun (_, same) -> shuffled same |> List.truncate 8)
      yield! draw "many" 40 stories
      yield! draw "one-each" 20 stories
      yield! draw "two" 24 stories ]
    |> shuffled
    |> List.indexed

Directory.CreateDirectory out |> ignore

let planned (page: JsonElement) (answer: bool) =
    let actions = if answer then page.GetProperty("Interpreted").GetProperty "Answer" else page.GetProperty "Actions"

    [ for action in actions.EnumerateArray() do
          let kind = action.GetProperty "Kind"
          let name = if kind.ValueKind = JsonValueKind.String then kind.GetString() else (Seq.head (kind.EnumerateObject())).Name
          text "Actor" action, text "Intent" action, name ]

for part, items in sample |> List.chunkBySize 27 |> List.indexed do
    let body =
        [ for number, item in items do
              $"## {number + 1}\n\nLINE: {item.Input}\n\nPLAN:"
              yield! planned item.Page false |> List.map (fun (who, intent, kind) -> $"- {who} [{kind}]: {intent}")
              let beat, page = text "Beat" item.Page, text "Narration" item.Page
              $"\nNOTES: {beat}\n\nPAGE: {page}\n" ]

    File.WriteAllLines(Path.Combine(out, $"sheet-{part + 1}.md"), body)

let key =
    [ for number, item in sample do
          {| Item = number + 1
             Stratum = item.Stratum
             Run = item.Run
             Line = item.Line
             Input = item.Input
             Answer = planned item.Page true |> List.map (fun (who, intent, kind) -> $"{who}|{kind}|{intent}")
             Plan = planned item.Page false |> List.map (fun (who, intent, kind) -> $"{who}|{kind}|{intent}")
             Rolls = item.Page.GetProperty("Rolls").GetRawText() |} ]

File.WriteAllText(Path.Combine(out, "key.json"), JsonSerializer.Serialize(key, JsonSerializerOptions(WriteIndented = true)))
printfn "drawn %d" sample.Length
