// Run: `dotnet fsi spikes/ask-dm-121/count.fsx spikes/ask-dm-121/labels spikes/ask-dm-121/labels`. Counts the blind readers' labels against the key.
open System.IO

let sheets, labels = fsi.CommandLineArgs[1], fsi.CommandLineArgs[2]
let rows (path: string) = File.ReadAllLines path |> Array.toList |> List.filter ((<>) "") |> List.map (fun line -> line.Split '\t')
let key = rows (Path.Combine(sheets, "key.tsv"))
let weak = set [ "7"; "8"; "16"; "18"; "19"; "20"; "22" ]

/// number -> pair, kind for one sheet
let keyOf (sheet: string) = key |> List.filter (fun row -> row[0] = sheet) |> List.map (fun row -> row[1], (row[2], row[3])) |> Map.ofList

/// What both readers marked, and what only one did.
let both (name: string) (column: int) =
    let marked (reader: int) =
        rows (Path.Combine(labels, $"labels-{name}-{reader}.tsv")) |> List.filter (fun row -> row[column] = "1") |> List.map (fun row -> row[0]) |> Set.ofList

    let one, two = marked 1, marked 2
    Set.intersect one two, (one - two) + (two - one)

let report (title: string) (sheet: string) (column: int) =
    let agreed, split = both sheet column
    let keys = keyOf sheet
    let kind wanted = Set.filter (fun number -> snd keys[number] = wanted)
    let strong = agreed |> kind "near" |> Set.filter (fun number -> not (weak.Contains(fst keys[number])))
    printfn "%s: near %d of 72 (stronger pairs %d of 51), control %d of 72; readers differ on %d (%A)" title (agreed |> kind "near").Count strong.Count (agreed |> kind "control").Count split.Count (Set.toList split)

report "said" "judge" 1
report "stored" "judge" 2
report "hints" "hints" 1

// "pairs": picked from the questions with their answers; "questions": from the questions alone.
for test, reader in List.allPairs [ "pairs"; "questions" ] [ 1; 2 ] do
    let keys = keyOf "pairs"
    let picks = rows (Path.Combine(labels, $"labels-{test}-{reader}.tsv"))
    let right = picks |> List.filter (fun row -> snd keys[row[0] + row[1]] = "near") |> List.length
    printfn "%s, reader %d: right %d of %d" test reader right picks.Length
