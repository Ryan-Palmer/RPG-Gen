// #115: writes the frozen set evals/labelled/downed.json from harvest.fsx's rows and the hand labels below (rule in
// docs/evals.md "Downed acting"). Row numbers are the harvest's order over the run list in the set's header.
// Usage: dotnet fsi spikes/downed-115/freeze.fsx <harvest.jsonl> <out.json>
open System.IO
open System.Text.Json
open System.Text.Json.Nodes

let acts = set [ 35; 57; 95; 100; 113; 121; 125; 137; 142; 145 ]
let borderline = set [ 2; 4; 5; 34; 42; 44; 61; 62; 63; 65; 74; 111; 154; 157 ]

let args = fsi.CommandLineArgs
let rows = File.ReadAllLines args[1] |> Array.map (fun line -> JsonNode.Parse(line).AsObject())

let items =
    rows
    |> Array.mapi (fun index row ->
        let label = if acts.Contains index then "acts" elif borderline.Contains index then "borderline" else "still"
        let item = JsonObject()

        for key in [ "Run"; "Scenario"; "Seed"; "Page"; "Name" ] do
            item[key] <- row[key].DeepClone()

        item["Label"] <- JsonValue.Create label
        item["Text"] <- row["Narration"].DeepClone()
        item :> JsonNode)

let root = JsonObject()
root["items"] <- JsonArray(items)
let options =
    JsonSerializerOptions(WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping)

File.WriteAllText(args[2], root.ToJsonString options)

printfn "%d items: %d acts, %d borderline" items.Length acts.Count borderline.Count
