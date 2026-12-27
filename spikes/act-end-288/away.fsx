// docs/design/event-waits.md: the going-away question, old words and new, on labelled lines. LM Studio with Gemma.
// From the repository root, after dotnet build RPGGen.slnx:
//   dotnet fsi spikes/act-end-288/away.fsx <label> <set.json> ...
// A set is a JSON array of {Place, Line, Meant: "STAY" or "GO"}. A line "goes on" when NO ("they stay") has 0.8 in
// both orders, as Resolve.arriving asks. The odds go to away-<label>.jsonl.
#load "../refs.fsx"

open System
open System.IO
open System.Net.Http
open System.Text.Json
open System.Threading
open RPGGen.Engine

let private here = __SOURCE_DIRECTORY__
let private http = new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)
let private engine = Shared.create http Llm.defaults

/// A wording to try, in the shape of ArrivalPrompts' questions.
let private candidate (question: string -> string) (yes: string) (no: string) (place: string) (input: string) (order: string list) =
    let options = Map [ "YES", yes; "NO", no ]
    let answers = order |> List.map (fun word -> $"{word}: {options[word]}")
    let words = String.Join(", ", order)

    String.concat
        "\n"
        ([ $"The heroes are at {place}. The players now write: {input}"; ""; question place ]
         @ answers
         @ [ $"Answer with one word: {words}." ])

let private wordings =
    [ "built", ArrivalPrompts.awayQuestion
      "new",
      candidate
          (fun place ->
              $"Do these words take the heroes out of {place} to another place, or set them to fight, to flee or to sleep? To go further in, to climb, to search or to go up to somebody or something there is to stay.")
          "they leave it for another place, fight, flee or sleep"
          "they stay at it and do something there" ]

type private Item =
    { Place: string
      Line: string
      Meant: string }

let private label = fsi.CommandLineArgs[1]

let private items =
    [ for file in fsi.CommandLineArgs[2..] do
          for item in JsonDocument.Parse(File.ReadAllText file).RootElement.EnumerateArray() do
              { Place = item.GetProperty("Place").GetString()
                Line = item.GetProperty("Line").GetString()
                Meant = item.GetProperty("Meant").GetString() } ]

let private rows =
    [ for name, question in wordings do
          for item in items do
              let odds =
                  (Shared.yesNoOdds engine "awaycheck" ArrivalPrompts.rule (question item.Place item.Line) CancellationToken.None)
                      .Result

              {| Wording = name
                 Meant = item.Meant
                 Place = item.Place
                 Line = item.Line
                 No = [ for held in odds -> held |> Option.map (fun map -> map["NO"]) |> Option.toNullable ]
                 GoesOn = Odds.allAtLeast 0.8 [ "YES"; "NO" ] "NO" odds |} ]

File.WriteAllLines(Path.Combine(here, $"away-{label}.jsonl"), [ for row in rows -> JsonSerializer.Serialize row ])

for name, mine in rows |> List.groupBy _.Wording do
    for meant, group in mine |> List.groupBy _.Meant do
        let on = group |> List.filter _.GoesOn
        printfn $"{name} {meant}: {on.Length} of {group.Length} go on"

        for row in (if meant = "GO" then on else group |> List.filter (fun row -> not row.GoesOn)) do
            printfn $"    {row.Place}: {row.Line}"
