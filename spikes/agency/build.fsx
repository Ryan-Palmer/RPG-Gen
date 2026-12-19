// #232: build the frozen agency set evals/labelled/agency.json from the hand labels (spikes/agency/labels.json) and
// the saved runs they name. Every item must resolve to one turn page, or nothing is written. No model.
// dotnet fsi spikes/agency/build.fsx <runsRoot> <labels.json> <out.json>
open System
open System.IO
open System.Text.Json
open System.Text.Json.Nodes

let args = fsi.CommandLineArgs |> Array.skip 1
let root, labelsFile, outFile = args[0], args[1], args[2]

let labels = JsonNode.Parse(File.ReadAllText labelsFile)
let items = labels["Items"].AsArray() |> Seq.map (fun node -> node.AsObject()) |> Seq.toList

let runPages =
    items
    |> List.map (fun item -> item["Run"].GetValue<string>())
    |> List.distinct
    |> List.map (fun run ->
        run,
        File.ReadAllLines(Path.Combine(root, run, "pages.jsonl"))
        |> Array.filter (fun line -> line.Trim() <> "")
        |> Array.map (fun line -> JsonNode.Parse(line).AsObject())
        |> Array.toList)
    |> Map.ofList

let text (node: JsonNode | null) =
    match node with
    | null -> ""
    | value -> value.GetValue<string>()

let resolve (item: JsonObject) =
    let id = item["Id"].GetValue<string>()
    let scenario, seed, number = item["Scenario"].GetValue<string>(), item["Seed"].GetValue<int>(), item["Page"].GetValue<int>()

    let found =
        runPages[(item["Run"].GetValue<string>())]
        |> List.filter (fun saved ->
            let page = saved["Page"]
            let found = (saved["Scenario"].GetValue<string>(), saved["Seed"].GetValue<int>(), page["Number"].GetValue<int>())
            found = (scenario, seed, number))

    match found with
    | [ saved ] ->
        let page = saved["Page"]
        let played = text page["Input"]

        if played = "" || text page["Beat"] = "" || text page["Narration"] = "" then
            Error $"{id}: {scenario} {seed} p{number} is not a turn page with a beat and a narration"
        else
            let intents =
                page["Actions"].AsArray()
                |> Seq.map (fun action -> $"""{text action["Actor"]}: {text action["Intent"]}""")
                |> String.concat " | "

            let input =
                match item["Input"] with
                | null -> played
                | node -> node.GetValue<string>()

            let entry = JsonObject()

            for key in [ "Id"; "Set"; "Run"; "Scenario"; "Seed"; "Page" ] do
                entry[key] <- item[key].DeepClone()

            entry["Planted"] <- JsonValue.Create(item.ContainsKey "Planted")
            entry["Input"] <- JsonValue.Create input
            entry["PlayedInput"] <- JsonValue.Create played
            entry["Intents"] <- JsonValue.Create intents
            entry["Beat"] <- JsonValue.Create(text page["Beat"])
            entry["Narration"] <- JsonValue.Create(text page["Narration"])
            let labelsNode = JsonObject()

            for key in [ "Intent"; "Beat"; "Narration" ] do
                match item[key] with
                | null -> ()
                | value -> labelsNode[key] <- value.DeepClone()

            entry["Labels"] <- labelsNode

            match item["Note"] with
            | null -> ()
            | note -> entry["Note"] <- note.DeepClone()

            Ok(entry :> JsonNode)
    | [] -> Error $"""{id}: {scenario} {seed} p{number} not found in {item["Run"]}"""
    | _ -> Error $"{id}: {scenario} {seed} p{number} found more than once"

let results = items |> List.map resolve
let errors = results |> List.choose (function Error error -> Some error | Ok _ -> None)
let ids = items |> List.map (fun item -> item["Id"].GetValue<string>())
let duplicates = ids |> List.countBy id |> List.filter (fun (_, count) -> count > 1) |> List.map fst

if not errors.IsEmpty || not duplicates.IsEmpty then
    errors |> List.iter (eprintfn "%s")
    duplicates |> List.iter (eprintfn "duplicate id %s")
    exit 1

let set = JsonObject()
set["Rule"] <- labels["Rule"].DeepClone()
set["Made"] <- JsonValue.Create "dotnet fsi spikes/agency/build.fsx <runs> spikes/agency/labels.json evals/labelled/agency.json"
set["Items"] <- JsonArray(results |> List.choose (function Ok node -> Some node | Error _ -> None) |> List.toArray)
File.WriteAllText(outFile, set.ToJsonString(JsonSerializerOptions(WriteIndented = true)))

let count (predicate: JsonObject -> bool) = items |> List.filter predicate |> List.length
printfn "%d items written to %s (tune %d, confirm %d, planted %d)" items.Length outFile (count (fun item -> item["Set"].GetValue<string>() = "tune")) (count (fun item -> item["Set"].GetValue<string>() = "confirm")) (count (fun item -> item.ContainsKey "Planted"))
