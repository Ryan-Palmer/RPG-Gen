/// Speed with #325's rule (#34): a repair that ran only for ops #325 drops would not have run. Offline, numbers only,
/// from saved pages; `--read` prints what those repairs stored (eval stories only).
/// dotnet fsi spikes/speed-34/without.fsx [--read] <run folder>...
open System.IO
open System.Text.Json

let arguments = fsi.CommandLineArgs |> Array.toList |> List.tail
let reading = List.contains "--read" arguments
let opName (op: JsonElement) = if op.ValueKind = JsonValueKind.Object then (Seq.head (op.EnumerateObject())).Name else op.GetString()

let pages =
    [ for run in arguments |> List.filter ((<>) "--read") do
          for line in File.ReadLines(Path.Combine(run, "pages.jsonl")) do
              use document = JsonDocument.Parse line
              let page = document.RootElement.GetProperty "Page"
              let time (key: string) = match page.GetProperty("Timings").TryGetProperty key with | true, value -> value.GetDouble() | _ -> 0.0
              if page.GetProperty("Number").GetInt32() > 0 then
                  let list (key: string) = match page.TryGetProperty key with | true, value when value.ValueKind = JsonValueKind.Array -> Seq.toList (value.EnumerateArray()) | _ -> []
                  let refused = list "FirstRejected"
                  let placeOnly = not refused.IsEmpty && refused |> List.forall (fun no -> let op = no.GetProperty "Op" in opName op = "UpdateDescription" && no.GetRawText().Contains "a place keeps")
                  let first = list "FirstOps" |> List.map _.GetRawText() |> set
                  if reading && placeOnly then
                      for op in list "Requested" do
                          if opName op = "SetFact" && not (first.Contains(op.GetRawText())) then printfn "%s" (op.GetRawText())
                  time "total" - time "cast" - time "narrate" + time "narrate_first", time "repair", placeOnly ]

let percentile share (values: float list) =
    let sorted = List.sort values
    let rank = share * float (sorted.Length - 1)
    let low = int rank
    sorted[low] + (rank - float low) * (sorted[min (low + 1) (sorted.Length - 1)] - sorted[low])

let show name (values: float list) = printfn "%s: mean %.2f, p50 %.2f, p95 %.2f" name (List.average values) (percentile 0.5 values) (percentile 0.95 values)
if not reading then
    printfn "%d pages, %d repaired, %d for a place alone" pages.Length (pages |> List.filter (fun (_, repair, _) -> repair > 0.0) |> List.length) (pages |> List.filter (fun (_, _, place) -> place) |> List.length)
    show "first words as saved" (pages |> List.map (fun (words, _, _) -> words))
    show "first words without those repairs" (pages |> List.map (fun (words, repair, place) -> if place then words - repair else words))
