// The seven plans of arm L with the readers' words, one file to judge them by (#469, docs/design/event-place.md). No model.
// Usage: dotnet fsi spikes/event-place-469/seven.fsx spikes/event-place-469/run4
open System
open System.IO
open System.Text.Json

let private folder = (fsi.CommandLineArgs |> Array.skip 1)[0]

let private rows (file: string) =
    [ for line in File.ReadAllLines(Path.Combine(folder, file)) do
          if line.Trim() <> "" then
              yield line.Split '\t' |> Array.map (fun cell -> cell.Trim().Trim('`')) ]

let private byNumber (file: string) =
    rows file |> List.map (fun row -> row[0], row) |> Map.ofList

let private said (node: JsonElement) (name: string) =
    match node.TryGetProperty name with
    | true, value -> value.GetString() |> Option.ofObj |> Option.defaultValue ""
    | _ -> ""

let private items (node: JsonElement) (name: string) = [ for item in node.GetProperty(name).EnumerateArray() -> item ]

let private fitKey, private threadKey, private retoldKey =
    rows "fit-key.tsv", rows "thread-key.tsv", rows "retold-key.tsv"

let private fit = [ byNumber "fit-1.tsv"; byNumber "fit-2.tsv" ]
let private thread = [ byNumber "thread-1.tsv"; byNumber "thread-2.tsv" ]
let private retold = [ byNumber "retold-1.tsv"; byNumber "retold-2.tsv" ]

/// The event's words on each numbered item of the fit sheet.
let private sheet =
    File.ReadAllText(Path.Combine(folder, "fit.md")).Split("# PLAN ", StringSplitOptions.RemoveEmptyEntries)
    |> Array.map (fun block ->
        let lines = block.Split '\n' |> Array.map _.Trim()
        let event = lines |> Array.find _.StartsWith("THE EVENT")
        lines[0], event.Substring(event.IndexOf("): ") + 3).Trim())
    |> Map.ofArray

let private verdicts (readers: Map<string, string array> list) (number: string) (from: int) =
    readers |> List.map (fun reader -> String.concat ": " reader[number].[from..]) |> String.concat "; "

let private planText (plan: JsonElement) =
    let world, start = said plan "World", said plan "Start"
    let way = [ for one in items plan "Way" -> one.GetString() |> Option.ofObj |> Option.defaultValue "" ]
    let cast = items plan "Cast"

    let row (name: string) =
        cast
        |> List.tryFind (fun entry -> String.Equals(said entry "Name", name, StringComparison.OrdinalIgnoreCase))
        |> Option.map (fun entry ->
            let kind = if said entry "Kind" = "CastPlace" then "" else " (in the cast as " + (said entry "Kind") + ")"
            said entry "Role" + kind)
        |> Option.defaultValue (if name = start then said plan "StartText" else "no row in the cast")

    let number (key: string array list) (arm: string) =
        (key |> List.find (fun line -> line[1] = arm && line[2] = world))[0]

    [ yield $"""## {world}: {said plan "Title"}"""
      yield ""
      yield $"""**Start:** {start}. {said plan "StartText"}"""
      yield ""
      yield $"""**The story:** {said plan "Throughline"}"""
      yield ""
      yield $"""**One story?** {verdicts thread (number threadKey "J") 1}"""
      yield ""
      yield $"""**Ending told early?** {verdicts retold (number retoldKey "L") 1}"""
      yield ""

      let actOne = items plan "Events" |> List.filter (fun event -> event.GetProperty("Act").GetInt32() = 1)

      for index, event in List.indexed actOne do
          let place = way[index]
          let what = (said event "What").Trim()
          let ends = event.GetProperty("Turn").GetBoolean()
          let label = if ends then "**Ending**" else $"{index + 1}."
          yield $"{label} *{place}:* {what}"
          yield $"   - The stop: {row place}"

          let found =
              fitKey
              |> List.tryFind (fun line -> line[1] = "J" && line[2] = world && line[5] = place && sheet[line[0]] = what)

          match found with
          | Some line -> yield $"   - Readers: {verdicts fit line[0] 1}"
          | None -> ()

          yield "" ]

let private head =
    [ "# Round 4: the seven plans of arm L, with the readers' words (#469)"
      ""
      "Under each event: the stop's own row in the plan's cast (what is there, who lives there), then what each of two"
      "blind readers answered when asked whether the event happens at that place (where, how far, why). The call also"
      "wrote how each stop is reached from the one before; that was not kept."
      "" ]

File.WriteAllLines(
    Path.Combine(folder, "seven-plans.md"),
    head
    @ [ for line in File.ReadAllLines(Path.Combine(folder, "L.jsonl")) do
            yield! planText (JsonDocument.Parse(line).RootElement) ]
)

printfn "written"
