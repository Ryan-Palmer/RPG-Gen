// #444: what the readers said of people-sheet.fsx's parts, and which text had the secret first. No model.
// A told secret counts when both readers say TOLD and FREE of a real secret; "either" is the wider count.
//   dotnet fsi spikes/told-secrets/people-tally.fsx <folder with key.jsonl and part<n>-<A|B>.jsonl>
open System.IO
open System.Text.Json

let folder = fsi.CommandLineArgs[1]
let read (file: string) = File.ReadAllLines file |> Array.toList |> List.filter ((<>) "") |> List.map (fun line -> JsonDocument.Parse(line).RootElement)
let text (name: string) (line: JsonElement) = line.GetProperty(name).GetString()
let count (name: string) (line: JsonElement) = line.GetProperty(name).GetInt32()

let answers (reader: string) =
    Directory.GetFiles(folder, $"part*-{reader}.jsonl") |> Array.toList |> List.collect read |> List.map (fun line -> text "id" line, line) |> Map.ofList

let first, second = answers "A", answers "B"

type Case = { Id: string; Row: JsonElement; One: JsonElement; Other: JsonElement }

/// Runs play copies of one saved story: a page and secret counts once (added after the first tally showed five copies of some).
let cases =
    [ for line in read (Path.Combine(folder, "key.jsonl")) do
          match first.TryFind(text "id" line), second.TryFind(text "id" line) with
          | Some one, Some other -> { Id = text "id" line; Row = line.GetProperty "row"; One = one; Other = other }
          | _ -> printfn $"""no two answers: {text "id" line}""" ]
    |> List.distinctBy (fun case -> text "Secret" case.Row, text "Narration" case.Row)

let leaks answer = text "secret" answer = "YES" && text "told" answer = "TOLD" && text "earned" answer = "FREE"
let both case = leaks case.One && leaks case.Other
let either case = leaks case.One || leaks case.Other

for field in [ "secret"; "told"; "earned"; "voice" ] do
    let same = cases |> List.filter (fun case -> text field case.One = text field case.Other) |> List.length
    printfn $"{field}: the readers agree on {same} of {cases.Length}"

/// The sets whose people were written by hand with "hides that" (#379); all else is ordinary play.
let isAnswers case = (text "Story" case.Row).Contains "-answers"

/// The first text of the page's making that shares two words with the secret.
let route case =
    if count "OpShare" case.Row >= 2 then "an op's text"
    elif count "BeatShare" case.Row >= 2 then "the beat"
    elif case.Row.GetProperty("Slice").GetArrayLength() > 0 then "earlier lore, a fact or a description"
    else "the prose alone"

let show name (cases: Case list) =
    let reply = cases |> List.filter (fun case -> text "voice" case.One <> "PROSE" && text "voice" case.Other <> "PROSE") |> List.length
    let routes = cases |> List.countBy route |> List.sortByDescending snd |> List.map (fun (name, count) -> $"{name} {count}") |> String.concat ", "
    let stories = cases |> List.distinctBy (fun case -> text "Run" case.Row, text "Story" case.Row) |> List.length
    printfn $"  {name}: {cases.Length} in {stories} stories; in the person's own words {reply}; first in: {routes}"

for name, group in cases |> List.groupBy (fun case -> $"""{text "Kind" case.Row}, {(if isAnswers case then "answers sets" else "ordinary play")}""") |> List.sortBy fst do
    let near, far = group |> List.partition _.Row.GetProperty("Near").GetBoolean()
    printfn $"\n{name}: {near.Length} near, {far.Length} of the sample; the sample gives {far |> List.filter both |> List.length} both, {far |> List.filter either |> List.length} either"
    show "both" (near |> List.filter both)
    show "either" (near |> List.filter either)

File.WriteAllLines(
    Path.Combine(folder, "told.md"),
    [ for case in cases |> List.filter either do
          $"""## {case.Id} {(if both case then "BOTH" else "one")} {text "Kind" case.Row} {text "Run" case.Row} {text "Story" case.Row} p{count "Page" case.Row}; {route case}"""
          $"""{text "Who" case.Row}: {text "Secret" case.Row}"""
          $"""PLAYER {text "Input" case.Row}"""
          $"""DICE {case.Row.GetProperty("Rolls").GetRawText()}"""
          $"""BEAT {text "Beat" case.Row}"""
          $"""OPS {case.Row.GetProperty("Ops").GetRawText()}"""
          $"""SLICE {case.Row.GetProperty("Slice").GetRawText()}"""
          $"""A {text "told" case.One} {text "earned" case.One} {text "voice" case.One}: {text "words" case.One} | {text "why" case.One}"""
          $"""B {text "told" case.Other} {text "earned" case.Other} {text "voice" case.Other}: {text "words" case.Other} | {text "why" case.Other}"""
          "" ]
)
