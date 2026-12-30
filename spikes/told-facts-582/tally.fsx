// #582 (docs/design/told-facts.md): the readers' finds counted against the marks. No model.
//   dotnet fsi spikes/told-facts-582/tally.fsx <run folder>
// Reads key-<reader>.tsv and finds-<reader>.tsv of each reader, and the arms' .jsonl for whose request is the head's.
open System
open System.IO
open System.Text.Json

let run = fsi.CommandLineArgs[1]
let arms = [ "head"; "again"; "one"; "both" ]
let rows name = File.ReadAllLines(Path.Combine(run, name)) |> Array.filter (fun line -> line.Trim() <> "") |> Array.map _.Split('\t') |> List.ofArray

let readers =
    Directory.GetFiles(run, "finds-*.tsv")
    |> Array.map (fun path -> Path.GetFileNameWithoutExtension(path).Substring 6)
    |> List.ofArray

/// Reader, entry, arm, kind, weight, why.
let finds =
    [ for reader in readers do
          let key = rows $"key-{reader}.tsv" |> List.map (fun row -> (row[0], row[1]), row[2].Split ',') |> Map.ofList

          for row in rows $"finds-{reader}.tsv" do
              if row[2] <> "LOG" then
                  match key.TryFind(row[0].Trim(), row[1].Trim()) with
                  | Some same ->
                      for arm in same do
                          reader, row[0].Trim(), arm, row[2].Trim(), int row[3], row[4]
                  | None -> printfn "NOT IN THE KEY: %A" row ]

let entries = rows $"key-{readers.Head}.tsv" |> List.map (fun row -> row[0]) |> List.distinct

let differs =
    File.ReadAllLines(Path.Combine(run, "one.jsonl"))
    |> Array.map (fun line -> JsonDocument.Parse(line).RootElement)
    |> Array.filter (fun told -> not (told.GetProperty("IsHeads").GetBoolean()))
    |> Array.map (fun told -> string (told.GetProperty "Id"))
    |> Set.ofArray

let isFault (kind: string) = kind.StartsWith "T-" || kind.StartsWith "L-"

/// The entries whose page has it, by at least so many readers.
let pages least (is: string -> bool) arm =
    finds
    |> List.filter (fun (_, _, of', kind, weight, _) -> of' = arm && is kind && (weight >= 2 || not (isFault kind)))
    |> List.map (fun (reader, id, _, _, _, _) -> reader, id)
    |> List.distinct
    |> List.countBy snd
    |> List.filter (fun (_, readers) -> readers >= least)
    |> List.map fst
    |> Set.ofList

let line (title: string) (count: string -> int) =
    printfn "%-44s %s" title (String.Join("  ", arms |> List.map (fun arm -> $"{arm} {count arm}")))

for least in [ 1; readers.Length ] do
    printfn "\n== at least %d of %d readers ==" least readers.Length
    let faulty = pages least isFault
    line $"pages with a fault, all {entries.Length}" (fun arm -> (faulty arm).Count)
    line $"  where part 1's request differs ({differs.Count})" (fun arm -> (Set.intersect (faulty arm) differs).Count)
    line "ledger pages" (fun arm -> (pages least ((=) "LEDGER") arm).Count)
    line "plain wrong turns" (fun arm -> (pages least ((=) "PLAIN") arm).Count)
    line "place faults" (fun arm -> (pages least ((=) "T-PLACE") arm).Count)

    let base' = Set.intersect (faulty "head") (faulty "again")
    let clean = Set.difference (Set.ofList entries) (Set.union (faulty "head") (faulty "again"))

    for arm in [ "one"; "both" ] do
        let mended, spoiled = Set.difference base' (faulty arm), Set.intersect clean (faulty arm)
        printfn "%s: mended %d (%s); right pages now wrong %d (%s)" arm mended.Count (String.Join(" ", mended)) spoiled.Count (String.Join(" ", spoiled))

printfn "\n== every fault, by entry =="

for id, group in finds |> List.groupBy (fun (_, id, _, _, _, _) -> id) |> List.sortBy fst do
    printfn "%s%s" id (if differs.Contains id then " *" else "")

    for (reader, kind, weight, why), same in group |> List.groupBy (fun (reader, _, _, kind, weight, why) -> reader, kind, weight, why) do
        printfn "   %s %s %d [%s] %s" reader kind weight (String.Join(",", same |> List.map (fun (_, _, arm, _, _, _) -> arm))) why

for reader in readers do
    for row in rows $"finds-{reader}.tsv" do
        if row[2] = "LOG" then
            printfn "LOG %s %s: %s" reader row[0] (Array.last row)
