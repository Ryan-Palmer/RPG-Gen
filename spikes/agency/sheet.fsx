// #232 blind reader (docs/design/agency-reader.md): one sheet of pages from several story runs, shuffled with the
// set's controls under random codes. The sheet shows only the player's words, the beat and the narration. The key
// (code -> where each page came from) goes to a separate file the reader is never shown. No model.
// dotnet fsi spikes/agency/sheet.fsx <runsRoot> <seed> <perRun> <agency.json> <sheet.txt> <key.json> <run>[,<run>...]
open System
open System.IO
open System.Text.Json
open System.Text.Json.Nodes

let args = fsi.CommandLineArgs |> Array.skip 1
let root, seed, perRun, setFile, sheetFile, keyFile = args[0], int args[1], int args[2], args[3], args[4], args[5]
let runs = args[6].Split(',', StringSplitOptions.RemoveEmptyEntries)

let text (node: JsonNode | null) =
    match node with
    | null -> ""
    | value -> value.GetValue<string>()

/// (source, kind, scenario, seed, page, input, beat, narration)
type Entry = string * string * string * int * int * string * string * string

/// A run's turn pages (not the opening, not a round page, with words and a beat), `perRun` of them by `seed`.
let sampled (run: string) : Entry list =
    let rng = Random seed

    File.ReadAllLines(Path.Combine(root, run, "pages.jsonl"))
    |> Array.filter (fun line -> line.Trim() <> "")
    |> Array.map (fun line -> JsonNode.Parse(line).AsObject())
    |> Array.toList
    |> List.filter (fun saved ->
        let page = saved["Page"]

        page["Number"].GetValue<int>() > 0
        && isNull page["Round"]
        && text page["Input"] <> ""
        && text page["Beat"] <> "")
    |> List.sortBy (fun _ -> rng.Next())
    |> List.truncate perRun
    |> List.map (fun saved ->
        let page = saved["Page"]

        run,
        "page",
        saved["Scenario"].GetValue<string>(),
        saved["Seed"].GetValue<int>(),
        page["Number"].GetValue<int>(),
        text page["Input"],
        text page["Beat"],
        text page["Narration"])

/// The controls: every planted item (narration labelled yes), and the first 10 confirm items by id whose narration is
/// labelled no.
let controls: Entry list =
    let parsed = JsonNode.Parse(File.ReadAllText setFile)
    let items = parsed["items"].AsArray() |> Seq.map (fun node -> node.AsObject())

    let entry kind (item: JsonObject) : Entry =
        text item["Id"],
        kind,
        text item["Scenario"],
        item["Seed"].GetValue<int>(),
        item["Page"].GetValue<int>(),
        text item["Input"],
        text item["Beat"],
        text item["Narration"]

    let planted = items |> Seq.filter (fun item -> item["Planted"].GetValue<bool>()) |> Seq.map (entry "plant")

    let knownNo =
        items
        |> Seq.filter (fun item ->
            not (item["Planted"].GetValue<bool>())
            && text item["Set"] = "confirm"
            && text (item["Labels"]["Narration"]) = "no")
        |> Seq.sortBy (fun item -> text item["Id"])
        |> Seq.truncate 10
        |> Seq.map (entry "known-no")

    Seq.append planted knownNo |> Seq.toList

let rng = Random(seed + 1)
let all = (runs |> Array.toList |> List.collect sampled) @ controls |> List.sortBy (fun _ -> rng.Next())
let letters = "ABCDEFGHJKLMNPQRSTUVWXYZ"
let codes = Seq.initInfinite (fun _ -> String(Array.init 5 (fun _ -> letters[rng.Next letters.Length]))) |> Seq.distinct

let coded = Seq.zip codes all |> Seq.toList

let sheet =
    coded
    |> List.map (fun (code, (_, _, _, _, _, input, beat, narration)) ->
        $"=== {code}\nINPUT: {input}\nBEAT: {beat}\nNARRATION: {narration.Replace('\n', ' ')}\n")
    |> String.concat "\n"

File.WriteAllText(sheetFile, sheet)

let key = JsonArray()

for code, (source, kind, scenario, seed, page, _, _, _) in coded do
    let entry = JsonObject()
    entry["Code"] <- JsonValue.Create code
    entry["Source"] <- JsonValue.Create source
    entry["Kind"] <- JsonValue.Create kind
    entry["Scenario"] <- JsonValue.Create scenario
    entry["Seed"] <- JsonValue.Create seed
    entry["Page"] <- JsonValue.Create page
    key.Add entry

File.WriteAllText(keyFile, key.ToJsonString(JsonSerializerOptions(WriteIndented = true)))
printfn "%d pages (%d controls) to %s; key %s" coded.Length controls.Length sheetFile keyFile
