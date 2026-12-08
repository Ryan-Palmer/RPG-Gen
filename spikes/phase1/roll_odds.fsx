// Spike (8 Dec), F# port of roll_odds.py: the roll check measured with the shipped code (Prompts.rollRule,
// Prompts.rollQuestion, Llm.firstWordOdds, Mechanics.settleByOdds). Cases: every Easy check the Interpreter gave in
// the saved labelled runs below (read with our own PlannedAction type), asked about the player's words for a
// single action, otherwise the action's intent, as the pipeline does. Prints p(no roll) in both orders and how
// many checks of each label class a threshold would turn into no roll: on items that need a roll, that is a miss.
// Build first (dotnet build RPGGen.slnx), then: dotnet fsi spikes/phase1/roll_odds.fsx
#load "../refs.fsx"

open System
open System.IO
open System.Net.Http
open System.Text.Json
open System.Threading
open RPGGen.Core
open RPGGen.Engine

let root = Path.GetFullPath(Path.Combine(__SOURCE_DIRECTORY__, "..", ".."))

let runs =
    [ "20261208-111530-head-a"; "20261208-111804-head-b"; "20261208-123424-head-c"; "20261208-123704-head-d"
      "20261208-124429-copier-a"; "20261208-124952-copier-b"; "20261208-133012-rules-a"
      "20261208-124741-confirm-copier"; "20261208-133328-confirm-rules" ]

type Case = { Text: string; LabelClass: string; Check: CheckKind }

let text (element: JsonElement) = element.GetString() |> Option.ofObj |> Option.defaultValue ""

/// The first time each question text appears, in run order.
let cases =
    [ for run in runs do
          for line in File.ReadLines(Path.Combine(root, "evals", "runs", run, "outcomes.jsonl")) do
              let outcome = JsonDocument.Parse(line).RootElement
              let item = outcome.GetProperty "Item"
              let input = text (item.GetProperty "Input")
              let labelClass = (text (item.GetProperty "Label")).Split(':')[0]

              match Json.deserialize<PlannedAction list> (outcome.GetProperty("Actions").GetRawText()) with
              | Ok actions ->
                  for action in actions do
                      match action.Kind with
                      | Check(_, check, Easy, _) ->
                          let question = if actions.Length = 1 then input else action.Intent
                          { Text = question; LabelClass = labelClass; Check = check }
                      | _ -> ()
              | Error _ -> () ]
    |> List.distinctBy _.Text

let http = new HttpClient()

/// The odds of ROLL and NO, ROLL offered first and then NO first.
let oddsFor question =
    [ for rollFirst in [ true; false ] ->
          let odds, _ =
              (Llm.firstWordOdds http Llm.defaults "rollcheck" Prompts.rollRule (Prompts.rollQuestion question rollFirst)
                  [ "ROLL"; "NO" ] CancellationToken.None).Result

          odds |> Option.map (fun answers -> answers["ROLL"], answers["NO"]) ]

let noRollShare (odds: (float * float) option) =
    odds |> Option.map (fun (roll, no) -> if roll + no > 0.0 then no / (roll + no) else 0.5)

let measured =
    [ for case in cases ->
          let odds = oddsFor case.Text
          let shares = odds |> List.map noRollShare
          let lowest = shares |> List.map (Option.defaultValue 0.0) |> List.min
          // What the shipped rule does at its threshold: Some = the roll is dropped.
          let action = { Actor = CharacterId "x"; Intent = case.Text; Kind = Check("", case.Check, Easy, Normal) }
          case, shares, lowest, (Mechanics.settleByOdds action odds).IsSome ]
    |> List.sortBy (fun (_, _, lowest, _) -> lowest)

for case, shares, _, dropped in measured do
    let shown = shares |> List.map (Option.map (sprintf "%.2f") >> Option.defaultValue "none") |> String.concat "/"
    let mark = if dropped then " DROP" else ""
    printfn $"pNO {shown} [{case.LabelClass,-7}] {case.Text}{mark}"

printfn $"{Environment.NewLine}unique Easy checks: {measured.Length}"

let byClass (keep: float -> bool) =
    measured
    |> List.groupBy (fun (case, _, _, _) -> case.LabelClass)
    |> List.sortBy fst
    |> List.map (fun (labelClass, rows) ->
        let below = rows |> List.filter (fun (_, _, lowest, _) -> keep lowest) |> List.length
        $"{labelClass} {below}/{rows.Length}")
    |> String.concat ", "

for threshold in [ 0.5; 0.7; 0.8; 0.9; 0.95 ] do
    printfn $"threshold {threshold}: no roll for {byClass (fun lowest -> lowest >= threshold)}"

let shipped =
    measured
    |> List.groupBy (fun (case, _, _, _) -> case.LabelClass)
    |> List.sortBy fst
    |> List.map (fun (labelClass, rows) ->
        $"{labelClass} {rows |> List.filter (fun (_, _, _, dropped) -> dropped) |> List.length}/{rows.Length}")
    |> String.concat ", "

printfn $"shipped rule (Mechanics.settleByOdds at {Mechanics.rollCheckThreshold}): no roll for {shipped}"
