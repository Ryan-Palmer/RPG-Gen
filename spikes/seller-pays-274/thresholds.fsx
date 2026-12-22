// #274, exploratory, no model: saved `sales` runs read again at other thresholds (play uses Rulings.answerThreshold). Counts only.
//   dotnet fsi spikes/seller-pays-274/thresholds.fsx <run folder> [<run folder>...]
#load "../refs.fsx"

open System.IO
open RPGGen.Core
open RPGGen.Engine
open RPGGen.Eval

for folder in fsi.CommandLineArgs[1..] do
    let outcomes =
        File.ReadAllLines(Path.Combine(folder, "outcomes.jsonl"))
        |> Array.toList
        |> List.map (Json.deserialize<SaleSet.Outcome> >> Result.defaultWith (fun error -> failwith $"{error}"))

    printfn "%s" (Path.GetFileName folder)

    for threshold in [ 0.6; 0.7; 0.75; 0.8; 0.85; 0.9; 0.95 ] do
        let summary =
            outcomes
            |> List.map (fun outcome -> { outcome with Turned = Odds.allAtLeast threshold Sales.answers "SELL" outcome.Odds })
            |> SaleSet.summarise

        let show (ratio: Stats.Ratio) = $"{ratio.Hits}/{ratio.Of}"
        printfn "  %.2f: sales %s, payments turned %s, neither turned %s" threshold (show summary.SalesCaught) (show summary.PaymentsTurned) (show summary.NeitherTurned)
