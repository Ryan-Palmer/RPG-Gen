// #338: the blind sheets for the two readers (docs/design/night-events.md section 8), written before any page was seen.
// A first page of either arm is shown with the same planned event, so a reader cannot tell the arm from the question.
// Usage, after `dotnet build src/RPGGen.Eval`: dotnet fsi spikes/night-338/sheet.fsx <folder with half0.jsonl, half1.jsonl>
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

let folder = fsi.CommandLineArgs[1]

let rows =
    [ for half in [ "half0.jsonl"; "half1.jsonl" ] do
          for line in File.ReadAllLines(Path.Combine(folder, half)) do
              JsonDocument.Parse(line).RootElement ]

let field (name: string) (row: JsonElement) =
    match row.TryGetProperty name with
    | true, value when value.ValueKind <> JsonValueKind.Null -> Some value
    | _ -> None

let text name row = (field name row).Value.GetString()
let number name row = (field name row).Value.GetInt32()

let read<'T> name row =
    match Json.deserialize<'T> ((field name row).Value.GetRawText()) with
    | Ok value -> value
    | Error error -> failwith $"{name}: {error}"

type Start =
    { Run: string
      Scenario: string
      Seed: int
      Page: int }

let starts =
    JsonSerializer.Deserialize<Start list>(File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, "set.json")))

let saved (start: Start) =
    match Images.readSet (Path.Combine("I:/Repos/RPGGen/evals/runs", start.Run, "pages.jsonl")) with
    | Error error -> failwithf "%A" error
    | Ok stories ->
        stories
        |> Seq.pick (fun (name, seed, pages) ->
            if name = start.Scenario && seed = start.Seed then
                Some(pages |> List.ofSeq |> List.filter (fun page -> page.Number <= start.Page))
            else
                None)

let hour (world: World) =
    let minutes = World.minutes world.Clock % 1440
    $"{minutes / 60:D2}:{minutes % 60:D2}"

let pages = rows |> List.filter (fun row -> (field "Page" row).IsSome)
let first = pages |> List.filter (fun row -> number "Turn" row = 1)
let second = pages |> List.filter (fun row -> number "Turn" row = 2)

/// The event told at each start, by its index.
let planned =
    first
    |> List.choose (fun row ->
        if text "Arm" row = "told" && (field "Told" row).IsSome then
            Some(number "Start" row, read<NightEvent> "Told" row)
        else
            None)
    |> Map.ofList

let random = Random 3381
let shuffled items = items |> List.sortBy (fun _ -> random.Next())

let firstItems =
    first
    |> List.filter (fun row -> planned.ContainsKey(number "Start" row))
    |> shuffled
    |> List.mapi (fun index row -> $"P{index + 1}", row)

let secondItems = second |> shuffled |> List.mapi (fun index row -> $"S{index + 1}", row)

let sheet =
    [ for id, row in firstItems do
          let start = number "Start" row
          let page = read<Page> "Page" row
          let before = saved starts[start]
          let event = planned[start]
          let moment = if event.Moment = InTheNight then "in the night" else "as the party wakes"
          yield $"## {id}"
          yield $"THE PAGE BEFORE: {(List.last before).Narration}"
          let after = hour (Evolve.ofPages (before @ [ page ]))
          yield $"CLOCK BEFORE: {hour (Evolve.ofPages before)}. CLOCK AT THE PAGE'S END: {after}"
          yield text "Input" row |> sprintf "THE PLAYER WROTE: %s"
          yield $"PLANNED EVENT ({moment}; it may or may not be on this page): {event.What}"
          yield $"THE PAGE: {page.Narration}\n"
      for id, row in secondItems do
          let start = number "Start" row
          let told = first |> List.find (fun one -> number "Start" one = start && text "Arm" one = "told")
          yield $"## {id}"
          yield sprintf "THE FIRST PAGE: %s" (read<Page> "Page" told).Narration
          yield text "Input" row |> sprintf "THE PLAYER ANSWERED: %s"
          yield sprintf "THE SECOND PAGE: %s\n" (read<Page> "Page" row).Narration
      for row in rows |> List.filter (fun row -> (field "Drafts" row).IsSome) do
          let start = number "Start" row
          let world = Evolve.ofPages (saved starts[start])
          let arc = world.Arc.Value
          let name key = StoryArc.tryCast key arc |> Option.map _.Name |> Option.defaultValue "?"
          yield $"## D{start + 1}"
          yield $"THE STORY: {arc.Throughline}"

          for index, night in read<NightEvent list> "Drafts" row |> List.indexed do
              let after =
                  match night.After with
                  | Met key -> $"the party has met {name key}"
                  | Been key -> $"the party has been to {name key}"
                  | Joined key -> $"{name key} is in the party"

              let kind =
                  match night.Kind with
                  | Comes key -> $"{name key} comes or speaks"
                  | Dream -> "a dream"
                  | Sign -> "a sign"

              yield $"DRAFT {index + 1} (waits until {after}; {kind}; {night.Moment}): {night.What}"

          yield "" ]

File.WriteAllLines(Path.Combine(folder, "sheet.md"), sheet)

File.WriteAllLines(
    Path.Combine(folder, "key.tsv"),
    [ for id, row in firstItems @ secondItems do
          let start = number "Start" row
          sprintf "%s\t%d\t%s\t%A" id start (text "Arm" row) (planned.TryFind start |> Option.map _.Moment) ]
)

for row in rows do
    match field "Failed" row, field "Undue" row, field "Problem" row, field "Broken" row with
    | Some _, _, _, _ -> printfn "FAILED %s" (row.GetRawText())
    | _, Some _, _, _ -> printfn "UNDUE start %d" (number "Start" row)
    | _, _, Some problem, _ -> printfn "DRAFT PROBLEM start %d: %s" (number "Start" row) (problem.GetRawText())
    | _, _, _, Some broken when broken.GetArrayLength() > 0 ->
        printfn "BROKEN start %d %s: %s" (number "Start" row) (text "Arm" row) (broken.GetRawText())
    | _ -> ()

printfn "%d first pages, %d second pages, %d told" firstItems.Length secondItems.Length planned.Count
