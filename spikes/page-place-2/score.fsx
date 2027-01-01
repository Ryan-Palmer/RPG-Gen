/// The marks of page-place-2.md on a run's answers. No model.
///   dotnet fsi spikes/page-place-2/score.fsx <tune.tsv|blind.tsv> <out.jsonl> [least share, 0.9 | --step]
open System.IO
open System.Text.Json
let args = fsi.CommandLineArgs |> Array.tail
let least = if args.Length > 2 && args[2] <> "--step" then float args[2] else 0.9
let marks = File.ReadAllLines args[0] |> Array.map (fun line -> let cell = line.Split '\t' in String.concat "\t" cell[..2], (cell[3], cell[4], cell[5])) |> Map.ofArray
let rows =
    [ for line in File.ReadAllLines args[1] do
          let root = (JsonDocument.Parse line).RootElement
          let orders = [ for order in root.GetProperty("odds").EnumerateArray() -> [ for odd in order.EnumerateObject() -> odd.Name, odd.Value.GetDouble() ] |> Map.ofList ]
          let sure = (if orders.IsEmpty then Map.empty else orders.Head) |> Map.toList |> List.map fst |> List.tryFind (fun name -> orders |> List.forall (fun order -> order[name] >= least * (order.Values |> Seq.sum)))
          string (root.GetProperty("key").GetString()), sure, orders, root.GetProperty("seconds").GetDouble() ]
// "--step" counts what the app does: it moves the log only where the player's words went.
let isStep = Array.contains "--step" args
let steps =
    [ for line in File.ReadAllLines args[1] do
          let root = (JsonDocument.Parse line).RootElement
          match root.TryGetProperty "step" with
          | true, step when step.GetBoolean() -> root.GetProperty("key").GetString()
          | _ -> () ] |> Set.ofList
let isPlace = function "Elsewhere" | "NotTogether" -> false | _ -> true
let judged =
    [ for key, sure, orders, _ in rows do
          let kind, log, right = marks[key]
          let moved = sure |> Option.filter (fun place -> isPlace place && place <> log && (not isStep || steps.Contains key))
          let verdict =
              match kind, moved with
              | "wrong", Some place when place = right -> "mended"
              | "either", Some place when place = right -> "fine"
              | _, Some _ -> "HARM"
              | "wrong", None -> "missed"
              | _, None -> "left"
          key, kind, verdict, log, right, sure, orders ]
judged |> List.countBy (fun (_, kind, verdict, _, _, _, _) -> kind, verdict) |> List.sort |> List.iter (printfn "%A")
for key, kind, verdict, log, right, sure, orders in judged do
    if verdict = "HARM" || verdict = "missed" then
        let told = orders |> List.map (Map.toList >> List.filter (fun (_, odd) -> odd > 0.04) >> List.map (fun (name, odd) -> sprintf "%s %.2f" name odd) >> String.concat ", ") |> String.concat " | "
        printfn "%s %s  log %s, right %s: %s" verdict (key.Replace('\t', ' ')) log right told
let seconds = rows |> List.map (fun (_, _, _, seconds) -> seconds) |> List.sort
printfn "seconds: half %.2f, 95 in 100 %.2f" seconds[seconds.Length / 2] seconds[seconds.Length * 95 / 100]
