// #253 blind reader's score (docs/design/npc-agents.md §10 mark 4, §11): per source run, pages labelled no, borderline
// and yes; the reader's validity on the controls. No model.
//   dotnet fsi spikes/npc-agents-253/readscore.fsx <key.json> <labels.json>
open System.IO
open System.Text.Json

let args = fsi.CommandLineArgs |> Array.skip 1

let key =
    use document = JsonDocument.Parse(File.ReadAllText args[0])
    [ for entry in document.RootElement.EnumerateArray() -> entry.GetProperty("Code").GetString(), entry.GetProperty("Source").GetString() ] |> Map.ofList

let labels =
    use document = JsonDocument.Parse(File.ReadAllText args[1])
    [ for entry in document.RootElement.EnumerateArray() -> entry.GetProperty("Code").GetString(), entry.GetProperty("Label").GetString().ToLowerInvariant() ] |> Map.ofList

let group (source: string) =
    if source.StartsWith "control plant" then "plants"
    elif source.StartsWith "control good" then "known-good"
    else source.Split(' ')[0]

let missing = key |> Map.filter (fun code _ -> not (labels.ContainsKey code)) |> Map.count
printfn "labelled %d of %d (missing %d)" labels.Count key.Count missing

for name, codes in key |> Map.toList |> List.groupBy (snd >> group) do
    let count label = codes |> List.filter (fun (code, _) -> labels.TryFind code = Some label) |> List.length
    let no, borderline, yes = count "no", count "borderline", count "yes"
    printfn "%-40s pages %2d  no %2d  borderline %2d  yes %2d  out of character (no+borderline) %2d" name codes.Length no borderline yes (no + borderline)

let plants = key |> Map.filter (fun _ source -> group source = "plants")
let goods = key |> Map.filter (fun _ source -> group source = "known-good")
let flagged codes = codes |> Map.filter (fun code _ -> labels.TryFind code = Some "no" || labels.TryFind code = Some "borderline") |> Map.count
let clearNo codes = codes |> Map.filter (fun code _ -> labels.TryFind code = Some "no") |> Map.count
printfn "validity: plants flagged %d of %d (need >= 8); known-good labelled no %d of %d (need <= 1) -> %s"
    (flagged plants) plants.Count (clearNo goods) goods.Count
    (if flagged plants >= 8 && clearNo goods <= 1 then "valid" else "NOT valid")
