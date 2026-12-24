/// Why the repair ran, and what it cost (#34): the first answer's rejections by op and reason (numbers in the reason
/// blanked, names cut), over saved story runs. Offline.
/// dotnet fsi spikes/speed-34/repairs.fsx <run folder>...
open System
open System.IO
open System.Text.Json
open System.Text.RegularExpressions

let rows =
    [ for run in fsi.CommandLineArgs |> Array.toList |> List.tail do
          for line in File.ReadLines(Path.Combine(run, "pages.jsonl")) do
              use document = JsonDocument.Parse line
              let page = document.RootElement.GetProperty "Page"
              if page.GetProperty("Number").GetInt32() > 0 then
                  match page.TryGetProperty "FirstRejected" with
                  | true, rejected when rejected.ValueKind = JsonValueKind.Array ->
                      [ for no in rejected.EnumerateArray() ->
                            let op = no.GetProperty "Op"
                            let name = if op.ValueKind = JsonValueKind.Object then (Seq.head (op.EnumerateObject())).Name else op.GetString()
                            let reason = no.EnumerateObject() |> Seq.filter (fun field -> field.Name <> "Op") |> Seq.map (_.Value.ToString()) |> String.concat " "
                            name, Regex.Replace(Regex.Replace(reason, "'[^']*'|\"[^\"]*\"", "_"), "[0-9]+", "N") ],
                      page.GetProperty("Rejected").GetArrayLength()
                  | _ -> [], -1 ]

let repaired = rows |> List.filter (fun (_, left) -> left >= 0)
printfn "%d turn pages, %d repaired (%.0f%%); all rejections gone after it on %d" rows.Length repaired.Length (100.0 * float repaired.Length / float rows.Length) (repaired |> List.filter (fun (_, left) -> left = 0) |> List.length)
for op, count in repaired |> List.collect fst |> List.countBy fst |> List.sortByDescending snd |> List.truncate 14 do
    printfn "%4d %s" count op
printfn ""
for (op, reason), count in repaired |> List.collect fst |> List.map (fun (op, reason) -> op, String.Join(" ", reason.Split(' ') |> Array.rev |> Array.truncate 14 |> Array.rev)) |> List.countBy id |> List.sortByDescending snd |> List.truncate 26 do
    printfn "%4d %s: ...%s" count op reason
