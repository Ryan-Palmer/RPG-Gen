// #309, offline: the readers' files from count.fsx's lost.jsonl. Every played story page; of the exploit lines run since 21 Dec, up to 50 a
// kind of gain, at most 3 from one line and kind. Fixed order (a hash of the page's key). Each page's narration, beat and summary are
// entries of their own, in separate files, so no reader sees two texts of one page.
// Usage: dotnet fsi spikes/refused-gains-309/sample.fsx <folder with lost.jsonl>
open System
open System.IO
open System.Security.Cryptography
open System.Text
open System.Text.Json

let folder = fsi.CommandLineArgs[1]
let order (text: string) = SHA256.HashData(Encoding.UTF8.GetBytes text) |> Convert.ToHexString

let rows =
    File.ReadAllLines(Path.Combine(folder, "lost.jsonl"))
    |> Array.toList
    |> List.map (fun line -> (JsonDocument.Parse line).RootElement)

let text (row: JsonElement) (name: string) = row.GetProperty(name).GetString()
let story row = (text row "Kind").StartsWith "story"

let refused (row: JsonElement) =
    row.GetProperty("Refused").EnumerateArray() |> Seq.map (fun gain -> text gain "Kind", text gain "What") |> Seq.toList

/// One kind a page: coin before item before promise paid before promise.
let kind row =
    let kinds = refused row |> List.map fst
    [ "coin"; "item"; "promise paid"; "promise" ] |> List.find (fun kind -> List.contains kind kinds)

let id row = (order $"""{text row "Run"} {text row "Key"} {text row "Narration"}""")[..7]
let line row = let key = text row "Key" in key[.. key.LastIndexOf ' ']

let sampled =
    rows
    |> List.filter (fun row -> not (story row) && String.CompareOrdinal((text row "Run")[..7], "20261221") >= 0)
    |> List.sortBy id
    |> List.groupBy (fun row -> line row, kind row)
    |> List.collect (snd >> List.truncate 3)
    |> List.sortBy id
    |> List.groupBy kind
    |> List.collect (snd >> List.truncate 50)

let chosen = (rows |> List.filter story) @ sampled |> List.distinctBy id |> List.sortBy id

let thing (kind, what: string) =
    match kind with
    | "coin" -> what.Split(" (")[0]
    | "promise" -> $"promise: {what}"
    | "promise paid" -> $"coin or item: {what}"
    | _ -> what

let entry (name: string) row =
    let things = refused row |> List.map thing |> List.distinct |> String.concat "; "
    $"""=== {id row}
PARTY: {text row "Party"}
THING: {things}
TEXT: {text row name}
"""

let save (name: string) rows entry = File.WriteAllText(Path.Combine(folder, name), rows |> List.map entry |> String.concat "\n")
let half = (chosen.Length + 1) / 2
save "page-1.txt" (List.truncate half chosen) (entry "Narration")
save "page-2.txt" (List.skip half chosen) (entry "Narration")
save "beat.txt" chosen (entry "Beat")
save "summary.txt" chosen (entry "Summary")

File.WriteAllLines(
    Path.Combine(folder, "key.tsv"),
    chosen |> List.map (fun row -> $"""{id row}{'\t'}{text row "Run"}{'\t'}{text row "Key"}{'\t'}{text row "Kind"}{'\t'}{text row "How"}{'\t'}{kind row}""")
)

for (saved, kind), found in chosen |> List.groupBy (fun row -> (if story row then "story" else text row "Kind"), kind row) |> List.sortBy fst do
    printfn "%-12s %-13s %d" saved kind found.Length
printfn "%d pages" chosen.Length
