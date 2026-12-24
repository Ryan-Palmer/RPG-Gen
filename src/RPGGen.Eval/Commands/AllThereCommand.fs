/// The `all-there` command (#435, docs/design/on-the-way-cause.md): did they all go? Asked of the frozen gate files of #391
/// (`who-gate.json`, `who-gate-more.json`), on the pages where the Resolver's own answer moved the party, by the app's own code
/// (Settle.askAllThere). Prints and saves ids and odds, never a page's text.
module RPGGen.Eval.AllThereCommand

open System
open System.IO
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine

type Item =
    {
        Id: string
        /// Everybody went, by two blind readers.
        AllWent: bool
        Question: AllThere.Question
    }

let private read (file: string) =
    use doc =
        JsonDocument.Parse(File.ReadAllText(Path.Combine(Context.repoRoot, "evals", "labelled", file + ".json")))

    [ for entry in doc.RootElement.GetProperty("items").EnumerateArray() do
          let text (name: string) =
              match entry.TryGetProperty name with
              | true, value when value.ValueKind = JsonValueKind.String -> value.GetString() |> string
              | _ -> ""

          let texts (name: string) =
              [ for value in entry.GetProperty(name).EnumerateArray() -> value.GetString() |> string ]

          let here, movedTo = text "here", text "movedTo"
          let byQuestion = entry.GetProperty("byQuestion").ValueKind = JsonValueKind.True

          if movedTo <> "" && movedTo <> here && not byQuestion then
              // "the stairs down -> The Low Hall"
              let nextDoor =
                  texts "exits"
                  |> List.map (fun way -> way.Substring(way.LastIndexOf("-> ", StringComparison.Ordinal) + 3))

              let place: Location =
                  { Id = LocationId here
                    Name = here
                    Description = text "hereIs"
                    Visual = ""
                    Exits = []
                    Tags = Set.empty }

              { Id = text "id"
                AllWent = text "who" = "ALL"
                Question =
                  AllThere.question
                      place
                      movedTo
                      (texts "made" @ nextDoor)
                      (texts "party")
                      (texts "earlier")
                      (text "input")
                      (text "beat") } ]

let items () = [ "who-gate"; "who-gate-more" ] |> List.collect read

/// `all-there --check`: what would be asked (no model).
let check () =
    let went, others = items () |> List.partition _.AllWent
    let lines (some: Item list) = some |> List.distinctBy _.Question.Input |> List.length

    printfn
        $"all went: {went.Length} pages of {lines went} lines; not all: {others.Length} pages of {lines others} lines"

    0

type Outcome =
    { Id: string
      AllWent: bool
      Held: bool
      Odds: Map<string, float> option list list
      Seconds: float }

/// The marks, set before the run: C1 held where not everybody went, C2 held for nothing (over pages, and as the mean over the
/// player's lines), C3 the time.
type Summary =
    { Held: Stats.Ratio
      HeldForNothing: Stats.Ratio
      HeldForNothingByLine: float
      SecondsP95: float
      C1: bool
      C2: bool
      C3: bool }

let summarise (items: Item list) (outcomes: Outcome list) =
    let line = items |> List.map (fun item -> item.Id, item.Question.Input) |> Map.ofList
    let went, others = outcomes |> List.partition _.AllWent
    let held (some: Outcome list) = some |> List.filter _.Held |> List.length

    let byLine =
        went
        |> List.groupBy (fun outcome -> line[outcome.Id])
        |> List.averageBy (fun (_, some) -> float (held some) / float some.Length)

    let p95 = outcomes |> List.map _.Seconds |> Stats.percentile 0.95

    { Held = Stats.ratio (held others) others.Length
      HeldForNothing = Stats.ratio (held went) went.Length
      HeldForNothingByLine = byLine
      SecondsP95 = p95
      C1 = held others >= 28
      C2 = held went <= 20 && byLine <= 0.2
      C3 = p95 <= 1.0 }

let run (label: string) =
    task {
        let items = items ()
        let! run = SetRun.start "all-there" "who-gate, who-gate-more" $"{items.Length} moves" 1 label

        let! outcomes =
            items
            |> SetRun.ask run (fun _ item ->
                task {
                    let started = Diagnostics.Stopwatch.StartNew()
                    let! held, odds, _ = Settle.askAllThere run.Engine item.Question CancellationToken.None

                    return
                        { Id = item.Id
                          AllWent = item.AllWent
                          Held = held
                          Odds = odds
                          Seconds = started.Elapsed.TotalSeconds }
                })

        let summary = summarise items outcomes

        return
            SetRun.finish
                run
                summary
                {| C1Held = $"{Stats.format summary.Held}, at least 28: {summary.C1}"
                   C2HeldForNothing =
                    $"{Stats.format summary.HeldForNothing}, as the mean over lines {summary.HeldForNothingByLine:P0}; at most 20, and 20%%: {summary.C2}"
                   C3SecondsP95 = $"{summary.SecondsP95:F2}, at most 1: {summary.C3}"
                   NoOdds =
                    outcomes
                    |> List.filter (fun outcome -> outcome.Odds |> List.exists (List.exists _.IsNone))
                    |> List.map _.Id |}
    }
