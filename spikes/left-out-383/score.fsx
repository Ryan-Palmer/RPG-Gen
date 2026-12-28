// #383: joins the two blind readers' lines with the key. No model.
// dotnet fsi score.fsx <folder with a1..a3.txt and b1..b3.txt>
open System.IO

let folder = fsi.CommandLineArgs[1]

let read (reader: string) =
    [ for part in 1..3 do
          for line in File.ReadAllLines(Path.Combine(folder, $"{reader}{part}.txt")) do
              let cells = line.Split '|' |> Array.map _.Trim()
              if cells.Length >= 5 then int cells[0], cells ]
    |> Map.ofList

let a, b = read "a", read "b"
let key = File.ReadAllLines(Path.Combine(__SOURCE_DIRECTORY__, "key.tsv")) |> Array.map _.Split('\t') |> List.ofArray

let both index (case: int) = if a[case][index] = b[case][index] then a[case][index] else "split"
printfn "cases %d, %d" a.Count b.Count
for name, index in [ "told", 1; "where", 2; "missed", 3; "after", 4 ] do
    printfn "the same on %s: %d" name (key |> List.filter (fun row -> both index (int row[0]) <> "split") |> List.length)

for kind in [ "foe"; "other"; "told" ] do
    let cases = key |> List.filter (fun row -> row[1] = kind) |> List.map (fun row -> int row[0], row)
    printfn "\n%s: %d" kind cases.Length
    printfn "  told in any words: %A" (cases |> List.countBy (fst >> both 1))
    let silent = cases |> List.filter (fst >> both 1 >> (=) "NO")
    printfn "  not told, by both: %d; where %A" silent.Length (silent |> List.countBy (fst >> both 2))
    let isFault (case, _) = both 2 case = "HERE" && both 3 case = "MISSED"
    let faults = silent |> List.filter isFault
    printfn "  a fault (not told, HERE, MISSED, by both): %d; by at least one %d" faults.Length (silent |> List.filter (fun (case, _) -> a[case][3] = "MISSED" || b[case][3] = "MISSED") |> List.length)
    for case, row in faults do
        printfn "    %d %s | %s %s p%s | beat tells %s, last told %s ago, after %s | %s" case row[6] row[2] row[3] row[4] row[8] row[9] (both 4 case) (Array.last a[case])
    for case, row in silent |> List.filter (fst >> both 2 >> (=) "GONE") do
        printfn "    gone: %d %s | %s %s p%s | after %s | %s" case row[6] row[2] row[3] row[4] (both 4 case) (Array.last a[case])
