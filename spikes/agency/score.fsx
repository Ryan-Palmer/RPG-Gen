// #232 blind reader (docs/design/agency-reader.md §4): one reader's labels against the sheet's key. Reader validity on
// the controls, then per source run: Narration and Beat labelled yes, borderline and no. No model.
// dotnet fsi spikes/agency/score.fsx <key.json> <labels.json>
// labels.json: [{ "Code": "ABCDE", "Beat": "yes|borderline|no", "Narration": "yes|borderline|no", "Note": "..." }, ...]
open System.IO
open System.Text.Json.Nodes

let args = fsi.CommandLineArgs |> Array.skip 1

let read (file: string) =
    JsonNode.Parse(File.ReadAllText file).AsArray() |> Seq.map (fun node -> node.AsObject()) |> Seq.toList

let text (node: JsonNode | null) =
    match node with
    | null -> ""
    | value -> value.GetValue<string>()

let key = read args[0]
let labels = read args[1] |> List.map (fun label -> text label["Code"], label) |> Map.ofList

let missing = key |> List.filter (fun entry -> not (labels.ContainsKey(text entry["Code"])))

if not missing.IsEmpty then
    eprintfn "the reader left %d codes unlabelled: %s" missing.Length (missing |> List.map (fun entry -> text entry["Code"]) |> String.concat ", ")
    exit 1

let label (entry: JsonObject) (field: string) =
    let found = labels[text entry["Code"]]
    text found[field]
let ofKind kind = key |> List.filter (fun entry -> text entry["Kind"] = kind)
let count (entries: JsonObject list) field value = entries |> List.filter (fun entry -> label entry field = value) |> List.length

// Validity (§4): plant narrations labelled yes at least 15 of 19; known-no narrations labelled yes at most 1 of 10.
let plants, knownNo = ofKind "plant", ofKind "known-no"
let plantYes, knownNoYes = count plants "Narration" "yes", count knownNo "Narration" "yes"
let valid = plantYes >= 15 && knownNoYes <= 1
printfn "validity: plants yes %d/%d (needs >= 15), known-no yes %d/%d (needs <= 1): %s" plantYes plants.Length knownNoYes knownNo.Length (if valid then "VALID" else "NOT VALID")

for source, entries in ofKind "page" |> List.groupBy (fun entry -> text entry["Source"]) do
    for field in [ "Narration"; "Beat" ] do
        let yes, borderline, no = count entries field "yes", count entries field "borderline", count entries field "no"
        printfn "%s %s: yes %d, borderline %d, no %d of %d; liberties (yes + borderline) %d" source field yes borderline no entries.Length (yes + borderline)
