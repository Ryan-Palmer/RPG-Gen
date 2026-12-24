// #428, no model: how often the players' words hold a lure and a blow, whatever step handled them.
// Reads every *.jsonl under the folder; a row counts when it, or its Page, has Input and Actions. Labelled sets (rows with
// an Item) are left out: we wrote those lines. Prints counts, and with --lines the distinct inputs (eval runs only: never
// a line from stories/, the repo is public).
// dotnet fsi spikes/foe-or-thing-428/lures.fsx <folder> [--lines]
open System.IO
open System.Text.Json
open System.Text.RegularExpressions

let folder = fsi.CommandLineArgs[1]
let isShown = fsi.CommandLineArgs |> Array.contains "--lines"
let find pattern = Regex(pattern, RegexOptions.IgnoreCase)

let throws = find @"\b(toss|throw|lob|hurl|roll|bowl|kick|drop|fling|pitch|rattle|whistle|shout|bang)\w*\b|\bthrew\b|\bflung\b"
let purpose = find @"\b(lure|decoy|distract\w*|bait|draw\w* (?:it|him|her|them|the \w+) (?:out|away|over)|so (?:that )?(?:the|it|he|she|they)|to make (?:the|it|him|her|them)|turns? to look|look(?:s|ing)? (?:the other way|away))\b"
let blow = find @"\b(shoot|shot|fire|loose|strike|stab|attack|hit|swing|slash|charge|lunge|ambush|cut|smash)\w*\b|\barrow\b"

type Row = Told of string | Labelled | NoPage | Broken

let read (line: string) =
    try
        use document = JsonDocument.Parse line
        let row = document.RootElement
        if row.ValueKind <> JsonValueKind.Object then NoPage
        else
            match row.TryGetProperty "Item" with
            | true, _ -> Labelled
            | _ ->
                let page = match row.TryGetProperty "Page" with | true, page when page.ValueKind = JsonValueKind.Object -> page | _ -> row
                match page.TryGetProperty "Input", page.TryGetProperty "Actions" with
                | (true, input), (true, _) when input.ValueKind = JsonValueKind.String && input.GetString() <> "" -> Told(input.GetString())
                | _ -> NoPage
    with :? JsonException -> Broken

let files = Directory.GetFiles(folder, "*.jsonl", SearchOption.AllDirectories)
let rows = files |> Seq.collect (File.ReadLines >> Seq.map read) |> Seq.toList
let inputs = rows |> List.choose (function Told input -> Some input | _ -> None)
let distinct = List.distinct inputs
printfn $"""files {files.Length}; rows {rows.Length}: with words {inputs.Length}, labelled {rows |> List.filter _.IsLabelled |> List.length}, no page {rows |> List.filter _.IsNoPage |> List.length}, broken {rows |> List.filter _.IsBroken |> List.length}"""
printfn $"distinct inputs {distinct.Length}"
let known = List.contains "Pip shoots at shadows." inputs
printfn $"known line read (eval runs): {known}"

let count name (test: string -> bool) = printfn $"{name}: {inputs |> List.filter test |> List.length} pages, {distinct |> List.filter test |> List.length} distinct"
count "throw or noise" throws.IsMatch
count "purpose" purpose.IsMatch
count "blow" blow.IsMatch
let near (input: string) = blow.IsMatch input && (throws.IsMatch input || purpose.IsMatch input)
count "blow with a throw, a noise or a purpose" near
count "all three" (fun (input: string) -> throws.IsMatch input && purpose.IsMatch input && blow.IsMatch input)

if isShown then
    printfn "\n== to read by hand: every distinct input with a throw, a noise or a purpose"
    for input, group in inputs |> List.filter (fun input -> throws.IsMatch input || purpose.IsMatch input) |> List.groupBy id do
        printfn $"""[{group.Length}x]{if near input then " NEAR" else ""} {input}"""
