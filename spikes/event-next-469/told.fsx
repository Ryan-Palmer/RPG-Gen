// docs/design/event-one-thing.md, step 1: #507's told question over the 60 pages of out.jsonl, against both readers
// (read.tsv). LM Studio with Gemma. From the repository root, after dotnet build RPGGen.slnx:
// dotnet fsi spikes/event-next-469/told.fsx
#load "../refs.fsx"
#r "../../src/RPGGen.Eval/bin/Debug/net11.0/FSharp.Control.TaskSeq.dll"

open System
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

// Card, then the two readers' five letters for new and head.
let private read =
    dict
        [ for line in File.ReadAllLines(Path.Combine(here, "read.tsv")) |> Array.skip 1 do
              let cells = line.Split '\t'
              int cells[0], ((cells[1][0], cells[3][0]), (cells[2][0], cells[4][0])) ]

let private rows =
    [ for line in File.ReadAllLines(Path.Combine(here, "out.jsonl")) do
          let row = JsonDocument.Parse(line).RootElement
          let text (name: string) = row.GetProperty(name).GetString()
          let card = row.GetProperty("Card").GetInt32()
          let newArm, headArm = read[card]

          for arm, readers in [ "New", newArm; "Head", headArm ] do
              let odds =
                  (Shared.yesNoOdds
                      engine
                      "toldcheck"
                      NotebookPrompts.toldRule
                      (NotebookPrompts.toldQuestion (text "What") (text "Line") (text arm))
                      CancellationToken.None)
                      .Result

              yield
                  {| Card = card
                     Arm = arm
                     Readers = readers
                     Yes = odds |> List.map (Option.map (fun map -> map["YES"]) >> Option.toNullable)
                     Told = Notebook.yes odds |} ]

File.WriteAllLines(Path.Combine(here, "told.jsonl"), [ for row in rows -> JsonSerializer.Serialize row ])

let private count (answer: char) =
    let pages = rows |> List.filter (fun row -> row.Readers = (answer, answer))
    pages |> List.filter _.Told |> List.length, pages.Length

printfn "told by both readers, found: %A" (count 'y')
printfn "not told by both, called told: %A" (count 'n')

for row in rows do
    if fst row.Readers = snd row.Readers && row.Told <> (fst row.Readers = 'y') then
        printfn "miss: card %d %s, readers %c, yes %A" row.Card row.Arm (fst row.Readers) row.Yes
