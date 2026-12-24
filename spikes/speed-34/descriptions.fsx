/// Pages whose repair ran only for a place's UpdateDescription (#34): what the repair made of it. Offline, counts only.
/// dotnet fsi spikes/speed-34/descriptions.fsx <run folder>...
open System
open System.IO
open System.Text.Json

let opName (op: JsonElement) = if op.ValueKind = JsonValueKind.Object then (Seq.head (op.EnumerateObject())).Name else op.GetString()
let names (ops: JsonElement) = [ for op in ops.EnumerateArray() -> opName op, op.GetRawText() ]

let found =
    [ for run in fsi.CommandLineArgs |> Array.toList |> List.tail do
          for line in File.ReadLines(Path.Combine(run, "pages.jsonl")) do
              use document = JsonDocument.Parse line
              let page = document.RootElement.GetProperty "Page"
              match page.TryGetProperty "FirstRejected" with
              | true, rejected when rejected.ValueKind = JsonValueKind.Array ->
                  let refused = [ for no in rejected.EnumerateArray() -> opName (no.GetProperty "Op"), (no.GetProperty "Op").GetRawText(), no.GetRawText() ]
                  let only = refused |> List.forall (fun (name, _, _) -> name = "UpdateDescription")
                  let first, last = names (page.GetProperty "FirstOps"), names (page.GetProperty "Requested")
                  let dropped = refused |> List.map (fun (_, op, _) -> op) |> set
                  let kept = first |> List.filter (snd >> dropped.Contains >> not)
                  let added = last |> List.filter (fun op -> not (List.contains op kept))
                  let lost = kept |> List.filter (fun op -> not (List.contains op last))
                  only, refused.Length, List.map fst added, List.map fst lost, (page.GetProperty("Timings").GetProperty "repair").GetDouble(),
                  (refused |> List.map (fun (_, _, all) -> all.Contains "place keeps" ))
              | _ -> () ]

let onlyThese = found |> List.filter (fun (only, _, _, _, _, _) -> only)
printfn "%d repaired pages; %d for UpdateDescription alone (reason names a place: %d)" found.Length onlyThese.Length (onlyThese |> List.filter (fun (_, _, _, _, _, place) -> List.forall id place) |> List.length)
let shape (added: string list) (lost: string list) =
    match added, lost with
    | [], [] -> "the op is gone, nothing else changed"
    | added, lost when not added.IsEmpty && added |> List.forall ((=) "SetTag") && lost.IsEmpty -> "SetTag instead"
    | added, [] -> $"""{String.Join("+", List.distinct added)} instead"""
    | _ -> "other ops changed too"
for what, count in onlyThese |> List.map (fun (_, _, added, lost, _, _) -> shape added lost) |> List.countBy id |> List.sortByDescending snd do
    printfn "%4d %s" count what

let all = onlyThese |> List.collect (fun (_, _, added, _, _, _) -> List.distinct added)
printfn "pages whose repair wrote at least one new op of a kind:"
for kind, count in all |> List.countBy id |> List.sortByDescending snd do printfn "%4d %s" count kind
printfn "ops besides the refused one that the repair took out or reworded: %A" (onlyThese |> List.collect (fun (_, _, _, lost, _, _) -> lost) |> List.countBy id |> List.sortByDescending snd)
let seconds = onlyThese |> List.map (fun (_, _, _, _, seconds, _) -> seconds)
printfn "repair seconds, mean %.2f, sum %.0f" (List.average seconds) (List.sum seconds)
