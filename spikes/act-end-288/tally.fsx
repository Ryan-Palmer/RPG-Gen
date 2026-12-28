/// #288: the tables of docs/design/act-holds.md from the committed keys and readers' marks (spikes/act-end-288/marks).
/// dotnet fsi spikes/act-end-288/tally.fsx
open System.IO

let private marks = Path.Combine(__SOURCE_DIRECTORY__, "marks")

let private rows (file: string) =
    File.ReadAllLines(Path.Combine(marks, file))
    |> Array.map (fun line -> line.Split '\t' |> Array.map _.Trim())
    |> Array.filter (fun cells -> fst (System.Int32.TryParse cells[0]))
    |> List.ofArray

let private byItem (file: string) = rows file |> List.map (fun cells -> int cells[0], cells) |> Map.ofList

// What held each page: a letter counts when both readers give it.
for set, blank in [ "held-551", []; "held-mend", [ 7; 14; 47; 51; 56; 63; 69; 71 ] ] do
    let first, second = byItem $"{set}-reader-1.tsv", byItem $"{set}-reader-2.tsv"
    printfn $"\n{set}: held by | pages | R | W | T | N | split | not judged (no event in the file)"

    for held, group in
        rows $"{set}-key.tsv"
        |> List.groupBy (fun cells -> cells[3], cells.Length > 4 && cells[4].StartsWith "Over") do
        let items = group |> List.map (fun cells -> int cells[0])
        let judged = items |> List.except blank

        let count letter =
            judged
            |> List.filter (fun item -> first[item][1] = letter && second[item][1] = letter)
            |> List.length

        let split = judged |> List.filter (fun item -> first[item][1] <> second[item][1]) |> List.length
        let name, finished = held
        let right, wrong, already, nonsense = count "R", count "W", count "T", count "N"
        let note = if finished then " (a finished danger recorded)" else ""

        printfn
            $"{name}{note} | {items.Length} | {right} | {wrong} | {already} | {nonsense} | {split} | {items.Length - judged.Length}"

// The pages given an event: a mark counts when both say Y.
let private first = byItem "ends-reader-1.tsv"
let private second = byItem "ends-reader-2.tsv"
let private key = rows "ends-key.tsv"

let private report (name: string) (group: string array list) =
    let both column =
        group
        |> List.filter (fun cells ->
            let item = int cells[0]
            first[item][column] = "Y" && second[item][column] = "Y")
        |> List.length

    printfn $"{name} | {group.Length} | {both 1} | {both 3} | {both 2} | {both 4}"

printfn "\nevent pages: arm | pages | told | stand-off | leaving | from nowhere"

for arm, group in key |> List.groupBy (fun cells -> cells[1]) do
    report arm group

report
    "mend, the faulty rule would have held"
    (key |> List.filter (fun cells -> cells[1] = "mend" && cells[6] = "True"))

report "mend, pressed" (key |> List.filter (fun cells -> cells[1] = "mend" && cells[2] = "press"))
