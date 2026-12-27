// Counts the readers' answers for docs/design/event-place.md (#469). No model.
// Usage: dotnet fsi spikes/event-place-469/score.fsx <run folder>   (with fit-1.tsv, fit-2.tsv, whole-1.tsv, whole-2.tsv)
open System.IO

let private folder = (fsi.CommandLineArgs |> Array.skip 1)[0]

let private rows (file: string) =
    [ for line in File.ReadAllLines(Path.Combine(folder, file)) do
          if line.Trim() <> "" then
              yield line.Split '\t' |> Array.map _.Trim() ]

let private answers (file: string) =
    rows file |> List.map (fun row -> int row[0], row[1].Trim('`').ToUpperInvariant()) |> Map.ofList

/// number, arm, world, event, place, start
let private fitKey = rows "fit-key.tsv"
let private fit = [ answers "fit-1.tsv"; answers "fit-2.tsv" ]

for arm in [ "T"; "F"; "Q" ] do
    let items = fitKey |> List.filter (fun row -> row[1] = arm)
    let atStart (row: string array) = row[4] = row[5]

    let right (row: string array) (answer: string) =
        answer = "PLACE" || (answer = "START" && atStart row)

    let both =
        items |> List.filter (fun row -> fit |> List.forall (fun reader -> right row reader[int row[0]]))

    let each =
        fit |> List.map (fun reader -> items |> List.filter (fun row -> right row reader[int row[0]]) |> List.length)

    let away = items |> List.filter (atStart >> not)
    let awayRight = both |> List.filter (atStart >> not)

    printfn
        "%s fit: both %d of %d (each reader %A); at the start given %d; away from the start both %d of %d"
        arm
        both.Length
        items.Length
        each
        (items.Length - away.Length)
        awayRight.Length
        away.Length

/// number, arm, world
let private wholeKey = rows "whole-key.tsv"

for reader, file in [ 1, "whole-1.tsv"; 2, "whole-2.tsv" ] do
    let found = answers file

    for arm in [ "T"; "F" ] do
        let plans = wholeKey |> List.filter (fun row -> row[1] = arm)
        let yes = plans |> List.filter (fun row -> found[int row[0]] = "YES")
        let lost = plans |> List.filter (fun row -> found[int row[0]] <> "YES") |> List.map (fun row -> row[2])
        printfn "reader %d, %s: hangs together %d of %d; not: %A" reader arm yes.Length plans.Length lost
