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
open RPGGen.Core
open RPGGen.Engine

let private here = __SOURCE_DIRECTORY__
let private http = new HttpClient(Timeout = TimeSpan.FromMinutes 5.0)
let private engine = Shared.create http Llm.defaults

/// A wording to try, in the shape of ArrivalPrompts' questions.
let private candidate (question: string -> string) (yes: string) (no: string -> string) (place: string) (input: string) (order: string list) =
    let options = Map [ "YES", yes; "NO", no place ]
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
          (fun _ -> "they stay at it and do something there")
      // The built words with one sentence more.
      "added",
      candidate
          (fun place ->
              $"Do these words take the heroes away from {place}, or set them to fight, to flee or to sleep? To move about, to search or to climb at {place} does not take them away.")
          "they leave, set out for somewhere else, fight, flee or sleep"
          (fun _ -> "the heroes stay where they are and do something there")
      // The built question, and only the answers say more.
      "answers",
      candidate
          (fun place -> $"Do these words take the heroes away from {place}, or set them to fight, to flee or to sleep?")
          "they go to another place, or fight, flee or sleep"
          (fun place -> $"they are still at {place} after it, even if they move about, climb or go further in")
      // Where are they when it is done?
      "still",
      candidate
          (fun place ->
              $"When the heroes have done what these words say, have they gone from {place}, or are they fighting, fleeing or asleep?")
          "gone to another place, or fighting, fleeing or asleep"
          (fun place -> $"still at {place}, awake and not fighting")
      // "answers", with the ways of leaving named.
      "named",
      candidate
          (fun place -> $"Do these words take the heroes away from {place}, or set them to fight, to flee or to sleep?")
          "they go to another place (home, back, into a building, after somebody), or hide, fight, flee or sleep"
          (fun place -> $"they are still at {place} after it, even if they move about, climb or go further in")
      // "answers", asked of somewhere outside.
      "outside",
      candidate
          (fun place ->
              $"Do these words take the heroes somewhere outside {place}, or set them to fight, to flee or to sleep?")
          "they go somewhere outside it, or fight, flee or sleep"
          (fun place -> $"they are still at {place} after it, even if they move about, climb or go further in") ]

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
