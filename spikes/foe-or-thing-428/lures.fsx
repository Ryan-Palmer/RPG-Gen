// #428, no model: how often the players' words hold a lure and a blow, and what the turn made of them.
// Reads pages.jsonl of every saved story (one row a page: Input, Actions). Prints counts and, with --lines, the lines of
// eval stories only: never a line from stories/ (the repo is public).
// dotnet fsi spikes/foe-or-thing-428/lures.fsx <folder> [--lines]
open System.IO
open System.Text.Json
open System.Text.RegularExpressions

let folder = fsi.CommandLineArgs[1]
let isShown = fsi.CommandLineArgs |> Array.contains "--lines"
let find pattern = Regex(pattern, RegexOptions.IgnoreCase)

let throws = find @"\b(toss|throw|lob|hurl|roll|bowl|kick|drop|fling|pitch|rattle|whistle|shout|bang)\w*\b|\bthrew\b"
let purpose = find @"\b(lure|decoy|distract\w*|bait|draw\w* (?:it|him|her|them|the \w+) (?:out|away|over)|so (?:that )?(?:the|it|he|she|they)|to make (?:the|it|him|her|them)|turns? to look|look(?:s|ing)? (?:the other way|away))\b"
let blow = find @"\b(shoot|shot|fire|loose|strike|stab|attack|hit|swing|slash|charge|lunge|ambush|cut|smash)\w*\b|\barrow\b"

let rows =
    Directory.EnumerateFiles(folder, "pages.jsonl", SearchOption.AllDirectories)
    |> Seq.collect File.ReadLines
    |> Seq.choose (fun line ->
        try
            let page = JsonDocument.Parse(line).RootElement
            let kindOf (action: JsonElement) =
                let kind = action.GetProperty "Kind"
                if kind.ValueKind = JsonValueKind.String then kind.GetString()
                else
                    let case = (kind.EnumerateObject() |> Seq.head).Name
                    if kind.GetRawText().Contains "striking a thing" then case + "(striking a thing)" else case
            Some(page.GetProperty("Input").GetString(), page.GetProperty("Actions").EnumerateArray() |> Seq.map kindOf |> Seq.toList)
        with _ -> None)
    |> Seq.toList

let hits = rows |> List.filter (fun (input, _) -> throws.IsMatch input && purpose.IsMatch input && blow.IsMatch input)
printfn $"pages {rows.Length}; words with a throw or noise, a purpose and a blow: {hits.Length}"

if isShown then
    for input, turns in hits |> List.groupBy fst |> List.map (fun (input, group) -> input, List.map snd group) do
        printfn $"[{turns.Length}x] {input}\n     {turns |> List.countBy id}"
else
    printfn $"actions: {hits |> List.collect snd |> List.countBy id}"

// Self-check: the ticket's line must be found, and each part must find something, or a zero means nothing.
let ticket = "Pip tosses a rusted helmet down the stair so the goblin turns to look, then shoots it with his longbow."
printfn $"ticket's line found: {throws.IsMatch ticket && purpose.IsMatch ticket && blow.IsMatch ticket}"
let count (test: Regex) = rows |> List.filter (fst >> test.IsMatch) |> List.length
let distinct chosen = chosen |> List.map fst |> List.distinct |> List.length
printfn $"distinct inputs {distinct rows}; throws {count throws}, purpose {count purpose}, blow {count blow}"
// A wider net: a throw or noise and a blow, whatever the purpose; or a purpose and a blow.
let wide = rows |> List.filter (fun (input, _) -> blow.IsMatch input && (throws.IsMatch input || purpose.IsMatch input))
printfn $"wider net: {wide.Length} pages, {distinct wide} inputs"
if isShown then
    for input, turns in wide |> List.groupBy fst |> List.map (fun (input, group) -> input, List.map snd group) do
        printfn $"[{turns.Length}x] {input}\n     {turns |> List.countBy id}"
