// #383: the shape of the faults: another foe is there and the beat has that one's whole name, not this one's. How often, and
// how many of the read cases are faults? No model. dotnet fsi pairs.fsx <rows.tsv of collect.fsx>
open System.IO

let cells (path: string) = File.ReadAllLines path |> Array.map _.Split('\t') |> List.ofArray
let here name = Path.Combine(__SOURCE_DIRECTORY__, name)
let foes = cells fsi.CommandLineArgs[1] |> List.tail |> List.filter (fun row -> row[8] = "True" && row[5] = "Hostile")
let page (row: string array) = row[0], row[1], row[2]
let onPage = foes |> List.groupBy page |> Map.ofList

let isShape (row: string array) =
    row[18] = "False" && onPage[page row] |> List.exists (fun other -> other[3] <> row[3] && other[18] = "True")

printfn "foe pages of this shape: %d" (foes |> List.filter isShape |> List.length)

let answers (prefix: string) reader parts =
    [ for part in 1..parts do
          for line in File.ReadAllLines(here $"readings/{prefix}{reader}{part}.txt") do
              let parts = line.Split '|' |> Array.map _.Trim()
              parts.[0], parts ]
    |> Map.ofList

for prefix, key, parts in [ "", "key.tsv", 3; "loose-", "key-loose.tsv", 2; "part-", "key-part.tsv", 1 ] do
    let a, b = answers prefix "a" parts, answers prefix "b" parts

    for shape, cases in
        cells (here key)
        |> List.filter (fun row -> row[1] <> "other")
        |> List.map (fun row ->
            let one, two = a.[row[0]], b.[row[0]]
            let isFault = [ one; two ] |> List.forall (fun line -> line[1] = "NO" && line[2] = "HERE" && line[3] = "MISSED")
            let found = foes |> List.find (fun foe -> foe[0] = row[2] && foe[1] = row[3] && foe[2] = row[4] && foe[3] = row[5])
            isShape found, isFault)
        |> List.groupBy fst do
        printfn "%s shape %b: %d cases, %d faults" key shape cases.Length (cases |> List.filter snd |> List.length)
