// #327 offline (no model): what the wait before a new story's first page is made of. Reads the spans of page 0 in each
// saved story's calls.jsonl. Play-mode and eval-mode runs apart (settings.json).
// Usage: dotnet fsi spikes/world-first-327/start.fsx <runs folder> <first day, 20261219>
open System
open System.IO
open System.Text.Json.Nodes
let runs, day = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let text (name: string) (node: JsonNode) = match node[name] with null -> "" | value -> value.ToString()
let modeOf (run: string) =
    let path = Path.Combine(run, "settings.json")
    if File.Exists path then (let all = File.ReadAllText path in all.Replace("\n", " ").Replace("\r", "")) else "?"
let starts =
    [ for run in Directory.GetDirectories runs do
          if String.CompareOrdinal(Path.GetFileName run, day) >= 0 then
              for path in Directory.EnumerateFiles(run, "calls.jsonl", SearchOption.AllDirectories) do
                  let spans =
                      File.ReadLines path |> Seq.truncate 200 |> Seq.map (JsonNode.Parse >> nonNull)
                      |> Seq.filter (fun span -> text "Number" span = "0")
                      |> Seq.map (fun span -> text "Stage" span, float (text "Seconds" span)) |> List.ofSeq
                  let total stage = spans |> List.filter (fst >> (=) stage) |> List.sumBy snd
                  if total "arcdraft" > 0.0 then
                      modeOf run, [ "drafted", total "arcdraft"; "writer calls", float (spans |> List.filter (fst >> (=) "arc") |> List.length)
                                    "one writer call", (spans |> List.filter (fst >> (=) "arc") |> List.averageBy snd)
                                    "checks", total "arccheck"; "page 0 words", total "narrate"; "opening", total "opening" ] ]
let at (share: float) (values: float list) = let sorted = List.sort values in sorted[min (sorted.Length - 1) (int (share * float sorted.Length))]
for mode, group in starts |> List.groupBy fst do
    printfn $"{group.Length} starts, {mode}"
    for stage in group |> List.head |> snd |> List.map fst do
        let values = group |> List.map (snd >> List.find (fst >> (=) stage) >> snd)
        printfn $"   {stage}: p50 {at 0.5 values:F1}, p95 {at 0.95 values:F1}"
