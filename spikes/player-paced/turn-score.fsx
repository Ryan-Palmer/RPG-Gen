// The first experiment's marks, from the two readers' files and the run's rows.
// Usage: dotnet fsi spikes/player-paced/turn-score.fsx
open System.IO
open System.Text.Json

let parse (text: string) = JsonDocument.Parse(text).RootElement
let local (name: string) = parse (File.ReadAllText(Path.Combine(__SOURCE_DIRECTORY__, name)))

let cells (name: string) =
    (local name).EnumerateArray()
    |> Seq.map (fun cell -> (cell.GetProperty("case").GetInt32(), cell.GetProperty("version").GetString()), cell)
    |> Map.ofSeq

let reads = [ cells "turn-read-1.json"; cells "turn-read-2.json" ]
let key = local "turn-key.json"

let rows =
    [ for half in [ 0; 1 ] do
          let file = $"I:/Repos/RPGGen/evals/runs/20261223-161000-288-arrivals/turn-{half}.jsonl"

          for line in File.ReadLines file do
              yield parse line ]

let strict =
    rows
    |> List.map (fun row ->
        (row.GetProperty("Start").GetInt32(), row.GetProperty("Arm").GetString(), row.GetProperty("Turn").GetInt32()),
        row.GetProperty("Strict").ValueKind = JsonValueKind.True)
    |> Map.ofList

for arm in [ "new"; "head" ] do
    let found =
        [ for start in 0..23 do
              for version in [ "X"; "Y" ] do
                  if key.GetProperty(string start).GetProperty(version).GetString() = arm then
                      yield start, version ]

    printfn "%s" arm

    for mark in [ "seen"; "asks"; "fits"; "played"; "settled" ] do
        let said (read: Map<int * string, JsonElement>) cell =
            read[cell].GetProperty(mark).ValueKind = JsonValueKind.True

        let count test = found |> List.filter test |> List.length
        let both cell = reads |> List.forall (fun read -> said read cell)
        let either cell = reads |> List.exists (fun read -> said read cell)
        let failing = if mark = "settled" then either else both >> not

        printfn
            "  %s: both %d, one %d, r1 %d, r2 %d; listed %A"
            mark
            (count both)
            (count either)
            (count (said reads[0]))
            (count (said reads[1]))
            (found |> List.filter failing |> List.map fst)

    let differs =
        found
        |> List.filter (fun (start, version) ->
            strict[(start, arm, 1)]
            <> (reads |> List.forall (fun read -> read[(start, version)].GetProperty("seen").ValueKind = JsonValueKind.True)))

    printfn "  strict differs %A" (List.map fst differs)
    printfn "  with third page %d" (found |> List.filter (fun (start, _) -> strict.ContainsKey((start, arm, 3))) |> List.length)
