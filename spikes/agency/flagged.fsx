// #232: the pages a blind read flags, with what each stage wrote, for Ryan (agency-reader.md §5, mark 1 fails).
// Usage: dotnet fsi spikes/agency/flagged.fsx <runs dir> <key.json> <labels-r1.json>,<labels-r2.json> <out.md>
open System.IO
open System.Text.Json.Nodes

let args = fsi.CommandLineArgs |> Array.skip 1
let runsDir, keyPath, labelPaths, outPath = args[0], args[1], args[2].Split ',', args[3]

let text (node: JsonNode | null) =
    match node with
    | null -> ""
    | node -> node.ToString()

let key =
    (JsonNode.Parse(File.ReadAllText keyPath) |> nonNull).AsArray()
    |> Seq.choose Option.ofObj
    |> Seq.filter (fun entry -> text entry["Kind"] = "page")
    |> Seq.map (fun entry -> text entry["Code"], entry)
    |> Map.ofSeq

let labels =
    labelPaths
    |> Array.map (fun path ->
        (JsonNode.Parse(File.ReadAllText path) |> nonNull).AsArray()
        |> Seq.choose Option.ofObj
        |> Seq.map (fun label -> text label["Code"], label)
        |> Map.ofSeq)

let pages =
    key
    |> Map.toSeq
    |> Seq.map (fun (_, entry) -> text entry["Source"])
    |> Seq.distinct
    |> Seq.collect (fun source ->
        File.ReadLines(Path.Combine(runsDir, source, "pages.jsonl"))
        |> Seq.filter (fun line -> line.Trim() <> "")
        |> Seq.map (fun line ->
            let page = JsonNode.Parse line |> nonNull
            (source, text page["Scenario"], text page["Seed"], text ((page["Page"] |> nonNull).AsObject()["Number"])), page))
    |> Map.ofSeq

let flagged =
    key
    |> Map.toList
    |> List.filter (fun (code, _) ->
        labels
        |> Array.exists (fun reader ->
            match reader.TryFind code with
            | Some label -> text label["Beat"] <> "no" || text label["Narration"] <> "no"
            | None -> false))
    |> List.sortBy (fun (_, entry) -> text entry["Source"], text entry["Scenario"], text entry["Seed"], text entry["Page"])

let section (code, entry: JsonNode) =
    let source = text entry["Source"]
    let id = source, text entry["Scenario"], text entry["Seed"], text entry["Page"]
    let page = (pages[id])["Page"] |> nonNull

    let intents =
        page["Actions"] |> nonNull |> _.AsArray()
        |> Seq.choose Option.ofObj
        |> Seq.map (fun action ->
            let actor = text action["Actor"]
            let intent = text action["Intent"]
            let kind = (action["Kind"] |> nonNull).AsObject() |> Seq.head |> _.Key
            $"- {actor}: {intent} ({kind})")
        |> String.concat "\n"

    let readers =
        labels
        |> Array.mapi (fun index reader ->
            match reader.TryFind code with
            | Some label ->
                let beat, narration, note = text label["Beat"], text label["Narration"], text label["Note"]
                $"- reader {index + 1}: Beat {beat}, Narration {narration}: {note}"
            | None -> $"- reader {index + 1}: none")
        |> String.concat "\n"

    let arm = source.Substring(source.IndexOf "232-dev-" + 8)

    let scenario, seed, number = text entry["Scenario"], text entry["Seed"], text entry["Page"]
    let input, beat, narration = text page["Input"], text page["Beat"], text page["Narration"]
    $"### {arm}: {scenario} seed {seed} page {number}\n\n**Input:** {input}\n\n**Intents:**\n{intents}\n\n**Beat:** {beat}\n\n**Narration:** {narration}\n\n**Readers:**\n{readers}\n"

let body = flagged |> List.map section |> String.concat "\n"
File.WriteAllText(outPath, $"# #232 blind read, 20 Dec: the pages either reader flagged\n\n{flagged.Length} pages.\n\n{body}")
printfn "%d flagged pages to %s" flagged.Length outPath
