// #434: the two readers' answers (reader.md) against when the state got the thing. No model.
// Usage: dotnet fsi spikes/opening-thing-434/tally.fsx <folder with cases.jsonl, readerA.jsonl and readerB.jsonl>
open System.IO
open System.Text.Json
open System.Text.RegularExpressions

let folder = fsi.CommandLineArgs[1]
let lines (name: string) = File.ReadAllLines(Path.Combine(folder, name)) |> Array.toList |> List.filter ((<>) "") |> List.map (fun line -> JsonDocument.Parse(line).RootElement)
let text (name: string) (line: JsonElement) = line.GetProperty(name).GetString()
let count (name: string) (case: JsonElement) = case.GetProperty(name).GetArrayLength()
let first, second = lines "readerA.jsonl", lines "readerB.jsonl"

let state case =
    if count "HeldBefore" case > 0 then "1 before"
    elif count "HeldAfter" case > 0 then "2 on that page"
    elif count "HeldLater" case > 0 then "3 later"
    else "4 never"

/// Words for more than going up to it and looking.
let hands = Regex(@"\b(tak(e|es|ing)|lift|lever|open|grab|pull|haul|snag|catch|secure|pick|steal|search|pry|poke|contents|board|load|save|destroy|brace)\w*\b", RegexOptions.IgnoreCase)

for field in [ "goes"; "page"; "after"; "hold" ] do
    let same = List.zip first second |> List.filter (fun (one, other) -> text field one = text field other) |> List.length
    printfn $"{field}: the readers agree on {same} of {first.Length}"

// A thing that only the record has twice is no fault that a player sees: both readers named these four as such.
let recordOnly = set [ "C20"; "C36"; "C43"; "C47" ]

let goes =
    List.zip3 (lines "cases.jsonl") first second
    |> List.filter (fun (_, one, other) -> text "goes" one = "YES" || text "goes" other = "YES")
    |> List.map (fun (case, one, other) ->
        let id = text "id" one
        let either field wanted = List.contains (text field one) wanted || List.contains (text field other) wanted
        let over = either "page" [ "PARTLY"; "IGNORED"; "DENIED" ]
        let later = either "after" [ "LOST"; "TWICE"; "CLASH" ] && not (recordOnly.Contains id)
        {| Id = id
           State = state case
           Run = (text "Id" case).Split('/')[0]
           Same = text "Event" case, text "Input" case
           Hands = hands.IsMatch(text "Input" case)
           Over = over
           Later = later
           Record = recordOnly.Contains id |})

printfn $"{goes.Length} cases go for the thing; from here each opening and player line counts once"
let once = goes |> List.distinctBy _.Same

let show (name: string) (cases: {| Id: string; State: string; Run: string; Same: string * string; Hands: bool; Over: bool; Later: bool; Record: bool |} list) =
    let number test = cases |> List.filter test |> List.length
    printfn $"{name}: {cases.Length}; passed over {number _.Over}; wrong later {number _.Later}; a player could notice {number (fun case -> case.Over || case.Later)}; only the record {number _.Record}"

show "all" once
for name, cases in once |> List.groupBy _.State |> List.sortBy fst do show name cases
for hand, cases in once |> List.groupBy _.Hands do show (if hand then "hands on it" else "looks or goes to it") cases
for _, cases in goes |> List.groupBy _.Same |> List.filter (fun (_, cases) -> cases.Length > 1) do
    let ids = cases |> List.map (fun case -> $"{case.Id} {case.Run} {case.State}") |> String.concat " | "
    printfn $"one opening and line: {ids}"
