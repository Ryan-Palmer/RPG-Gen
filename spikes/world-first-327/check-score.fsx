// #327: does Gemma see which plans do not hang together? Scores the answers of check-ask.fsx against the blind readers' verdicts.
// Marks: docs/design/world-first.md section 16. No model.
// Usage: dotnet fsi spikes/world-first-327/check-score.fsx <runs folder> <answers.jsonl>
#load "../refs.fsx"

open System
open System.IO
open System.Text.Json.Nodes
open RPGGen.Engine

/// `No`: NO's share of YES and NO, the mean of the two orders. None: an order had no answer.
type Answer = { Run: string; World: string; Repeat: int; Wording: string; No: float option }

let runs = fsi.CommandLineArgs[1]
let answers = File.ReadAllLines fsi.CommandLineArgs[2] |> Array.toList |> List.map (Json.deserialize<Answer> >> Result.defaultWith failwith)

/// The folder, and its two counted readers.
let judged =
    [ "20261223-185618-327-run1", [ "answers1"; "answers2" ]
      "20261224-002334-327-tune/judged", [ "answers1"; "answers2" ]
      "20261224-183022-327-places-gate", [ "A1"; "A2" ] ]

/// Sound: both readers said that the plan hangs together. Broken: one of them or both said that it does not.
let sound =
    Map.ofList
        [ for run, readers in judged do
              let verdicts =
                  [ for reader in readers ->
                        let root = nonNull (JsonNode.Parse(File.ReadAllText(Path.Combine(runs, run, reader + ".json"))))
                        nonNull root["hangs"] ]
              for line in File.ReadAllLines(Path.Combine(runs, run, "key.txt")) do
                  // "compass-01 H 7", and in the last run "A dyers-01 P 8" (pack B has no rolled plans).
                  let parts = line.Split ' ' |> Array.toList
                  match (if parts.Length = 4 then (if parts.Head = "A" then parts.Tail else []) else parts) with
                  | [ number; ("S" | "P"); repeat ] when not (number.StartsWith "t-") ->
                      (run, number.Substring(0, number.LastIndexOf '-'), int repeat),
                      verdicts |> List.forall (fun (verdict: JsonNode) -> (nonNull verdict[number]).GetValue<bool>())
                  | _ -> () ]

let tuning = set [ "compass"; "bell"; "greyhollow" ]

let isSound (answer: Answer) = sound[answer.Run, answer.World, answer.Repeat]
/// A plan with no answer is not sent back.
let sentBack threshold (answer: Answer) = answer.No |> Option.exists (fun no -> no >= threshold)

/// Broken plans found, sound plans sent back, and how many there are of each.
let count threshold (answers: Answer list) =
    let good, broken = answers |> List.partition isSound
    (broken |> List.filter (sentBack threshold)).Length, broken.Length, (good |> List.filter (sentBack threshold)).Length, good.Length

let tune, test = answers |> List.partition (fun answer -> tuning.Contains answer.World)

/// On the tuning part only: the most broken plans found with at most one sound plan in ten sent back. A tie goes to fewer
/// sound plans sent back, then to the threshold nearest 0.5, then to the first wording.
let wording, threshold =
    [ for wording in answers |> List.map _.Wording |> List.distinct |> List.sort do
          let mine = tune |> List.filter (fun answer -> answer.Wording = wording)
          for step in 1..19 do
              let threshold = float step / 20.0
              let found, broken, wrong, good = count threshold mine
              if step % 2 = 0 then printfn $"tuning {wording} at {threshold:F2}: finds {found} of {broken}, sends back {wrong} of {good} sound"
              if 10 * wrong <= good then (-found, wrong, abs (step - 10), wording), (wording, threshold) ]
    |> List.minBy fst
    |> snd

let chosen = test |> List.filter (fun answer -> answer.Wording = wording)
let found, broken, wrong, good = count threshold chosen
printfn $"CHOSEN {wording} at {threshold:F2}; no answer for {(answers |> List.filter _.No.IsNone).Length} of {answers.Length}"
let word passed = if passed then "met" else "FAILED"
printfn $"MARK 1 finds {found} of {broken} broken plans (at least half): {word (2 * found >= broken)}"
printfn $"MARK 2 sends back {wrong} of {good} sound plans (at most one in ten): {word (10 * wrong <= good)}"
for run, plans in chosen |> List.groupBy _.Run do
    let found, broken, wrong, good = count threshold plans
    printfn $"  {run}: finds {found} of {broken}, sends back {wrong} of {good} sound"
