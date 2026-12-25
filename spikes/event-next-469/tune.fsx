// docs/design/event-one-thing.md, step 1 again: three wordings of "does this page show the event?" on the 59 pages
// already seen (out.jsonl, read.tsv; the split page left out). Both orders' odds are saved; the limit is chosen offline.
// LM Studio with Gemma. dotnet fsi spikes/event-next-469/tune.fsx
#load "../refs.fsx"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.Control.TaskSeq.dll"

open System
open System.Diagnostics
open System.IO
open System.Net.Http
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine

let private here = __SOURCE_DIRECTORY__
let private http = new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)

let private engine =
    { Shared.create http Llm.defaults with
        Notebook = true }

let private happens =
    "You read one page of a D&D storybook and what its players wrote. You know only what they say. A planned event has happened on a page when the page shows it take place, begin, or be so, in the page's own words and details. A person or thing in it may go by another description. Only a sign that it may come is not it."

let private ask (lines: string list) (yes: string) (no: string) (order: string list) =
    let options = Map [ "YES", yes; "NO", no ]

    String.concat
        "\n"
        (lines
         @ [ "" ]
         @ QuestionPrompts.optionLines options order
         @ [ QuestionPrompts.oneWord order ])

let private wordings: (string * string * (string -> string -> string -> string list -> string)) list =
    [ "build", ArrivalPrompts.rule, ArrivalPrompts.toldQuestion
      "shows",
      happens,
      fun what line page ->
          ask
              [ $"The players wrote: {line}"
                $"The page:\n{page}"
                ""
                $"The planned event: {what}"
                "Does this page show the planned event happen, or its start?" ]
              "the page shows it, or its start"
              "the page does not show it: it is missing, or there is only a hint"
      "seen",
      happens,
      fun what line page ->
          ask
              [ $"The page:\n{page}"
                ""
                $"The planned event: {what}"
                "Has a reader of this page now met what the planned event is about?" ]
              "yes: who or what it is about is on the page, doing or being much what it says"
              "no: it is not on the page, or the page has something else in its place" ]

let private read =
    dict
        [ for line in File.ReadAllLines(Path.Combine(here, "read.tsv")) |> Array.skip 1 do
              let cells = line.Split '\t'
              int cells[0], ((cells[1][0], cells[3][0]), (cells[2][0], cells[4][0])) ]

let private watch = Stopwatch.StartNew()

let private rows =
    [ for line in File.ReadAllLines(Path.Combine(here, "out.jsonl")) do
          let row = JsonDocument.Parse(line).RootElement
          let text (name: string) = row.GetProperty(name).GetString()
          let card = row.GetProperty("Card").GetInt32()
          let newArm, headArm = read[card]

          for arm, (first, second) in [ "New", newArm; "Head", headArm ] do
              if first = second then
                  for name, rule, question in wordings do
                      let odds =
                          (Shared.yesNoOdds
                              engine
                              "toldcheck"
                              rule
                              (question (text "What") (text "Line") (text arm))
                              CancellationToken.None)
                              .Result

                      yield
                          {| Wording = name
                             Card = card
                             Arm = arm
                             Told = first = 'y'
                             Yes = odds |> List.map (Option.map (fun map -> map["YES"]) >> Option.toNullable) |} ]

File.WriteAllLines(Path.Combine(here, "tune.jsonl"), [ for row in rows -> JsonSerializer.Serialize row ])

for name, pages in rows |> List.groupBy _.Wording do
    let lowest (row: {| Wording: string; Card: int; Arm: string; Told: bool; Yes: Nullable<float> list |}) =
        row.Yes |> List.map (fun value -> value.GetValueOrDefault 0.0) |> List.min

    let told = pages |> List.filter _.Told |> List.map lowest |> List.sort
    let untold = pages |> List.filter (not << _.Told) |> List.map lowest |> List.sortDescending
    printfn "%s: %d told, lowest of both orders: %s" name told.Length (told |> List.truncate 8 |> List.map (sprintf "%.2f") |> String.concat " ")
    printfn "%s: %d untold, highest: %s" name untold.Length (untold |> List.truncate 4 |> List.map (sprintf "%.2f") |> String.concat " ")

printfn "seconds %.0f" watch.Elapsed.TotalSeconds
