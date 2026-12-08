// Spike (8 Dec), F# port of rest_odds.py: the rest side question measured with the shipped code (Mechanics.mayRest,
// Prompts.restRule/restQuestion/restOrders, Llm.firstWordOdds, Mechanics.restVerdict). Cases: every scripted or
// labelled line with a rest word, with hand labels for the dev scripts. `fresh` as an argument runs instead the 30
// lines in rest_fresh.json that the rule's author never saw (the clean test).
// Build first (dotnet build RPGGen.slnx), then: dotnet fsi spikes/phase1/rest_odds.fsx [fresh]
#load "../refs.fsx"

open System
open System.IO
open System.Net.Http
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine

let root = Path.GetFullPath(Path.Combine(__SOURCE_DIRECTORY__, "..", ".."))

let readJson (path: string) =
    JsonDocument.Parse(File.ReadAllText(Path.Combine(root, path))).RootElement.Clone()

let text (element: JsonElement) = element.GetString() |> Option.ofObj |> Option.defaultValue ""

/// The expected verdict for a label, None for labels that say nothing about rests.
let fromLabel =
    function
    | "rest:long" -> Some(Some LongRest)
    | "rest:short" -> Some(Some ShortRest)
    | "no-rest" -> Some None
    | _ -> None

/// Dev-script lines read by eye (a rest word but no label of their own).
let byHand =
    Map
        [ "We find somewhere safe to rest until dawn.", Some LongRest
          "We make camp for the night in a sheltered spot.", Some LongRest
          "We take a short rest and talk about what we have found so far.", Some ShortRest
          "We take a short rest to tend any hurts.", Some ShortRest
          "We rest for an hour in the lee of the rocks.", Some ShortRest
          "Hilde makes camp and they sleep until morning.", Some LongRest
          // A minute or two, not an hour (the one-hour rule).
          "Pip and Hilde share a waterskin and catch their breath.", None ]

let developmentCases =
    let scripted =
        [ for file in Directory.GetFiles(Path.Combine(root, "evals", "scenarios", "dev"), "*.json") do
              for line in (readJson file).GetProperty("script").EnumerateArray() do
                  let input = text line
                  if Mechanics.mayRest input then
                      // A rest word but no rest ("nearest", "that night") unless read by eye.
                      input, byHand.TryFind input |> Option.defaultValue None ]

    let labelled =
        [ for file in [ "interpreter.json"; "interpreter-confirm.json" ] do
              for item in (readJson (Path.Combine("evals", "labelled", file))).GetProperty("items").EnumerateArray() do
                  let input = text (item.GetProperty "input")

                  match fromLabel (text (item.GetProperty "label")) with
                  | Some expected -> input, expected
                  | None when Mechanics.mayRest input -> input, byHand.TryFind input |> Option.defaultValue None
                  | None -> () ]

    // Labelled lines win over the dev scripts' guesses; each line once.
    labelled @ scripted |> List.distinctBy fst

let freshCases =
    [ for item in (readJson "spikes/phase1/rest_fresh.json").EnumerateArray() ->
          text (item.GetProperty "input"), fromLabel (text (item.GetProperty "label")) |> Option.flatten ]

let cases = if fsi.CommandLineArgs |> Array.contains "fresh" then freshCases else developmentCases

let http = new HttpClient()

let oddsFor input =
    [ for order in Prompts.restOrders ->
          let odds, _ =
              (Llm.firstWordOdds http Llm.defaults "restcheck" Prompts.restRule (Prompts.restQuestion input order)
                  [ "LONG"; "SHORT"; "NO" ] CancellationToken.None).Result

          odds ]

let show (verdict: RestKind option) =
    match verdict with
    | Some LongRest -> "LONG"
    | Some ShortRest -> "SHORT"
    | None -> "NO"

let share (answer: string) (odds: Map<string, float> option) =
    match odds with
    | Some answers ->
        let get key = answers.TryFind key |> Option.defaultValue 0.0
        sprintf "%.2f" (get answer / max 1e-9 (get "LONG" + get "SHORT" + get "NO"))
    | None -> "none"

let results =
    [ for input, expected in cases ->
          let odds = oddsFor input
          let got = Mechanics.restVerdict odds
          let flag = if got = expected then "" else "   <-- WRONG"
          let shares answer = odds |> List.map (share answer) |> String.concat "/"
          printfn $"""want {show expected,-5} got {show got,-5} LONG {shares "LONG"} SHORT {shares "SHORT"} | {input}{flag}"""
          show expected, got = expected ]

/// expected answer -> (right, total)
let tally =
    results
    |> List.fold
        (fun (counts: Map<string, int * int>) (expected, right) ->
            let rightSoFar, total = counts.TryFind expected |> Option.defaultValue (0, 0)
            counts.Add(expected, ((if right then rightSoFar + 1 else rightSoFar), total + 1)))
        Map.empty

let score answer =
    tally.TryFind answer |> Option.map (fun (right, total) -> $"{right}/{total}") |> Option.defaultValue "0/0"

printfn $"""{Environment.NewLine}threshold {Mechanics.restThreshold}: LONG {score "LONG"}, SHORT {score "SHORT"}, NO {score "NO"}"""
