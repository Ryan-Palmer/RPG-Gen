// #364: joins the eight writers' drafts of each table, checks the fields and closed values, numbers the rows and writes
// `all-<table>.jsonl` for the readers, with the seeds mixed. Prints what is wrong and the most alike pairs.
// Usage: dotnet fsi spikes/tables-364/merge.fsx
#load "shared.fsx"

open System
open System.IO
open System.Text.Json
open System.Text.Json.Nodes
open System.Text.RegularExpressions
open Shared

let fields =
    Map
        [ "threats", "what driver needs"
          "wants", "kind text needs"
          "secrets", "kind text needs"
          "manners", "text"
          "trades", "trade settings"
          "places", "name map land safe hub settings trades see ask needs"
          "road", "id kind land ends text choice people ride risk foe needs"
          "camp", "kind who moment shelter settings text needs"
          "rumours", "truth text really settings needs"
          "things", "kind key nature past settings needs" ]
    |> Map.map (fun _ names -> names.Split ' ' |> Set.ofArray)

/// Words that no row may have.
let banned =
    Regex(@"\b(hooded|cloaked|prophec\w*|cult|necromancer\w*|amulet\w*|runes?|ravens?|eerie|ominous|mysterious\w*|ancient|strange\w*|dawn|hurry|too late|deadline)\b|[;–—]", RegexOptions.IgnoreCase)

let options = JsonSerializerOptions(Encoder = Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping)

for table in tables do
    let rows =
        Directory.GetFiles($"{folder}/drafts", $"{table}-*.jsonl")
        |> Array.sort
        |> Array.collect (read >> Array.ofList)

    Random(364).Shuffle rows

    let numbered =
        rows
        |> Array.mapi (fun index row ->
            let names = row.AsObject() |> Seq.map _.Key |> Set.ofSeq
            let number = $"{table[0]}{index + 1}"
            if names <> fields[table] then printfn $"{table} {number}: fields {names}"
            let whole = row.ToJsonString options
            for found in banned.Matches whole do printfn $"{table} {number}: '{found.Value}' in {subject table row}"
            let copy = JsonObject()
            copy["n"] <- number
            for pair in row.AsObject() do copy[pair.Key] <- (match pair.Value with null -> null | value -> value.DeepClone())
            copy)

    File.WriteAllLines($"{folder}/all-{table}.jsonl", numbered |> Array.map _.ToJsonString(options))
    let words = numbered |> Array.map (fun row -> text "n" row, subject table row, stems (subject table row))

    let pairs =
        [ for i in 0 .. words.Length - 1 do
              for j in i + 1 .. words.Length - 1 do
                  let (one, _, first), (other, _, second) = words[i], words[j]
                  overlap first second, one, other ]
        |> List.sortDescending

    printfn $"{table}: {rows.Length} rows; pairs over 0.3: {pairs |> List.filter (fun (score, _, _) -> score > 0.3) |> List.length}"
    if table <> "trades" then
        for score, one, other in List.truncate 3 pairs do printfn $"    {score:F2} {one} {other}"
