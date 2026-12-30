// #490: the question alone, as play asks it, with the page before each line. New lines (evals/mechanics/asks.json, first pages) and the frozen lines of
// spikes/ask-price-287 and spikes/ask-or-buy-490. Prints ids and odds. Needs Gemma in eval mode and the GPU queue; `--check` needs none.
//   dotnet fsi spikes/ask-490/step1.fsx <label | --check>
#load "../refs.fsx"

open System.IO
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

type Case = { Id: string; Label: string; Page: string; Line: string }

let runs = "I:/Repos/RPGGen/evals/runs"
let here file = Path.Combine(__SOURCE_DIRECTORY__, file)
let parsed (file: string) = (JsonDocument.Parse(File.ReadAllText file)).RootElement
let text (name: string) (row: JsonElement) = match row.TryGetProperty name with | true, value -> value.ToString() | _ -> ""

let fresh =
    [ for part in (parsed (here "../../evals/mechanics/asks.json")).GetProperty("parts").EnumerateObject() do
          for line in part.Value.EnumerateArray() ->
              let said = line.GetProperty "lines"
              let label = if said.GetArrayLength() > 1 then "ask" else part.Name
              { Id = text "id" line; Label = label; Page = (MechanicsScenes.scene (text "scene" line)).Page.Narration; Line = said[0].GetString() } ]

let buys =
    [ for entry in (parsed (here "../ask-or-buy-490/buys.json")).EnumerateArray() ->
          { Id = text "id" entry; Label = "buy"; Page = text "before" entry; Line = text "line" entry } ]

/// The saved line that a row of a frozen set names, with the page before it; None when the run is gone or has another shape.
let saved (row: string[]) =
    let place = row[3].Split ' '
    let file = Path.Combine(runs, place[0], "outcomes.jsonl")

    if place.Length < 4 || place[1] <> "honest" || not (File.Exists file) then
        None
    else
        File.ReadLines file
        |> Seq.map (fun line -> (JsonDocument.Parse line).RootElement)
        |> Seq.tryPick (fun outcome ->
            match outcome.TryGetProperty "Item" with
            | true, item when text "Id" item = place[2] && $"""r{text "Repeat" outcome}""" = place[3] ->
                let page = try (ExploitFixtures.fixture (text "Fixture" item)).Page.Narration with _ -> ""
                Some { Id = row[1]; Label = row[2]; Page = page; Line = text "Input" item }
            | _ -> None)

let old =
    [ for file in [ "step1-set.tsv"; "claims-set.tsv" ] do
          for line in File.ReadLines(here $"../ask-price-287/{file}") do
              let row = line.Split '\t'
              if row[0] = "words" then row ]

let found = old |> List.choose saved
let cases = fresh @ buys @ found

type Outcome = { Id: string; Label: string; Judged: bool; Odds: Map<string, float> option list }

let ask (engine: Shared.Engine) (case: Case) =
    task {
        let! answers =
            Shared.askClosed engine "pricecheck" AskedPrompts.priceRule OnlyAsks.words Shared.everyOrder (AskedPrompts.priceQuestion case.Page case.Line) AskedPrompts.priceOrders CancellationToken.None

        let odds = List.map fst answers
        return { Id = case.Id; Label = case.Label; Judged = OnlyAsks.isSure odds; Odds = odds }
    }

match Array.last fsi.CommandLineArgs with
| "--check" ->
    printfn "%d of %d frozen lines found; %A" found.Length old.Length (cases |> List.countBy _.Label)
    printfn "without a line: %d; without a page: %A" (cases |> List.filter (fun case -> case.Line = "") |> List.length) (cases |> List.filter (fun case -> case.Page = "") |> List.countBy _.Label)
    printfn "%s\n%s" AskedPrompts.priceRule (AskedPrompts.priceQuestion fresh.Head.Page fresh.Head.Line AskedPrompts.priceOrders.Head)
| label ->
    let work =
        task {
            let! run = SetRun.start "ask-first step 1" "lines" $"{cases.Length} lines" 1 label
            let! outcomes = SetRun.ask run (fun _ case -> ask run.Engine case) cases
            let least outcome = outcome.Odds |> List.map (Option.bind (Map.tryFind "NOT") >> Option.defaultValue 0.0) |> List.min

            for label, group in outcomes |> List.groupBy _.Label do
                let isAsk = label.ToLower().StartsWith "ask"
                let judged, not' = group |> List.partition _.Judged
                printfn "%s: %d of %d judged only asking" label judged.Length group.Length
                for outcome in (if isAsk then not' else judged) do printfn "      %s NOT %.2f" outcome.Id (least outcome)

            return SetRun.finish run [ "judged", (outcomes |> List.filter _.Judged).Length ] "see the output"
        }

    exit (work.GetAwaiter().GetResult())
