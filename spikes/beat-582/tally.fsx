// #582 (docs/design/beat-after-log.md): the readers' finds counted against the marks. No model.
//   dotnet fsi spikes/beat-582/tally.fsx <run folder> <arm>...
// Reads key-<file>-<reader>.tsv and finds-<file>-<reader>.tsv for the files faults, news and speech.
open System
open System.IO

let run = fsi.CommandLineArgs[1]
let arms = fsi.CommandLineArgs |> Array.skip 2 |> List.ofArray

let rows (name: string) =
    File.ReadAllLines(Path.Combine(run, name))
    |> Array.filter (fun line -> line.Trim() <> "")
    |> Array.map (fun line -> line.Split '\t' |> Array.map _.Trim())
    |> List.ofArray

let readersOf (file: string) =
    Directory.GetFiles(run, $"finds-{file}-*.tsv")
    |> Array.map (fun path -> (Path.GetFileNameWithoutExtension path).Substring($"finds-{file}-".Length))
    |> List.ofArray

/// Reader, entry, arm and the rest of the reader's line.
let finds (file: string) =
    [ for reader in readersOf file do
          let key = rows $"key-{file}-{reader}.tsv" |> List.map (fun row -> (row[0], row[1]), row[2]) |> Map.ofList

          for row in rows $"finds-{file}-{reader}.tsv" do
              match key.TryFind(row[0], row[1]) with
              | Some arm -> reader, row[0], arm, List.ofArray row[2..]
              | None -> printfn "NOT IN THE KEY: %A" row ]

let line (title: string) (count: string -> string) =
    printfn "%-46s %s" title (String.Join("  ", arms |> List.map (fun arm -> $"{arm} {count arm}")))

let faults = finds "faults"

/// The entries of an arm that at least so many readers have a line for.
let pages finds least is arm =
    finds
    |> List.filter (fun (_, _, of', rest) -> of' = arm && is rest)
    |> List.map (fun (reader, id, _, _) -> reader, id)
    |> List.distinct
    |> List.countBy snd
    |> List.filter (fun (_, readers) -> readers >= least)
    |> List.map fst
    |> Set.ofList

let heavy (rest: string list) = rest.Length > 1 && int rest[1] >= 2
let isFault (rest: string list) = (rest.Head.StartsWith "T-" || rest.Head.StartsWith "L-") && heavy rest

for least in [ 1; 2 ] do
    printfn "\n== at least %d of %d readers ==" least (readersOf "faults").Length
    let count is arm = string (pages faults least is arm |> Set.count)
    line "pages with a fault (weight 2 or 3)" (count isFault)
    line "  that tell what is not so" (count (fun rest -> isFault rest && rest.Head.StartsWith "T-"))
    line "  that leave out what is so" (count (fun rest -> isFault rest && rest.Head.StartsWith "L-"))
    line "pages with something new" (count (fun rest -> rest.Head = "N-NEW"))
    line "ledger pages" (count (fun rest -> rest.Head = "LEDGER"))
    line "logs that did not do what was asked" (count (fun rest -> rest.Head = "LOG"))
    line "pages that lost news (weight 2 or 3)" (fun arm -> string (pages (finds "news") least (fun rest -> rest.Head = "LOST" && heavy rest) arm |> Set.count))

let news = finds "news"

line "\npieces of news on the pages, a reader's mean" (fun arm ->
    let told = news |> List.filter (fun (_, _, of', rest) -> of' = arm && rest.Head = "COUNT") |> List.sumBy (fun (_, _, _, rest) -> float rest[1])
    $"%.1f{told / float (readersOf "news").Length}")

printfn "\n== speech: which is the flatter, of the pairs with head =="

for arm in List.tail arms do
    let calls =
        [ for reader in readersOf "speech" do
              let key = rows $"key-speech-{reader}.tsv" |> List.filter (fun row -> row[4] = arm)
              let called = rows $"finds-speech-{reader}.tsv" |> List.map (fun row -> row[0], row[1]) |> Map.ofList

              for number, letters in key |> List.groupBy (fun row -> row[0]) do
                  match called.TryFind number with
                  | Some "SAME" -> "same"
                  | Some letter -> letters |> List.find (fun row -> row[1] = letter) |> fun row -> if row[2] = "head" then "head" else "arm"
                  | None -> "not read" ]
        |> List.countBy id

    printfn "%s: %A" arm calls

printfn "\n== every line, by entry =="

for id, group in faults @ news |> List.filter (fun (_, _, _, rest) -> rest.Head <> "COUNT") |> List.groupBy (fun (_, id, _, _) -> id) |> List.sortBy fst do
    printfn "%s" id

    for reader, _, arm, rest in group |> List.sortBy (fun (_, _, arm, _) -> arm) do
        printfn "   %-6s %s %s" arm reader (String.Join(" ", rest))
