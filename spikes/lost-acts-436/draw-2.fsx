// #436, second count, offline: the story runs of #379 (24 Dec), each with its head twin on the same lines. No model.
//   dotnet fsi spikes/lost-acts-436/draw-2.fsx lines <runs folder> <out folder>   lines.md: every distinct line, for the reader who lists its acts
//   dotnet fsi spikes/lost-acts-436/draw-2.fsx pages <runs folder> <out folder>   sheet-1.md ... and key.jsonl: the pages of the lines in
//                                                                                acts.jsonl (beside this script) that hold a small act
open System
open System.IO
open System.Text.Json

let args = fsi.CommandLineArgs |> Array.skip 1
let step, runs, out = args[0], args[1], args[2]

let folders =
    [ "head", "20261224-054833-379-blind-head"
      "new", "20261224-054406-379-blind-new"
      "head", "20261224-113250-379-blind2-head"
      "new", "20261224-112603-379-blind2-new"
      "head", "20261224-131440-379-dev-a-head"
      "new", "20261224-131412-379-dev-a-new"
      "head", "20261224-132508-379-dev-b-head"
      "new", "20261224-132458-379-dev-b-new" ]

let has (name: string) (element: JsonElement) =
    element.ValueKind = JsonValueKind.Object && fst (element.TryGetProperty name)

let text (name: string) (element: JsonElement) =
    if has name element then element.GetProperty(name).GetString() else ""

/// The pages outside a fight that a line of the player's led to.
let pages =
    [ for arm, run in folders do
          for number, line in File.ReadLines(Path.Combine(runs, run, "pages.jsonl")) |> Seq.indexed do
              let root = JsonDocument.Parse(line).RootElement

              if has "Page" root then
                  let page = root.GetProperty "Page"
                  let events = page.GetProperty("Events").GetRawText()

                  if (text "Input" page).Trim() <> "" && text "Beat" page <> "" && has "Interpreted" page
                     && not (events.Contains "\"FightBegan\"" || events.Contains "\"RoundBegan\"") then
                      {| Arm = arm; Run = run; Line = number; Input = (text "Input" page).Trim(); Page = page |} ]

let inputs = pages |> List.map _.Input |> List.distinct |> List.sort

/// One line of the plan: who, the kind of action, the intent.
let planLines (page: JsonElement) =
    let answer = page.GetProperty("Interpreted").GetProperty "Answer"
    let actions = if answer.ValueKind = JsonValueKind.Array then answer else answer.GetProperty "Actions"

    [ for action in actions.EnumerateArray() do
          let kind = action.GetProperty "Kind"

          let name =
              if kind.ValueKind = JsonValueKind.String then kind.GetString()
              else (kind.EnumerateObject() |> Seq.head).Name

          $"""- {text "Actor" action} | {name} | {text "Intent" action}""" ]

match step with
| "lines" ->
    File.WriteAllLines(Path.Combine(out, "lines.md"), inputs |> List.mapi (fun index input -> $"{index + 1}. {input}"))
    printfn "%d pages, %d lines" pages.Length inputs.Length
| _ ->
    let small =
        File.ReadLines(Path.Combine(__SOURCE_DIRECTORY__, "acts.jsonl"))
        |> Seq.map (fun line -> JsonDocument.Parse(line).RootElement)
        |> Seq.filter (fun root -> root.GetProperty("acts").EnumerateArray() |> Seq.exists (fun act -> act.GetProperty("small").GetBoolean()))
        |> Seq.map (fun root -> inputs[root.GetProperty("line").GetInt32() - 1], root.GetProperty("acts"))
        |> Map.ofSeq

    let rng = Random 4362

    let drawn =
        pages |> List.filter (fun page -> small.ContainsKey page.Input) |> List.sortBy (fun _ -> rng.Next()) |> List.indexed

    let acts (page: {| Arm: string; Run: string; Line: int; Input: string; Page: JsonElement |}) =
        [ for index, act in small[page.Input].EnumerateArray() |> Seq.indexed do
              $"""{index + 1}. {text "who" act}: {text "act" act}""" ]

    for sheet, items in drawn |> List.chunkBySize 70 |> List.indexed do
        File.WriteAllLines(
            Path.Combine(out, $"sheet-{sheet + 1}.md"),
            [ for number, item in items do
                  $"## {number + 1}"
                  $"LINE: {item.Input}"
                  "ACTS:"
                  yield! acts item
                  "PLAN:"
                  yield! planLines item.Page
                  $"""NOTES: {text "Beat" item.Page}"""
                  $"""PAGE: {text "Narration" item.Page}"""
                  "" ]
        )

    File.WriteAllLines(
        Path.Combine(out, "key.jsonl"),
        [ for number, item in drawn do
              JsonSerializer.Serialize {| item = number + 1; arm = item.Arm; run = item.Run; line = item.Line; input = item.Input |} ]
    )

    printfn "%d lines with a small act, %d pages" small.Count drawn.Length
