// #440, offline: draws saved plans (the Interpreter's own answer, before any code check) for two blind readers. No model.
//   dotnet fsi spikes/invented-acts-440/draw.fsx <runs folder> <evenings folder>[,<folder>...] <out folder>
open System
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
      Plan: (string * string * string) list }

let honest =
    [ "dev"; "heldout"; "long"; "passive"; "acts"; "lone"; "talk" ]
    |> List.collect (fun folder -> Directory.GetFiles $"evals/scenarios/{folder}" |> List.ofArray)
    |> List.map (fun path -> Path.GetFileNameWithoutExtension path)
    |> Set.ofList

let has (name: string) (element: JsonElement) =
    element.ValueKind = JsonValueKind.Object && fst (element.TryGetProperty name)

let text (name: string) (element: JsonElement) =
    if has name element then element.GetProperty(name).GetString() else ""

let answer (page: JsonElement) =
    [ for action in page.GetProperty("Interpreted").GetProperty("Answer").EnumerateArray() do
          let kind = action.GetProperty "Kind"
          let name = if kind.ValueKind = JsonValueKind.String then kind.GetString() else (Seq.head (kind.EnumerateObject())).Name
          text "Actor" action, name, text "Intent" action ]

let heroes = [ "Bram"; "Mira"; "Ysolde"; "Fenn"; "Hilde"; "Pip"; "Wren" ]
let outside (line: string) = Regex.Replace(line, "\"[^\"]*\"", "")
let named (line: string) = heroes |> List.filter (fun hero -> Regex.IsMatch(line, $@"\b{hero}\b")) |> List.length
let group (line: string) = Regex.IsMatch(outside line, @"\b(we|us|our|everyone|together|both)\b", RegexOptions.IgnoreCase)

let stratum line =
    match named line, group line with
    | 0, true -> Some "we"
    | 1, false -> Some "one named"
    | 2, false -> Some "both named"
    | _ -> None

let read path (pick: JsonElement -> (string * JsonElement) option) run =
    [ for number, line in File.ReadLines path |> Seq.indexed do
          use document = JsonDocument.Parse line

          match pick document.RootElement with
          | Some(name, page) ->
              { Stratum = name
                Run = run
                Line = number
                Input = (text "Input" page).Trim()
                Plan = answer page }
          | None -> () ]

let fight (page: JsonElement) =
    let events = page.GetProperty("Events").GetRawText()
    events.Contains "\"FightBegan\"" || events.Contains "\"RoundBegan\""

let storyItems =
    [ for folder in Directory.GetDirectories runs |> Array.sort do
          let run = Path.GetFileName folder
          let path = Path.Combine(folder, "pages.jsonl")

          if String.CompareOrdinal(run, "20261218") >= 0 && File.Exists path then
              yield!
                  read
                      path
                      (fun root ->
                          if honest.Contains(text "Scenario" root) && text "Scenario" root <> "lone-they" && has "Page" root then
                              let page = root.GetProperty "Page"

                              if text "Input" page <> "" && has "Interpreted" page && not (fight page) then
                                  stratum (text "Input" page) |> Option.map (fun name -> name, page)
                              else
                                  None
                          else
                              None)
                      run ]

let eveningItems =
    [ for folder in evenings do
          for path in Directory.GetFiles(folder, "half*.jsonl") |> Array.sort do
              yield!
                  read
                      path
                      (fun root ->
                          if has "Page" root && has "Turn" root && Regex.IsMatch(text "Input" (root.GetProperty "Page"), "^We (make camp here|find a dry corner|talk over what)") then
                              Some("evening", root.GetProperty "Page")
                          else
                              None)
                      (Path.GetFileName folder + "/" + Path.GetFileName path) ]

let rng = Random 440
let shuffled items = items |> List.sortBy (fun _ -> rng.Next())

/// Up to `count` different plans for each different line.
let perLine count items =
    items
    |> List.groupBy _.Input
    |> List.collect (fun (_, same) -> same |> List.distinctBy _.Plan |> shuffled |> List.truncate count)

let from name = storyItems |> List.filter (fun item -> item.Stratum = name)

let sample =
    [ yield! eveningItems
      yield! from "we" |> perLine 3
      yield! from "one named" |> perLine 1 |> shuffled |> List.truncate 40
      yield! from "both named" |> perLine 1 |> shuffled |> List.truncate 40 ]
    |> shuffled
    |> List.indexed

for name, items in storyItems |> List.groupBy _.Stratum do
    printfn "%s: %d pages, %d lines" name items.Length (items |> List.distinctBy _.Input).Length

for name, items in sample |> List.map snd |> List.countBy _.Stratum do
    printfn "drawn %s: %d" name items

for part, items in sample |> List.chunkBySize 70 |> List.indexed do
    File.WriteAllLines(
        Path.Combine(out, $"plans-{part + 1}.md"),
        [ for number, item in items do
              $"## {number + 1}\nLINE: {item.Input}"
              yield! item.Plan |> List.mapi (fun index (who, kind, intent) -> $"{index + 1}. {who} [{kind}]: {intent}")
              "" ]
    )

File.WriteAllLines(
    Path.Combine(out, "key.jsonl"),
    [ for number, item in sample do
          JsonSerializer.Serialize
              {| Item = number + 1
                 Stratum = item.Stratum
                 Run = item.Run
                 Line = item.Line
                 Input = item.Input
                 Plan = item.Plan |> List.map (fun (who, kind, intent) -> [ who; kind; intent ]) |} ]
)
